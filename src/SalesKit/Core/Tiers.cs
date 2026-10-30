namespace SalesKit.Core;

internal enum TierId { Everyday, CopilotPlus, Builder }

internal enum DemoId { Recap, Router, Npu, Code }

/// <summary>A tier of the Surface AI story. Partial: its demo runs here, but the PC is not the class the tier is named for.</summary>
internal sealed record Tier(TierId Id, string Name, string Device, string WhatItDoes, bool Available, string Status, bool Partial = false);

internal sealed record DemoState(DemoId Id, TierId Tier, string Role, bool Available, string Reason);

/// <summary>What the kit makes of this PC: its class, which tiers it can show, and which demos are open (with a reason when not).</summary>
internal sealed record Assessment(HardwareInfo Hardware, string Class, string ClassLine, IReadOnlyList<Tier> Tiers, IReadOnlyList<DemoState> Demos)
{
    internal Tier TierOf(TierId id) => Tiers.First(t => t.Id == id);

    internal DemoState Demo(DemoId id) => Demos.First(d => d.Id == id);

    /// <summary>Model roles the open demos need, in load order (smallest first so the first demo is ready soonest).</summary>
    internal string[] Roles => Demos.Where(d => d.Available && d.Role.Length > 0).Select(d => d.Role).Distinct().ToArray();

    internal JsonObject Describe() => new()
    {
        ["hardware"] = Hardware.Describe(),
        ["class"] = Class,
        ["classLine"] = ClassLine,
        ["tiers"] = new JsonArray(Tiers.Select(t => (JsonNode)new JsonObject
        {
            ["id"] = t.Id.ToString(), ["name"] = t.Name, ["available"] = t.Available, ["partial"] = t.Partial, ["status"] = t.Status,
        }).ToArray()),
        ["demos"] = new JsonArray(Demos.Select(d => (JsonNode)new JsonObject
        {
            ["id"] = d.Id.ToString(), ["tier"] = d.Tier.ToString(), ["role"] = d.Role, ["available"] = d.Available, ["reason"] = d.Reason,
        }).ToArray()),
        ["roles"] = new JsonArray(Roles.Select(r => (JsonNode)r).ToArray()),
    };
}

internal static class Tiers
{
    internal const string ClassBuilder = "Builder PC";
    internal const string ClassCopilotPlus = "Copilot+ PC class";
    internal const string ClassNpu = "AI PC with an NPU";
    internal const string ClassEveryday = "Windows 11 PC";

    /// <summary>Smallest memory that runs the everyday local model comfortably alongside Office and Teams.</summary>
    internal const double EverydayMinGb = 8;

    /// <summary>Copilot+ PCs need 16 GB or more (some Surface models are Copilot+ only with 16 GB, S5).</summary>
    internal const double CopilotPlusMinGb = 16;

    /// <summary>The local coding model (14B) needs a Surface Laptop Ultra class GPU and memory.</summary>
    internal const double BuilderMinGb = 24;

