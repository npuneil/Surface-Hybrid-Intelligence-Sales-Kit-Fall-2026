using Dk = SurfaceDeviceKit;

namespace SalesKit.Content;

/// <summary>One split of a Surface Laptop Ultra's unified memory between the GPU and Windows, and what the kit plans with it. Every
/// number comes from the device kit's sample profile and model catalog, planned the way the kit plans a real PC (see RoleCatalog).</summary>
internal sealed record TierSplit(
    string ProfileId, bool Maximum, double GpuMemoryGb, double WindowsGb, double GpuBudgetGb,
    Placement? Code, Placement? Draft, Placement? Industry, Placement? IndustryAlone, Placement? Vision, Placement? Speech,
    double GpuHeldGb, int RoomFor14B)
{
    /// <summary>GPU memory the kit's models leave free.</summary>
    internal double GpuLeftGb => Math.Max(0, Math.Round(GpuBudgetGb - GpuHeldGb, 2));

    /// <summary>The industry workflows share a model another demo already holds, so nothing extra loads for them.</summary>
    internal bool IndustryShared => Industry is { } i && (i.Key == Draft?.Key || i.Key == Code?.Key);

    /// <summary>Different models the kit loads together on this split.</summary>
    internal int Models => new[] { Code, Draft, Industry, Vision, Speech }.OfType<Placement>().DistinctBy(p => p.Key).Count();
}

/// <summary>A Surface Laptop Ultra memory size: the NVIDIA app's default split, and its maximum when that is more.</summary>
internal sealed record UltraTier(int InstalledGb, TierSplit Default, TierSplit? Maximum, bool Measured, string Note)
{
    internal IEnumerable<TierSplit> Splits => Maximum is null ? [Default] : [Default, Maximum];
}

/// <summary>A Surface with Snapdragon or Intel: its NPU and the model the kit runs there.</summary>
internal sealed record NpuTier(
    string ProfileId, string Surface, string Chip, int InstalledGb, double ModelBudgetGb, double? NpuTops, bool CopilotPlusClass,
    Placement? Npu, Placement? Draft, Placement? Industry, Placement? IndustryAlone, Placement? Vision, Placement? Speech)
{
    internal string MediaRuns => MemoryTiers.MediaLine(Industry, Vision, Speech);

    internal string Runs => Draft is null
        ? "No local model fits; hybrid AI uses the cloud."
        : $"{Draft.Title} on the {Draft.Device} runs {(Npu?.Key == Draft.Key ? "the NPU demo and " : "")}everyday drafting" + (Industry is null
            ? IndustryAlone is null
                ? ". The industry workflows need a bigger model than fits here."
                : $". The industry workflows need {MemoryTiers.IndustrySmallestTitle}, which doesn't fit next to it."
            : Industry.Key == Draft.Key
                ? ", and the industry workflows share it."
                : $"; the industry workflows run {Industry.Title} on the {Industry.Device}.");

    internal string CopilotLine => InstalledGb >= MemoryTiers.CopilotPlusMinGb
        ? $"Copilot+ PC features need {MemoryTiers.CopilotPlusMinGb:0} GB or more; this configuration has {InstalledGb} GB. Confirm on the SKU."
        : $"Below the {MemoryTiers.CopilotPlusMinGb:0} GB Copilot+ PC features need, and only the smallest model fits in its {MemoryTiers.Gb(ModelBudgetGb)} for models.";
}

/// <summary>Intel or Snapdragon Surfaces with an NPU the kit uses: the everyday model on the NPU from <see cref="FromGb"/>, and where the
/// industry workflows run (from <see cref="IndustryFromGb"/>). Worked out over every Copilot+ class sample of the family.</summary>
internal sealed record NpuFamily(string Name, string Short, int FromGb, Placement Everyday, Placement? Industry, int IndustryFromGb)
{
    internal bool Shared => Industry?.Key == Everyday.Key;

    private string From => Industry is not null && IndustryFromGb > FromGb ? $" from {IndustryFromGb} GB" : "";

    internal string Headline => $"Surfaces with {Name} and {FromGb} GB or more run {Everyday.Title} on the NPU for everyday drafting" + (Industry is null
        ? "; the industry workflows need a bigger model than fits next to it."
        : Shared ? $", and the industry workflows share it{From}." : $"; the industry workflows run {Industry.Title} on the {Industry.Device}{From}.");

