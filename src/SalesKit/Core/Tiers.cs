using Dk = SurfaceDeviceKit;

namespace SalesKit.Core;

internal enum TierId { Everyday, CopilotPlus, Builder }

internal enum DemoId { Recap, Router, Npu, Code }

/// <summary>A tier of the Surface AI story. Partial: its demo runs here, but the PC is not the class the tier is named for.</summary>
internal sealed record Tier(TierId Id, string Name, string Device, string WhatItDoes, bool Available, string Status, bool Partial = false);

/// <summary>A demo on this PC: open or greyed (with the reason), and where its model is expected to run.</summary>
internal sealed record DemoState(DemoId Id, TierId Tier, string Role, bool Available, string Reason, Placement? Expected = null);

/// <summary>What the kit makes of this PC: its class, which tiers it can show, which demos are open (with a reason when not),
/// and where each demo's model is expected to run.</summary>
internal sealed record Assessment(
    HardwareInfo Hardware, string Class, string ClassLine, IReadOnlyList<Tier> Tiers, IReadOnlyList<DemoState> Demos,
    IReadOnlyDictionary<string, Placement?> Expected)
{
    internal Tier TierOf(TierId id) => Tiers.First(t => t.Id == id);

    internal DemoState Demo(DemoId id) => Demos.First(d => d.Id == id);

    /// <summary>The device kit puts the NPU first on this PC and the NPU demo is open: the demos lead with the NPU.</summary>
    internal bool NpuFirst => Hardware.Profile.DeviceClass == "npu-first" && Demo(DemoId.Npu).Available;

    /// <summary>Demos in the order the presenter should show them on this PC.</summary>
    internal IReadOnlyList<DemoState> Ordered =>
        (NpuFirst ? new[] { DemoId.Npu, DemoId.Recap, DemoId.Router, DemoId.Code } : [DemoId.Recap, DemoId.Router, DemoId.Npu, DemoId.Code])
        .Select(Demo).ToList();

    /// <summary>Model roles the open demos need, in the order they load (the first demo shown is ready soonest).</summary>
    internal string[] Roles => Ordered.Where(d => d.Available && d.Role.Length > 0).Select(d => d.Role).Distinct().ToArray();

    internal JsonObject Describe() => new()
    {
        ["hardware"] = Hardware.Describe(),
        ["class"] = Class,
        ["classLine"] = ClassLine,
        ["deviceClass"] = Hardware.Profile.DeviceClass,
        ["npuFirst"] = NpuFirst,
        ["tiers"] = new JsonArray(Tiers.Select(t => (JsonNode)new JsonObject
        {
            ["id"] = t.Id.ToString(), ["name"] = t.Name, ["available"] = t.Available, ["partial"] = t.Partial, ["status"] = t.Status,
        }).ToArray()),
        ["demos"] = new JsonArray(Ordered.Select(d => (JsonNode)new JsonObject
        {
            ["id"] = d.Id.ToString(), ["tier"] = d.Tier.ToString(), ["role"] = d.Role, ["available"] = d.Available, ["reason"] = d.Reason,
            ["expected"] = d.Expected?.Summary,
        }).ToArray()),
        ["roles"] = new JsonArray(Roles.Select(r => (JsonNode)r).ToArray()),
        ["expected"] = new JsonObject(Expected.Select(e => new KeyValuePair<string, JsonNode?>(e.Key, e.Value?.Describe()))),
    };
}

internal static class Tiers
{
    internal const string ClassBuilder = "Builder PC";
    internal const string ClassCopilotPlus = "Copilot+ PC class";
    internal const string ClassGpu = "AI PC with an NVIDIA GPU";
    internal const string ClassNpu = "AI PC with an NPU";
    internal const string ClassEveryday = "Windows 11 PC";

    /// <summary>Smallest memory that runs the everyday local model comfortably alongside Office and Teams.</summary>
    internal const double EverydayMinGb = 8;

    /// <summary>Must keep "Arm64 kit": the Your Surface page uses it to tell emulation apart from a missing feature.</summary>
    internal const string UseArm64 = "Open the Arm64 kit on this Surface: this x64 copy runs under emulation and can't use the ";

    internal static string ClassOf(string pcClass) => pcClass switch
    {
        "builder" => ClassBuilder,
        "copilot-plus" => ClassCopilotPlus,
        "gpu" => ClassGpu,
        "npu" => ClassNpu,
        _ => ClassEveryday,
    };

