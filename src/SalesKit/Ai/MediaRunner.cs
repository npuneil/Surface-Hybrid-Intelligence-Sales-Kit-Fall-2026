namespace SalesKit.Ai;

/// <summary>One photo or voice run: what the vision or speech model read, how closely it matches the sample's words, and the draft the
/// industry workflow wrote from it. Every number is measured on this PC.</summary>
internal sealed record MediaRun(
    string Id, bool Ok, bool Cancelled, string Heard, WordScore Score, double ReadSeconds, double AudioSeconds, int Chunks,
    string ModelLabel, string Device, string Ep, GenerationResult? Reading, IndustryRun? Draft, string[] MissedInReading, string[] MissedInDraft,
    string Note)
{
    /// <summary>Seconds of audio per second of transcribing; above 1 is quicker than real time.</summary>
    internal double Speedup => ReadSeconds > 0 && AudioSeconds > 0 ? AudioSeconds / ReadSeconds : 0;

    internal string ReadSummary
    {
        get
        {
            string on = $"{ModelLabel} on {LoadedModel.OnChip(Device, Ep)}";
            string accuracy = Score.ReferenceWords > 0 ? $" · {Score.Accuracy * 100:0}% of words match the sample" : "";
            return Reading is { } r
                ? $"Read by {on} in {Format.Seconds(ReadSeconds)}{accuracy} · {(r.TokensMeasured ? "" : "≈")}{r.OutputTokens} tokens · {Format.Rate(r.TokensPerSecond)}"
                : $"Heard by {on}: {Format.Seconds(AudioSeconds)} of audio in {Format.Seconds(ReadSeconds)} ({Speedup:0.#}x real time, " +
                  $"{Chunks} part{(Chunks == 1 ? "" : "s")}){accuracy}";
        }
    }

    internal JsonObject Describe() => new()
    {
        ["media"] = Id,
        ["ok"] = Ok,
        ["cancelled"] = Cancelled,
        ["note"] = Note,
        ["model"] = ModelLabel, ["device"] = Device, ["ep"] = Ep,
        ["readSeconds"] = Math.Round(ReadSeconds, 2),
        ["audioSeconds"] = Math.Round(AudioSeconds, 2),
        ["speedup"] = Math.Round(Speedup, 1),
        ["chunks"] = Chunks,
        ["wordErrors"] = Score.Errors, ["referenceWords"] = Score.ReferenceWords, ["wordAccuracy"] = Math.Round(Score.Accuracy, 3),
        ["missedInReading"] = new JsonArray(MissedInReading.Select(m => (JsonNode)m).ToArray()),
        ["missedInDraft"] = new JsonArray(MissedInDraft.Select(m => (JsonNode)m).ToArray()),
        ["reading"] = Reading?.Describe(),
        ["heard"] = Heard.Length > 2000 ? Heard[..2000] + "..." : Heard,
        ["draft"] = Draft?.Describe(),
    };
}

internal static class MediaRunner
{
    internal const string ReadSystem =
        "You read photos of handwritten and printed notes. Write out every line of text exactly as written, in reading order, one line " +
        "per line. Keep numbers, IDs and abbreviations as written. Add nothing else: no title, no comments, no Markdown.";

    internal const string ReadPrompt = "Transcribe all the text in this photo exactly, line by line.";

    /// <summary>Room for a full page of notes; the samples take about 200 tokens.</summary>
    internal const int ReadMaxTokens = 700;

    internal static string Stage(MediaWorkflow m) => m.Kind == MediaKind.Photo ? "photo reading" : "transcript";

