namespace SalesKit.Core;

internal static class Native
{
    internal const uint EsContinuous = 0x80000000, EsSystemRequired = 0x00000001;

    [DllImport("kernel32.dll")]
    internal static extern uint SetThreadExecutionState(uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetPhysicallyInstalledSystemMemory(out ulong totalMemoryInKilobytes);

    [StructLayout(LayoutKind.Sequential)]
    internal struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    internal static MemoryStatusEx MemoryStatus()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        return GlobalMemoryStatusEx(ref status) ? status : default;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool AttachConsole(int processId);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    internal static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

    [DllImport("user32.dll")]
    internal static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr AddDllDirectory(string newDirectory);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr LoadLibraryExW(string fileName, IntPtr file, uint flags);

    internal const uint LoadLibrarySearchDllLoadDir = 0x00000100, LoadLibrarySearchDefaultDirs = 0x00001000;

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    private const int ProcessPowerThrottling = 4;
    private const uint PowerThrottlingCurrentVersion = 1, PowerThrottlingExecutionSpeed = 0x1;

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessInformation(IntPtr process, int informationClass, ref PowerThrottlingState information, uint size);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    /// <summary>True once the kit has opted out of EcoQoS.</summary>
    internal static bool PowerThrottlingOff { get; private set; }

    /// <summary>Opts the kit out of EcoQoS, which Windows applies to windowless and background processes (a headless test, or the
    /// app behind a slide deck) and which slows the CPU side of token generation.</summary>
    internal static void OptOutOfPowerThrottling()
    {
        var state = new PowerThrottlingState { Version = PowerThrottlingCurrentVersion, ControlMask = PowerThrottlingExecutionSpeed, StateMask = 0 };
        PowerThrottlingOff = SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state, (uint)Marshal.SizeOf<PowerThrottlingState>());
    }
}

/// <summary>Keeps the PC awake while models download or load, so a long first-run setup is not interrupted by sleep.</summary>
internal sealed class KeepAwake : IDisposable
{
    private bool _disposed;

    internal KeepAwake() => Native.SetThreadExecutionState(Native.EsContinuous | Native.EsSystemRequired);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Native.SetThreadExecutionState(Native.EsContinuous);
    }
}

internal static class Format
{
    internal static string Seconds(double seconds) => seconds <= 0 ? "-" : seconds < 10 ? $"{seconds:0.00} s" : $"{seconds:0.0} s";

    internal static string Rate(double tps) => tps <= 0 ? "-" : tps >= 100 ? $"{tps:0} tok/s" : $"{tps:0.0} tok/s";

    internal static string Gb(double gb) => gb <= 0 ? "-" : gb < 10 ? $"{gb:0.0} GB" : $"{gb:0} GB";

    internal static string FirstLine(string message)
    {
        string line = (message ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "";
        return line.Length <= 220 ? line : line[..220] + "...";
    }
}
