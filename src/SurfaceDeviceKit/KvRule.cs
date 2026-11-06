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
}

/// <summary>
/// The context window the kit gives a model, and the memory its KV cache then takes. ONNX Runtime GenAI builds that share the past and
/// present buffers reserve the cache for the whole window up front, so a 128K window can take more memory than the weights. The kit gives
/// a model at most <see cref="KvCacheSection.MaxWindow"/> tokens (<see cref="KvCacheSection.NpuWindow"/> on an NPU), then halves that while
/// the cache would take more than <see cref="KvCacheSection.TargetGb"/>, but never below <see cref="KvCacheSection.MinWindow"/> (or the
/// model's own window when that is smaller). One rule for the planners and the runtime, so what loads matches what was planned.
/// </summary>
public static class KvRule
{
    public static int BytesPerValue(KvCacheSection rule, string laneId) => laneId == "cpu" ? rule.CpuBytes : rule.AcceleratorBytes;

    /// <summary>Keys and values for every layer and KV head, for one token.</summary>
    public static long BytesPerToken(int layers, int kvHeads, int headSize, int bytesPerValue) => 2L * layers * kvHeads * headSize * bytesPerValue;

    public static long Window(KvCacheSection rule, long nativeWindow, long bytesPerToken, bool npu)
    {
        long window = Math.Min(nativeWindow, rule.MaxWindow);
        if (npu) window = Math.Min(window, rule.NpuWindow);
        while (window > rule.MinWindow && Gb(window, bytesPerToken) > rule.TargetGb) window = Math.Max(rule.MinWindow, window / 2);
        return window;
    }

    /// <summary>Gigabytes (GiB, like every size in the kit) the cache takes for a window.</summary>
    public static double Gb(long window, long bytesPerToken) => window * (double)bytesPerToken / (1024.0 * 1024 * 1024);
}
