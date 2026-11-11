namespace SalesKit.Content;

internal enum MediaKind { Photo, Voice }

/// <summary>A photo or voice version of an industry workflow. The vision or speech model reads the sample on the Surface, then the
/// industry workflow writes its draft from what was read. The exact words on the photo or in the recording ship next to the sample as
/// a .txt file (tools\Render-MediaAssets.ps1 writes both), so word accuracy is measured against what is really there. Facts are what the
/// reading and the draft must both keep; HeardFacts only the reading, such as the surname of a patient the draft is written to.
/// Readers, when set, are the only models that run the sample: the ones that read it right in the kit's live tests where a smaller
/// model on the role's ladder got its key details wrong (ReadersTested says what the tests found).</summary>
internal sealed record MediaWorkflow(
    string Id, string BaseId, MediaKind Kind, string Title, string OneLiner, string Say, string Asset, string SampleNote, string[] Facts,
    string[]? ReadingOnly = null, string[]? Readers = null, string ReadersTested = "")
{
    internal Workflow Base => Industries.Find(BaseId) ?? throw new InvalidOperationException($"No industry workflow {BaseId}.");

    internal string[] HeardFacts => ReadingOnly ?? [];

    /// <summary>Whether this model may read the sample: any model on the role's ladder, unless the sample names its readers.</summary>
    internal bool Accepts(string alias) => Readers is null || Readers.Contains(alias, StringComparer.OrdinalIgnoreCase);

    /// <summary>"Whisper large-v3 turbo": the models that may read the sample, or "" when any model on the role's ladder may.</summary>
    internal string ReaderTitles => string.Join(" or ", (Readers ?? []).Select(RoleCatalog.TitleOf));

    /// <summary>Why the sample doesn't run with the model this Surface reads it with (its title), and what the kit's tests found.</summary>
    internal string NeedsReader(string have) =>
        $"{Title} needs {ReaderTitles}, and this Surface {(Kind == MediaKind.Photo ? "reads photos" : "transcribes voice notes")} " +
        $"with {have}. {ReadersTested}".TrimEnd();

    /// <summary>The demo role whose model reads this sample.</summary>
    internal string Role => Kind == MediaKind.Photo ? "vision" : "speech";

    internal string Glyph => Kind == MediaKind.Photo ? "\uE722" : "\uE720";

    internal string KindLabel => Kind == MediaKind.Photo ? "Photo" : "Voice";

    internal string AssetPath => Path.Combine(AppPaths.AssetsDirectory, Asset);

    internal string SourcePath => Path.ChangeExtension(AssetPath, ".txt");

    /// <summary>The words on the photo or in the recording, or "" when the sample is missing.</summary>
    internal string Source => File.Exists(SourcePath) ? File.ReadAllText(SourcePath).Replace("\r\n", "\n").Trim() : "";
}

internal static class MediaWorkflows
{
    internal static readonly MediaWorkflow[] All =
    [
        new("photo-retail", "retail", MediaKind.Photo, "Clipboard photo to action list",
            "Reads a photo of the manager's handwritten store-walk clipboard, then writes the shift's action list.",
            "Picture a store manager who walks the floor with a clipboard. Take a photo: a vision model on this Surface reads the handwriting and the " +
            "workflow writes the action list for the shift. The photo and the notes stay on the PC.",
            @"media\store-214-clipboard.png",
            "Sample photo: a fictional clipboard note, drawn in a handwriting font for this kit.",
            ["pallet", "88213", "INC-4471", "cooler"]),

        new("photo-manufacturing", "manufacturing", MediaKind.Photo, "Shift log photo to incident report",
            "Reads a photo of the night shift's handwritten log, then writes the quality incident report.",
            "Where the night shift writes the log by hand, the quality engineer photographs it at the line; a vision model on this Surface reads " +
            "it and the workflow drafts the incident report on the plant floor, with no connection needed.",
            @"media\line-2-shift-log.png",
            "Sample photo: a fictional shift log, drawn in a handwriting font for this kit.",
            ["FB-2207", "L-5531", "Die 14"]),

        new("voice-health", "health", MediaKind.Voice, "Dictation to after-visit summary",
            "Transcribes the clinician's dictated visit note, then drafts the after-visit summary.",
            "The clinician dictates between rooms. Speech recognition runs on this Surface, so the recording stays on the PC, and the " +
            "after-visit summary is drafted for the clinician to review.",
            @"media\lopez-dictation.wav",
            "Sample recording: a fictional dictation read by a Windows text-to-speech voice.",
            ["lisinopril", "metformin", "potassium"], ["Lopez"], ["whisper-large-v3-turbo"],
            "In the kit's tests, Whisper small heard the medicines \"lisinopril\" and \"metformin\" wrong, and Whisper large-v3 turbo " +
            "got both right, on the GPU and on the CPU."),

        new("voice-energy", "energy", MediaKind.Voice, "Voice note to inspection report",
            "Transcribes a technician's spoken notes at a substation, then writes the inspection report and work orders.",
            "At a substation the technician's hands are full, and there may be no signal. She talks through what she sees; speech " +
            "recognition on this Surface writes it down, and the workflow turns it into the inspection report on site.",
            @"media\eastgate-voice-note.wav",
            "Sample recording: fictional field notes read by a Windows text-to-speech voice.",
            ["T2", "D-3", "Thursday"]),
    ];

    internal static MediaWorkflow? Find(string? id) => All.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));

    internal static IEnumerable<MediaWorkflow> Of(MediaKind kind) => All.Where(m => m.Kind == kind);

    /// <summary>Whether some photo or voice workflow takes this model for its role ("vision" or "speech").</summary>
    internal static bool AnyAccepts(string role, string alias) => All.Any(m => m.Role == role && m.Accepts(alias));

    /// <summary>How many of the photo and voice workflows run with these readers (a model alias by role, or null for none).</summary>
    internal static int Opened(Func<string, string?> aliasOf) => All.Count(m => aliasOf(m.Role) is { } alias && m.Accepts(alias));

    internal static IEnumerable<(string Where, string Text)> AllText() =>
        All.SelectMany(m => new[]
        {
            ($"media {m.Id} title", m.Title), ($"media {m.Id} one-liner", m.OneLiner), ($"media {m.Id} say", m.Say),
            ($"media {m.Id} sample note", m.SampleNote), ($"media {m.Id} source", m.Source), ($"media {m.Id} readers tested", m.ReadersTested),
        });
}
