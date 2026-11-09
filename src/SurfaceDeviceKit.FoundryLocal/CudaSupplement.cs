using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SurfaceDeviceKit.FoundryLocal;

public sealed record CudaSupplementStatus(string State, string Detail, string? Path = null);

/// <summary>
/// The Foundry Local CUDA provider bundles for Windows ARM64 leave out NVIDIA libraries that local models need. The 1.30 bundle
/// (Foundry Local 2.1) ships cuDNN 9 without its tensor-IR and convolution engine libraries, and some chat models (Phi-4-mini)
/// build their attention through cuDNN. The 1.31 bundle (Foundry Local 2.3) ships no CUDA runtime, cuBLAS or cuDNN at all.
/// This preloads NVIDIA's own redistributables (pinned by version and SHA-256, downloaded from PyPI or NVIDIA's package index
/// only when the user asks) before Foundry Local loads the provider. A copy another Surface demo app already prepared is reused.
/// Ported from the Surface Sales Kit, which ported it from the CES 2027 station.
/// </summary>
internal static class CudaSupplement
{
    private sealed record Wheel(string Name, string Version, string File, string Sha256, string Prefix);

    /// <summary>One set of NVIDIA libraries, installed to gpu-media-runtime\&lt;Tag&gt; and loaded in PreloadOrder.
    /// Needed while the active provider bundle lacks its Sentinel library.</summary>
    private sealed record Part(string Tag, string Label, string Sentinel, string[] PreloadOrder, Wheel[] Wheels, int DownloadMb, string Reason);

    /// <summary>Only Foundry Local 2.2 and later need this part; the 2.1 bundle carries these libraries itself.</summary>
    private static readonly Part CudaRuntime = new(
        "cudart-13.4.92_cublas-13.7.0.27", "CUDA runtime 13.4 and cuBLAS 13.7", "cudart64_13.dll",
        ["cudart64_13.dll", "cublasLt64_13.dll", "cublas64_13.dll"],
        [
            new("nvidia-cuda-runtime", "13.4.92", "nvidia_cuda_runtime-13.4.92-py3-none-win_arm64.whl",
                "43972819798ca06ad6354f6cbdb82a0a113f88b94e9ea90256d660027b0b3b60", "nvidia/cu13/bin/arm64/"),
            new("nvidia-cublas", "13.7.0.27", "nvidia_cublas-13.7.0.27-py3-none-win_arm64.whl",
                "4cf58f2c8a4743a2717b0f5c51a90f0d93ada416d71eb3d96b17ca29b7af0106", "nvidia/cu13/bin/arm64/"),
        ],
        160, "Foundry Local 2.3 CUDA provider bundle imports cuBLAS and loads the CUDA runtime without shipping either.");

    private static readonly Part Cudnn = new(
        "cudnn-9.26.1.1_nvrtc-13.4.92", "cuDNN 9.26 and NVRTC 13.4", "cudnn_cnn64_9.dll",
        [
            "nvrtc64_130_0.dll", "nvrtc-builtins64_134.dll", "cudnn64_9.dll", "cudnn_graph64_9.dll",
            "cudnn_engines_tensor_ir64_9.dll", "cudnn_engines_precompiled64_9.dll", "cudnn_engines_runtime_compiled64_9.dll",
            "cudnn_heuristic64_9.dll", "cudnn_ops64_9.dll", "cudnn_cnn64_9.dll", "cudnn_adv64_9.dll", "cudnn_ext64_9.dll",
        ],
        [
            new("nvidia-cudnn-cu13", "9.26.1.1", "nvidia_cudnn_cu13-9.26.1.1-py3-none-win_arm64.whl",
                "f1f2ec54a923ca02c9d8aee02a168da87067fae9ac0a408bb9ccf4936fe4a9f7", "nvidia/cudnn/bin/"),
            new("nvidia-cuda-nvrtc", "13.4.92", "nvidia_cuda_nvrtc-13.4.92-py3-none-win_arm64.whl",
                "1620066e967e93119d67338628935cbb1196b53a1474b07f14b7b77aba477284", "nvidia/cu13/bin/arm64/"),
        ],
        210, "Foundry Local CUDA provider bundle lacks cuDNN tensor-IR and convolution engine libraries.");

    // The runtime part loads first: cuBLAS needs cuBLASLt, and the provider imports both.
    private static readonly Part[] Parts = [CudaRuntime, Cudnn];

    private static readonly List<IntPtr> Handles = [];
    private static readonly Dictionary<string, string> Preloaded = new(StringComparer.Ordinal);

    internal static bool Applies(DeviceProfile device) =>
        device.Gpus.Any(g => g.Vendor == "nvidia") && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;

