using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.AI.Foundry.Local;

namespace SurfaceDeviceKit.FoundryLocal;

/// <summary>What <see cref="FoundryEngine.LoadBestAsync"/> ended up doing.</summary>
public sealed record LoadOutcome(LoadedModel Model, ResolvedPlan Plan, IReadOnlyList<string> Problems)
{
    /// <summary>True when the model that started is not the first choice, so the screen can say so.</summary>
    public bool FellBack => Plan.Primary is { } first && first.VariantId != Model.Id;
}

public sealed partial class FoundryEngine
{
    private readonly SemaphoreSlim _modelGate = new(1, 1);
    private readonly Dictionary<string, LoadedModel> _loaded = new(StringComparer.Ordinal);

    public IReadOnlyList<LoadedModel> LoadedModels
    {
        get { lock (_loaded) return _loaded.Values.ToList(); }
    }

    /// <summary>Downloads (only when allowed), loads and warms the model. Loading the same variant twice returns the one already loaded.</summary>
    public async Task<LoadedModel> LoadAsync(ResolvedModel choice, bool allowDownload = false, Action<string>? progress = null, CancellationToken ct = default)
    {
        await EnsureStartedAsync(ct);
        await _modelGate.WaitAsync(ct);
        try
        {
            lock (_loaded)
                if (_loaded.TryGetValue(choice.VariantId, out var ready)) return ready;
            var model = choice.Variant;
            try
            {
                bool cached = await model.IsCachedAsync(ct);
                if (!cached)
                {
                    if (!allowDownload) throw new DownloadRequiredException(choice);
                    progress?.Invoke($"Downloading {choice.Title} ({EngineFormat.Gb(choice.FileGb)})...");
                    await model.DownloadAsync(p => progress?.Invoke($"Downloading {choice.Title}: {p:0}%"), ct);
                }
                progress?.Invoke($"Loading {choice.Title} on the {choice.LaneLabel}...");
                LoadedModel loaded;
                try { loaded = await StartAsync(choice, cached, progress, ct); }
                catch (WarmUpException failure) when (choice.Lane == "gpu")
                {
                    // A GPU build that loads but fails its first answer gets one clean reload before the plan falls back:
                    // Qwen3.8 27B on CUDA failed one warm-up in nine loads on a Surface Laptop Ultra (CUDA graph capture,
                    // "capturing stream has unjoined work"), and later loads warmed up normally. Its reload took 16 s, not 115 s.
                    Log($"Warm-up of {choice.VariantId} failed ({EngineFormat.FirstLine(failure.InnerException!.Message)}); unloading it and loading it once more.");
                    await UnloadAfterFailureAsync(model);
                    progress?.Invoke($"{choice.Title} did not warm up; loading it once more on the {choice.LaneLabel}...");
                    loaded = await StartAsync(choice, cached, progress, ct);
                }
                lock (_loaded) _loaded[choice.VariantId] = loaded;
                Log($"Loaded {choice.VariantId} on {choice.Device}/{choice.EpLabel}: load {loaded.LoadSeconds:0.0} s, warm {loaded.WarmSeconds:0.0} s");
                return loaded;
            }
            catch (OperationCanceledException) { throw; }
            catch (DownloadRequiredException) { throw; }
            catch (Exception exception)
            {
                var cause = exception is WarmUpException warm ? warm.InnerException! : exception;
                Log($"Load {choice.VariantId} failed: {cause}");
                _failed.Add(choice.VariantId);
                await UnloadAfterFailureAsync(model);
                throw new ModelLoadException($"{choice.Title} could not start on the {choice.LaneLabel}: {EngineFormat.FirstLine(cause.Message)}",
                    [$"{choice.Title} could not start on the {choice.LaneLabel}: {EngineFormat.FirstLine(cause.Message)}"]);
            }
        }
        finally { _modelGate.Release(); }
    }

