using Dk = SurfaceDeviceKit;

namespace SalesKit.Ai;

/// <summary>Where one demo role's model is expected to run on a device, worked out from the device kit's catalog before anything loads.</summary>
internal sealed record Placement(
    string Role, string Alias, string Title, string Class, double ParamsB, string Lane, string Device, string Ep, double RequiredGb, bool SizeEstimated)
{
    internal string Key => MemoryLedger.Key(Alias, Lane);

    internal string Summary => $"{Title} on {LoadedModel.OnChip(Device, Ep)}";

    internal JsonObject Describe() => new()
    {
        ["role"] = Role, ["alias"] = Alias, ["title"] = Title, ["class"] = Class, ["paramsB"] = ParamsB, ["lane"] = Lane,
        ["device"] = Device, ["ep"] = Ep, ["requiredGb"] = Math.Round(RequiredGb, 2), ["sizeEstimated"] = SizeEstimated,
    };
}

/// <summary>Memory the demo models hold while they are loaded together. Dedicated video memory is one pool; the NPU, integrated
/// GPU and CPU all draw on system memory, so they share the other. A model two roles share is held once.</summary>
internal sealed class MemoryLedger
{
    private readonly Dictionary<string, (string Pool, double Gb)> _holds = new(StringComparer.OrdinalIgnoreCase);

    internal static string Key(string alias, string lane) => $"{alias}@{lane}";

    internal IReadOnlyDictionary<string, (string Pool, double Gb)> Holds => _holds;

    internal void Hold(string key, Dk.LaneInfo lane, double gb) => _holds.TryAdd(key, (RoleCatalog.Pool(lane), gb));

    internal bool Holding(string key) => _holds.ContainsKey(key);

    internal double Used(string pool) => _holds.Values.Where(h => h.Pool == pool).Sum(h => h.Gb);

    internal bool Fits(string key, Dk.LaneInfo lane, double gb) => Holding(key) || Used(RoleCatalog.Pool(lane)) + gb <= lane.BudgetGb + 1e-9;
}

/// <summary>
/// Which model each demo role tries on which lane, best first. The NPU demo stays on the NPU, code generation stays on an NVIDIA GPU,
/// and everyday drafting takes the device's preferred lane (the NPU first on Copilot+ PCs). Roles are planned together so the models
/// a device loads at once fit in its memory: the NPU demo first, then code, then drafting (which reuses a model already placed), then
/// the industry workflows, which take the biggest general model left room for on an NVIDIA GPU and otherwise Phi-4-mini, shared with
/// drafting where drafting runs it. Where Phi-4-mini doesn't fit, they are greyed. Each model counts its weights, runtime overhead and
/// its KV cache at the context window the kit gives it on that lane (see <see cref="Dk.KvRule"/>).
/// </summary>
internal static class RoleCatalog
{
    internal static readonly string[] PlanOrder = ["npu", "code", "draft", "industry"];

    /// <summary>General models for the industry workflows on an NVIDIA GPU, biggest first.</summary>
    internal static readonly string[] IndustryModels = ["gpt-oss-20b", "qwen2.5-14b", "qwen2.5-7b"];

    /// <summary>The smallest model the industry workflows run, on any lane. The smaller drafting models left key details out in live
    /// tests, even on a second try: Phi-3.5-mini in 2 of the 8 workflows, Qwen2.5 0.5B in all 8.</summary>
    internal const string IndustrySmallest = "phi-4-mini";

    /// <summary>Models that failed the industry workflows in live tests; the self-test checks no ladder offers them.</summary>
    internal static readonly string[] FailedIndustry = ["phi-3.5-mini", "qwen2.5-0.5b"];

    internal static readonly string[] NpuModels = ["phi-4-mini", "phi-3.5-mini", "qwen2.5-1.5b", "qwen2.5-0.5b"];

    internal static readonly string[] CodeModels = [FlagshipCode, "qwen2.5-coder-14b", "qwen2.5-coder-7b"];

    /// <summary>The biggest code model (a CUDA-only build). It is offered only on a GPU with room for it next to the biggest workflow
    /// model and the first drafting model, so it never pushes those down their ladders.</summary>
    internal const string FlagshipCode = "qwen3.8-27b";

    /// <summary>GPU memory the flagship code model needs with the biggest workflow model and the first drafting model beside it.</summary>
    internal static double FlagshipNeedGb(string laneId, Dk.Catalog? catalog = null)
    {
        catalog ??= Dk.Catalog.Default;
        double total = 0;
        foreach (string alias in new[] { FlagshipCode, IndustryModels[0], DraftModels[0] })
        {
            if (!catalog.Models.TryGetValue(alias, out var spec) || spec.SizeFor(laneId) is not { } size) return double.PositiveInfinity;
            total += Math.Round(catalog.LoadCost(spec, laneId, size.Gb), 2, MidpointRounding.AwayFromZero);
        }
        return total;
    }

    internal static readonly string[] DraftModels = ["phi-4-mini", "phi-3.5-mini", "qwen2.5-1.5b"];

    /// <summary>The last resort for drafting on any lane: small enough for an 8 GB PC.</summary>
    internal const string DraftFallback = "qwen2.5-0.5b";

    internal static string Purpose(string role) => role switch
    {
        "draft" => "Everyday drafting",
        "npu" => "NPU demo",
        "code" => "Code generation",
        "industry" => "Industry workflows",
        _ => role,
    };

