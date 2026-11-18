namespace SurfaceDeviceKit;

/// <summary>What a model's KV cache holds per token, from its Hugging Face config or its build's genai_config.json.</summary>
public sealed class KvShape
{
    /// <summary>Layers that keep a cache as long as the window. Models that mix in sliding-window or linear-attention layers say in the catalog how they were counted.</summary>
    public int Layers { get; set; }
    public int KvHeads { get; set; }
    public int HeadSize { get; set; }
    /// <summary>The model's own context window in tokens.</summary>
    public long Window { get; set; }
}

/// <summary>The catalog's context window rule (see <see cref="KvRule"/>).</summary>
public sealed class KvCacheSection
{
    public string Note { get; set; } = "";
    public long MaxWindow { get; set; } = 16384;
    public long NpuWindow { get; set; } = 4096;
    public long MinWindow { get; set; } = 4096;
    public double TargetGb { get; set; } = 1.0;
    /// <summary>Bytes per cached value on the CPU lane: the CPU builds keep the cache in 32-bit floats.</summary>
    public int CpuBytes { get; set; } = 4;
    /// <summary>Bytes per cached value on a GPU or NPU (16-bit floats).</summary>
    public int AcceleratorBytes { get; set; } = 2;
    /// <summary>Small GPU lanes, where the KV cache gets a smaller target and counts with the allocator's growth past it. None when absent.</summary>
    public TightLaneSection? Tight { get; set; }
    /// <summary>CUDA builds the runtime loads with leaner memory settings. None when absent.</summary>
    public LeanCudaSection? LeanCuda { get; set; }
}

/// <summary>
/// A GPU lane of a listed vendor and kind with at most <see cref="MaxBudgetGb"/> for models (for example a 24 GB Surface Laptop Ultra with
/// its default GPU memory split). On CUDA, ONNX Runtime GenAI keeps the KV cache in a device memory arena that grows in doubling steps of
/// up to <see cref="ArenaStepGb"/>, so the arena can hold up to twice the cache. On these lanes the kit halves the window while the cache
/// would take more than <see cref="TargetGb"/> (never below the minimum window) and counts the cache plus that growth.
/// </summary>
public sealed class TightLaneSection
{
    public string Note { get; set; } = "";
    public List<string> Vendors { get; set; } = [];
    /// <summary>Lane kinds the rule covers ("gpu-unified"); every kind when empty.</summary>
    public List<string> Kinds { get; set; } = [];
    public double MaxBudgetGb { get; set; }
    public double TargetGb { get; set; } = 0.5;
    public double ArenaStepGb { get; set; } = 1.0;
}

/// <summary>
/// CUDA builds the kit loads with leaner memory settings: <see cref="ProviderOptions"/> go into the decoder's CUDA provider options and,
/// for <see cref="ChunkModels"/>, <see cref="ChunkSize"/> into search.chunk_size, for one load, where the build does not set them itself.
/// Only the listed models, on the listed process architectures, and never a build that uses CUDA graphs or a paged KV engine.
/// </summary>
public sealed class LeanCudaSection
{
    public string Note { get; set; } = "";
    public List<string> Models { get; set; } = [];
    public List<string> Architectures { get; set; } = [];
    public Dictionary<string, string> ProviderOptions { get; set; } = [];
    public List<string> ChunkModels { get; set; } = [];
    public int ChunkSize { get; set; }
}

/// <summary>The lean CUDA settings for one load (see <see cref="LeanCudaSection"/>); <see cref="ChunkSize"/> 0 leaves prefill unchunked.</summary>
public sealed record LeanLoad(IReadOnlyDictionary<string, string> ProviderOptions, int ChunkSize);

/// <summary>
/// The context window the kit gives a model, and the memory its KV cache then takes. ONNX Runtime GenAI builds that share the past and
/// present buffers reserve the cache for the whole window up front, so a 128K window can take more memory than the weights. The kit gives
/// a model at most <see cref="KvCacheSection.MaxWindow"/> tokens (<see cref="KvCacheSection.NpuWindow"/> on an NPU), then halves that while
/// the cache would take more than <see cref="KvCacheSection.TargetGb"/>, but never below <see cref="KvCacheSection.MinWindow"/> (or the
/// model's own window when that is smaller). A tight GPU lane (<see cref="TightLaneSection"/>) uses a smaller target and also counts the
/// allocator's growth past the cache. One rule for the planners and the runtime, so what loads matches what was planned.
/// </summary>
public static class KvRule
{
    public static int BytesPerValue(KvCacheSection rule, string laneId) => laneId == "cpu" ? rule.CpuBytes : rule.AcceleratorBytes;

    /// <summary>Keys and values for every layer and KV head, for one token.</summary>
    public static long BytesPerToken(int layers, int kvHeads, int headSize, int bytesPerValue) => 2L * layers * kvHeads * headSize * bytesPerValue;

    public static long Window(KvCacheSection rule, long nativeWindow, long bytesPerToken, bool npu, bool tight = false)
    {
        long window = Math.Min(nativeWindow, rule.MaxWindow);
        if (npu) window = Math.Min(window, rule.NpuWindow);
        double target = tight && rule.Tight is { } t ? Math.Min(rule.TargetGb, t.TargetGb) : rule.TargetGb;
        while (window > rule.MinWindow && Gb(window, bytesPerToken) > target) window = Math.Max(rule.MinWindow, window / 2);
        return window;
    }

    /// <summary>True for an available GPU lane of a vendor and kind <see cref="KvCacheSection.Tight"/> lists, with no more than its budget.</summary>
    public static bool IsTight(KvCacheSection rule, LaneInfo? lane) =>
        rule.Tight is { } t && lane is { Id: "gpu", Available: true } && t.Vendors.Contains(lane.Vendor, StringComparer.OrdinalIgnoreCase)
        && (t.Kinds.Count == 0 || t.Kinds.Contains(lane.Kind, StringComparer.OrdinalIgnoreCase))
        && lane.BudgetGb <= t.MaxBudgetGb + 1e-9;

    /// <summary>GiB a lane counts for a KV cache: the cache, plus on a tight lane the arena's growth past it (the cache again, up to one step).</summary>
    public static double HeldGb(KvCacheSection rule, double kvGb, bool tight) =>
        tight && rule.Tight is { } t ? kvGb + Math.Min(kvGb, t.ArenaStepGb) : kvGb;

    /// <summary>The lean CUDA settings for one load, or null: only for a model <see cref="KvCacheSection.LeanCuda"/> lists, loading with the
    /// CUDA execution provider on the GPU lane, in a process architecture it lists ("arm64", "x64").</summary>
    public static LeanLoad? Lean(KvCacheSection rule, string alias, string laneId, string ep, string architecture)
    {
        if (rule.LeanCuda is not { } lean || laneId != "gpu" || !string.Equals(ep, "cuda", StringComparison.OrdinalIgnoreCase)) return null;
        if (!lean.Models.Contains(alias, StringComparer.OrdinalIgnoreCase)
            || !lean.Architectures.Contains(architecture, StringComparer.OrdinalIgnoreCase)) return null;
        if (lean.ProviderOptions.Count == 0 && lean.ChunkSize <= 0) return null;
        return new LeanLoad(lean.ProviderOptions, lean.ChunkModels.Contains(alias, StringComparer.OrdinalIgnoreCase) ? Math.Max(0, lean.ChunkSize) : 0);
    }

    /// <summary>Gigabytes (GiB, like every size in the kit) the cache takes for a window.</summary>
    public static double Gb(long window, long bytesPerToken) => window * (double)bytesPerToken / (1024.0 * 1024 * 1024);
}
