using Microsoft.Win32;

namespace SalesKit.Core;

internal sealed record GpuAdapter(string Name, double MemoryGb);

/// <summary>What this PC is, read from the registry and Win32 (no WMI, no network, no admin rights).</summary>
internal sealed record HardwareInfo(
    string Cpu, string Manufacturer, string Model, string Sku,
    IReadOnlyList<GpuAdapter> Gpus, IReadOnlyList<string> Npus,
    double InstalledGb, double VisibleGb, string Vendor, string Architecture, string Os, string Machine)
{
    /// <summary>Set when the hardware is a built-in sample device (--simulate), not the PC the kit runs on.</summary>
    public string? SimulatedAs { get; init; }

    public bool IsSimulated => SimulatedAs is not null;

    public double MemoryGb => InstalledGb > 0 ? InstalledGb : VisibleGb;

    public bool HasNvidiaGpu => Gpus.Any(g => g.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase));

    public bool HasNpu => Npus.Count > 0;

    /// <summary>The x64 kit running on an Arm64 Surface: local models are limited to the CPU (no CUDA, no NPU).</summary>
    public bool IsEmulated => Architecture.Contains("under emulation", StringComparison.Ordinal);

    public double BestGpuMemoryGb => Gpus.Count == 0 ? 0 : Gpus.Max(g => g.MemoryGb);

    public string SiliconLabel => Vendor switch
    {
        "nvidia" => "NVIDIA",
        "qualcomm" => "Snapdragon",
        "intel" => "Intel",
        "amd" => "AMD",
        _ => "Unknown",
    };

    public string DeviceLabel
    {
        get
        {
            string name = string.IsNullOrWhiteSpace(Model) || Model.Contains("To be filled", StringComparison.OrdinalIgnoreCase) ? Machine : Model;
            return Regex.Replace(name, @"^Microsoft\s+", "");
        }
    }

    public bool IsSurface => Manufacturer.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) && Model.Contains("Surface", StringComparison.OrdinalIgnoreCase);

    public string MemoryLabel => $"{Math.Round(MemoryGb):0} GB";

    public string ShortCpu => Clean(Cpu);

    public string GpuLabel => Gpus.Count == 0 ? "No GPU reported" : string.Join(" + ", Gpus.Select(g => Clean(g.Name)));

    public string NpuLabel => Npus.Count == 0 ? "No NPU found" : string.Join(" + ", Npus.Select(Clean));

    internal static string Clean(string name)
    {
        string text = Regex.Replace(name, @"\((R|TM|tm|r)\)", "");
        text = Regex.Replace(text, @"\s+\(.*\)$", "");
        return Regex.Replace(text, @"\s{2,}", " ").Trim();
    }

    internal JsonObject Describe() => new()
    {
        ["simulatedAs"] = SimulatedAs,
        ["machine"] = Machine,
        ["manufacturer"] = Manufacturer,
        ["model"] = Model,
        ["sku"] = Sku,
        ["cpu"] = Cpu,
        ["vendor"] = Vendor,
        ["gpus"] = new JsonArray(Gpus.Select(g => (JsonNode)new JsonObject { ["name"] = g.Name, ["memoryGb"] = Math.Round(g.MemoryGb, 1) }).ToArray()),
        ["npus"] = new JsonArray(Npus.Select(n => (JsonNode)n).ToArray()),
        ["installedGb"] = Math.Round(InstalledGb, 1),
        ["visibleGb"] = Math.Round(VisibleGb, 1),
        ["architecture"] = Architecture,
        ["os"] = Os,
    };
}

internal static class HardwareProbe
{
    private const string DisplayClass = "{4d36e968-e325-11ce-bfc1-08002be10318}";
    private const string ComputeAcceleratorClass = "{f01a9d53-3ff6-48d2-9f97-c8a7004be10c}";
    private static HardwareInfo? _cached;

