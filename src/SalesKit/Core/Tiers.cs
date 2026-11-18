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

    /// <summary>Model roles to load, in order: the open demos' roles (the first demo shown is ready soonest), then the industry
    /// workflows' model, which often is the everyday model itself, then photo reading and voice notes where they fit next to them.</summary>
    internal string[] Roles => Ordered.Where(d => d.Available && d.Role.Length > 0).Select(d => d.Role)
        .Concat(Industry is not null ? ["industry"] : Array.Empty<string>())
        .Concat(Industry is not null ? RoleCatalog.MediaRoles.Where(r => Expected.GetValueOrDefault(r) is not null) : [])
        .Distinct().ToArray();

    /// <summary>Where the industry workflows' model is expected to run; null when no model big enough for them fits this PC.</summary>
    internal Placement? Industry => Expected.GetValueOrDefault("industry");

    /// <summary>Where the photo-reading model is expected to run; null when it doesn't fit next to the others.</summary>
    internal Placement? Vision => Expected.GetValueOrDefault("vision");

    /// <summary>Where the voice-notes model is expected to run; null when it doesn't fit next to the others.</summary>
    internal Placement? Speech => Expected.GetValueOrDefault("speech");

    /// <summary>Where the industry workflows' model would run with no demo models loaded: tells "fits only on its own" from "never fits".</summary>
    internal Placement? IndustryAlone => RoleCatalog.Expected(Hardware.Profile, ["industry"]).GetValueOrDefault("industry");

    /// <summary>The industry workflows get a model of their own (not the everyday one) on this PC.</summary>
    internal bool IndustryHasOwnModel => Industry is { } p && Expected.Where(e => e.Key != "industry").All(e => e.Value?.Key != p.Key);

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
        var expected = RoleCatalog.Expected(p, RoleCatalog.AllRoles);
        var draft = expected.GetValueOrDefault("draft");
        var npuPick = expected.GetValueOrDefault("npu");
        var code = expected.GetValueOrDefault("code");
        var npuLane = hw.Lane("npu");
        var gpuLane = hw.Lane("gpu");
        var gpu = p.Gpus.FirstOrDefault(g => g.Name == gpuLane.Device);

        string cls = ClassOf(p.PcClass);
        double codeNeed = SmallestNeed(RoleCatalog.CodeModels, "gpu");
        double codeBudget = hw.IsEmulated ? Dk.Classifier.Budget(catalog, gpuLane.Kind, gpu?.VramGb ?? 0, p.Memory.VisibleGb) : gpuLane.BudgetGb;
        bool codeFits = code is not null || (hw.IsEmulated && RoleCatalog.IsCodeLane(gpuLane) && codeBudget >= codeNeed);
        string line = ClassLine(hw, gpuLane, codeFits);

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
            builderStatus = hw.IsEmulated && codeBudget >= codeNeed
                ? UseArm64 + "NVIDIA GPU."
                : $"Needs about {codeNeed:0.0} GB of {(p.Cpu.UnifiedMemory ? "GPU" : "free video")} memory for the code model; this GPU can give models about {codeBudget:0.0} GB.";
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

        // What the smallest model with a build for this lane needs, KV cache included (as the plan counts it).
        double SmallestNeed(IEnumerable<string> aliases, string lane)
        {
            var info = p.Lane(lane);
            return aliases
                .Select(a => catalog.Models.GetValueOrDefault(a))
                .Where(m => m is not null && m.HasBuildOn(lane, info?.Vendor ?? "") && m.SizeFor(lane) is not null)
                .Select(m => info is null ? catalog.LoadCost(m, lane, m!.SizeFor(lane)!.Value.Gb) : catalog.LoadCost(m, info, m!.SizeFor(lane)!.Value.Gb))
                .DefaultIfEmpty(0).Min();
        }
    }

    private static string ClassLine(HardwareInfo hw, Dk.LaneInfo gpuLane, bool codeFits)
    {
        var p = hw.Profile;
        string memory = $"{hw.MemoryLabel} of {(p.Cpu.UnifiedMemory ? "unified " : "")}memory";
        string line = p.PcClass switch
        {
            "builder" when codeFits => $"Builds and runs bigger local models, including code generation, on its NVIDIA RTX GPU with {memory}.",
            "builder" => $"Runs local models on its NVIDIA RTX GPU with {memory}; code generation and bigger models need more memory (Memory tiers shows what each size runs).",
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
        string? NpuModel, string? DraftModel, string? CodeModel, string? IndustryModel, string? VisionModel, string? SpeechModel,
        string? AliasOf = null)
    {
        internal bool IsAlias => AliasOf is not null;
    }

    private sealed record Expect(string Class, string Tiers, string? Npu, string? Draft, string? Code, string? Industry, string? Vision, string? Speech);

    private const string Phi4Npu = "phi-4-mini@npu";
    private const string Phi35Npu = "phi-3.5-mini@npu";
    private const string Phi4Gpu = "phi-4-mini@gpu";
    private const string GptOssGpu = "gpt-oss-20b@gpu";
    private const string Qwen27Gpu = "qwen3.8-27b@gpu";
    private const string Vl8Gpu = "qwen3-vl-8b-instruct@gpu";
    private const string Vl4Cpu = "qwen3-vl-4b-instruct@cpu";
    private const string TurboGpu = "whisper-large-v3-turbo@gpu";
    private const string TurboCpu = "whisper-large-v3-turbo@cpu";
    private const string SmallCpu = "whisper-small@cpu";
    private const string BaseCpu = "whisper-base@cpu";

    // Worked out by hand from the catalog's sizes, KV shapes and budgets (see RoleCatalog), and re-derived by a separate script, not
    // copied from the code's output. A model costs its file size x 1.15 + 0.5 GB plus its KV cache at the window the kit gives it (16K
    // at most, 4K on the NPU, halved down to 4K while the cache is over 1 GB; 4 bytes a value on the CPU, 2 elsewhere). The industry
    // workflows take a bigger general model when one fits on the NVIDIA GPU next to the code and drafting models, and otherwise
    // Phi-4 mini (shared where drafting runs it); they are greyed where Phi-4 mini doesn't fit.
    // Photo reading and voice notes come last, and only where the industry workflows have a model (they hand those workflows what
    // they read and hear). Foundry Local builds Qwen3-VL and Whisper for CUDA and the CPU only, so they use the GPU only on NVIDIA:
    // Qwen3-VL 8B 7.95 GB or 4B 5.06 (8K window) there, else 4B 4.77 on the CPU (2B is left out: it misread the sample photos);
    // Whisper large-v3 turbo 1.40 on the GPU, else turbo 1.94, small 0.99 or base 0.73 on the CPU (turbo first: the health dictation
    // runs only with turbo). They are planned photo reading first and voice notes first; voice notes first wins only where it runs
    // more of the four photo and voice workflows (the health dictation counts only with turbo). Where the CPU and GPU share memory,
    // the system pool counts too.
    private static readonly Dictionary<string, Expect> Expectations = new(StringComparer.OrdinalIgnoreCase)
    {
        // Snapdragon: Foundry Local has no Phi-4 mini build for the Qualcomm NPU, so the NPU demo and drafting take Phi-3.5 mini there
        // (4.45 GB at its 4K window). Phi-4 mini for the workflows then goes on the Adreno GPU (5.64): 10.09 GB misses the 7.02 GB that
        // 16 GB gives models, and fits the 10.53 of 24 GB and everything above.
        // Photos and voice: 32 GB gives models 14.13, so Qwen3-VL 4B (14.86) misses and Whisper large-v3 turbo makes 12.03. At 64 GB,
        // Qwen3-VL 4B and turbo make 16.80 of 28.53. At 24 GB neither fits the 0.44 GB left.
        ["snapdragon-x-plus-16"] = new(Tiers.ClassCopilotPlus, "YYN", Phi35Npu, Phi35Npu, null, null, null, null),
        ["snapdragon-x-elite-16"] = new(Tiers.ClassCopilotPlus, "YYN", Phi35Npu, Phi35Npu, null, null, null, null),
        ["snapdragon-x-elite-32"] = new(Tiers.ClassCopilotPlus, "YYN", Phi35Npu, Phi35Npu, null, Phi4Gpu, null, TurboCpu),
        ["snapdragon-x-elite-64"] = new(Tiers.ClassCopilotPlus, "YYN", Phi35Npu, Phi35Npu, null, Phi4Gpu, Vl4Cpu, TurboCpu),
        // 8 GB: only Qwen2.5 0.5B fits, so drafting takes the last resort and the industry workflows, which need Phi-4 mini, are greyed.
        ["snapdragon-x2-plus-8"] = new(Tiers.ClassNpu, "YPN", "qwen2.5-0.5b@npu", "qwen2.5-0.5b@npu", null, null, null, null),
        ["snapdragon-x2-plus-16"] = new(Tiers.ClassCopilotPlus, "YYN", Phi35Npu, Phi35Npu, null, null, null, null),
        ["snapdragon-x2-plus-24"] = new(Tiers.ClassCopilotPlus, "YYN", Phi35Npu, Phi35Npu, null, Phi4Gpu, null, null),
        ["snapdragon-x2-elite-64"] = new(Tiers.ClassCopilotPlus, "YYN", Phi35Npu, Phi35Npu, null, Phi4Gpu, Vl4Cpu, TurboCpu),
        ["snapdragon-x-elite-16-emulated"] = new(Tiers.ClassCopilotPlus, "YNN", null, "phi-4-mini@cpu", null, "phi-4-mini@cpu", null, null),
        // 16 GB with one Phi-4 mini (5.64 of 7.02): Whisper small fits (6.63); turbo (7.58) and Qwen3-VL 4B (10.41) don't. Likewise on
        // Intel and AMD.
        ["snapdragon-sq3-16"] = new(Tiers.ClassEveryday, "YNN", null, Phi4Gpu, null, Phi4Gpu, null, SmallCpu),
        // Intel: Phi-4 mini on the NPU (5.14 GB at its 4K window) runs the NPU demo, drafting and the workflows from 16 GB. Whisper
        // large-v3 turbo next to it would make 7.08 of 7.02 at 16 GB, so small (6.13) takes the voice notes there; at 32 and 64 GB,
        // Qwen3-VL 4B and turbo make 11.85.
        ["intel-lunar-lake-16"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null, Phi4Npu, null, SmallCpu),
        ["intel-lunar-lake-32"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null, Phi4Npu, Vl4Cpu, TurboCpu),
        // 8 GB: Copilot+ class NPU, but the system pool gives models 1.7 GB, so only the 0.5B model fits (as on the X2 Plus with 8 GB),
        // and the industry workflows are greyed.
        ["intel-series-3-8"] = new(Tiers.ClassNpu, "YPN", "qwen2.5-0.5b@npu", "qwen2.5-0.5b@npu", null, null, null, null),
        // 24 GB: photo reading first, Qwen3-VL 4B makes 9.91 of 10.53 and then even Whisper base (10.64) misses: two workflows. Voice
        // notes first, turbo makes 7.08 and Qwen3-VL 4B (11.85) misses: also two, so photo reading stays first.
        ["intel-series-3-24"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null, Phi4Npu, Vl4Cpu, null),
        ["intel-series-3-64"] = new(Tiers.ClassCopilotPlus, "YYN", Phi4Npu, Phi4Npu, null, Phi4Npu, Vl4Cpu, TurboCpu),
        ["intel-meteor-lake-16"] = new(Tiers.ClassNpu, "YNN", null, Phi4Gpu, null, Phi4Gpu, null, SmallCpu),
        ["intel-12th-gen-16"] = new(Tiers.ClassEveryday, "YNN", null, Phi4Gpu, null, Phi4Gpu, null, SmallCpu),
        ["intel-pentium-8"] = new(Tiers.ClassEveryday, "YNN", null, "qwen2.5-0.5b@cpu", null, null, null, null),
        // 6 GB of video memory (5.2 for models): Phi-4 mini (5.64 at an 8K window) misses it, so drafting takes Phi-3.5 mini (4.45) and
        // the workflows load Phi-4 mini on the CPU (7.02 of 7.07 GB, at a 4K window). Neither lane has room for photos or voice.
        ["nvidia-dgpu-16"] = new(Tiers.ClassGpu, "YNN", null, "phi-3.5-mini@gpu", null, "phi-4-mini@cpu", null, null),
        // 8 GB: the 7B coder (6.81 of 7.2) fills the GPU, so drafting and the workflows share Phi-4 mini on the CPU. At 24 GB, Qwen3-VL
        // 4B (11.79) misses the CPU's 10.67 and Whisper large-v3 turbo fits (8.96); from 32 GB, Qwen3-VL 4B and turbo (13.73 of 14.27).
        ["nvidia-dgpu-24"] = new(Tiers.ClassGpu, "YNP", null, "phi-4-mini@cpu", "qwen2.5-coder-7b@gpu", "phi-4-mini@cpu", null, TurboCpu),
        ["nvidia-dgpu-32"] = new(Tiers.ClassGpu, "YNP", null, "phi-4-mini@cpu", "qwen2.5-coder-7b@gpu", "phi-4-mini@cpu", Vl4Cpu, TurboCpu),
        ["nvidia-dgpu-64"] = new(Tiers.ClassGpu, "YNP", null, "phi-4-mini@cpu", "qwen2.5-coder-7b@gpu", "phi-4-mini@cpu", Vl4Cpu, TurboCpu),
        // Ultra GPU budgets (video memory less 2 GB): 6 (24 GB), 12.5 (32), 14 (32, maximum), 20.5 (48), 30 (48, maximum), 28.5 (64),
        // 46 (64, maximum), 60.5 (128) and 94 (128, maximum). The CPU lane gets min(45% of what Windows sees, that less 6 GB).
        // On the GPU: Qwen2.5-Coder 14B 11.36 (4K window), the 7B coder 6.81 (16K), Phi-4 mini 5.64 (8K), gpt-oss 20B 14.01 (16K),
        // Qwen3.8 27B 22.09 (16K: only 16 of its 64 layers hold a KV cache). The 27B is offered only where it fits next to gpt-oss 20B
        // and Phi-4 mini: 22.09 + 14.01 + 5.64 = 41.74 GB.
        // 24: even the 7B coder misses 6 GB, so code generation is greyed; Phi-4 mini (5.64) drafts and runs the workflows. Photos and
        // voice go to the CPU: Qwen3-VL 4B and Whisper small make 5.76 of 6.53 (turbo would make 6.71), three workflows. Voice notes
        // first, turbo (1.94) leaves no room for Qwen3-VL 4B (6.71): two, so photo reading stays first.
        ["nvidia-n1x-24"] = new(Tiers.ClassBuilder, "YNN", null, Phi4Gpu, null, Phi4Gpu, Vl4Cpu, SmallCpu),
        // 32 by default: the 14B coder leaves 1.14 GB, so drafting and the workflows share Phi-4 mini on the CPU (7.02 of 7.2 GB), and
        // neither lane has room for photos or voice.
        ["nvidia-n1x-32"] = new(Tiers.ClassBuilder, "YNY", null, "phi-4-mini@cpu", "qwen2.5-coder-14b@gpu", "phi-4-mini@cpu", null, null),
        // 32 at the maximum: Windows keeps 16 GB, so the CPU gives models 6.53 GB, short of Phi-4 mini's 7.02. Qwen2.5 1.5B (2.38) joins
        // the coder on the GPU for drafting (13.74 of 14 GB) and the workflows are greyed: they need Phi-4 mini, which fits neither lane.
        ["nvidia-n1x-32-gpu16"] = new(Tiers.ClassBuilder, "YNY", null, "qwen2.5-1.5b@gpu", "qwen2.5-coder-14b@gpu", null, null, null),
        // 48 by default: 11.36 + 5.64 = 17.00 of 20.5 GB; Qwen2.5 7B (6.81) would make 23.81, so the workflows share Phi-4 mini. Whisper
        // large-v3 turbo fits next to them (18.40); Qwen3-VL 4B (22.06) doesn't, so photos use Qwen3-VL 4B on the CPU.
        ["nvidia-n1x-48"] = new(Tiers.ClassBuilder, "YNY", null, Phi4Gpu, "qwen2.5-coder-14b@gpu", Phi4Gpu, Vl4Cpu, TurboGpu),
        // 48 at the maximum: gpt-oss would make 31.01 of 30 GB, so Qwen2.5 14B (11.36, total 28.36) runs the workflows. Turbo makes
        // 29.76; photos go to the CPU.
        ["nvidia-n1x-48-gpu32"] = new(Tiers.ClassBuilder, "YNY", null, Phi4Gpu, "qwen2.5-coder-14b@gpu", "qwen2.5-14b@gpu", Vl4Cpu, TurboGpu),
        // 64 by default: gpt-oss would make 31.01 of 28.5 GB, so Qwen2.5 14B (total 28.36) runs the workflows, and the 27B (41.74) misses.
        // The GPU has no room left, so photos and voice go to the CPU (Qwen3-VL 4B and Whisper large-v3 turbo, 6.71 of 14.4).
        ["nvidia-n1x-64"] = new(Tiers.ClassBuilder, "YNY", null, Phi4Gpu, "qwen2.5-coder-14b@gpu", "qwen2.5-14b@gpu", Vl4Cpu, TurboCpu),
        // 64 at the maximum and both 128 GB splits: 41.74 GB fits 46, 60.5 and 94, so Qwen3.8 27B writes the code and gpt-oss 20B runs
        // the workflows. At 46 GB, Qwen3-VL 4B (46.80) misses the GPU, so it reads the photos on the CPU (4.77 of 6.53) and Whisper
        // large-v3 turbo joins the models on the GPU (43.14); voice notes first places the same two. At 128 GB, Qwen3-VL 8B and turbo
        // join them on the GPU (51.09).
        ["nvidia-n1x-64-gpu48"] = new(Tiers.ClassBuilder, "YNY", null, Phi4Gpu, Qwen27Gpu, GptOssGpu, Vl4Cpu, TurboGpu),
        ["nvidia-n1x-128"] = new(Tiers.ClassBuilder, "YNY", null, Phi4Gpu, Qwen27Gpu, GptOssGpu, Vl8Gpu, TurboGpu),
        ["nvidia-n1x-128-gpu96"] = new(Tiers.ClassBuilder, "YNY", null, Phi4Gpu, Qwen27Gpu, GptOssGpu, Vl8Gpu, TurboGpu),
        ["amd-ryzen-16"] = new(Tiers.ClassEveryday, "YNN", null, Phi4Gpu, null, Phi4Gpu, null, SmallCpu),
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
            var e = Expectations.GetValueOrDefault(device.Id) ?? new Expect("?", "???", null, null, null, null, null, null);
            list.Add(new Sample(device.Id, device.Label, HardwareProbe.Simulate(device), e.Class, e.Tiers[0], e.Tiers[1], e.Tiers[2], e.Npu, e.Draft, e.Code, e.Industry,
                e.Vision, e.Speech));
        }
        foreach (var (alias, target) in Aliases)
            if (list.FirstOrDefault(s => s.Id == target) is { } t)
                list.Add(t with { Id = alias, AliasOf = target });
        return list;
    }
}