    /// <summary>Caps the context window, loads the model and warms it up: a chat model with a four-token answer, a speech model with the
    /// app's speech sample (<see cref="EngineOptions.SpeechWarmUp"/>) or a second of silence. A failed warm-up throws
    /// <see cref="WarmUpException"/>, so the caller can tell a model that loaded but would not answer from one that did not load.</summary>
    private async Task<LoadedModel> StartAsync(ResolvedModel choice, bool cached, Action<string>? progress, CancellationToken ct)
    {
        var model = choice.Variant;
        var clock = Stopwatch.StartNew();
        WindowCap? cap = null;
        try
        {
            if (!await model.IsLoadedAsync(ct))
            {
                if (choice.IsChat) cap = await CapWindowAsync(choice, ct);
                else if (choice.IsSpeech) cap = await OpenSpeechWindowAsync(choice, ct);
                await model.LoadAsync(ct);
            }
            var loaded = new LoadedModel { Model = model, Choice = choice, WasCached = cached, LoadSeconds = clock.Elapsed.TotalSeconds };
            if (cap?.Plan is not null) loaded.ContextTokens = cap.Window;
            if (loaded.ContextTokens is not > 0) loaded.ContextTokens = await ModelWindow.ReadAsync(model, ct);
            if (choice.IsChat)
            {
                // The warm-up runs before the build's own config goes back, so a runtime that reads it on first use still sees the cap.
                progress?.Invoke($"Warming up {choice.Title}...");
                clock.Restart();
                try { await GenerateCoreAsync(loaded, "", "Reply with OK.", new GenOptions { MaxTokens = 4, AllowEmpty = true, Temperature = 0 }, null, ct); }
                catch (Exception exception) when (exception is not OperationCanceledException) { throw new WarmUpException(exception); }
                loaded.WarmSeconds = clock.Elapsed.TotalSeconds;
            }
            else if (choice.IsSpeech)
            {
                progress?.Invoke($"Warming up {choice.Title}...");
                clock.Restart();
                string wav = Path.Combine(Path.GetTempPath(), $"devicekit-warm-{Environment.ProcessId}-{Guid.NewGuid():N}.wav");
                try
                {
                    byte[]? speech = null;
                    try { speech = _options.SpeechWarmUp?.Invoke(); }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
                    {
                        Log($"The speech sample for the warm-up could not be read, so it uses silence: {exception.Message}");
                    }
                    File.WriteAllBytes(wav, speech ?? SilentWav(16000, 1.0));
                    string heard = await TranscribeCoreAsync(loaded, wav, "en", ct);
                    Log($"Warm-up of {choice.VariantId}: {(speech is null ? "a second of silence" : "a speech sample")}, heard {heard.Length} characters " +
                        $"in {clock.Elapsed.TotalSeconds:0.00} s" + (heard.Length > 0 ? $": \"{EngineFormat.FirstLine(heard[..Math.Min(heard.Length, 80)])}\"" : ""));
                }
                catch (Exception exception) when (exception is not OperationCanceledException) { throw new WarmUpException(exception); }
                finally
                {
                    try { File.Delete(wav); }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
                }
                loaded.WarmSeconds = clock.Elapsed.TotalSeconds;
            }
            return loaded;
        }
        finally { if (cap is not null) PutBackWindow(choice, cap); }
    }

    /// <summary>A WAV file of silence (16-bit mono PCM), for warming a speech model up.</summary>
    internal static byte[] SilentWav(int rate, double seconds)
    {
        int samples = (int)(rate * seconds);
        var bytes = new byte[44 + samples * 2];
        var span = bytes.AsSpan();
        "RIFF"u8.CopyTo(span);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(span[4..], 36 + samples * 2);
        "WAVEfmt "u8.CopyTo(span[8..]);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(span[16..], 16);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(span[20..], 1);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(span[22..], 1);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(span[24..], rate);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(span[28..], rate * 2);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(span[32..], 2);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(span[34..], 16);
        "data"u8.CopyTo(span[36..]);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(span[40..], samples * 2);
        return bytes;
    }

