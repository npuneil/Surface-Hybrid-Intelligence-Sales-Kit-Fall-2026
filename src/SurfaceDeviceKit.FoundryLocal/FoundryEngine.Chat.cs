using System.Diagnostics;
using System.Text;
using Microsoft.AI.Foundry.Local;

namespace SurfaceDeviceKit.FoundryLocal;

/// <summary>Whether a prompt fits the model's context window, measured by the runtime's own tokenizer.</summary>
public sealed record PromptFit(bool Fits, long PromptTokens, long RequiredTokens, long ContextLimitTokens, long DeficitTokens);

public sealed partial class FoundryEngine
{
    // One request at a time on the accelerator; a second one would only queue inside the runtime and skew the timings.
    private readonly SemaphoreSlim _generationGate = new(1, 1);

    /// <summary>Streams a reply from a loaded model and measures it. <paramref name="onText"/> receives each visible piece as it arrives;
    /// reasoning output is not shown. Cancelling returns what has arrived so far with <see cref="GenerationResult.Cancelled"/> set.</summary>
    public async Task<GenerationResult> GenerateAsync(
        LoadedModel model, string system, string prompt, GenOptions? options = null, Action<string>? onText = null, CancellationToken ct = default)
    {
        if (!model.Choice.IsChat) throw new InvalidOperationException($"{model.Label} is a {model.Choice.Task} model, so it does not take chat prompts.");
        await _generationGate.WaitAsync(ct);
        try { return await GenerateCoreAsync(model, system, prompt, options ?? new GenOptions(), onText, ct); }
        catch (ModelOutputException exception) when (exception.Detail is not null)
        {
            Log($"{model.Id}: {exception.Message} {exception.Detail}");
            throw;
        }
        finally { _generationGate.Release(); }
    }

    /// <summary>Streams a reply about one image (PNG bytes) from a loaded vision-language model, measured like <see cref="GenerateAsync"/>.</summary>
    public async Task<GenerationResult> GenerateWithImageAsync(
        LoadedModel model, string system, string prompt, byte[] png, GenOptions? options = null, Action<string>? onText = null, CancellationToken ct = default)
    {
        if (!model.Choice.IsVision) throw new InvalidOperationException($"{model.Label} is a {model.Choice.Task} model, so it does not read images.");
        if (png is not { Length: > 0 }) throw new ArgumentException("The image is empty.", nameof(png));
        await _generationGate.WaitAsync(ct);
        try { return await GenerateCoreAsync(model, system, prompt, options ?? new GenOptions(), onText, ct, png); }
        catch (ModelOutputException exception) when (exception.Detail is not null)
        {
            Log($"{model.Id}: {exception.Message} {exception.Detail}");
            throw;
        }
        finally { _generationGate.Release(); }
    }

    /// <summary>Transcribes one WAV file with a loaded speech model. Whisper hears up to 30 seconds a call, so longer audio goes in chunks.</summary>
    public async Task<string> TranscribeFileAsync(LoadedModel model, string wavPath, string language = "en", CancellationToken ct = default)
    {
        if (!model.Choice.IsSpeech) throw new InvalidOperationException($"{model.Label} is a {model.Choice.Task} model, so it does not transcribe audio.");
        await _generationGate.WaitAsync(ct);
        try { return await TranscribeCoreAsync(model, wavPath, language, ct); }
        finally { _generationGate.Release(); }
    }

    private static async Task<string> TranscribeCoreAsync(LoadedModel model, string wavPath, string language, CancellationToken ct)
    {
        using var session = new AudioSession(model.Model);
        using var request = new Request();
        request.AddItem(TextItem.OpenAIJson(new System.Text.Json.Nodes.JsonObject
        {
            ["model"] = model.Id, ["filename"] = wavPath, ["language"] = language,
        }.ToJsonString()));
        using var response = await session.ProcessRequestAsync(request, ct);
        foreach (var item in response)
        {
            switch (item)
            {
                case SpeechResultItem speech:
                    return (speech.Text ?? "").Trim();
                case TextItem text when !string.IsNullOrWhiteSpace(text.Text):
                    // Some runtimes return the OpenAI transcription JSON as text.
                    string value = text.Text.Trim();
                    if (value.StartsWith('{'))
                    {
                        try { return (System.Text.Json.Nodes.JsonNode.Parse(value)?["text"]?.GetValue<string>() ?? "").Trim(); }
                        catch (System.Text.Json.JsonException) { }
                    }
                    return value;
            }
        }
        return "";
    }

    /// <summary>Asks the runtime how many tokens the prompt takes and whether it, plus the reply, fits the context window.</summary>
    public async Task<PromptFit?> PreflightAsync(LoadedModel model, string system, string prompt, int maxTokens, CancellationToken ct = default)
    {
        try
        {
            using var session = new ChatSession(model.Model);
            using var request = new Request();
            if (!string.IsNullOrWhiteSpace(system)) request.AddItem(MessageItem.System(system));
            request.AddItem(MessageItem.User(prompt));
            session.SetOptions(new RequestOptions { Search = new SearchOptions { MaxOutputTokens = maxTokens } });
            var result = await session.PreflightRequestAsync(request, ct);
            return new PromptFit(result.Fits, result.PromptTokens, result.RequiredTokens, result.ContextLimitTokens, result.DeficitTokens);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log($"Preflight on {model.Id} failed: {exception.Message}");
            return null;
        }
    }