    /// <summary>What the talk track's Intel and Snapdragon answer must say about this family.</summary>
    internal string TalkTrack => $"{Everyday.Title} on {Short} NPUs" + (Industry is null
        ? ""
        : Shared ? $", shared by the industry workflows{From}" : $", with the workflows on {Industry.Title} on the {Industry.Device}{From}");
}

/// <summary>
/// The Memory tiers page: what each Surface Laptop Ultra memory size runs with the NVIDIA app's default split and its maximum, and what
/// Intel and Snapdragon Surfaces run on their NPUs. Splits for 24 to 64 GB follow a third-party table of the NVIDIA app (S17); both
/// 128 GB splits were measured on a Surface Laptop Ultra. Plans are catalog estimates that count each model's KV cache at the context
/// window the kit gives it.
/// </summary>
internal static class MemoryTiers
{
    /// <summary>Windows always keeps at least this much when the GPU gets more (S17).</summary>
    internal const double WindowsKeepsGb = 16;

    /// <summary>Some Surface models are Copilot+ PCs only with this much memory or more (S5, S22).</summary>
    internal const double CopilotPlusMinGb = 16;

    /// <summary>The general model "room for more" is counted in.</summary>
    internal const string RoomModel = "qwen2.5-14b";

    /// <summary>Installed memory, the sample profile for the NVIDIA app's default split, and for its maximum (none when they are equal).</summary>
    internal static readonly (int Gb, string Default, string? Maximum)[] UltraProfiles =
    [
        (24, "nvidia-n1x-24", null),
        (32, "nvidia-n1x-32", "nvidia-n1x-32-gpu16"),
        (48, "nvidia-n1x-48", "nvidia-n1x-48-gpu32"),
        (64, "nvidia-n1x-64", "nvidia-n1x-64-gpu48"),
        (128, "nvidia-n1x-128", "nvidia-n1x-128-gpu96"),
    ];

    /// <summary>Current Surface Laptop configurations with Snapdragon X2 and Intel Core Ultra (Series 3), smallest memory first per chip.</summary>
    internal static readonly string[] NpuProfiles =
    [
        "snapdragon-x2-plus-16", "snapdragon-x2-plus-24", "snapdragon-x2-elite-64", "intel-series-3-8", "intel-series-3-24", "intel-series-3-64",
    ];

    /// <summary>The spec sheet behind each Intel and Snapdragon card (chip, memory options, NPU TOPS), and the 16 GB Copilot+ rule (S5).</summary>
    internal static readonly Dictionary<string, string[]> NpuSources = new(StringComparer.OrdinalIgnoreCase)
    {
        ["snapdragon-x2-plus-16"] = ["S20", "S5"],
        ["snapdragon-x2-plus-24"] = ["S21", "S5"],
        ["snapdragon-x2-elite-64"] = ["S20", "S5"],
        ["intel-series-3-8"] = ["S22", "S5"],
        ["intel-series-3-24"] = ["S22", "S5"],
        ["intel-series-3-64"] = ["S23", "S5"],
    };

    /// <summary>Sources behind the page: the NVIDIA app splits and how to change them, and the Intel and Snapdragon spec sheets.</summary>
    internal static readonly string[] Sources = ["S1", "S17", "S18", "S19", "S20", "S21", "S22", "S23", "S5"];

    /// <summary>Sources behind each Surface Laptop Ultra card: the device's memory options and the NVIDIA app's splits.</summary>
    internal static readonly string[] TierSources = ["S1", "S17"];

    /// <summary>Windows sees about this much less than the memory the GPU leaves it, measured on the 128 GB Surface Laptop Ultra.</summary>
    internal const double WindowsReservedGb = 1.5;

    internal const string Intro =
        "Surface Laptop Ultra shares one pool of memory between Windows and its NVIDIA RTX GPU, and the NVIDIA app sets the split. " +
        "Each card shows the default split and the most the app gives the GPU, and what this kit loads with each: worked out from the " +
        "model catalog the same way the kit plans the Surface it runs on.";