    private static string Target(string appData, Part part) => Path.Combine(appData, "gpu-media-runtime", part.Tag);

    internal static string? ActiveBundleBin(string appData)
    {
        string root = Path.Combine(appData, "ep", "cuda-ep");
        try
        {
            string name = File.ReadAllText(Path.Combine(root, "active")).Trim();
            if (name.Length == 0 || name is "." or ".." || name.IndexOfAny(['\\', '/', ':', '*', '?', '"', '<', '>', '|']) >= 0) return null;
            string bin = Path.Combine(root, "bundles", name, "bin");
            return Directory.Exists(bin) ? bin : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>The parts the active CUDA bundle lacks; no bundle yet counts as lacking them all. The CUDA runtime part only
    /// applies from Foundry Local 2.2 on (<paramref name="sdk22OrLater"/>).</summary>
    private static Part[] Needed(string appData, bool sdk22OrLater)
    {
        string? bin = ActiveBundleBin(appData);
        return Parts.Where(part => (sdk22OrLater || part != CudaRuntime) && (bin is null || !File.Exists(Path.Combine(bin, part.Sentinel)))).ToArray();
    }

    private static bool IsInstalled(Part part, string target) =>
        File.Exists(Path.Combine(target, "manifest.json")) && part.PreloadOrder.All(n => File.Exists(Path.Combine(target, "bin", n)));

    /// <summary>Finds (or, when allowed, downloads) the libraries the CUDA bundle lacks and preloads them. Must run before
    /// FoundryLocalManager.CreateAsync. A part already on the PC loads even while another still waits for downloads.</summary>
    internal static async Task<CudaSupplementStatus> EnsureAsync(string appData, IEnumerable<string> otherAppData, bool sdk22OrLater, bool allowDownload, Action<string>? progress, CancellationToken ct)
    {
        var missing = new List<Part>();
        foreach (var part in Needed(appData, sdk22OrLater))
        {
            if (Preloaded.ContainsKey(part.Tag)) continue;
            string target = Target(appData, part);
            if (!IsInstalled(part, target))
            {
                string? existing = otherAppData.Select(other => Target(other, part)).FirstOrDefault(t => IsInstalled(part, t));
                if (existing is not null) target = existing;
                else if (!allowDownload) { missing.Add(part); continue; }
                else await InstallAsync(part, target, progress, ct);
            }
            Preload(part, target);
        }
        var loaded = Parts.Where(part => Preloaded.ContainsKey(part.Tag)).ToList();
        string? paths = loaded.Count == 0 ? null : string.Join(";", loaded.Select(part => Preloaded[part.Tag]));
        if (missing.Count > 0)
            return new("missing", $"NVIDIA GPU libraries are not on this PC yet. Allow downloads to fetch NVIDIA {string.Join(" plus ", missing.Select(p => p.Label))} (about {missing.Sum(p => p.DownloadMb)} MB).", paths);
        if (loaded.Count == 0) return new("not_needed", "The CUDA provider bundle already includes the NVIDIA libraries it needs.");
        return new("active", $"NVIDIA {string.Join(" plus ", loaded.Select(p => p.Label))} loaded for local models on the NVIDIA GPU.", paths);
    }

    private static void Preload(Part part, string target)
    {
        string bin = Path.Combine(target, "bin");
        NativeMethods.AddDllDirectory(bin);
        foreach (string name in part.PreloadOrder)
        {
            IntPtr handle = NativeMethods.LoadLibraryExW(Path.Combine(bin, name), IntPtr.Zero,
                NativeMethods.LoadLibrarySearchDllLoadDir | NativeMethods.LoadLibrarySearchDefaultDirs);
            if (handle == IntPtr.Zero)
                throw new InvalidOperationException($"Could not load {name} from the NVIDIA GPU libraries (Win32 error {Marshal.GetLastWin32Error()}).");
            Handles.Add(handle);
        }
        Preloaded[part.Tag] = bin;
    }

    private static async Task InstallAsync(Part part, string target, Action<string>? progress, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        string staging = Path.Combine(Path.GetDirectoryName(target)!, ".staging-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Path.Combine(staging, "bin"));
        Directory.CreateDirectory(Path.Combine(staging, "licenses"));
        try
        {
            // A short connect timeout lets a blocked host fall through to the next source instead of stalling setup.
            using var http = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(30) }) { Timeout = TimeSpan.FromMinutes(30) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("SurfaceDeviceKit/1.0 (+https://pypi.org)");
            var sources = new JsonArray();
            foreach (var wheel in part.Wheels)
            {
                var (file, url) = await FetchAsync(http, wheel, staging, progress, ct);
                sources.Add(new JsonObject { ["name"] = wheel.Name, ["version"] = wheel.Version, ["file"] = wheel.File, ["sha256"] = wheel.Sha256, ["source"] = url });
                using (var archive = ZipFile.OpenRead(file))
                {
                    foreach (var entry in archive.Entries)
                    {
                        string full = entry.FullName.Replace('\\', '/');
                        if (full.StartsWith(wheel.Prefix, StringComparison.Ordinal) && full.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                            && !full[wheel.Prefix.Length..].Contains('/'))
                            entry.ExtractToFile(Path.Combine(staging, "bin", entry.Name), overwrite: true);
                        else if (full.EndsWith(".dist-info/licenses/LICENSE", StringComparison.Ordinal))
                            entry.ExtractToFile(Path.Combine(staging, "licenses", wheel.Name + "-LICENSE.txt"), overwrite: true);
                    }
                }
                File.Delete(file);
            }
            string[] incomplete = part.PreloadOrder.Where(n => !File.Exists(Path.Combine(staging, "bin", n))).ToArray();
            if (incomplete.Length > 0) throw new InvalidOperationException("The NVIDIA GPU libraries are incomplete: " + string.Join(", ", incomplete));
            var manifest = new JsonObject
            {
                ["tag"] = part.Tag,
                ["installed_at"] = DateTimeOffset.UtcNow.ToString("O"),
                ["wheels"] = sources,
                ["reason"] = part.Reason,
            };
            File.WriteAllText(Path.Combine(staging, "manifest.json"), manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
            Directory.Move(staging, target);
        }
        finally
        {
            if (Directory.Exists(staging)) try { Directory.Delete(staging, recursive: true); } catch (IOException) { }
        }
    }

    /// <summary>Downloads a wheel and checks it against its SHA-256 pin. PyPI comes first; NVIDIA's own package index serves the
    /// same files for networks that block PyPI's file host. Either way, only a file that matches the pin is used.</summary>
    private static async Task<(string File, string Url)> FetchAsync(HttpClient http, Wheel wheel, string folder, Action<string>? progress, CancellationToken ct)
    {
        string file = Path.Combine(folder, wheel.File);
        var failures = new List<string>();
        string?[] urls = [await PyPiUrlAsync(http, wheel, progress, ct), $"https://pypi.nvidia.com/{wheel.Name}/{wheel.File}"];
        foreach (string? url in urls)
        {
            if (url is null) continue;
            string host = new Uri(url).Host;
            try
            {
                progress?.Invoke($"Downloading {wheel.Name} {wheel.Version} from {host}...");
                await DownloadAsync(http, url, file, wheel.Name, progress, ct);
                string actual = Convert.ToHexStringLower(await HashAsync(file, ct));
                if (string.Equals(actual, wheel.Sha256, StringComparison.OrdinalIgnoreCase)) return (file, url);
                failures.Add($"{host}: failed SHA-256 verification (got {actual})");
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException || (exception is TaskCanceledException && !ct.IsCancellationRequested))
            {
                failures.Add($"{host}: {EngineFormat.FirstLine(exception.Message)}");
            }
            if (File.Exists(file)) File.Delete(file);
        }
        throw new InvalidOperationException($"Could not download {wheel.File}; nothing was installed. {string.Join("; ", failures)}");
    }

    private static async Task<string?> PyPiUrlAsync(HttpClient http, Wheel wheel, Action<string>? progress, CancellationToken ct)
    {
        progress?.Invoke($"Looking up {wheel.Name}=={wheel.Version} on PyPI...");
        try
        {
            string meta = await http.GetStringAsync($"https://pypi.org/pypi/{wheel.Name}/{wheel.Version}/json", ct);
            string? url = (JsonNode.Parse(meta)?["urls"] as JsonArray)?
                .FirstOrDefault(u => u?["filename"]?.GetValue<string>() == wheel.File)?["url"]?.GetValue<string>();
            return url is not null && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? url : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException || (exception is TaskCanceledException && !ct.IsCancellationRequested))
        {
            return null;
        }
    }

    private static async Task DownloadAsync(HttpClient http, string url, string path, string label, Action<string>? progress, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        long? total = response.Content.Headers.ContentLength;
        await using var source = await response.Content.ReadAsStreamAsync(ct);
        await using var target = File.Create(path);
        byte[] buffer = new byte[1 << 20];
        long done = 0;
        int lastPercent = -1;
        int read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read), ct);
            done += read;
            int percent = total is > 0 ? (int)(done * 100 / total.Value) : -1;
            if (percent != lastPercent && percent % 5 == 0) progress?.Invoke($"Downloading {label}: {percent}%");
            lastPercent = percent;
        }
    }

    private static async Task<byte[]> HashAsync(string path, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        return await SHA256.HashDataAsync(stream, ct);
    }
}