    private async Task UnloadAfterFailureAsync(IModel model)
    {
        try { if (await model.IsLoadedAsync(CancellationToken.None)) await model.UnloadAsync(CancellationToken.None); }
        catch (Exception unload) { Log("Unload after a failed start also failed: " + unload.Message); }
    }

    private sealed class WarmUpException(Exception inner) : Exception(inner.Message, inner);

    /// <summary>
    /// Gives a chat build on the GPU or CPU the context window <see cref="KvRule"/> allows for this load (see <see cref="ModelWindow.Cap"/>):
    /// ONNX Runtime GenAI reserves the KV cache for the whole window, so a 128K window would take more memory than the plan counted. On a
    /// tight GPU lane (<see cref="KvRule.IsTight"/>, of the sample device in test mode) the window is smaller, and a CUDA build the catalog
    /// lists also gets the lean memory settings (<see cref="KvRule.Lean"/>). Never stops a load: a build it cannot read or write loads as it shipped.
    /// </summary>
    private async Task<WindowCap?> CapWindowAsync(ResolvedModel choice, CancellationToken ct)
    {
        string laneId = choice.Device.ToLowerInvariant();
        if (laneId == "npu") return null;
        try
        {
            string folder = await choice.Variant.GetPathAsync(ct);
            if (string.IsNullOrWhiteSpace(folder)) return null;
            var rule = Service.Catalog.KvCache;
            bool tight = KvRule.IsTight(rule, (PlanProfile ?? Hardware.Profile).Lane(laneId));
            var lean = KvRule.Lean(rule, choice.Alias, laneId, choice.Ep, RuntimeInformation.ProcessArchitecture.ToString());
            var cap = ModelWindow.Cap(folder, rule, laneId, tight, lean);
            if (cap?.Plan is { } plan)
                Log($"Context window for {choice.VariantId}: {plan.Window:N0} tokens for this load instead of the build's {plan.BuildWindow:N0}, " +
                    (plan.Blocks is { } blocks
                        ? $"in {blocks:N0} KV blocks, so its KV cache takes {plan.KvGb:0.00} GB instead of up to {plan.BuildKvGb:0.00} GB."
                        : $"so its KV cache takes {plan.KvGb:0.00} GB instead of {plan.BuildKvGb:0.00} GB.") +
                    (tight ? " (Small-GPU rule: this GPU lane has little memory for models.)" : ""));
            if (cap is { Lean.Count: > 0 })
                Log($"Lean CUDA memory settings for {choice.VariantId} for this load: {string.Join(", ", cap.Lean)}.");
            return cap;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception)
        {
            Log($"Context window for {choice.VariantId} left as the build ships it: {exception.Message}");
            return null;
        }
    }

