using Fl = SurfaceDeviceKit.FoundryLocal;

namespace SalesKit.Ai;

internal sealed record GenOptions
{
    public int MaxTokens { get; init; } = 400;
    public float? Temperature { get; init; }
    public bool AllowEmpty { get; init; }
    /// <summary>For reasoning models whose chat template takes it (gpt-oss): "low", "medium" or "high".</summary>
    public string? ReasoningEffort { get; init; }
}

/// <summary>Everything measured about one generation. Tokens come from the runtime's usage report when it provides one.</summary>
internal sealed record GenerationResult(
    string Text, double FirstTokenSeconds, double TotalSeconds, int OutputTokens, bool TokensMeasured, bool Cancelled,
    string ModelLabel, string Ep, string Device, double DecodeSeconds)
{
    /// <summary>Decode rate: tokens after the first one, over the time after the first token.</summary>
    public double TokensPerSecond => OutputTokens > 1 && DecodeSeconds > 0.05 ? (OutputTokens - 1) / DecodeSeconds : 0;

    public string Summary =>
        $"{ModelLabel} on {LoadedModel.OnChip(Device, Ep)} · first words in {Format.Seconds(FirstTokenSeconds)} · {(TokensMeasured ? "" : "≈")}{OutputTokens} tokens · {Format.Rate(TokensPerSecond)}";

    internal JsonObject Describe() => new()
    {
        ["model"] = ModelLabel, ["device"] = Device, ["ep"] = Ep, ["firstTokenSeconds"] = Math.Round(FirstTokenSeconds, 2),
        ["totalSeconds"] = Math.Round(TotalSeconds, 2), ["tokens"] = OutputTokens, ["tokensMeasured"] = TokensMeasured,
        ["tokensPerSecond"] = Math.Round(TokensPerSecond, 1), ["cancelled"] = Cancelled, ["chars"] = Text.Length,
    };
}

internal sealed class ModelOutputException(string message) : Exception(message);

/// <summary>Streaming chat on a loaded model. The device kit's engine runs one request at a time on the accelerator and measures it.</summary>
internal static class Chat
{
    internal static async Task<GenerationResult> RunAsync(
        KitEngine engine, LoadedModel model, string system, string prompt, GenOptions options, Action<string>? onText, CancellationToken ct)
    {
        try
        {
            var r = await engine.Foundry.GenerateAsync(model.Inner, system, prompt, ToFoundry(options), onText, ct);
            return FromFoundry(r);
        }
        catch (Fl.ModelOutputException exception) { throw new ModelOutputException(exception.Message); }
    }

    /// <summary>A chat turn with a PNG image before the prompt, on a vision-language model.</summary>
    internal static async Task<GenerationResult> RunWithImageAsync(
        KitEngine engine, LoadedModel model, string system, string prompt, byte[] png, GenOptions options, Action<string>? onText, CancellationToken ct)
    {
        try
        {
            var r = await engine.Foundry.GenerateWithImageAsync(model.Inner, system, prompt, png, ToFoundry(options), onText, ct);
            return FromFoundry(r);
        }
        catch (Fl.ModelOutputException exception) { throw new ModelOutputException(exception.Message); }
    }

    private static Fl.GenOptions ToFoundry(GenOptions options) =>
        new() { MaxTokens = options.MaxTokens, Temperature = options.Temperature, AllowEmpty = options.AllowEmpty, ReasoningEffort = options.ReasoningEffort };

    private static GenerationResult FromFoundry(Fl.GenerationResult r) =>
        new(r.Text, r.FirstTokenSeconds, r.TotalSeconds, r.OutputTokens, r.TokensMeasured, r.Cancelled, r.ModelLabel, r.Ep, r.Device, r.DecodeSeconds);
}