    internal static HardwareInfo Probe() => _cached ??= ProbeCore();

    private static HardwareInfo ProbeCore()
    {
        string cpu = Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString").Trim();
        string manufacturer = Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemManufacturer");
        string model = Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName");
        string sku = Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemSKU");
        var gpus = new List<GpuAdapter>();
        var npus = new List<string>();
        foreach (var (description, memoryGb) in ClassDevices(DisplayClass))
        {
            if (description.Contains("NPU", StringComparison.OrdinalIgnoreCase)) npus.Add(description);
            else if (!Regex.IsMatch(description, "Basic (Display|Render)|Remote Display|Indirect|Virtual", RegexOptions.IgnoreCase))
                gpus.Add(new GpuAdapter(description, memoryGb));
        }
        foreach (var (description, _) in ClassDevices(ComputeAcceleratorClass))
            if (!npus.Contains(description, StringComparer.OrdinalIgnoreCase)) npus.Add(description);

        double installed = Native.GetPhysicallyInstalledSystemMemory(out ulong kb) ? kb / 1024d / 1024d : 0;
        double visible = Native.MemoryStatus().TotalPhys / 1024d / 1024d / 1024d;

        string os = $"Windows {Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion")} (build {Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild")}.{RegInt(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR")})".Replace("  ", " ");
        string arch = RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();
        if (RuntimeInformation.ProcessArchitecture != RuntimeInformation.OSArchitecture)
            arch += $" (app runs as {RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()} under emulation)";
        return new HardwareInfo(cpu, manufacturer, model, sku, gpus, npus, installed, visible, VendorOf(cpu, gpus), arch, os, Environment.MachineName);
    }

    internal static string VendorOf(string cpu, IReadOnlyList<GpuAdapter> gpus) =>
        Has(cpu, "Snapdragon") || Has(cpu, "Qualcomm") ? "qualcomm" :
        Has(cpu, "NVIDIA") ? "nvidia" :
        Has(cpu, "Intel") ? "intel" :
        Has(cpu, "AMD") ? "amd" :
        gpus.Any(g => Has(g.Name, "NVIDIA")) ? "nvidia" : "unknown";

    private static bool Has(string text, string token) => text.Contains(token, StringComparison.OrdinalIgnoreCase);

    private static List<(string Description, double MemoryGb)> ClassDevices(string classGuid)
    {
        var found = new List<(string, double)>();
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Control\Class\{classGuid}");
            if (root is null) return found;
            foreach (string name in root.GetSubKeyNames())
            {
                if (!Regex.IsMatch(name, @"^\d{4}$")) continue;
                try
                {
                    using var key = root.OpenSubKey(name);
                    string description = key?.GetValue("DriverDesc") as string ?? "";
                    if (description.Length == 0) continue;
                    double memory = Bytes(key!.GetValue("HardwareInformation.qwMemorySize")) ?? Bytes(key.GetValue("HardwareInformation.MemorySize")) ?? 0;
                    if (!found.Any(f => f.Item1 == description)) found.Add((description, memory / 1024d / 1024d / 1024d));
                }
                catch (System.Security.SecurityException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (Exception exception) { AppPaths.LogError("Probe " + classGuid, exception); }
        return found;
    }

    private static double? Bytes(object? value) => value switch
    {
        long l => l,
        int i => (uint)i,
        byte[] { Length: >= 8 } b => BitConverter.ToInt64(b, 0),
        byte[] { Length: >= 4 } b => BitConverter.ToUInt32(b, 0),
        _ => null,
    };

    private static string Reg(string path, string name)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(path);
            return key?.GetValue(name)?.ToString()?.Trim() ?? "";
        }
        catch (Exception) { return ""; }
    }

    private static string RegInt(string path, string name)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(path);
            return key?.GetValue(name) is int value ? value.ToString(CultureInfo.InvariantCulture) : "0";
        }
        catch (Exception) { return "0"; }
    }
}
