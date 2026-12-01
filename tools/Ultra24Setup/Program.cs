using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ultra24Setup;

internal sealed record PayloadFile(string Path, long Length, string Sha256);
internal sealed record PayloadManifest(string SourceCommit, string Version, string PayloadSha256, PayloadFile[] Files);

internal static class Program
{
    private const string AppExe = "SurfaceSalesKitFall2026.exe";
    private static readonly string LogRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SurfaceSalesKitFall2026", "setup");
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static string _session = "";

    private static async Task<int> Main(string[] args)
    {
        bool interactive = (args.Length == 0 || args is ["--compiler-only"]) && !Console.IsInputRedirected;
        try
        {
            Console.WriteLine("Surface Hybrid Intelligence - Sales Kit Fall 2026");
            Console.WriteLine("Setup for Surface Laptop Ultra, 24 GB / NVIDIA ARM64");
            Console.WriteLine();
            if (args is not ([] or ["--self-test"] or ["--verify-payload"] or ["--check-compiler"] or ["--compiler-only"] or ["--check-target"] or ["--extract-only", _]))
                throw new ArgumentException("Options: --self-test | --verify-payload | --check-compiler | --compiler-only | --check-target | --extract-only DIRECTORY");
            if (args is ["--self-test"]) return SetupChecks.Run();
            if (args is ["--check-compiler"]) return (await CudaToolkit.CheckAsync()).Status == "verified" ? 0 : 2;

            var manifest = ReadManifest();
            Console.WriteLine($"App {manifest.Version}, source {manifest.SourceCommit}");
            VerifyArchive(manifest);
            Console.WriteLine("Embedded application archive verified.");
            if (args is ["--verify-payload"])
            {
                VerifyEntries(manifest);
                Console.WriteLine($"PASS: all {manifest.Files.Length} embedded files verified.");
                return 0;
            }
            if (args is ["--extract-only", var destination])
            {
                Extract(Path.GetFullPath(destination), manifest);
                Console.WriteLine($"Extracted and verified: {Path.GetFullPath(destination)}");
                return 0;
            }
            if (RuntimeInformation.OSArchitecture != Architecture.Arm64 || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
                throw new InvalidOperationException("This setup requires Windows 11 22H2 or later on ARM64. It is not for Intel/x64 PCs.");

            _session = Path.Combine(LogRoot, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(_session);
            string installRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "SurfaceSalesKitFall2026-Ultra24");
            string staging = Path.Combine(installRoot, ".staging-" + Guid.NewGuid().ToString("N"));
            string appDirectory;
            try
            {
                Extract(staging, manifest);
                string probePath = Path.Combine(_session, "device.json");
                await RunAsync(Path.Combine(staging, AppExe), ["--probe", "--report", probePath], TimeSpan.FromMinutes(2));
                var device = ReadReport(probePath);
                if (args is ["--compiler-only"])
                {
                    ValidateDevice(device);
                    var compilerOnly = await CompilerStepAsync(interactive);
                    return compilerOnly.Status == "verified" ? 0 : 2;
                }
                ValidateTarget(device);
                Console.WriteLine("Confirmed: 24 GB Surface Laptop Ultra; Phi-4 mini on the GPU for drafting and industries.");
                Console.WriteLine("Code generation and the NPU demo stay disabled on this configuration.");
                if (args is ["--check-target"]) return 0;
                appDirectory = Path.Combine(installRoot, manifest.Version + "-" + manifest.PayloadSha256[..12].ToLowerInvariant());
                if (Directory.Exists(appDirectory)) VerifyFiles(appDirectory, manifest);
                else Directory.Move(staging, appDirectory);
            }
            finally
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
            }

            Console.WriteLine();
            Console.WriteLine("Plug in, stay online and close other AI apps. The Sales Kit installs for this user.");
            Console.WriteLine("Downloading missing models and NVIDIA runtimes, then running the demos and industry checks.");
            Console.WriteLine("This may take several minutes. Downloaded models are kept for future offline use.");
            Console.WriteLine("No separate Python, .NET SDK or full CUDA developer toolkit is required.");
            Console.WriteLine($"Reports: {_session}");
            Console.WriteLine();
            string exe = Path.Combine(appDirectory, AppExe);
            await RunAsync(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                @"WindowsPowerShell\v1.0\powershell.exe"),
                ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(appDirectory, "Install-Shortcut.ps1"),
                 "-Exe", exe, "-Desktop"], TimeSpan.FromMinutes(2));
            await CompilerStepAsync(interactive);
            Console.WriteLine("Now checking the Sales Kit's Foundry provider and live demos, separately from the compiler.");
            string livePath = Path.Combine(_session, "live-test.json");
            int liveExit = await RunAsync(exe, ["--live-test", "--allow-download", "--report", livePath], TimeSpan.FromMinutes(100), requireSuccess: false);
            if (!File.Exists(livePath)) throw new InvalidOperationException($"Live checks produced no report (exit {liveExit}).");
            ValidateLiveReport(ReadReport(livePath));
            if (liveExit != 0) throw new InvalidOperationException($"Live checks exited with code {liveExit} despite the report. Setup is not ready.");
            Console.WriteLine();
            Console.WriteLine("READY: models and runtimes are installed; every open demo and workflow passed.");
            Console.WriteLine("Open the kit from its desktop or Start shortcut. The demos now work without internet.");
            Console.WriteLine("Windows and the GPU driver must already be installed; setup does not replace drivers.");
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = appDirectory });
            if (interactive) { Console.WriteLine("Press Enter to close setup."); Console.ReadLine(); }
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine("SETUP NOT READY: " + exception.Message);
            if (_session.Length > 0)
            {
                File.WriteAllText(Path.Combine(_session, "setup-error.txt"), exception.ToString());
                Console.Error.WriteLine($"Reports: {_session}");
            }
            Console.Error.WriteLine("If files were installed, they are kept. Resolve the error and rerun this setup to reuse downloads.");
            if (interactive) { Console.Error.WriteLine("Press Enter to close setup."); Console.ReadLine(); }
            return 1;
        }
    }

    private static async Task<CompilerReport> CompilerStepAsync(bool interactive)
    {
        var result = await CudaToolkit.OfferAsync(interactive);
        File.WriteAllText(Path.Combine(_session, "compiler.json"), JsonSerializer.Serialize(result));
        if (result.Status != "verified") Console.WriteLine($"COMPILER NOT VERIFIED ({result.Status}). The Sales Kit's inference demos do not require nvcc.");
        return result;
    }

    private static Stream Resource(string name) =>
        Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
        ?? throw new InvalidDataException($"Missing embedded payload: {name}");

    private static PayloadManifest ReadManifest()
    {
        using var stream = Resource("manifest.json");
        var manifest = JsonSerializer.Deserialize<PayloadManifest>(stream, Json)
            ?? throw new InvalidDataException("Missing payload manifest.");
        if (manifest.Files.Length == 0 || !manifest.Files.Any(f => f.Path == AppExe))
            throw new InvalidDataException("The payload does not include the application.");
        return manifest;
    }

    private static void VerifyArchive(PayloadManifest manifest)
    {
        using var stream = Resource("kit.zip");
        if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(manifest.PayloadSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Embedded application archive failed SHA-256 verification.");
    }

    private static void VerifyEntries(PayloadManifest manifest)
    {
        using var stream = Resource("kit.zip");
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var files = zip.Entries.Where(e => !string.IsNullOrEmpty(e.Name))
            .ToDictionary(e => e.FullName.Replace('/', '\\'), StringComparer.OrdinalIgnoreCase);
        if (files.Count != manifest.Files.Length) throw new InvalidDataException("Unexpected file count in the embedded archive.");
        foreach (var file in manifest.Files)
        {
            if (!files.TryGetValue(file.Path, out var entry) || entry.Length != file.Length)
                throw new InvalidDataException("Missing or incomplete payload file: " + file.Path);
            using var content = entry.Open();
            if (!Convert.ToHexString(SHA256.HashData(content)).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Payload file failed SHA-256 verification: " + file.Path);
        }
    }

    private static void Extract(string directory, PayloadManifest manifest)
    {
        if (Directory.Exists(directory) || File.Exists(directory))
            throw new IOException("Extraction destination already exists: " + directory);
        using var stream = Resource("kit.zip");
        ZipFile.ExtractToDirectory(stream, directory);
        VerifyFiles(directory, manifest);
    }

    private static void VerifyFiles(string directory, PayloadManifest manifest)
    {
        foreach (var file in manifest.Files)
        {
            string path = Path.GetFullPath(Path.Combine(directory, file.Path));
            if (!path.StartsWith(Path.GetFullPath(directory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Payload path escapes its destination: " + file.Path);
            if (!File.Exists(path) || new FileInfo(path).Length != file.Length)
                throw new InvalidDataException("Missing or incomplete installed file: " + file.Path);
            using var stream = File.OpenRead(path);
            if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Installed file failed SHA-256 verification: " + file.Path);
        }
    }

    private static JsonObject ReadReport(string path) =>
        JsonNode.Parse(File.ReadAllText(path)) as JsonObject
        ?? throw new InvalidDataException("Invalid report: " + path);

    internal static void ValidateDevice(JsonObject report)
    {
        var a = report["assessment"] ?? throw new InvalidDataException("The hardware probe returned no assessment.");
        var hw = a["hardware"] ?? throw new InvalidDataException("The hardware probe returned no hardware.");
        double memory = hw["installedGb"]?.GetValue<double>() ?? 0;
        string model = hw["model"]?.GetValue<string>() ?? "";
        string vendor = hw["vendor"]?.GetValue<string>() ?? "";
        if (!model.Contains("Surface Laptop Ultra", StringComparison.OrdinalIgnoreCase)
            || !vendor.Equals("nvidia", StringComparison.OrdinalIgnoreCase) || memory is < 23 or > 25)
            throw new InvalidOperationException($"This setup is for a 24 GB Surface Laptop Ultra, not {model} ({memory:0.#} GB). No models were downloaded.");
        if (report["packageInfo"]?["recommended"]?.GetValue<string>() != "NVIDIA-arm64")
            throw new InvalidDataException("The detected device does not take the NVIDIA ARM64 package.");
    }

    internal static void ValidateTarget(JsonObject report)
    {
        ValidateDevice(report);
        var expected = report["assessment"]?["expected"];
        foreach (string role in new[] { "draft", "industry" })
            if (expected?[role]?["alias"]?.GetValue<string>() != "phi-4-mini"
                || expected[role]?["lane"]?.GetValue<string>() != "gpu")
                throw new InvalidOperationException("The detected GPU memory split does not fit the expected Phi-4 mini plan. Check the NVIDIA app memory settings.");
        if (expected?["code"] is not null || expected?["npu"] is not null)
            throw new InvalidDataException("The target plan unexpectedly enables a code or NPU model.");
    }

    internal static void ValidateLiveReport(JsonObject report)
    {
        var notes = report["engine"]?["foundry"]?["notes"] as JsonArray;
        bool denied = notes?.Any(note => note?.GetValue<string>() is { } text
            && text.Contains("CUDA", StringComparison.OrdinalIgnoreCase) && text.Contains("403", StringComparison.Ordinal)) == true;
        string detail = denied ? " Foundry's CUDA provider reported HTTP 403. Installing nvcc does not grant access to that provider." : "";
        if (report["failed"]?.GetValue<int>() != 0 || report["error"] is not null)
            throw new InvalidOperationException("The live checks did not pass." + detail + " See live-test.json; keep your downloaded models.");
        var placements = report["placements"] as JsonArray ?? throw new InvalidDataException("No model placement report.");
        foreach (string role in new[] { "draft", "industry" })
            if (!placements.Any(p => p?["role"]?.GetValue<string>() == role
                && p["actual"]?.GetValue<string>() == "phi-4-mini@gpu"
                && p["matches"]?.GetValue<bool>() == true))
                throw new InvalidOperationException($"The {role} model did not run as planned on the NVIDIA GPU." + detail + " Read live-test.json.");
    }

    private static async Task<int> RunAsync(string exe, string[] arguments, TimeSpan timeout, bool requireSuccess = true)
    {
        var info = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! };
        // Do not move Foundry's shared cache or inherit diagnostic lane overrides from the launching shell.
        foreach (string variable in new[] { "SALESKIT_FOUNDRY_APPDATA", "SURFACE_DEVICEKIT_APPDATA",
                     "SALESKIT_SKIP_GPU_LIBS", "SURFACE_DEVICEKIT_SKIP_GPU_LIBS" })
            info.Environment.Remove(variable);
        foreach (string argument in arguments) info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new IOException("Could not start " + exe);
        using var cts = new CancellationTokenSource(timeout);
        try { await process.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw new TimeoutException(Path.GetFileName(exe) + " timed out. Check the reports and rerun setup.");
        }
        if (requireSuccess && process.ExitCode != 0)
            throw new InvalidOperationException($"{Path.GetFileName(exe)} exited with code {process.ExitCode}. Check the reports and rerun setup.");
        return process.ExitCode;
    }
}