    internal const string Estimates =
        "Planning estimates from the device kit's catalog: a model needs its file size plus 15% and 0.5 GB to load, plus its KV cache " +
        "(the memory that holds the conversation) for the context window the kit gives it: up to 16K tokens, 4K on an NPU, and less where " +
        "that cache would pass 1 GB. On a Surface Laptop Ultra whose GPU has 8 GB or less for models, such as the 24 GB size at its default " +
        "split, the cache stays near 0.5 GB where the model allows, and is counted again (up to 1 GB more) for the way the CUDA runtime " +
        "grows its memory. Splits for 24 to 64 GB follow a third-party table of " +
        "the NVIDIA app and were not measured on a Surface; both 128 GB splits were measured on a Surface Laptop Ultra. Windows sees about " +
        "1.5 GB less than the memory the GPU leaves it, as measured on the 128 GB Surface Laptop Ultra. Confirm memory options on the exact SKU.";

    internal sealed record HowToStep(string Title, string Detail, string[] Sources);

    internal static readonly HowToStep[] HowTo =
    [
        new("Open the NVIDIA app", "Go to System > Advanced and find Dedicated GPU Memory (GB).", ["S18", "S19"]),
        new("Pick the split", $"The range depends on the memory installed; each card shows the default and the most the app allows. Windows always keeps at least {WindowsKeepsGb:0} GB.", ["S17"]),
        new("Restart", "The new split takes effect after a restart.", ["S17", "S19"]),
        new("Match it to the job", "Keep the default for everyday work. Give the GPU more for model work: bigger models, or several at once.", []),
    ];

    private static IReadOnlyList<UltraTier>? _ultra;
    private static IReadOnlyList<NpuTier>? _npu;

    internal static IReadOnlyList<UltraTier> Ultra => _ultra ??= UltraProfiles.Select(BuildTier).ToList();

    internal static IReadOnlyList<NpuTier> Npu => _npu ??= NpuProfiles.Select(BuildNpu).ToList();

    /// <summary>"16 GB", "14.5 GB": whole numbers without decimals.</summary>
    internal static string Gb(double gb) => Math.Abs(gb - Math.Round(gb)) < 0.05 ? $"{Math.Round(gb):0} GB" : $"{gb:0.0} GB";

    /// <summary>"Qwen2.5-Coder 14B · GPU", or "None" when no model fits.</summary>
    internal static string Where(Placement? p) => p is null ? "None" : $"{p.Title} · {p.Device}";

    /// <summary>What one more 14B-class general model needs on the GPU, KV cache included.</summary>
    internal static double RoomCost()
    {
        var catalog = Dk.Catalog.Default;
        return catalog.Models.TryGetValue(RoomModel, out var spec) && spec.SizeFor("gpu") is { } size
            ? Math.Round(catalog.LoadCost(spec, "gpu", size.Gb), 2, MidpointRounding.AwayFromZero)
            : 0;
    }

    /// <summary>"Phi-4 mini": the smallest model the industry workflows run.</summary>
    internal static string IndustrySmallestTitle =>
        Dk.Catalog.Default.Models.TryGetValue(RoleCatalog.IndustrySmallest, out var spec) ? spec.Title : RoleCatalog.IndustrySmallest;

    /// <summary>The smallest Surface Laptop Ultra memory size from which every size and split runs code generation, or null.</summary>
    internal static int? CodeFromGb
    {
        get
        {
            var coding = Ultra.SkipWhile(t => t.Splits.Any(s => s.Code is null)).ToList();
            return coding.Count > 0 && coding.All(t => t.Splits.All(s => s.Code is not null)) ? coding[0].InstalledGb : null;
        }
    }

    /// <summary>The coder every size gets from <see cref="CodeFromGb"/> up, where the biggest coder doesn't take over: "Qwen2.5-Coder 14B".</summary>
    internal static string? BaseCodeTitle =>
        CodeFromGb is { } from ? Ultra.First(t => t.InstalledGb == from).Default.Code?.Title : null;

    /// <summary>The model a split plans for photo reading ("vision") or voice notes ("speech").</summary>
    internal static Placement? MediaOf(TierSplit s, string role) => MediaOf(s.Vision, s.Speech, role);

    internal static Placement? MediaOf(Placement? vision, Placement? speech, string role) =>
        role == "vision" ? vision : role == "speech" ? speech : null;

