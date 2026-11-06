namespace SalesKit.Core;

/// <summary>Install folder and the per-user data root (logs, test reports).</summary>
internal static class AppPaths
{
    private static readonly object LogGate = new();

    internal static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    internal static string BaseDirectory => AppContext.BaseDirectory;
    internal static string AssetsDirectory => Path.Combine(BaseDirectory, "Assets");
    internal static string DataRoot { get; private set; } = Path.Combine(LocalAppData, "SurfaceSalesKitFall2026");
    internal static string LogsDirectory => Ensure(Path.Combine(DataRoot, "logs"));
    internal static string LogFile => Path.Combine(LogsDirectory, $"kit-{DateTime.Now:yyyyMMdd}.log");

    internal static void OverrideData(string? directory)
    {
        if (!string.IsNullOrWhiteSpace(directory)) DataRoot = Path.GetFullPath(directory);
    }

    internal static string Ensure(string directory)
    {
        Directory.CreateDirectory(directory);
        return directory;
    }

    internal static void Log(string message)
    {
        try
        {
            lock (LogGate) File.AppendAllText(LogFile, $"[{DateTimeOffset.Now:O}] {message}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static void LogError(string context, Exception exception) => Log($"ERROR {context}: {exception}");

    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    internal static void WriteJsonAtomic(string path, JsonNode value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, value.ToJsonString(Json));
        File.Move(temp, path, overwrite: true);
    }
}