    internal static Assessment Assess(HardwareInfo hw)
    {
        var p = hw.Profile;
        var catalog = Dk.Catalog.Default;
        var expected = RoleCatalog.Expected(p, RoleCatalog.PlanOrder);
        var draft = expected.GetValueOrDefault("draft");
        var npuPick = expected.GetValueOrDefault("npu");
        var code = expected.GetValueOrDefault("code");
        var npuLane = hw.Lane("npu");
        var gpuLane = hw.Lane("gpu");
        var gpu = p.Gpus.FirstOrDefault(g => g.Name == gpuLane.Device);

        string cls = ClassOf(p.PcClass);
        string line = ClassLine(hw, gpuLane);

        bool everyday = draft is not null;
        string everydayStatus = everyday
            ? $"Ready: a small local model runs on this PC's {LaneWord(hw, draft!.Lane)}."
            : $"Needs {EverydayMinGb:0} GB of memory or more for a local model; this PC has {hw.MemoryLabel}. Cloud AI still works.";

        bool npu = npuLane.Available && npuPick is not null;
        bool npuPartial = npu && p.PcClass != "copilot-plus";
        string npuName = HardwareInfo.Clean(npuLane.Device);
        string npuStatus = true switch
        {
            _ when npu && !npuPartial => $"Ready: local AI runs on the {npuName}.",
            _ when npu => $"Partly: this NPU runs local models ({npuName}), but the PC is not Copilot+ class " +
                (p.Memory.Tier >= catalog.Thresholds.CopilotPlusMinRamGb
                    ? "(check the Copilot+ PC badge on the exact SKU)."
                    : $"(needs {catalog.Thresholds.CopilotPlusMinRamGb:0} GB or more; this one has {hw.MemoryLabel})."),
            _ when npuLane.Available =>
                $"The NPU needs about {SmallestNeed(RoleCatalog.NpuModels, "npu"):0.0} GB of memory for the smallest model; this PC can give it {npuLane.BudgetGb:0.0} GB.",
            _ when hw.IsEmulated && p.Npus.Any(n => n.RatedTops >= catalog.Thresholds.NpuMinTopsForLlm && n.RuntimeSupported) => UseArm64 + "NPU.",
            _ when p.Cpu.Vendor == "nvidia" =>
                "This Surface runs its local models on the NVIDIA RTX GPU. Show the NPU demo on a Snapdragon X or Intel Core Ultra Copilot+ PC.",
            _ when hw.HasNpu => npuLane.Note.TrimEnd() + " Show this on a Copilot+ PC.",
            _ when npuLane.Note.StartsWith("Windows did not report", StringComparison.Ordinal) => npuLane.Note,
            _ => "No NPU found. Show this on a Copilot+ PC (Snapdragon X or Intel Core Ultra 200V and later).",
        };

        bool builder = code is not null;
        bool builderPartial = builder && p.PcClass != "builder";
        string gpuName = HardwareInfo.Clean(gpuLane.Device);
        string builderStatus;
        if (builder && !builderPartial) builderStatus = $"Ready: code generation and bigger models on the {gpuName}.";
        else if (builder) builderStatus = $"Partly: code generation runs on the {gpuName} ({gpu?.VramGb ?? 0:0} GB of video memory), but the Builder PC is Surface Laptop Ultra.";
        else if (RoleCatalog.IsCodeLane(gpuLane))
        {
            double need = SmallestNeed(RoleCatalog.CodeModels, "gpu");
            double budget = hw.IsEmulated ? Dk.Classifier.Budget(catalog, gpuLane.Kind, gpu?.VramGb ?? 0, p.Memory.VisibleGb) : gpuLane.BudgetGb;
            builderStatus = hw.IsEmulated && budget >= need
                ? UseArm64 + "NVIDIA GPU."
                : $"Needs about {need:0.0} GB of free video memory for the code model; this GPU can give models about {budget:0.0} GB.";
        }
        else builderStatus = "Needs Surface Laptop Ultra (NVIDIA RTX GPU with CUDA).";

        var tiers = new List<Tier>
        {
            new(TierId.Everyday, "Every Surface", "Any Surface on Windows 11",
                "Hybrid AI: Copilot in the cloud, plus a small private model on the device for everyday drafting.", everyday, everydayStatus),
            new(TierId.CopilotPlus, "Copilot+ PC", "Surface Pro and Surface Laptop with Snapdragon X or Intel Core Ultra",
                "An NPU with 40+ TOPS runs AI on the device, privately and offline.", npu, npuStatus, npuPartial),
            new(TierId.Builder, "Builder PC", "Surface Laptop Ultra (NVIDIA RTX Spark)",
                "Builds, tests and runs bigger local models and code generation on an RTX GPU.", builder, builderStatus, builderPartial),
        };

        var demos = new List<DemoState>
        {
            new(DemoId.Recap, TierId.Everyday, "draft", everyday, everyday ? "" : everydayStatus, draft),
            new(DemoId.Router, TierId.Everyday, "", true, "", draft),
            new(DemoId.Npu, TierId.CopilotPlus, "npu", npu, npu ? "" : npuStatus, npuPick),
            new(DemoId.Code, TierId.Builder, "code", builder, builder ? "" : builderStatus, code),
        };
        return new Assessment(hw, cls, line, tiers, demos, expected);

        double SmallestNeed(IEnumerable<string> aliases, string lane) => aliases
            .Select(a => catalog.Models.TryGetValue(a, out var m) ? m.SizeFor(lane) : null)
            .Where(s => s is not null).Select(s => catalog.LoadCost(s!.Value.Gb)).DefaultIfEmpty(0).Min();
    }