    /// <summary>"the NPU demo", "everyday drafting", "code generation": a role's purpose mid-sentence, keeping acronyms.</summary>
    internal static string PurposeMidSentence(string role)
    {
        string purpose = Purpose(role);
        return purpose.Length > 1 && char.IsUpper(purpose[1]) ? "the " + purpose : char.ToLowerInvariant(purpose[0]) + purpose[1..];
    }

    internal static string Pool(Dk.LaneInfo lane) => lane.Kind is "gpu-discrete" or "gpu-unified" ? "gpu" : "system";

    /// <summary>An NVIDIA GPU with its own (or unified) memory: the only lane the code demo uses. Shape only; the lane may be unavailable.</summary>
    internal static bool IsCodeLane(Dk.LaneInfo lane) =>
        lane.Id == "gpu" && lane.Vendor == "nvidia" && lane.Kind is "gpu-discrete" or "gpu-unified";

    /// <summary>(model, lane) pairs a role tries, best first, over available lanes. A forced lane (testing) replaces the role's own lanes.
    /// Models above a lane's class cap are left out.</summary>
    internal static IEnumerable<(string Alias, string Lane)> Ladder(string role, Dk.DeviceProfile profile, string? forcedLane = null, Dk.Catalog? catalog = null)
    {
        catalog ??= Dk.Catalog.Default;
        var lanes = profile.Lanes.Where(l => l.Available && (forcedLane is null || l.Id == forcedLane)).ToList();
        IEnumerable<(string Alias, Dk.LaneInfo Lane)> pairs = role switch
        {
            "npu" => from lane in lanes.Where(l => forcedLane is not null || l.Id == "npu") from alias in NpuModels select (alias, lane),
            "code" => from lane in lanes.Where(l => forcedLane is not null || IsCodeLane(l))
                      from alias in CodeModels
                      where alias != FlagshipCode || lane.BudgetGb + 1e-9 >= FlagshipNeedGb(lane.Id, catalog)
                      select (alias, lane),
            "draft" => (from lane in lanes from alias in DraftModels select (alias, lane)).Concat(from lane in lanes select (DraftFallback, lane)),
            // Planned after drafting, so where drafting runs Phi-4-mini, the workflows share it.
            "industry" => (from lane in lanes.Where(l => forcedLane is not null || IsCodeLane(l)) from alias in IndustryModels select (alias, lane))
                .Concat(from lane in lanes select (IndustrySmallest, lane)),
            _ => [],
        };
        foreach (var (alias, lane) in pairs)
            if (catalog.Models.TryGetValue(alias, out var spec) && catalog.ModelClasses.Rank(spec.Class) <= catalog.ModelClasses.Rank(lane.ClassCap))
                yield return (alias, lane.Id);
    }

    /// <summary>The joint plan from the catalog alone (no runtime): what each role should get on this device. The live engine follows the
    /// same ladder and ledger with real file sizes, and can fall further when a build is missing or fails to start.</summary>
    internal static Dictionary<string, Placement?> Expected(Dk.DeviceProfile profile, IEnumerable<string> roles, string? forcedLane = null)
    {
        var catalog = Dk.Catalog.Default;
        var wanted = roles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ledger = new MemoryLedger();
        var result = new Dictionary<string, Placement?>(StringComparer.OrdinalIgnoreCase);
        foreach (string role in PlanOrder.Where(wanted.Contains))
        {
            Placement? chosen = null;
            foreach (var (alias, laneId) in Ladder(role, profile, forcedLane, catalog))
            {
                var lane = profile.Lane(laneId)!;
                var spec = catalog.Models[alias];
                // The live engine finds a missing build in the live catalog; the catalog alone needs the list.
                if (!spec.HasBuildOn(laneId, lane.Vendor)) continue;
                if (spec.SizeFor(laneId) is not { } size) continue;
                double required = Math.Round(catalog.LoadCost(spec, laneId, size.Gb), 2, MidpointRounding.AwayFromZero);
                string key = MemoryLedger.Key(alias, laneId);
                if (required > lane.BudgetGb + 1e-9 || !ledger.Fits(key, lane, required)) continue;
                ledger.Hold(key, lane, required);
                chosen = new Placement(role, alias, spec.Title, spec.Class, spec.Params, laneId, DeviceOf(laneId, catalog),
                    EpLabel(lane.Eps.FirstOrDefault()), required, size.Estimated);
                break;
            }
            result[role] = chosen;
        }
        return result;
    }

    internal static string DeviceOf(string laneId, Dk.Catalog? catalog = null) =>
        (catalog ?? Dk.Catalog.Default).Lanes.TryGetValue(laneId, out var spec) ? spec.DeviceType.ToUpperInvariant() : laneId.ToUpperInvariant();

    internal static string EpLabel(string? ep) => (ep ?? "").ToLowerInvariant() switch
    {
        "cuda" => "CUDA",
        "nvtensorrtrtx" => "TensorRT for RTX",
        "qnn" => "QNN",
        "openvino" => "OpenVINO",
        "vitisai" => "Vitis AI",
        "webgpu" => "WebGPU",
        "dml" => "DirectML",
        "cpu" => "CPU",
        "" => "unknown",
        var other => other,
    };
}