    // Copilot+ class silicon (NPU over 40 TOPS, S6): Snapdragon X, Intel Core Ultra 200V and Series 3, AMD Ryzen AI 300 and later.
    private static readonly Regex CopilotPlusIntel = new(@"Core\s*Ultra\s*(X?\d+\s+)?(2\d\dV|3\d\d)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CopilotPlusAmd = new(@"Ryzen\s*AI\s*(Max\+?\s*|\d\s*)?(3\d\d|HX\s*3\d\d|PRO\s*3\d\d)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    internal static bool CopilotPlusSilicon(HardwareInfo hw) => hw.Vendor switch
    {
        "qualcomm" => hw.Cpu.Contains("Snapdragon", StringComparison.OrdinalIgnoreCase) && hw.HasNpu,
        "intel" => CopilotPlusIntel.IsMatch(Regex.Replace(hw.Cpu, @"\((R|TM)\)", "")) && hw.HasNpu,
        "amd" => CopilotPlusAmd.IsMatch(hw.Cpu) && hw.HasNpu,
        _ => false,
    };

    /// <summary>An NPU that Foundry Local can run language models on (Qualcomm QNN, Intel OpenVINO, AMD Vitis AI).</summary>
    internal static bool NpuRunsModels(HardwareInfo hw) => hw.HasNpu && hw.Vendor is "qualcomm" or "intel" or "amd";

    internal static bool BuilderSilicon(HardwareInfo hw) =>
        hw.Gpus.Any(g => Regex.IsMatch(g.Name, @"NVIDIA.*RTX", RegexOptions.IgnoreCase));

    internal static Assessment Assess(HardwareInfo hw)
    {
        double gb = hw.MemoryGb;
        bool builderDevice = BuilderSilicon(hw) && gb >= BuilderMinGb;
        bool builder = builderDevice && !hw.IsEmulated;
        bool copilotPlus = CopilotPlusSilicon(hw) && gb >= CopilotPlusMinGb;
        bool npuModels = NpuRunsModels(hw) && !hw.IsEmulated;
        bool everyday = gb >= EverydayMinGb;
        const string UseArm64 = "Open the Arm64 kit on this Surface: this x64 copy runs under emulation and can't use the ";

        string cls, line;
        if (builderDevice)
        {
            cls = ClassBuilder;
            line = "Builds and runs bigger local models, including code generation, on its NVIDIA RTX GPU with up to 128 GB of unified memory.";
        }
        else if (copilotPlus)
        {
            cls = ClassCopilotPlus;
            line = "Copilot+ class silicon and 16 GB or more: runs local AI on its NPU. Confirm the Copilot+ PC badge on the exact SKU.";
        }
        else if (hw.HasNpu)
        {
            cls = ClassNpu;
            line = CopilotPlusSilicon(hw)
                ? $"Copilot+ class silicon, but {hw.MemoryLabel} of memory: some Surface models are Copilot+ PCs only with 16 GB or more."
                : "Has an NPU below the Copilot+ class (Copilot+ PCs need an NPU over 40 TOPS). Hybrid AI runs here; local models use the CPU or GPU.";
        }
        else
        {
            cls = ClassEveryday;
            line = "Runs hybrid AI: Microsoft 365 Copilot in the cloud plus small local models on the CPU or GPU.";
        }
        if (hw.IsEmulated)
            line += " This copy of the kit is the x64 build running under emulation, so local models use only the CPU. Open the Arm64 kit for the full demos.";

        string everydayStatus = everyday
            ? $"Ready: a small local model runs on this PC's {EverydayDevice(hw)}."
            : $"Needs {EverydayMinGb:0} GB of memory or more for a local model; this PC has {hw.MemoryLabel}. Cloud AI still works.";
        string npuStatus = (npuModels, hw.HasNpu, hw.Vendor) switch
        {
            (true, _, _) when copilotPlus => $"Ready: local AI runs on the {HardwareInfo.Clean(hw.Npus[0])}.",
            (true, _, _) => $"Partly: this NPU runs local models ({HardwareInfo.Clean(hw.Npus[0])}), but the PC is not Copilot+ class ({(CopilotPlusSilicon(hw) ? "needs 16 GB+" : "NPU under 40 TOPS")}).",
            (false, true, "nvidia") => "This Surface runs its local models on the NVIDIA RTX GPU. Show the NPU demo on a Snapdragon X or Intel Core Ultra Copilot+ PC.",
            (false, true, _) when hw.IsEmulated && NpuRunsModels(hw) => UseArm64 + "NPU.",
            (false, true, _) => "An NPU is present, but the local model runtime has no NPU models for it.",
            _ => "No NPU found. Show this on a Copilot+ PC (Snapdragon X or Intel Core Ultra 200V and later).",
        };
        string builderStatus = builder
            ? $"Ready: code generation and bigger models on the {HardwareInfo.Clean(hw.Gpus.First(g => g.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)).Name)}."
            : builderDevice
                ? UseArm64 + "NVIDIA GPU."
                : BuilderSilicon(hw)
                    ? $"Needs {BuilderMinGb:0} GB of memory or more; this PC has {hw.MemoryLabel}."
                    : "Needs Surface Laptop Ultra (NVIDIA RTX GPU with CUDA).";

        var tiers = new List<Tier>
        {
            new(TierId.Everyday, "Every Surface", "Any Surface on Windows 11",
                "Hybrid AI: Copilot in the cloud, plus a small private model on the device for everyday drafting.", everyday, everydayStatus),
            new(TierId.CopilotPlus, "Copilot+ PC", "Surface Pro and Surface Laptop with Snapdragon X or Intel Core Ultra",
                "An NPU over 40 TOPS runs AI on the device, privately and offline.", npuModels, npuStatus, npuModels && !copilotPlus),
            new(TierId.Builder, "Builder PC", "Surface Laptop Ultra (NVIDIA RTX Spark)",
                "Builds, tests and runs bigger local models and code generation on an RTX GPU.", builder, builderStatus),
        };

        var demos = new List<DemoState>
        {
            new(DemoId.Recap, TierId.Everyday, "draft", everyday, everyday ? "" : everydayStatus),
            new(DemoId.Router, TierId.Everyday, "", true, ""),
            new(DemoId.Npu, TierId.CopilotPlus, "npu", npuModels, npuModels ? "" : npuStatus),
            new(DemoId.Code, TierId.Builder, "code", builder, builder ? "" : builderStatus),
        };
        return new Assessment(hw, cls, line, tiers, demos);
    }

    internal static string EverydayDevice(HardwareInfo hw) => hw.Vendor switch
    {
        _ when hw.IsEmulated => "CPU",
        "nvidia" => "RTX GPU",
        "qualcomm" when hw.HasNpu => "NPU",
        "intel" when hw.HasNpu => "NPU or GPU",
        "amd" when hw.HasNpu => "NPU or GPU",
        _ => "CPU or GPU",
    };
}

/// <summary>Sample Surface devices for rehearsing the kit and testing the tiers (--simulate). Hardware from public spec sheets.</summary>
internal static class SimulatedDevices
{
    internal sealed record Sample(string Id, string Title, HardwareInfo Hardware, string ExpectedClass, bool Everyday, bool Npu, bool Builder);