    /// <summary>The smallest Surface Laptop Ultra memory size from which every size and split runs photo reading or voice notes (given a
    /// workflow: runs that workflow, with a model it takes), or null. Walks down from the biggest size, since a small size can run them
    /// while the next one up can't.</summary>
    internal static int? MediaFromGb(string role, MediaWorkflow? m = null)
    {
        int? from = null;
        foreach (var t in Ultra.OrderByDescending(t => t.InstalledGb))
        {
            if (t.Splits.Any(s => MediaOf(s, role) is not { } p || (m is not null && !m.Accepts(p.Alias)))) break;
            from = t.InstalledGb;
        }
        return from;
    }

    private static string ShowOn(string role, MediaWorkflow? m) =>
        MediaFromGb(role, m) is { } gb ? $" Show it on a Surface Laptop Ultra with {gb} GB or more." : "";

    /// <summary>Why photo reading or voice notes (or one of their workflows) don't run on a Surface whose plan leaves them out, and where
    /// to show them.</summary>
    internal static string MediaMissing(string role, Placement? industry, MediaWorkflow? m = null) =>
        (industry is null
            ? "Photo reading and voice notes hand what they read and hear to the industry workflows, and those don't run on this Surface."
            : $"{RoleCatalog.Purpose(role)} {(role == "speech" ? "need" : "needs")} more memory than is left next to the other demo models on this Surface.") + ShowOn(role, m);

    /// <summary>Why a photo or voice workflow doesn't run on a Surface with this plan, and where to show it; null where it runs.</summary>
    internal static string? MediaLocked(MediaWorkflow m, Placement? industry, Placement? reader) =>
        industry is null || reader is null ? MediaMissing(m.Role, industry, m)
        : m.Accepts(reader.Alias) ? null
        : m.NeedsReader(reader.Title) + ShowOn(m.Role, m);

    /// <summary>"Qwen3.8 27B", when some split runs the biggest coder.</summary>
    internal static string? FlagshipCodeTitle =>
        Ultra.SelectMany(t => t.Splits).Select(s => s.Code).FirstOrDefault(c => c?.Alias == RoleCatalog.FlagshipCode)?.Title;

    /// <summary>Where the biggest coder runs: "from 64 GB with the NVIDIA app maximum, or at 128 GB by default".</summary>
    internal static string? FlagshipCodeSizes => FirstSizes(s => s.Code?.Alias == RoleCatalog.FlagshipCode);

    /// <summary>The first memory sizes whose split passes: "from 64 GB with the NVIDIA app maximum, or at 128 GB by default", or null.</summary>
    internal static string? FirstSizes(Func<TierSplit, bool> passes)
    {
        var withMax = Ultra.FirstOrDefault(t => t.Maximum is { } m && passes(m));
        var withDefault = Ultra.FirstOrDefault(t => passes(t.Default));
        var ways = new List<string>();
        if (withMax is not null && (withDefault is null || withMax.InstalledGb < withDefault.InstalledGb))
            ways.Add($"from {withMax.InstalledGb} GB with the NVIDIA app maximum");
        if (withDefault is not null) ways.Add($"{(ways.Count > 0 ? "or " : "")}at {withDefault.InstalledGb} GB by default");
        return ways.Count == 0 ? null : string.Join(", ", ways);
    }

    /// <summary>Chip families whose NPU the kit uses: sample id prefix, name in a headline, short name.</summary>
    internal static readonly (string Prefix, string Name, string Short)[] NpuChips =
    [
        ("intel-", "Intel Core Ultra (Series 2 or 3)", "Intel"),
        ("snapdragon-", "Snapdragon X or X2", "Snapdragon"),
    ];

    private static IReadOnlyList<NpuFamily>? _families;

    /// <summary>Each chip family's claim, worked out over every Copilot+ class sample of it (not only the cards), smallest memory first.
    /// A family is left out when its samples don't share one everyday model on the NPU and one workflow model from some size up.</summary>
    internal static IReadOnlyList<NpuFamily> NpuFamilies => _families ??= BuildFamilies().ToList();

