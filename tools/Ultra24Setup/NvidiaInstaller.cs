using System.Diagnostics;
using System.Security.Cryptography;

namespace Ultra24Setup;

internal static class NvidiaInstaller
{
    private const string Name = "cuda_13.5.0_windows_arm64.exe";
    internal const string Url = "https://developer.download.nvidia.com/compute/cuda/13.5.0/local_installers/" + Name;
    private const long Size = 2_596_681_472;
    private const string Sha256 = "2aca28b6a53a38fe63acc7660fde5b8f8a080d3c1229a95923a7bbf3420bd539";

    internal static async Task RunAsync()
    {
        string besideSetup = Path.Combine(AppContext.BaseDirectory, Name);
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SurfaceSalesKitFall2026", "downloads");
        string destination = File.Exists(besideSetup) ? besideSetup : Path.Combine(directory, Name);
        string? temporary = null;
        Process wizard;
        using var limit = new CancellationTokenSource(TimeSpan.FromHours(2));
        try
        {
            if (!File.Exists(destination))
            {
                Directory.CreateDirectory(directory);
                temporary = Path.Combine(directory, $"{Name}.{Guid.NewGuid():N}.partial");
                Console.WriteLine($"Downloading from NVIDIA: {Url}");
                await DownloadAsync(temporary, limit.Token);
                // Keep Windows' normal Internet-origin and application reputation checks for the downloaded EXE.
                await File.WriteAllTextAsync(temporary + ":Zone.Identifier", $"[ZoneTransfer]\r\nZoneId=3\r\nHostUrl={Url}\r\n", limit.Token);
            }
            else Console.WriteLine($"Using the existing NVIDIA installer: {destination}");

            Console.WriteLine("Checking the original NVIDIA installer (SHA-256) before opening it...");
            wizard = await OpenVerifiedAsync(temporary ?? destination, destination, Size, Sha256, path =>
            {
                Console.WriteLine("Follow NVIDIA's wizard and include the CUDA compiler (nvcc). Leave this Sales Kit window open.");
                return Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path)! })
                    ?? throw new IOException("Windows did not start NVIDIA's wizard.");
            }, limit.Token);
        }
        finally
        {
            if (temporary is not null) File.Delete(temporary);
        }
        using (wizard)
        {
            await wizard.WaitForExitAsync();
            if (wizard.ExitCode is 3010 or 1641) Console.WriteLine("NVIDIA requested a Windows restart. After restarting, rerun Sales Kit setup.");
            else if (wizard.ExitCode != 0) throw new IOException($"NVIDIA's wizard exited with code {wizard.ExitCode}. The compiler is not verified.");
        }
    }

    private static async Task DownloadAsync(string temporary, CancellationToken ct)
    {
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        using var response = await http.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length != Size)
            throw new InvalidDataException("NVIDIA returned an unexpected installer size. Nothing will run.");
        await using var source = await response.Content.ReadAsStreamAsync(ct);
        await using var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        byte[] buffer = new byte[1 << 20];
        long done = 0;
        int next = 5, read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            done += read;
            if (done > Size) throw new InvalidDataException("The NVIDIA download exceeds its expected size. Nothing will run.");
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
            if (done * 100 / Size >= next)
            {
                Console.WriteLine($"CUDA Toolkit download: {next}%");
                next += 5;
            }
        }
        if (done != Size) throw new EndOfStreamException("The CUDA Toolkit download was interrupted. Rerun setup to try again.");
    }

    internal static async Task<T> OpenVerifiedAsync<T>(string source, string destination, long size, string sha256,
        Func<string, T> open, CancellationToken ct)
    {
        bool promote = !source.Equals(destination, StringComparison.OrdinalIgnoreCase);
        using var file = new FileStream(source, FileMode.Open, FileAccess.Read, promote ? FileShare.Read | FileShare.Delete : FileShare.Read);
        if (file.Length != size || !Convert.ToHexStringLower(await SHA256.HashDataAsync(file, ct)).Equals(sha256, StringComparison.Ordinal))
            throw new InvalidDataException("The file does not match NVIDIA's pinned installer. Nothing will run. " +
                (promote ? "Rerun setup to try the download again." : $"Replace the unverified copy: {source}"));
        if (promote) File.Move(source, destination);
        return open(destination);
    }
}
