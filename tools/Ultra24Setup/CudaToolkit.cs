using System.ComponentModel;
using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;

namespace Ultra24Setup;

internal sealed record CompilerReport(string Status, string? Version = null, string? Path = null, string? Detail = null);

internal static class CudaToolkit
{
    private const string License = "https://docs.nvidia.com/cuda/eula/index.html";

    internal static Task<CompilerReport> OfferAsync(bool interactive) =>
        OfferAsync(interactive, CheckAsync, NvidiaInstaller.RunAsync, Console.In);

    internal static async Task<CompilerReport> OfferAsync(bool interactive, Func<Task<CompilerReport>> check,
        Func<Task> runWizard, TextReader input)
    {
        var result = await check();
        if (result.Status == "verified") return result;
        Console.WriteLine("The Sales Kit does not compile CUDA code. Its Foundry GPU provider is a separate download.");
        if (!interactive)
        {
            Console.WriteLine("Optional compiler setup skipped (no interactive console).");
            return new("skipped");
        }

        Console.WriteLine();
        Console.WriteLine("Optional: install NVIDIA's CUDA Toolkit 13.5 compiler for Windows 11 ARM64 (about 2.6 GB).");
        Console.WriteLine($"NVIDIA's license: {License}");
        Console.WriteLine("Setup will get the original installer from NVIDIA, check it, then open NVIDIA's wizard.");
        Console.WriteLine("The wizard may require administrator approval. Select the CUDA compiler (nvcc) in the wizard.");
        Console.Write("Type Y and press Enter to get the compiler, or just press Enter to skip: ");
        string? answer = input.ReadLine()?.Trim();
        if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase) && !string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
            return new("skipped");

        try { await runWizard(); }
        catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException
            or UnauthorizedAccessException or Win32Exception or OperationCanceledException)
        {
            Console.Error.WriteLine($"NVIDIA compiler installation did not finish: {error.Message}");
            Console.Error.WriteLine($"Official installer: {NvidiaInstaller.Url}");
            return new("install-failed", Detail: error.Message);
        }
        while (true)
        {
            result = await check();
            if (result.Status == "verified") return result;
            Console.WriteLine("The ARM64 compiler is not ready yet. Finish NVIDIA's wizard; if it requires a restart, rerun this setup afterwards.");
            Console.Write("Press Enter to check the compiler, or type S and press Enter to continue without it: ");
            answer = input.ReadLine()?.Trim();
            if (answer is null || string.Equals(answer, "s", StringComparison.OrdinalIgnoreCase)) return result;
        }
    }

    internal static async Task<CompilerReport> CheckAsync()
    {
        CompilerReport? broken = null;
        foreach (var path in Candidates())
        {
            try
            {
                using (var stream = File.OpenRead(path))
                using (var pe = new PEReader(stream))
                {
                    if (!IsArm64((ushort)pe.PEHeaders.CoffHeader.Machine))
                    {
                        Console.WriteLine($"Skipping a compiler that is not native Windows ARM64: {path}");
                        continue;
                    }
                }
                var start = new ProcessStartInfo(path)
                {
                    UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)!,
                    RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                };
                start.ArgumentList.Add("--version");
                using var process = Process.Start(start) ?? throw new IOException("Could not run the installed CUDA compiler.");
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                try { await process.WaitForExitAsync(limit.Token); }
                catch (OperationCanceledException)
                {
                    if (!process.HasExited) process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync();
                    throw new TimeoutException("The installed nvcc compiler timed out during its version check.");
                }
                string version = ParseVersion(process.ExitCode, await stdout + "\n" + await stderr);
                Console.WriteLine($"COMPILER VERIFIED: nvcc {version} ({path}). This checks the compiler, not GPU demo readiness.");
                return new("verified", version, path);
            }
            catch (Exception error) when (error is IOException or BadImageFormatException or InvalidDataException
                or UnauthorizedAccessException or Win32Exception or TimeoutException)
            {
                Console.Error.WriteLine($"Could not verify {path}: {error.Message}");
                broken = new("not-working", Path: path, Detail: error.Message);
            }
        }
        if (broken is not null) return broken;
        Console.WriteLine("Compiler not found in the Windows ARM64 CUDA Toolkit installation folders.");
        return new("not-found");
    }

    private static IEnumerable<string> Candidates()
    {
        // Read machine settings afresh: this setup process predates any CUDA_PATH update made by the NVIDIA wizard.
        var roots = new List<string?>();
        string standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA GPU Computing Toolkit\CUDA");
        roots.Add(Environment.GetEnvironmentVariable("CUDA_PATH_V13_5", EnvironmentVariableTarget.Machine));
        roots.Add(Environment.GetEnvironmentVariable("CUDA_PATH", EnvironmentVariableTarget.Machine));
        if (Directory.Exists(standard))
            roots.AddRange(Directory.EnumerateDirectories(standard, "v*")
                .OrderByDescending(dir => Version.TryParse(Path.GetFileName(dir)[1..], out var version) ? version : new Version()));
        foreach (string? root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root) || root.StartsWith(@"\\", StringComparison.Ordinal)) continue;
            foreach (string relative in new[] { @"bin\nvcc.exe", @"bin\arm64\nvcc.exe" })
            {
                string path = Path.Combine(root, relative);
                if (File.Exists(path)) yield return path;
            }
        }
    }

    internal static bool IsArm64(ushort machine) => machine is 0xaa64 or 0xa641 or 0xa64e;

    internal static string ParseVersion(int exitCode, string output)
    {
        var match = Regex.Match(output, @"(?im)^\s*Cuda compilation tools,\s*release\s+(\d+\.\d+)\b");
        if (exitCode != 0 || !match.Success)
            throw new InvalidDataException($"nvcc --version did not confirm an installed CUDA compiler (exit {exitCode}).");
        return match.Groups[1].Value;
    }
}
