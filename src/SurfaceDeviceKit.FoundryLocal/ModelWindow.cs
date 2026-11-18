using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AI.Foundry.Local;

namespace SurfaceDeviceKit.FoundryLocal;

/// <summary>
/// The context window of a model that is on this PC. Foundry Local's catalog often leaves it blank, but every build ships a
/// <c>genai_config.json</c> that states it, so a cached build can be asked directly. A caller that knows the window can size its
/// prompts to it instead of assuming the smallest.
/// </summary>
public static class ModelWindow
{
    private const string ConfigFile = "genai_config.json";
    /// <summary>Suffix of the copy of a build's own genai_config.json kept while the kit has the window capped.</summary>
    public const string OriginalSuffix = ".original";
    private static readonly JsonDocumentOptions JsonOptions = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
    private static readonly Regex MaxLength = new("(\"max_length\"\\s*:\\s*)\\d+", RegexOptions.CultureInvariant);
    private static readonly Regex ContextLength = new("(\"context_length\"\\s*:\\s*)\\d+", RegexOptions.CultureInvariant);
    private static readonly JsonSerializerOptions PagedWriteOptions = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The window of a cached build, or null when the build is not on this PC or states none.</summary>
    internal static async Task<long?> ReadAsync(IModel variant, CancellationToken ct)
    {
        try
        {
            string folder = await variant.GetPathAsync(ct).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(folder) ? null : FromFolder(folder);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return null; }
    }

    /// <summary>Reads the window from the folder a build was unpacked to (or one folder below it).</summary>
    public static long? FromFolder(string folder)
    {
        if (!Directory.Exists(folder)) return null;
        string direct = Path.Combine(folder, ConfigFile);
        if (File.Exists(direct)) return FromConfig(direct);
        foreach (string child in Directory.EnumerateDirectories(folder))
        {
            string nested = Path.Combine(child, ConfigFile);
            if (File.Exists(nested) && FromConfig(nested) is { } window) return window;
        }
        return null;
    }