    /// <summary>Lets a speech build on the GPU or CPU write a whole part (see <see cref="ModelWindow.OpenSpeechWindow"/>). Never stops a
    /// load: a build it cannot read or write loads as it shipped.</summary>
    private async Task<WindowCap?> OpenSpeechWindowAsync(ResolvedModel choice, CancellationToken ct)
    {
        if (choice.Device.Equals("npu", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            string folder = await choice.Variant.GetPathAsync(ct);
            if (string.IsNullOrWhiteSpace(folder)) return null;
            var opened = ModelWindow.OpenSpeechWindow(folder);
            if (opened?.Plan is { } plan)
                Log($"Transcript length for {choice.VariantId}: up to {plan.Window:N0} tokens a part for this load instead of the build's {plan.BuildWindow:N0}.");
            return opened;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception)
        {
            Log($"Transcript length for {choice.VariantId} left as the build ships it: {exception.Message}");
            return null;
        }
    }

    private void PutBackWindow(ResolvedModel choice, WindowCap cap)
    {
        try
        {
            if (cap.Restore())
                Log($"Put back the build's own genai_config.json for {choice.VariantId}" + (cap.Plan is not null ? $"; the loaded model keeps {cap.Window:N0} tokens." : "."));
        }
        catch (Exception exception) { Log($"Could not put back genai_config.json for {choice.VariantId} ({exception.Message}). The next load or --restore-windows puts it back."); }
    }

    /// <summary>
    /// Plans the workload and loads the strongest option that starts. A model that is not downloaded is skipped unless downloads are
    /// allowed, and one that fails to start (a driver or provider problem) is left out while the next option, such as the same
    /// model on another device, is tried. Throws <see cref="ModelLoadException"/> with the reasons when nothing starts.
    /// </summary>
    public async Task<LoadOutcome> LoadBestAsync(string workload, bool allowDownload = false, Action<string>? progress = null, int maxAttempts = 3, CancellationToken ct = default)
    {
        var plan = await ResolveAsync(workload, ct);
        var problems = new List<string>();
        ResolvedModel? needsDownload = null;
        int attempts = 0;
        foreach (var option in plan.Options)
        {
            if (!option.Cached && !allowDownload) { needsDownload ??= option; continue; }
            if (attempts++ >= maxAttempts) break;
            if (problems.Count > 0) progress?.Invoke($"{problems[^1]} Trying {option.Summary}...");
            try
            {
                var loaded = await LoadAsync(option, allowDownload, progress, ct);
                return new LoadOutcome(loaded, plan, problems);
            }
            catch (ModelLoadException failure) { problems.AddRange(failure.Problems); }
        }

        string message;
        if (plan.Options.Count == 0) message = "No model for this workload can run on this PC. " + string.Join(" ", plan.Notes);
        else if (problems.Count == 0 && needsDownload is not null)
            message = $"Nothing for this workload is on this PC yet. The best option, {needsDownload.Summary}. Allow downloads to fetch it.";
        else message = string.Join(" ", problems.Take(3));
        throw new ModelLoadException(message.Trim(), problems);
    }

    public async Task UnloadAsync(LoadedModel model, CancellationToken ct = default)
    {
        await _modelGate.WaitAsync(ct);
        try
        {
            lock (_loaded) _loaded.Remove(model.Id);
            try { if (await model.Model.IsLoadedAsync(CancellationToken.None)) await model.Model.UnloadAsync(CancellationToken.None); }
            catch (Exception exception) { Log($"Unload {model.Id} failed: {exception.Message}"); }
        }
        finally { _modelGate.Release(); }
    }

    public async Task UnloadAllAsync()
    {
        foreach (var model in LoadedModels) await UnloadAsync(model);
    }

    /// <summary>Stops Foundry Local and starts it again, for example to pick up providers installed in the meantime.</summary>
    public async Task RestartAsync(bool allowDownload = false, Action<string>? progress = null, CancellationToken ct = default)
    {
        await _initGate.WaitAsync(ct);
        try
        {
            await StopCoreAsync();
            await StartCoreAsync(allowDownload, progress, ct);
        }
        finally { _initGate.Release(); }
    }

    private async Task StopCoreAsync()
    {
        foreach (var model in LoadedModels)
        {
            try { if (await model.Model.IsLoadedAsync(CancellationToken.None)) await model.Model.UnloadAsync(CancellationToken.None); }
            catch (Exception exception) { Log($"Unload {model.Id} failed: {exception.Message}"); }
        }
        lock (_loaded) _loaded.Clear();
        _modelsByAlias.Clear();
        _catalog = null;
        _eps = [];
        _usable.Clear();
        _usable.Add("cpu");
        try { if (FoundryLocalManager.IsInitialized) FoundryLocalManager.Instance.Dispose(); }
        catch (Exception exception) { Log("Foundry Local dispose failed: " + exception.Message); }
        State = EngineState.NotStarted;
    }

    public async ValueTask DisposeAsync()
    {
        await _initGate.WaitAsync();
        try { await StopCoreAsync(); }
        finally { _initGate.Release(); }
    }
}