    private static string ClassLine(HardwareInfo hw, Dk.LaneInfo gpuLane)
    {
        var p = hw.Profile;
        string line = p.PcClass switch
        {
            "builder" => $"Builds and runs bigger local models, including code generation, on its NVIDIA RTX GPU with {hw.MemoryLabel} of {(p.Cpu.UnifiedMemory ? "unified " : "")}memory.",
            "copilot-plus" => "Copilot+ class silicon and 16 GB or more: runs local AI on its NPU. Confirm the Copilot+ PC badge on the exact SKU.",
            "gpu" => $"Runs local models on its {HardwareInfo.Clean(gpuLane.Device)} with CUDA. The Builder PC for bigger models is Surface Laptop Ultra.",
            "npu" when p.Npus.Any(n => n.RatedTops >= Dk.Catalog.Default.Thresholds.CopilotPlusMinTops) =>
                $"Copilot+ class silicon, but {hw.MemoryLabel} of memory: some Surface models are Copilot+ PCs only with 16 GB or more.",
            "npu" => "Has an NPU below the Copilot+ class (Copilot+ PCs need an NPU with 40+ TOPS). Hybrid AI runs here; local models use the CPU or GPU.",
            _ => $"Runs hybrid AI: Microsoft 365 Copilot in the cloud plus small local models on the {string.Join(" or ", p.Lanes.Where(l => l.Available).Select(l => RoleCatalog.DeviceOf(l.Id)))}.",
        };
        if (hw.IsEmulated)
            line += " This copy of the kit is the x64 build running under emulation, so local models use only the CPU. Open the Arm64 kit for the full demos.";
        return line;
    }

    /// <summary>NPU, RTX GPU, NVIDIA GPU, GPU or CPU: the words for where a lane runs on this PC.</summary>
    internal static string LaneWord(HardwareInfo hw, string laneId)
    {
        var lane = hw.Profile.Lane(laneId);
        return laneId switch
        {
            "npu" => "NPU",
            "gpu" when lane?.Vendor == "nvidia" => lane.Device.Contains("RTX", StringComparison.OrdinalIgnoreCase) ? "RTX GPU" : "NVIDIA GPU",
            "gpu" => "GPU",
            _ => "CPU",
        };
    }
}

/// <summary>Sample Surface devices for rehearsing the kit and testing the tiers (--simulate). They are the device kit's simulated
/// profiles, classified exactly like a probed PC; the short ids the first kit used still work.</summary>
internal static class SimulatedDevices
{
    /// <summary>A sample with the answers the kit must give for it. Tier marks: Y ready, P partly, N greyed. Placements are alias@lane.</summary>
    internal sealed record Sample(
        string Id, string Title, HardwareInfo Hardware, string ExpectedClass, char Everyday, char Npu, char Builder,
        string? NpuModel, string? DraftModel, string? CodeModel, string? AliasOf = null)
    {
        internal bool IsAlias => AliasOf is not null;
    }

    private sealed record Expect(string Class, string Tiers, string? Npu, string? Draft, string? Code);

    private const string Phi4Npu = "phi-4-mini@npu";