    /// <summary>Reads <c>model.context_length</c>, else <c>search.max_length</c>, from one genai_config.json (from the build's own copy while the
    /// kit has the window capped). A value that is not a positive number is ignored.</summary>
    public static long? FromConfig(string path)
    {
        try
        {
            string source = File.Exists(path + OriginalSuffix) ? path + OriginalSuffix : path;
            using var document = JsonDocument.Parse(File.ReadAllText(source), JsonOptions);
            var root = document.RootElement;
            return Positive(root, "model", "context_length") ?? Positive(root, "search", "max_length");
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>The genai_config.json of a build folder (or one folder below it), or null.</summary>
    public static string? ConfigPath(string folder)
    {
        if (!Directory.Exists(folder)) return null;
        string direct = Path.Combine(folder, ConfigFile);
        if (File.Exists(direct)) return direct;
        return Directory.EnumerateDirectories(folder).Select(child => Path.Combine(child, ConfigFile)).FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// The window <see cref="KvRule"/> gives the build this genai_config.json describes on a lane, or null when the build keeps it as
    /// shipped: it does not reserve a window-long KV cache (no shared past/present buffer and no paged KV engine), it does not state its
    /// shape, or it already asks for no more than the rule allows. A build with a paged KV engine (<c>engine.dynamic_batching</c>) reserves
    /// num_blocks × block_size tokens of cache, and its runtime profiles switch to bigger pools by device memory, so its plan also gives the
    /// block count that holds the window. Only layers that keep a window-long cache count: a build that lists state groups keeps a
    /// fixed-size state in its other (linear-attention) layers. On a tight GPU lane (<see cref="KvRule.IsTight"/>) the rule's smaller target applies.
    /// </summary>
    public static WindowPlan? PlanCap(string json, KvCacheSection rule, string laneId, bool tight = false)
    {
        if (laneId == "npu") return null;
        using var document = JsonDocument.Parse(json, JsonOptions);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;
        var paged = PagedEngine(root);
        bool shared = root.TryGetProperty("search", out var search) && search.ValueKind == JsonValueKind.Object
            && search.TryGetProperty("past_present_share_buffer", out var share) && share.ValueKind == JsonValueKind.True;
        if (!shared && paged is null) return null;
        long? max = Positive(root, "search", "max_length");
        long? own = Positive(root, "model", "context_length") ?? max;
        if (max is null || own is null) return null;
        if (!(root.TryGetProperty("model", out var model) && model.ValueKind == JsonValueKind.Object
              && model.TryGetProperty("decoder", out var decoder) && decoder.ValueKind == JsonValueKind.Object)) return null;
        long? layers = CachedLayers(decoder), kvHeads = Positive(decoder, "num_key_value_heads");
        long? heads = Positive(decoder, "num_attention_heads"), hidden = Positive(decoder, "hidden_size");
        long? headSize = Positive(decoder, "head_size") ?? (hidden is { } h && heads is { } n ? (long?)(h / n) : null);
        if (layers is null || kvHeads is null || headSize is not > 0) return null;
        long perToken = KvRule.BytesPerToken((int)layers.Value, (int)kvHeads.Value, (int)headSize.Value, KvRule.BytesPerValue(rule, laneId));
        long window = KvRule.Window(rule, own.Value, perToken, npu: false, tight);
        if (paged is { } engine)
        {
            window = Math.Min(window, max.Value);
            if (window >= max.Value && engine.Pools.All(pool => pool.Blocks <= BlocksFor(window, pool.BlockSize))) return null;
            long blocks = BlocksFor(window, engine.BlockSize);
            return new WindowPlan(window, max.Value, KvRule.Gb(blocks * engine.BlockSize, perToken),
                KvRule.Gb(engine.Pools.Max(pool => pool.Blocks * pool.BlockSize), perToken), blocks);
        }
        return window >= max.Value ? null : new WindowPlan(window, max.Value, KvRule.Gb(window, perToken), KvRule.Gb(max.Value, perToken));
    }

    private sealed record Pool(long Blocks, long BlockSize);
    private sealed record Paged(long BlockSize, IReadOnlyList<Pool> Pools);

    /// <summary>A build's paged KV engine: its own block pool and the pools its runtime profiles switch to. Null for other builds.</summary>
    private static Paged? PagedEngine(JsonElement root)
    {
        if (!(root.TryGetProperty("engine", out var engine) && engine.ValueKind == JsonValueKind.Object
              && engine.TryGetProperty("dynamic_batching", out var batching) && batching.ValueKind == JsonValueKind.Object)) return null;
        if (Positive(batching, "block_size") is not { } blockSize || Positive(batching, "num_blocks") is not { } blocks) return null;
        var pools = new List<Pool> { new(blocks, blockSize) };
        if (root.TryGetProperty("runtime_profiles", out var profiles) && profiles.ValueKind == JsonValueKind.Array)
            foreach (var profile in profiles.EnumerateArray())
                if (Child(Child(Child(profile, "overlay"), "engine"), "dynamic_batching") is { } pool && Positive(pool, "num_blocks") is { } count)
                    pools.Add(new(count, Positive(pool, "block_size") ?? blockSize));
        return new Paged(blockSize, pools);

        static JsonElement? Child(JsonElement? parent, string key) =>
            parent is { ValueKind: JsonValueKind.Object } p && p.TryGetProperty(key, out var child) && child.ValueKind == JsonValueKind.Object ? child : null;
    }

    /// <summary>Layers that keep a window-long KV cache: the paged_kv state group's layers when the build lists state groups, else every layer.</summary>
    private static long? CachedLayers(JsonElement decoder)
    {
        if (!(decoder.TryGetProperty("state_groups", out var groups) && groups.ValueKind == JsonValueKind.Array)) return Positive(decoder, "num_hidden_layers");
        var layers = new HashSet<long>();
        foreach (var group in groups.EnumerateArray())
            if (group.ValueKind == JsonValueKind.Object && group.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String
                && kind.GetString() == "paged_kv" && group.TryGetProperty("layer_ids", out var ids) && ids.ValueKind == JsonValueKind.Array)
                foreach (var id in ids.EnumerateArray())
                    if (id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out long layer)) layers.Add(layer);
        // Groups the kit does not recognise count every layer: a smaller window than needed, never a bigger cache than planned.
        return layers.Count > 0 ? layers.Count : Positive(decoder, "num_hidden_layers");
    }

    private static long BlocksFor(long window, long blockSize) => (window + blockSize - 1) / blockSize;

    /// <summary>Writes a paged build's window and the block count that holds it: search.max_length, model.context_length, and num_blocks
    /// in the engine and every runtime profile that sets one. Everything else stays as the build ships it.</summary>
    private static string? WritePaged(string text, long window)
    {
        if (JsonNode.Parse(text, documentOptions: JsonOptions) is not JsonObject root || root["search"] is not JsonObject search) return null;
        search["max_length"] = window;
        if (root["model"] is JsonObject model && model["context_length"] is JsonValue) model["context_length"] = window;
        var pools = new List<JsonObject>();
        if (Obj(Obj(root, "engine"), "dynamic_batching") is { } engine) pools.Add(engine);
        if (root["runtime_profiles"] is JsonArray profiles)
            pools.AddRange(profiles.Select(profile => Obj(Obj(Obj(profile, "overlay"), "engine"), "dynamic_batching")).OfType<JsonObject>());
        if (pools.Count == 0 || !TryLong(pools[0]["block_size"], out long baseBlockSize)) return null;
        foreach (var pool in pools.Where(pool => pool["num_blocks"] is JsonValue))
            pool["num_blocks"] = BlocksFor(window, TryLong(pool["block_size"], out long size) ? size : baseBlockSize);
        return root.ToJsonString(PagedWriteOptions);

        static JsonObject? Obj(JsonNode? parent, string key) => parent is JsonObject o && o[key] is JsonObject child ? child : null;
        static bool TryLong(JsonNode? node, out long value)
        {
            value = 0;
            return node is JsonValue v && v.TryGetValue(out value) && value > 0;
        }
    }

    /// <summary>
    /// Writes the window <see cref="PlanCap"/> gives a build into its genai_config.json, for one load: ONNX Runtime GenAI reads the file
    /// when the model loads and reserves the KV cache for that many tokens. With <paramref name="lean"/> on the GPU lane it also writes the
    /// lean CUDA settings (see <see cref="WriteLean"/>). The build's own file is kept next to it as genai_config.json.original until
    /// <see cref="Restore"/> puts it back. NPU builds are never touched: they are compiled for fixed shapes. Returns null, with the build
    /// as it shipped, when there is nothing to change or the file is not understood.
    /// </summary>
    public static WindowCap? Cap(string folder, KvCacheSection rule, string laneId, bool tight = false, LeanLoad? lean = null)
    {
        if (laneId == "npu" || ConfigPath(folder) is not { } config) return null;
        string original = config + OriginalSuffix;
        string text = File.ReadAllText(File.Exists(original) ? original : config);
        var plan = PlanCap(text, rule, laneId, tight);

        string capped = text;
        if (plan is { Blocks: not null })
        {
            if (WritePaged(text, plan.Window) is not { } paged)
            {
                Restore(config);
                return null;
            }
            capped = paged;
        }
        else if (plan is not null)
        {
            capped = MaxLength.Replace(text, m => m.Groups[1].Value + plan.Window.ToString(System.Globalization.CultureInfo.InvariantCulture), 1);
            capped = ContextLength.Replace(capped, m => m.Groups[1].Value + plan.Window.ToString(System.Globalization.CultureInfo.InvariantCulture), 1);
        }

        IReadOnlyList<string> applied = [];
        if (lean is not null && laneId == "gpu" && WriteLean(capped, lean) is { } leaned)
            (capped, applied) = leaned;
        if (plan is null && applied.Count == 0)
        {
            Restore(config);
            return null;
        }

        using (var check = JsonDocument.Parse(capped, JsonOptions))
        {
            var root = check.RootElement;
            bool ok = (plan is null || (Positive(root, "search", "max_length") == plan.Window
                    && (!HasNumber(root, "model", "context_length") || Positive(root, "model", "context_length") == plan.Window)))
                && PlanCap(capped, rule, laneId, tight) is null
                && (applied.Count == 0 || WriteLean(capped, lean!) is null);
            if (!ok)
            {
                Restore(config);
                return null;
            }
        }

        if (!File.Exists(original)) File.Copy(config, original);
        string temp = config + ".kit-tmp";
        File.WriteAllText(temp, capped, new UTF8Encoding(false));
        File.Move(temp, config, overwrite: true);
        return new WindowCap(config, plan, applied);
    }

    /// <summary>
    /// Adds lean CUDA settings to a build's genai_config.json text: the provider options to the decoder's CUDA provider options and the
    /// chunk size as search.chunk_size (prefill in chunks of that many tokens), each only where the build does not set it. Null, with
    /// nothing to write, for a build without CUDA provider options on its decoder, with a paged KV engine or with CUDA graphs on, or when
    /// the build already sets everything. Applied settings come back as "key=value".
    /// </summary>
    private static (string Text, IReadOnlyList<string> Applied)? WriteLean(string text, LeanLoad lean)
    {
        if (JsonNode.Parse(text, documentOptions: JsonOptions) is not JsonObject root) return null;
        if (Obj(root, "engine") is { } engine && engine["dynamic_batching"] is not null) return null;
        if (Obj(Obj(Obj(root, "model"), "decoder"), "session_options")?["provider_options"] is not JsonArray providers) return null;
        if (providers.OfType<JsonObject>().Select(entry => Obj(entry, "cuda")).OfType<JsonObject>().FirstOrDefault() is not { } cuda) return null;
        if (On(cuda["enable_cuda_graph"])) return null;

        var applied = new List<string>();
        foreach (var (key, value) in lean.ProviderOptions.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            if (!cuda.ContainsKey(key))
            {
                cuda[key] = value;
                applied.Add($"{key}={value}");
            }
        if (lean.ChunkSize > 0 && Obj(root, "search") is { } search && !search.ContainsKey("chunk_size"))
        {
            search["chunk_size"] = lean.ChunkSize;
            applied.Add($"chunk_size={lean.ChunkSize}");
        }
        return applied.Count == 0 ? null : (root.ToJsonString(PagedWriteOptions), applied);

        static JsonObject? Obj(JsonNode? parent, string key) => parent is JsonObject o && o[key] is JsonObject child ? child : null;
        static bool On(JsonNode? node) => node is JsonValue value
            && (value.TryGetValue(out string? word) ? word is "1" || string.Equals(word, "true", StringComparison.OrdinalIgnoreCase)
                : value.TryGetValue(out bool flag) ? flag
                : value.TryGetValue(out long number) && number != 0);
    }

    /// <summary>
    /// Gives a speech build its whole decoder window for one load when its genai_config.json asks for less. Whisper large-v3 turbo's CUDA
    /// build ships search.max_length 20 where its decoder holds model.context_length 448 tokens, so each 30-second part would end after
    /// about 16 words, and Foundry Local's audio requests don't change the length. Like <see cref="Cap"/>, it keeps the build's own file
    /// as genai_config.json.original until <see cref="Restore"/> puts it back. Returns null, with the build as it shipped, when the build
    /// already allows its whole window or the file is not understood.
    /// </summary>
    public static WindowCap? OpenSpeechWindow(string folder)
    {
        if (ConfigPath(folder) is not { } config) return null;
        string original = config + OriginalSuffix;
        string text = File.ReadAllText(File.Exists(original) ? original : config);
        long? length, window;
        using (var document = JsonDocument.Parse(text, JsonOptions))
        {
            length = Positive(document.RootElement, "search", "max_length");
            window = Positive(document.RootElement, "model", "context_length");
        }
        if (length is not { } shipped || window is not { } whole || shipped >= whole)
        {
            Restore(config);
            return null;
        }

        string opened = MaxLength.Replace(text, m => m.Groups[1].Value + whole.ToString(System.Globalization.CultureInfo.InvariantCulture), 1);
        using (var check = JsonDocument.Parse(opened, JsonOptions))
            if (Positive(check.RootElement, "search", "max_length") != whole || Positive(check.RootElement, "model", "context_length") != whole)
            {
                Restore(config);
                return null;
            }

        if (!File.Exists(original)) File.Copy(config, original);
        string temp = config + ".kit-tmp";
        File.WriteAllText(temp, opened, new UTF8Encoding(false));
        File.Move(temp, config, overwrite: true);
        return new WindowCap(config, new WindowPlan(whole, shipped, 0, 0));
    }

    /// <summary>Puts a build's own genai_config.json back if the kit capped its window. True when a file was put back.</summary>
    public static bool Restore(string config)
    {
        string original = config + OriginalSuffix;
        if (!File.Exists(original)) return false;
        File.Copy(original, config, overwrite: true);
        File.Delete(original);
        return true;
    }

    /// <summary>Puts back every genai_config.json the kit left capped under these model folders, for example after the app was stopped mid-load.</summary>
    public static IReadOnlyList<string> RestoreAll(IEnumerable<string> roots)
    {
        var restored = new List<string>();
        var walk = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (string root in roots.Where(Directory.Exists))
            foreach (string original in Directory.EnumerateFiles(root, ConfigFile + OriginalSuffix, walk))
            {
                string config = original[..^OriginalSuffix.Length];
                if (Restore(config)) restored.Add(config);
            }
        return restored;
    }

    private static bool HasNumber(JsonElement root, string section, string key) =>
        root.TryGetProperty(section, out var block) && block.ValueKind == JsonValueKind.Object
        && block.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number;

    private static long? Positive(JsonElement block, string key) =>
        block.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long number) && number > 0 ? number : null;

    private static long? Positive(JsonElement root, string section, string key) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(section, out var block) && block.ValueKind == JsonValueKind.Object
        && block.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out long number) && number > 0
            ? number
            : null;
}

/// <summary>The window the kit gives a build for one load, the window the build asks for, and the KV cache each takes (GiB). For a build
/// with a paged KV engine, <see cref="Blocks"/> is the block count written for the window and <see cref="BuildKvGb"/> is the largest pool
/// its runtime profiles could pick.</summary>
public sealed record WindowPlan(long Window, long BuildWindow, double KvGb, double BuildKvGb, long? Blocks = null);

/// <summary>What the kit wrote into a build's genai_config.json for one load: a window (<see cref="Plan"/>, null when the build keeps its
/// own) and lean CUDA settings (<see cref="Lean"/>, "key=value", empty when none). <see cref="Restore"/> puts the build's own file back.</summary>
public sealed class WindowCap(string configPath, WindowPlan? plan, IReadOnlyList<string>? lean = null)
{
    public string ConfigPath { get; } = configPath;
    public WindowPlan? Plan { get; } = plan;
    /// <summary>The window written for this load, or 0 when the build keeps its own.</summary>
    public long Window => Plan?.Window ?? 0;
    public IReadOnlyList<string> Lean { get; } = lean ?? [];

    public bool Restore() => ModelWindow.Restore(ConfigPath);
}
