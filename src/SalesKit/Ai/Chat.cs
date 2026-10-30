using Microsoft.AI.Foundry.Local;

namespace SalesKit.Ai;

internal sealed record GenOptions
{
    public int MaxTokens { get; init; } = 400;
    public float? Temperature { get; init; }
    public bool AllowEmpty { get; init; }
}

/// <summary>Everything measured about one generation. Tokens come from the runtime's usage report when it provides one.</summary>
internal sealed record GenerationResult(
    string Text, double FirstTokenSeconds, double TotalSeconds, int OutputTokens, bool TokensMeasured, bool Cancelled,
    string ModelLabel, string Ep, string Device, double DecodeSeconds)
{
    /// <summary>Decode rate: tokens after the first one, over the time after the first token.</summary>
    public double TokensPerSecond => OutputTokens > 1 && DecodeSeconds > 0.05 ? (OutputTokens - 1) / DecodeSeconds : 0;

    public string Summary =>
        $"{ModelLabel} on the {LoadedModel.DeviceWord(Device)} ({Ep}) · first words in {Format.Seconds(FirstTokenSeconds)} · {(TokensMeasured ? "" : "≈")}{OutputTokens} tokens · {Format.Rate(TokensPerSecond)}";

    internal JsonObject Describe() => new()
    {
        ["model"] = ModelLabel, ["device"] = Device, ["ep"] = Ep, ["firstTokenSeconds"] = Math.Round(FirstTokenSeconds, 2),
        ["totalSeconds"] = Math.Round(TotalSeconds, 2), ["tokens"] = OutputTokens, ["tokensMeasured"] = TokensMeasured,
        ["tokensPerSecond"] = Math.Round(TokensPerSecond, 1), ["cancelled"] = Cancelled, ["chars"] = Text.Length,
    };
}

internal sealed class ModelOutputException(string message) : Exception(message);

/// <summary>Streaming chat on a loaded Foundry Local model, one request at a time on the accelerator.</summary>
internal static class Chat
{
    internal static async Task<GenerationResult> RunAsync(
        KitEngine engine, LoadedModel model, string system, string prompt, GenOptions options, Action<string>? onText, CancellationToken ct)
    {
        await engine.Gpu.WaitAsync(ct);
        try
        {
            using var session = new ChatSession(model.Model);
            using var request = new Request();
            if (!string.IsNullOrWhiteSpace(system)) request.AddItem(MessageItem.System(system));
            request.AddItem(MessageItem.User(prompt));
            session.SetStreaming(true);
            session.SetOptions(new RequestOptions
            {
                Search = new SearchOptions { MaxOutputTokens = options.MaxTokens, Temperature = options.Temperature ?? 0.2f, TopP = 1.0f },
            });
            return await StreamAsync(session, request, model, options, onText, ct);
        }
        finally { engine.Gpu.Release(); }
    }

    private static async Task<GenerationResult> StreamAsync(
        ChatSession session, Request request, LoadedModel model, GenOptions options, Action<string>? onText, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        double firstAny = -1;
        int chunks = 0;
        var text = new StringBuilder();
        bool cancelled = false;
        TokenUsage? usage = null;
        try
        {
            var stream = session.ProcessStreamingRequestAsync(request, ct);
            await foreach (var item in stream.WithCancellation(ct))
            {
                string piece = item switch
                {
                    TextItem t when t.Type == TextItemType.Reasoning => "",
                    TextItem t => t.Text ?? "",
                    MessageItem m when m.IsSimpleText() => m.GetSimpleText(),
                    _ => "",
                };
                if (piece.Length == 0) continue;
                if (firstAny < 0) firstAny = clock.Elapsed.TotalSeconds;
                chunks++;
                text.Append(piece);
                onText?.Invoke(piece);
            }
            try
            {
                using var final = await stream.FinalResponse;
                usage = final.GetUsage();
            }
            catch (Exception) when (ct.IsCancellationRequested) { cancelled = true; }
        }
        catch (OperationCanceledException) { cancelled = true; }
        catch (FoundryLocalException) when (ct.IsCancellationRequested) { cancelled = true; }

        double total = clock.Elapsed.TotalSeconds;
        bool measured = usage is { CompletionTokens: > 0 };
        int tokens = measured ? usage!.CompletionTokens : chunks;
        string answer = text.ToString().Trim();
        if (!cancelled && answer.Length == 0 && !options.AllowEmpty)
            throw new ModelOutputException($"{model.Label} returned no answer. Run it again.");
        return new GenerationResult(answer, firstAny < 0 ? total : firstAny, total, tokens, measured, cancelled,
            model.Label, model.Ep, model.Device, firstAny >= 0 ? total - firstAny : 0);
    }
}
