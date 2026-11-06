using System.Text;
using System.Text.Json;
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
    /// shipped: it does not reserve a window-long KV cache (no shared past/present buffer), it does not state its shape, or it already
    /// asks for no more than the rule allows.
    /// </summary>
    public static WindowPlan? PlanCap(string json, KvCacheSection rule, string laneId)
    {
        if (laneId == "npu") return null;
        using var document = JsonDocument.Parse(json, JsonOptions);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (!(root.TryGetProperty("search", out var search) && search.ValueKind == JsonValueKind.Object
              && search.TryGetProperty("past_present_share_buffer", out var share) && share.ValueKind == JsonValueKind.True)) return null;
        long? max = Positive(root, "search", "max_length");
        long? own = Positive(root, "model", "context_length") ?? max;
        if (max is null || own is null) return null;
        if (!(root.TryGetProperty("model", out var model) && model.ValueKind == JsonValueKind.Object
              && model.TryGetProperty("decoder", out var decoder) && decoder.ValueKind == JsonValueKind.Object)) return null;
        long? layers = Positive(decoder, "num_hidden_layers"), kvHeads = Positive(decoder, "num_key_value_heads");
        long? heads = Positive(decoder, "num_attention_heads"), hidden = Positive(decoder, "hidden_size");
        long? headSize = Positive(decoder, "head_size") ?? (hidden is { } h && heads is { } n ? (long?)(h / n) : null);
        if (layers is null || kvHeads is null || headSize is not > 0) return null;
        long perToken = KvRule.BytesPerToken((int)layers.Value, (int)kvHeads.Value, (int)headSize.Value, KvRule.BytesPerValue(rule, laneId));
        long window = KvRule.Window(rule, own.Value, perToken, npu: false);
        return window >= max.Value ? null : new WindowPlan(window, max.Value, KvRule.Gb(window, perToken), KvRule.Gb(max.Value, perToken));
    }

    /// <summary>
    /// Writes the window <see cref="PlanCap"/> gives a build into its genai_config.json, for one load: ONNX Runtime GenAI reads the file
    /// when the model loads and reserves the KV cache for that many tokens. The build's own file is kept next to it as
    /// genai_config.json.original until <see cref="Restore"/> puts it back. NPU builds are never touched: they are compiled for fixed
    /// shapes. Returns null, with the build as it shipped, when there is nothing to cap or the file is not understood.
    /// </summary>
    public static WindowCap? Cap(string folder, KvCacheSection rule, string laneId)
    {
        if (laneId == "npu" || ConfigPath(folder) is not { } config) return null;
        string original = config + OriginalSuffix;
        string text = File.ReadAllText(File.Exists(original) ? original : config);
        if (PlanCap(text, rule, laneId) is not { } plan)
        {
            Restore(config);
            return null;
        }

        string capped = MaxLength.Replace(text, m => m.Groups[1].Value + plan.Window.ToString(System.Globalization.CultureInfo.InvariantCulture), 1);
        capped = ContextLength.Replace(capped, m => m.Groups[1].Value + plan.Window.ToString(System.Globalization.CultureInfo.InvariantCulture), 1);
        using (var check = JsonDocument.Parse(capped, JsonOptions))
        {
            var root = check.RootElement;
            bool ok = Positive(root, "search", "max_length") == plan.Window
                && (!HasNumber(root, "model", "context_length") || Positive(root, "model", "context_length") == plan.Window);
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
        return new WindowCap(config, plan);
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

/// <summary>The window the kit gives a build for one load, the window the build asks for, and the KV cache each takes (GiB).</summary>
public sealed record WindowPlan(long Window, long BuildWindow, double KvGb, double BuildKvGb);

/// <summary>A window the kit wrote into a build's genai_config.json for one load. <see cref="Restore"/> puts the build's own file back.</summary>
public sealed class WindowCap(string configPath, WindowPlan plan)
{
    public string ConfigPath { get; } = configPath;
    public WindowPlan Plan { get; } = plan;
    public long Window => Plan.Window;

    public bool Restore() => ModelWindow.Restore(ConfigPath);
}