    /// <summary>The chat_template_kwargs JSON for one request: the model's own template settings (thinking off for Qwen3.8) and the
    /// request's reasoning effort, or null when there are none. Values keep their JSON types: a chat template reads the string "false" as true.</summary>
    public static string? ChatTemplateKwargs(string? modelKwargs, string? reasoningEffort)
    {
        var kwargs = modelKwargs is { Length: > 0 } && System.Text.Json.Nodes.JsonNode.Parse(modelKwargs) is System.Text.Json.Nodes.JsonObject own
            ? own
            : new System.Text.Json.Nodes.JsonObject();
        if (reasoningEffort is { Length: > 0 }) kwargs["reasoning_effort"] = reasoningEffort;
        return kwargs.Count > 0 ? kwargs.ToJsonString() : null;
    }

    private static async Task<GenerationResult> GenerateCoreAsync(
        LoadedModel model, string system, string prompt, GenOptions options, Action<string>? onText, CancellationToken ct, byte[]? png = null)
    {
        using var session = new ChatSession(model.Model);
        using var request = new Request();
        if (!string.IsNullOrWhiteSpace(system)) request.AddItem(MessageItem.System(system));
        if (png is { Length: > 0 })
            request.AddItem(new MessageItem(MessageRole.User, new List<Item> { ImageItem.CreateOwned("png", new ReadOnlyMemory<byte>(png)), new TextItem(prompt) }, null));
        else request.AddItem(MessageItem.User(prompt));
        session.SetStreaming(true);
        var search = new SearchOptions { MaxOutputTokens = options.MaxTokens, Temperature = options.Temperature ?? 0.2f, TopP = 1.0f };
        var extra = new Dictionary<string, string>();
        if (options.GuidanceType is { Length: > 0 } guidanceType && options.GuidanceData is { Length: > 0 } guidanceData)
        {
            extra["guidance_type"] = guidanceType;
            extra["guidance_data"] = guidanceData;
        }
        if (ChatTemplateKwargs(model.Choice.TemplateKwargs, options.ReasoningEffort) is { } templateKwargs) extra["chat_template_kwargs"] = templateKwargs;
        // AdditionalOptions must not be assigned at all (not even null) when there are none: the runtime rejects a null dictionary.
        session.SetOptions(extra.Count > 0 ? new RequestOptions { Search = search, AdditionalOptions = extra } : new RequestOptions { Search = search });

        var clock = Stopwatch.StartNew();
        double firstAny = -1;
        // First generated token of any kind. Reasoning models think (hidden) before they answer, and the runtime's token count
        // includes that thinking, so the decode rate is timed from here rather than from the first visible word.
        double firstGenerated = -1;
        int chunks = 0, reasoningChunks = 0;
        var text = new StringBuilder();
        bool cancelled = false;
        TokenUsage? usage = null;
        var harmony = UsesHarmony(model) ? new HarmonyFilter() : null;
        void Show(string piece)
        {
            if (piece.Length == 0) return;
            if (firstAny < 0) firstAny = clock.Elapsed.TotalSeconds;
            text.Append(piece);
            onText?.Invoke(piece);
        }
        try
        {
            var stream = session.ProcessStreamingRequestAsync(request, ct);
            await foreach (var item in stream.WithCancellation(ct))
            {
                if (item is TextItem { Type: TextItemType.Reasoning } thought)
                {
                    if (string.IsNullOrEmpty(thought.Text)) continue;
                    if (firstGenerated < 0) firstGenerated = clock.Elapsed.TotalSeconds;
                    chunks++;
                    reasoningChunks++;
                    continue;
                }
                string piece = item switch
                {
                    TextItem t => t.Text ?? "",
                    MessageItem m when m.IsSimpleText() => m.GetSimpleText(),
                    _ => "",
                };
                if (piece.Length == 0) continue;
                if (firstGenerated < 0) firstGenerated = clock.Elapsed.TotalSeconds;
                chunks++;
                Show(harmony is null ? piece : harmony.Feed(piece));
            }
            if (harmony is not null) Show(harmony.Feed("", final: true));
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
        int tokens = OutputTokens(model.Choice.Ep, measured ? usage!.CompletionTokens : 0, chunks);
        string answer = text.ToString().Trim();
        if (!cancelled && answer.Length == 0 && !options.AllowEmpty)
        {
            string detail = $"({tokens} of {options.MaxTokens} tokens{(measured ? "" : " (chunks)")} in {total:0.0} s; {reasoningChunks} reasoning chunks; " +
                $"{harmony?.HiddenChars ?? 0} hidden Harmony characters; reasoning effort {options.ReasoningEffort ?? "default"})";
            throw new ModelOutputException(tokens >= options.MaxTokens
                ? $"{model.Label} used its whole token limit thinking and gave no answer. Run it again."
                : $"{model.Label} returned no answer. Run it again.", detail);
        }
        return new GenerationResult(answer, firstAny < 0 ? total : firstAny, total, tokens, measured, cancelled,
            model.Label, model.Ep, model.Device, firstGenerated >= 0 ? total - firstGenerated : 0);
    }

    /// <summary>gpt-oss models write in Harmony channels, which the runtime may stream as plain text.</summary>
    public static bool UsesHarmony(LoadedModel model) => model.Choice.Alias.StartsWith("gpt-oss", StringComparison.OrdinalIgnoreCase);

    /// <summary>Output tokens for the speed figures: the runtime's count when it gives one, else the streamed chunks. QNN builds also count
    /// the padding of the last prefill window (a Snapdragon Surface Laptop reported 79 tokens for a 79-character answer), so their count is
    /// capped at the streamed chunks.</summary>
    public static int OutputTokens(string ep, int reported, int chunks) =>
        reported <= 0 ? chunks : EngineFormat.NormEp(ep) == "qnn" ? Math.Min(reported, chunks) : reported;
}