    private static HardwareInfo Hw(string id, string model, string cpu, (string Name, double Gb)[] gpus, string[] npus, double gb, string arch) =>
        new(cpu, "Microsoft Corporation", model, "", gpus.Select(g => new GpuAdapter(g.Name, g.Gb)).ToArray(), npus, gb, gb,
            HardwareProbe.VendorOf(cpu, gpus.Select(g => new GpuAdapter(g.Name, g.Gb)).ToArray()), arch, "Windows 11", "SAMPLE")
        { SimulatedAs = id };

    internal static readonly Sample[] All =
    [
        new("laptop-ultra", "Surface Laptop Ultra, 128 GB",
            Hw("laptop-ultra", "Microsoft Surface Laptop Ultra", "NVIDIA RTX Spark N1X (6144-core GPU, 20-core CPU)",
                [("NVIDIA RTX Spark N1X (6144-core Blackwell RTX GPU)", 62.5)], ["NVIDIA NPU"], 128, "arm64"),
            Tiers.ClassBuilder, true, false, true),
        new("pro-snapdragon", "Surface Pro (11th Edition), Snapdragon X Elite, 16 GB",
            Hw("pro-snapdragon", "Microsoft Surface Pro, 11th Edition", "Snapdragon(R) X Elite - X1E80100 - Qualcomm(R) Oryon(TM) CPU",
                [("Qualcomm(R) Adreno(TM) X1-85 GPU", 0.5)], ["Snapdragon(R) X Elite - X1E80100 - Qualcomm(R) Hexagon(TM) NPU"], 16, "arm64"),
            Tiers.ClassCopilotPlus, true, true, false),
        new("laptop13-8gb", "Surface Laptop 13-inch, Snapdragon X Plus, 8 GB",
            Hw("laptop13-8gb", "Microsoft Surface Laptop 13-inch", "Snapdragon(R) X Plus - X1P42100 - Qualcomm(R) Oryon(TM) CPU",
                [("Qualcomm(R) Adreno(TM) X1-45 GPU", 0.5)], ["Snapdragon(R) X Plus - X1P42100 - Qualcomm(R) Hexagon(TM) NPU"], 8, "arm64"),
            Tiers.ClassNpu, true, true, false),
        new("laptop-intel", "Surface Laptop (7th Edition), Intel Core Ultra 7 268V, 32 GB",
            Hw("laptop-intel", "Microsoft Surface Laptop, 7th Edition", "Intel(R) Core(TM) Ultra 7 268V",
                [("Intel(R) Arc(TM) 140V GPU (16GB)", 0.1)], ["Intel(R) AI Boost"], 32, "x64"),
            Tiers.ClassCopilotPlus, true, true, false),
        new("pro10-intel", "Surface Pro 10 for Business, Intel Core Ultra 5 135U, 16 GB",
            Hw("pro10-intel", "Microsoft Surface Pro 10 for Business", "Intel(R) Core(TM) Ultra 5 135U",
                [("Intel(R) Graphics", 0.1)], ["Intel(R) AI Boost"], 16, "x64"),
            Tiers.ClassNpu, true, true, false),
        new("pro9-intel", "Surface Pro 9, Intel Core i7-1265U, 16 GB",
            Hw("pro9-intel", "Microsoft Surface Pro 9", "12th Gen Intel(R) Core(TM) i7-1265U",
                [("Intel(R) Iris(R) Xe Graphics", 0.1)], [], 16, "x64"),
            Tiers.ClassEveryday, true, false, false),
    ];

    internal static Sample? Find(string? id) =>
        All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
}