    /// <summary>Reads the sample (photo or recording) with the role's model, then runs the industry workflow on what it read.
    /// <paramref name="onHeard"/> gets the reading as it arrives, <paramref name="onDraft"/> the draft, and <paramref name="onStage"/>
    /// "read", then "draft".</summary>
    internal static async Task<MediaRun> RunAsync(
        KitEngine? engine, MediaWorkflow media, Action<string>? onHeard, Action<string>? onDraft, Action<string>? onStage, CancellationToken ct)
    {
        var model = engine?.Role(media.Role)
            ?? throw new InvalidOperationException(engine?.Problem(media.Role)
                ?? $"The model for {RoleCatalog.PurposeMidSentence(media.Role)} is not loaded yet. Use Get ready on the Your Surface page.");
        if (!File.Exists(media.AssetPath)) throw new FileNotFoundException($"The sample {media.Asset} is missing from this copy of the kit.", media.AssetPath);
        string source = media.Source;
        onStage?.Invoke("read");
        AppPaths.Log($"{media.Id}: {Stage(media)} with {model.Label} on {model.Device}/{model.Ep}");

        var clock = Stopwatch.StartNew();
        string heard;
        GenerationResult? reading = null;
        double audioSeconds = 0;
        int chunks = 1;
        bool cancelled = false;
        if (media.Kind == MediaKind.Photo)
        {
            var image = await Images.PrepareAsync(media.AssetPath);
            reading = await Chat.RunWithImageAsync(engine!, model, ReadSystem, ReadPrompt, image.Png,
                new GenOptions { MaxTokens = ReadMaxTokens, Temperature = 0 }, onHeard, ct);
            heard = Industries.Clean(reading.Text);
            cancelled = reading.Cancelled;
        }
        else
        {
            var (rate, pcm) = Wav.ReadMono(media.AssetPath);
            short[] samples = rate == Wav.WhisperRate ? pcm : Wav.Resample(pcm, rate, Wav.WhisperRate);
            audioSeconds = samples.Length / (double)Wav.WhisperRate;
            var plan = Wav.PlanChunks(samples, Wav.WhisperRate);
            chunks = plan.Count;
            var parts = new List<string>();
            string folder = AppPaths.Ensure(Path.Combine(Path.GetTempPath(), "SurfaceSalesKitFall2026"));
            for (int i = 0; i < plan.Count; i++)
            {
                if (ct.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }
                var (start, end) = plan[i];
                string path = Path.Combine(folder, $"voice-{Environment.ProcessId}-{Guid.NewGuid():N}.wav");
                try
                {
                    Wav.Write(path, Wav.WhisperRate, samples.AsSpan(start, end - start));
                    var part = Stopwatch.StartNew();
                    string text = await engine!.Foundry.TranscribeFileAsync(model.Inner, path, "en", ct);
                    AppPaths.Log($"{media.Id}: part {i + 1} of {plan.Count}, {(end - start) / (double)Wav.WhisperRate:0.0} s of audio, " +
                        $"heard in {part.Elapsed.TotalSeconds:0.00} s, {text.Length} characters");
                    if (text.Length == 0) continue;
                    onHeard?.Invoke((parts.Count > 0 ? " " : "") + text);
                    parts.Add(text);
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                    break;
                }
                finally
                {
                    try { File.Delete(path); }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
                }
            }
            heard = string.Join(" ", parts);
        }
        double readSeconds = clock.Elapsed.TotalSeconds;
        var score = source.Length > 0 ? Words.Errors(source, heard) : new WordScore(0, 0, 0);
        string[] missedReading = cancelled ? [] : media.Facts.Concat(media.HeardFacts).Where(f => !Has(heard, f)).ToArray();
        AppPaths.Log($"{media.Id}: {Stage(media)} done in {readSeconds:0.00} s, {chunks} part(s), {score.Accuracy * 100:0}% of words match" +
            (cancelled ? ", stopped" : missedReading.Length > 0 ? $", missed {string.Join(", ", missedReading)}" : ""));
        if (cancelled || heard.Length == 0)
        {
            string why = cancelled ? "Stopped." : $"The {Stage(media)} came back empty.";
            return new MediaRun(media.Id, false, cancelled, heard, score, readSeconds, audioSeconds, chunks, model.Label, model.Device, model.Ep,
                reading, null, missedReading, [], why);
        }

        onStage?.Invoke("draft");
        // The sections are checked by the workflow; the facts here, hyphen-tolerant, since speech and handwriting vary in "T-2" or "T2".
        var draft = await IndustryRunner.RunAsync(engine, media.Base with { Facts = [] }, heard, checkContent: true, onDraft, ct);
        bool draftCancelled = draft.Result?.Cancelled == true;
        string[] missedDraft = draftCancelled ? [] : draft.Missing.Concat(media.Facts.Where(f => !Has(draft.Text, f))).ToArray();
        string note = draftCancelled ? "Stopped."
            : missedReading.Length > 0 ? $"The {Stage(media)} missed: {string.Join(", ", missedReading)}."
            : missedDraft.Length > 0 ? $"The draft missed: {string.Join(", ", missedDraft)}. Run it again."
            : "";
        bool ok = !draftCancelled && missedReading.Length == 0 && missedDraft.Length == 0;
        AppPaths.Log($"{media.Id}: draft done, {(ok ? "every key detail kept" : note)}");
        return new MediaRun(media.Id, ok, draftCancelled, heard, score, readSeconds, audioSeconds, chunks, model.Label, model.Device, model.Ep,
            reading, draft, missedReading, missedDraft, note);
    }

    /// <summary>Whether the text keeps a fact: like <see cref="Industries.Mentions"/>, but a hyphen or space between letters and a digit
    /// is optional on both sides, since speech and handwriting vary: "T-2", "T 2" and "T2" are the same ID, while "88213" still needs
    /// its own word start, and an ID read with an extra digit ("INC-44712") is not the ID.</summary>
    internal static bool Has(string text, string fact) =>
        Regex.IsMatch(Industries.Clean(text), FactPattern(fact), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static string FactPattern(string fact)
    {
        string trimmed = fact.Trim();
        return @"(?<!\w)" + string.Join(@"[-\s]?", Regex.Split(trimmed, @"(?<=[A-Za-z])[-\s]?(?=\d)").Select(Regex.Escape))
            + (trimmed.Length > 0 && char.IsDigit(trimmed[^1]) ? @"(?!\d)" : "");
    }

    /// <summary>The first part of the first voice sample, at 16 kHz, as the device kit warms a speech model up with: the first parts of
    /// real speech a Whisper build hears on the GPU take seconds longer than the rest, so they're heard while the model loads rather than
    /// in front of a customer. Null when the sample is missing.</summary>
    internal static byte[]? WarmUpSpeech()
    {
        string? sample = MediaWorkflows.Of(MediaKind.Voice).Select(m => m.AssetPath).FirstOrDefault(File.Exists);
        if (sample is null) return null;
        var (rate, pcm) = Wav.ReadMono(sample);
        short[] samples = rate == Wav.WhisperRate ? pcm : Wav.Resample(pcm, rate, Wav.WhisperRate);
        if (samples.Length == 0) return null;
        var (start, end) = Wav.PlanChunks(samples, Wav.WhisperRate)[0];
        return Wav.ToBytes(Wav.WhisperRate, samples.AsSpan(start, end - start));
    }
}