    private static IEnumerable<NpuFamily> BuildFamilies()
    {
        foreach (var (prefix, name, shortName) in NpuChips)
        {
            var plans = SimulatedDevices.Profiles
                .Where(s => s.Id.StartsWith(prefix, StringComparison.Ordinal) && !s.Hardware.IsEmulated && s.Hardware.Profile.PcClass == "copilot-plus")
                .Select(s => (Gb: s.Hardware.Profile.Memory.Tier, Plan: RoleCatalog.Expected(s.Hardware.Profile, RoleCatalog.PlanOrder)))
                .OrderBy(x => x.Gb).ToList();
            if (plans.Count == 0 || plans[0].Plan.GetValueOrDefault("draft") is not { Lane: "npu" } everyday) continue;
            if (plans.Any(x => x.Plan.GetValueOrDefault("draft")?.Key != everyday.Key || x.Plan.GetValueOrDefault("npu")?.Key != everyday.Key)) continue;
            var withIndustry = plans.SkipWhile(x => x.Plan.GetValueOrDefault("industry") is null).ToList();
            var industry = withIndustry.Count > 0 ? withIndustry[0].Plan.GetValueOrDefault("industry") : null;
            if (withIndustry.Any(x => x.Plan.GetValueOrDefault("industry")?.Key != industry?.Key)) continue;
            yield return new NpuFamily(name, shortName, plans[0].Gb, everyday, industry, withIndustry.Count > 0 ? withIndustry[0].Gb : 0);
        }
    }

    /// <summary>Where the industry workflows run, for a Surface where they don't: "Surface Laptop Ultra with the NVIDIA app's default
    /// split, or a Surface with ...".</summary>
    internal static string WorkflowsRunOn()
    {
        var parts = new List<string>();
        if (Ultra.All(t => t.Splits.All(s => s.Industry is not null))) parts.Add("Surface Laptop Ultra");
        else if (Ultra.All(t => t.Default.Industry is not null)) parts.Add("Surface Laptop Ultra with the NVIDIA app's default split");
        var chips = NpuFamilies.Where(f => f.Industry is not null).Select(f => $"{f.Name} and {f.IndustryFromGb} GB or more").ToList();
        if (chips.Count > 0) parts.Add("a Surface with " + string.Join(", or with ", chips));
        return parts.Count == 0 ? "a Surface with more memory" : string.Join(", or ", parts);
    }

    /// <summary>Why the industry workflows don't run on a PC whose plan has no model for them (alone: the plan for the workflows only).</summary>
    internal static string WorkflowsMissing(Placement? alone) => alone is null
        ? "No model big enough for the industry workflows fits in this Surface's memory."
        : $"The industry workflows need {IndustrySmallestTitle} or a bigger model, and none fits next to the demo models in this Surface's memory.";

    /// <summary>The plan for a sample profile's split.</summary>
    internal static TierSplit Split(string profileId, bool maximum) =>
        Split((SimulatedDevices.Find(profileId) ?? throw new InvalidOperationException($"No sample profile '{profileId}'.")).Hardware, profileId, maximum);

    /// <summary>The plan for any PC's split, a real one included: the code, drafting, workflow, photo and voice models together, the
    /// workflow model on its own, and the GPU memory the models leave free.</summary>
    internal static TierSplit Split(HardwareInfo hw, string profileId, bool maximum)
    {
        var p = hw.Profile;
        var plan = RoleCatalog.Expected(p, RoleCatalog.AllRoles);
        var alone = RoleCatalog.Expected(p, ["industry"]).GetValueOrDefault("industry");
        var gpuLane = p.Lane("gpu");
        double budget = gpuLane is { Available: true } && RoleCatalog.Pool(gpuLane) == "gpu" ? gpuLane.BudgetGb : 0;
        double held = plan.Values.OfType<Placement>()
            .Where(x => p.Lane(x.Lane) is { } lane && RoleCatalog.Pool(lane) == "gpu")
            .DistinctBy(x => x.Key).Sum(x => x.RequiredGb);
        double room = RoomCost();
        double left = Math.Max(0, budget - held);
        int more = room > 0 ? (int)Math.Floor((left + 1e-9) / room) : 0;
        double vram = p.Gpus.Where(g => g.Vendor == "nvidia").Select(g => g.VramGb).DefaultIfEmpty(0).Max();
        return new TierSplit(profileId, maximum, vram, hw.VisibleGb, budget,
            plan.GetValueOrDefault("code"), plan.GetValueOrDefault("draft"), plan.GetValueOrDefault("industry"), alone,
            plan.GetValueOrDefault("vision"), plan.GetValueOrDefault("speech"), Math.Round(held, 2), more);
    }