    // Worked out by hand from the catalog's sizes and budgets (see RoleCatalog), not copied from the code's output.
    private static readonly Dictionary<string, Expect> Expectations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["snapdragon-x-plus-16"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["snapdragon-x-elite-16"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["snapdragon-x-elite-32"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["snapdragon-x-elite-64"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["snapdragon-x2-plus-8"] = new(Tiers.ClassNpu, "YPN", "qwen2.5-0.5b@npu", "qwen2.5-0.5b@npu", null),
        ["snapdragon-x2-plus-16"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["snapdragon-x2-elite-24"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["snapdragon-x2-elite-64"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["snapdragon-x-elite-16-emulated"] = new(Tiers.ClassCopilotPlus, "YNN", null, "phi-4-mini@cpu", null),
        ["snapdragon-sq3-16"] = new(Tiers.ClassEveryday, "YNN", null, "phi-4-mini@gpu", null),
        ["intel-lunar-lake-16"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["intel-lunar-lake-32"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["intel-series-3-24"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["intel-series-3-64"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null),
        ["intel-meteor-lake-16"] = new(Tiers.ClassNpu, "YNN", null, "phi-4-mini@gpu", null),
        ["intel-12th-gen-16"] = new(Tiers.ClassEveryday, "YNN", null, "phi-4-mini@gpu", null),
        ["intel-pentium-8"] = new(Tiers.ClassEveryday, "YNN", null, "qwen2.5-0.5b@cpu", null),
        ["nvidia-dgpu-16"] = new(Tiers.ClassGpu, "YNN", null, "phi-4-mini@gpu", null),
        ["nvidia-dgpu-24"] = new(Tiers.ClassGpu, "YNP", null, "phi-4-mini@cpu", "qwen2.5-coder-7b@gpu"),
        ["nvidia-dgpu-32"] = new(Tiers.ClassGpu, "YNP", null, "phi-4-mini@cpu", "qwen2.5-coder-7b@gpu"),
        ["nvidia-dgpu-64"] = new(Tiers.ClassGpu, "YNP", null, "phi-4-mini@cpu", "qwen2.5-coder-7b@gpu"),
        ["nvidia-n1x-32"] = new(Tiers.ClassBuilder, "YNY", null, "phi-3.5-mini@gpu", "qwen2.5-coder-14b@gpu"),
        ["nvidia-n1x-64"] = new(Tiers.ClassBuilder, "YNY", null, "phi-4-mini@gpu", "qwen2.5-coder-14b@gpu"),
        ["nvidia-n1x-128"] = new(Tiers.ClassBuilder, "YNY", null, "phi-4-mini@gpu", "qwen2.5-coder-14b@gpu"),
        ["amd-ryzen-16"] = new(Tiers.ClassEveryday, "YNN", null, "phi-4-mini@gpu", null),
    };

    /// <summary>The first kit's sample ids, kept so scripts and habits keep working.</summary>
    internal static readonly (string Alias, string Target)[] Aliases =
    [
        ("laptop-ultra", "nvidia-n1x-128"),
        ("pro-snapdragon", "snapdragon-x-elite-16"),
        ("laptop13-8gb", "snapdragon-x2-plus-8"),
        ("laptop-intel", "intel-lunar-lake-32"),
        ("pro10-intel", "intel-meteor-lake-16"),
        ("pro9-intel", "intel-12th-gen-16"),
    ];

    private static IReadOnlyList<Sample>? _all;

    /// <summary>Every sample: the device kit's profiles, then the short ids.</summary>
    internal static IReadOnlyList<Sample> All => _all ??= Build();

    /// <summary>The device kit's profiles without the short ids.</summary>
    internal static IEnumerable<Sample> Profiles => All.Where(s => !s.IsAlias);

    /// <summary>Profiles the expectations table does not cover (a newer device kit added them): the self-test reports these.</summary>
    internal static IEnumerable<string> Unexpected => Dk.SimulatedProfiles.All.Select(d => d.Id).Where(id => !Expectations.ContainsKey(id));

    internal static Sample? Find(string? id) =>
        id is null ? null : All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));

    private static List<Sample> Build()
    {
        var list = new List<Sample>();
        foreach (var device in Dk.SimulatedProfiles.All)
        {
            var e = Expectations.GetValueOrDefault(device.Id) ?? new Expect("?", "???", null, null, null);
            list.Add(new Sample(device.Id, device.Label, HardwareProbe.Simulate(device), e.Class, e.Tiers[0], e.Tiers[1], e.Tiers[2], e.Npu, e.Draft, e.Code));
        }
        foreach (var (alias, target) in Aliases)
            if (list.FirstOrDefault(s => s.Id == target) is { } t)
                list.Add(t with { Id = alias, AliasOf = target });
        return list;
    }
}
