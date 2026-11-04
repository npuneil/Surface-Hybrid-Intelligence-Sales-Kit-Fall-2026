using Dk = SurfaceDeviceKit;

namespace SalesKit.Core;

/// <summary>What this PC is, as the Surface device kit sees it (registry, Win32 and DXGI reads: no WMI, no network, no admin rights).
/// <see cref="Report"/> is the kit's whole answer (lanes, capabilities and per-workload model plans); the properties here are the
/// short labels the pages and the probe output use.</summary>
internal sealed class HardwareInfo
{
    private HardwareInfo(Dk.DeviceReport report, string machine)
    {
        Report = report;
        Machine = machine;
    }

    internal static HardwareInfo From(Dk.DeviceReport report, string? machine = null) =>
        new(report, machine ?? (report.Profile.Source == "simulated" ? "SAMPLE" : Environment.MachineName));

    public Dk.DeviceReport Report { get; }

    public Dk.DeviceProfile Profile => Report.Profile;

    public string Machine { get; }

    /// <summary>The sample device id when this is a built-in sample (--simulate), not the PC the kit runs on.</summary>
    public string? SimulatedAs => Profile.SimulatedId;

    public bool IsSimulated => Profile.Source == "simulated";

    public string Cpu => Profile.Cpu.Name;

    public string Manufacturer => Profile.Manufacturer;

    public string Model => Profile.Product;

    public double InstalledGb => Profile.Memory.InstalledGb;

    public double VisibleGb => Profile.Memory.VisibleGb;

    public double MemoryGb => InstalledGb > 0 ? InstalledGb : VisibleGb;

    public IReadOnlyList<Dk.GpuInfo> Gpus => Profile.Gpus;

    public IReadOnlyList<Dk.NpuInfo> Npus => Profile.Npus;

    public bool HasNvidiaGpu => Gpus.Any(g => g.Vendor == "nvidia");

    public bool HasNpu => Npus.Count > 0;

    /// <summary>An x64 build running on an Arm64 Surface: GPU and NPU runtimes cannot load, so local models use only the CPU.</summary>
    public bool IsEmulated => Profile.Os.Emulated;

    public Dk.LaneInfo Lane(string id) => Profile.Lane(id) ?? throw new KeyNotFoundException($"No lane '{id}'.");

    /// <summary>qualcomm, intel, nvidia, amd or unknown: whose chip this is (an Intel laptop with an RTX GPU is intel).</summary>
    public string Vendor => Profile.Cpu.Vendor is "qualcomm" or "intel" or "nvidia" or "amd" ? Profile.Cpu.Vendor
        : HasNvidiaGpu ? "nvidia" : "unknown";

    public string SiliconLabel => Vendor switch
    {
        "nvidia" => "NVIDIA",
        "qualcomm" => "Snapdragon",
        "intel" => "Intel",
        "amd" => "AMD",
        _ => "Unknown",
    };

    public string Architecture => IsEmulated ? $"{Profile.Os.Arch} (app runs as {Profile.Os.ProcessArch} under emulation)" : Profile.Os.Arch;

    public string Os => Profile.Os.Version.Length > 0
        ? $"Windows {Profile.Os.Version}{(Profile.Os.Build > 0 ? $" (build {Profile.Os.Build})" : "")}"
        : "Windows 11";

    public string DeviceLabel
    {
        get
        {
            string name = string.IsNullOrWhiteSpace(Model) || Model.Contains("To be filled", StringComparison.OrdinalIgnoreCase) ? Machine : Model;
            return Regex.Replace(name, @"^Microsoft\s+", "");
        }
    }

    public bool IsSurface => Profile.IsSurface;

    public string MemoryLabel => Profile.Memory.Tier > 0 ? $"{Profile.Memory.Tier} GB" : $"{Math.Round(MemoryGb):0} GB";

    public string ShortCpu => Clean(Cpu);

    public string GpuLabel => Gpus.Count == 0 ? "No GPU reported" : string.Join(" + ", Gpus.Select(g => Clean(g.Name)));

    public string NpuLabel => Npus.Count == 0 ? "No NPU found" : string.Join(" + ", Npus.Select(n => Clean(n.Name)));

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
        ["sku"] = Profile.Sku,
        ["cpu"] = Cpu,
        ["vendor"] = Vendor,
        ["gpus"] = new JsonArray(Gpus.Select(g => (JsonNode)new JsonObject
        {
            ["name"] = g.Name, ["vendor"] = g.Vendor, ["kind"] = g.Kind, ["memoryGb"] = Math.Round(g.VramGb, 1),
        }).ToArray()),
        ["npus"] = new JsonArray(Npus.Select(n => (JsonNode)new JsonObject
        {
            ["name"] = n.Name, ["vendor"] = n.Vendor, ["ratedTops"] = n.RatedTops, ["runsModels"] = n.LlmCapable,
        }).ToArray()),
        ["installedGb"] = Math.Round(InstalledGb, 1),
        ["visibleGb"] = Math.Round(VisibleGb, 1),
        ["architecture"] = Architecture,
        ["os"] = Os,
        ["pcClass"] = Profile.PcClass,
        ["deviceClass"] = Profile.DeviceClass,
        ["lanes"] = new JsonArray(Profile.Lanes.Select(l => (JsonNode)new JsonObject
        {
            ["id"] = l.Id, ["kind"] = l.Kind, ["available"] = l.Available, ["device"] = l.Device, ["budgetGb"] = l.BudgetGb,
            ["eps"] = new JsonArray(l.Eps.Select(e => (JsonNode)e).ToArray()), ["note"] = l.Note,
        }).ToArray()),
        ["catalogVersion"] = Report.CatalogVersion,
    };
}

/// <summary>The device kit's probe of this PC, and the built-in sample devices run through the same classifier.</summary>
internal static class HardwareProbe
{
    private static HardwareInfo? _cached;

    internal static HardwareInfo Probe() => _cached ??= HardwareInfo.From(Dk.DeviceKit.Service.Detected);

    /// <summary>A sample device classified exactly like a probed one. It covers the AI hardware only: free disk space, PowerPoint
    /// and nvidia-smi still come from this PC, because that is what would really happen here.</summary>
    internal static HardwareInfo Simulate(Dk.SimulatedDevice device, bool keepLocalFacts = true)
    {
        var raw = device.Raw;
        if (keepLocalFacts && LocalRaw() is { } local)
            raw = raw with
            {
                ModelDrive = local.ModelDrive, FreeDiskGb = local.FreeDiskGb, TotalDiskGb = local.TotalDiskGb,
                NvidiaSmi = local.NvidiaSmi, PowerPoint = local.PowerPoint, PowerPointVersion = local.PowerPointVersion,
            };
        return HardwareInfo.From(Dk.DeviceDetectionService.Analyze(raw, Dk.Catalog.Default, "simulated", device.Id, device.Label), "SAMPLE");
    }

    private static Dk.RawHardware? LocalRaw()
    {
        try { return Dk.DeviceKit.Service.Detected.Profile.Raw; }
        catch (Exception exception)
        {
            AppPaths.LogError("Probe for local facts", exception);
            return null;
        }
    }
}