    private static UltraTier BuildTier((int Gb, string Default, string? Maximum) t)
    {
        var def = Split(t.Default, false);
        var max = t.Maximum is null ? null : Split(t.Maximum, true);
        bool measured = new[] { t.Default, t.Maximum }.OfType<string>()
            .All(id => Dk.SimulatedProfiles.Find(id)?.Note.StartsWith("Measured", StringComparison.Ordinal) == true);
        string note = (max is null
                ? $"{Gb(def.GpuMemoryGb)} for the GPU is both the default and the most the NVIDIA app allows on {t.Gb} GB."
                : $"The NVIDIA app gives the GPU up to {Gb(max.GpuMemoryGb)} on {t.Gb} GB; Windows keeps at least {WindowsKeepsGb:0} GB.")
            + (measured ? " Both splits measured on a Surface Laptop Ultra." : " From a third-party table of the NVIDIA app; not measured on a Surface.");
        return new UltraTier(t.Gb, def, max, measured, note);
    }

    private static NpuTier BuildNpu(string profileId)
    {
        var sample = SimulatedDevices.Find(profileId) ?? throw new InvalidOperationException($"No sample profile '{profileId}'.");
        var hw = sample.Hardware;
        var plan = RoleCatalog.Expected(hw.Profile, RoleCatalog.AllRoles);
        string[] parts = sample.Title.Replace(" (representative)", "", StringComparison.Ordinal).Split(" · ");
        var npuLane = hw.Profile.Lane("npu");
        return new NpuTier(profileId, parts[0], parts.Length > 1 ? parts[1] : hw.ShortCpu, hw.Profile.Memory.Tier,
            npuLane?.BudgetGb ?? 0, hw.Npus.Select(n => n.RatedTops).FirstOrDefault(r => r is not null),
            hw.Profile.PcClass == "copilot-plus",
            plan.GetValueOrDefault("npu"), plan.GetValueOrDefault("draft"), plan.GetValueOrDefault("industry"),
            RoleCatalog.Expected(hw.Profile, ["industry"]).GetValueOrDefault("industry"),
            plan.GetValueOrDefault("vision"), plan.GetValueOrDefault("speech"));
    }

    private static readonly string[] CountWords = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"];

    internal static string CountWord(int n) => n >= 0 && n < CountWords.Length ? CountWords[n] : $"{n}";

    /// <summary>Where photo reading and voice notes run on a Surface, given where the industry workflows run (they hand their text to
    /// them), and which of their workflows need a model this Surface doesn't load.</summary>
    internal static string MediaLine(Placement? industry, Placement? vision, Placement? speech)
    {
        if (industry is null) return "Photo reading and voice notes feed the industry workflows, so they run where those do.";
        if (vision is null && speech is null) return "Photo reading and voice notes need more memory than is left next to the other models.";
        string photo = vision is null ? "Photo reading needs more memory than is left" : $"Photo reading runs {vision.Title} on the {vision.Device}";
        string voice = speech is null ? "voice notes need more memory than is left" : $"voice notes run {speech.Title} on the {speech.Device}";
        string needs = string.Concat(MediaWorkflows.All
            .Where(m => MediaOf(vision, speech, m.Role) is { } p && !m.Accepts(p.Alias))
            .Select(m => $" {m.Title} needs {m.ReaderTitles}."));
        return $"{photo}; {voice}.{needs}";
    }

    /// <summary>Lines a seller can say, each worked out from the tiers above (nothing typed in by hand).</summary>
    internal static IEnumerable<string> Headlines()
    {
        var tiers = Ultra;
        if (tiers.Count == 0) yield break;

        // Code generation: the memory sizes whose every split runs it (from the smallest such size up), and which coder each gets. The
        // biggest coder has its own line, next.
        if (CodeFromGb is { } codeFrom)
        {
            var coding = tiers.Where(t => t.InstalledGb >= codeFrom && t.Default.Code!.Alias != RoleCatalog.FlagshipCode).ToList();
            var groups = new List<(string Title, int From)>();
            foreach (var t in coding)
                if (groups.Count == 0 || groups[^1].Title != t.Default.Code!.Title) groups.Add((t.Default.Code!.Title, t.InstalledGb));
            string list = string.Join(", ", groups.Select((g, i) => $"{g.Title} {(i == 0 && groups.Count > 1 ? "at" : "from")} {g.From} GB"));
            var without = tiers.Where(t => t.InstalledGb < codeFrom).ToList();
            if (groups.Count > 0)
                yield return without.Count == 0
                    ? $"Every Surface Laptop Ultra memory size runs local code generation on its RTX GPU: {list}."
                    : $"Surface Laptop Ultra runs local code generation on its RTX GPU with {list}. " +
                      $"At {string.Join(" and ", without.Select(t => $"{t.InstalledGb} GB"))}, the GPU gets at most " +
                      $"{string.Join(" and ", without.Select(t => Gb((t.Maximum ?? t.Default).GpuMemoryGb)))}, too little for a code model.";
        }

        // The biggest coder, offered only where it fits next to the biggest workflow and drafting models.
        if (FlagshipCodeSizes is { } codeWays && FlagshipCodeTitle is { } coder)
            yield return $"{coder} takes over code generation next to the industry and drafting models {codeWays}.";

        // The biggest general model next to the code and drafting models: the first sizes that get it, by default and at the maximum.
        string biggest = RoleCatalog.IndustryModels[0];
        string? title = tiers.SelectMany(t => t.Splits).Select(s => s.Industry).FirstOrDefault(i => i?.Alias == biggest)?.Title;
        if (title is not null && FirstSizes(s => s.Industry?.Alias == biggest) is { } ways)
            yield return $"{title} runs the industry workflows next to the code and drafting models {ways}.";

        // Headroom on the biggest split.
        var top = tiers[^1].Maximum ?? tiers[^1].Default;
        if (top.RoomFor14B > 0)
            yield return $"At {tiers[^1].InstalledGb} GB with {Gb(top.GpuMemoryGb)} for the GPU, {Gb(top.GpuLeftGb)} of GPU memory is still free with all " +
                $"{CountWord(top.Models)} demo models loaded: room for about {top.RoomFor14B} more 14B-class models.";

        // Photo reading and voice notes: the sizes from which every split runs all of their workflows, and the models the biggest size
        // gives them.
        var mediaFrom = MediaWorkflows.All.Select(m => MediaFromGb(m.Role, m)).ToList();
        if (mediaFrom.All(f => f is not null)
            && tiers[^1].Splits.Select(s => (s.Vision?.Key, s.Speech?.Key)).Distinct().Count() == 1
            && tiers[^1].Default is { Vision: { } v, Speech: { } sp })
        {
            string chips = v.Lane == "gpu" && sp.Lane == "gpu" && v.Ep == sp.Ep
                ? $"both on the RTX GPU with {v.Ep}"
                : $"on {LoadedModel.OnChip(v.Device, v.Ep)} and {LoadedModel.OnChip(sp.Device, sp.Ep)}";
            yield return $"Photo reading and voice notes run on every Surface Laptop Ultra from {mediaFrom.Max(f => f!.Value)} GB, next to the code, " +
                $"drafting and workflow models. At {tiers[^1].InstalledGb} GB, {v.Title} reads the photos and {sp.Title} transcribes the voice notes, {chips}.";
        }

        // Intel and Snapdragon: the everyday model on the NPU, and where the industry workflows run.
        foreach (var family in NpuFamilies) yield return family.Headline;
    }

    /// <summary>Every customer-facing string on the page, for the self-test's claim checks.</summary>
    internal static IEnumerable<(string Where, string Text)> AllText()
    {
        yield return ("tiers intro", Intro);
        yield return ("tiers estimates", Estimates);
        foreach (string h in Headlines()) yield return ("tiers headline", h);
        foreach (var t in Ultra) yield return ($"tiers {t.InstalledGb} GB note", t.Note);
        foreach (var n in Npu) yield return ($"tiers {n.ProfileId}", n.Runs + " " + n.MediaRuns + " " + n.CopilotLine);
        foreach (var s in HowTo) yield return ($"tiers how-to {s.Title}", s.Title + " " + s.Detail);
    }

    /// <summary>Every source id the page shows, for the self-test's citation checks.</summary>
    internal static IEnumerable<(string Where, string[] Ids)> Citations()
    {
        yield return ("tiers sources", Sources);
        yield return ("tiers Ultra cards", TierSources);
        foreach (var s in HowTo) yield return ($"tiers how-to {s.Title}", s.Sources);
        foreach (var (id, ids) in NpuSources) yield return ($"tiers {id}", ids);
    }
}
