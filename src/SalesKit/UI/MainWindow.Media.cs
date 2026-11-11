using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using static SalesKit.UI.Ui;

namespace SalesKit.UI;

internal sealed partial class MainWindow
{
    private sealed class MediaView
    {
        internal required MediaWorkflow Media { get; init; }
        internal FrameworkElement Root { get; set; } = new Grid();
        internal TextBox? Heard { get; set; }
        internal TextBox? Output { get; set; }
        internal TextBlock? Metrics { get; set; }
        internal TextBlock? ModelLine { get; set; }
        internal Button? Run { get; set; }
        internal Button? Stop { get; set; }
        internal Button? Play { get; set; }
        internal ProgressRing? Ring { get; set; }
        internal CancellationTokenSource? Cts { get; set; }
        internal MediaRun? Last { get; set; }
        internal string? Error { get; set; }
    }

    private const string PlayLabel = "Play the recording";

    private readonly Dictionary<string, MediaView> _mediaViews = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Button> _mediaChips = new(StringComparer.Ordinal);
    private readonly ContentControl _mediaHost = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch };
    private string _mediaSelected = MediaWorkflows.All[0].Id;
    private Windows.Media.Playback.MediaPlayer? _player;
    private Windows.Media.Core.MediaSource? _playerSource;
    private MediaView? _playing;

    /// <summary>Photo and voice versions of four workflows: a vision or speech model on the PC reads the sample, then the workflow
    /// writes its draft from what was read.</summary>
    private FrameworkElement BuildMediaSection()
    {
        var chips = new AdaptiveGrid(230, 4).With(MediaWorkflows.All.Select(MediaChip).ToArray());
        SelectMedia(_mediaSelected);
        return Id(Section("Photo and voice",
            "A vision model reads a photo of handwritten notes, or a speech model transcribes a voice note, on the PC: on the NVIDIA GPU " +
            "with CUDA where there is room, otherwise on the CPU. Then the workflow writes the draft from what it read. Every photo and " +
            "recording here is a fictional sample made for this kit.",
            Stack(16, chips, _mediaHost)), "media-section");
    }

    private FrameworkElement MediaChip(MediaWorkflow m)
    {
        var button = ChipButton(Stack(6,
            Row(8, Glyph(m.Glyph, 18), Text($"{m.KindLabel} · {m.Base.Industry}", 15, Ink, FontWeights.SemiBold)),
            Text(m.Title, 12, AccentDeep, FontWeights.SemiBold),
            Small(m.OneLiner)));
        button.Click += (_, _) => SelectMedia(m.Id);
        _mediaChips[m.Id] = button;
        return Named(button, "media-chip-" + m.Id, $"{m.KindLabel}, {m.Base.Industry}: {m.Title}");
    }

    internal void SelectMedia(string id)
    {
        var media = MediaWorkflows.Find(id) ?? MediaWorkflows.All[0];
        _mediaSelected = media.Id;
        if (!_mediaViews.TryGetValue(media.Id, out var view))
        {
            view = BuildMediaView(media);
            _mediaViews[media.Id] = view;
        }
        _mediaHost.Content = view.Root;
        foreach (var (chipId, chip) in _mediaChips)
        {
            bool selected = chipId == media.Id;
            chip.BorderBrush = selected ? Accent : Line;
            chip.BorderThickness = new Thickness(selected ? 2 : 1);
        }
        RefreshMediaControls();
    }

    private MediaView BuildMediaView(MediaWorkflow m)
    {
        var view = new MediaView { Media = m };
        var w = m.Base;
        var head = Stack(8,
            Row(12, Glyph(m.Glyph, 26), Id(H2(m.Title), "media-title")),
            Row(8, Pill(w.Industry, AccentTint, AccentDeep), Pill(m.KindLabel, AccentTint, AccentDeep), Pill(w.Company + " (fictional)", GreyTint, GreyInk)),
            Body(m.OneLiner, Ink));
        var say = CardBorder(Lead(12, Glyph("\uE8F2", 18),
            Stack(4, Text("Say this", 13, AccentDeep, FontWeights.SemiBold), Body(m.Say, Ink))), 16, AccentTint, AccentTint);

        if (MemoryTiers.MediaLocked(m, _assessment.Industry, _assessment.Expected.GetValueOrDefault(m.Role)) is { } why)
        {
            var locked = CardBorder(Lead(14, Glyph("\uE72E", 22, GreyInk),
                Stack(6, H3("Not on this Surface"), Id(Body(why, Ink), "media-locked-text"))), 20, Faint);
            view.Root = Stack(16, head, say, locked);
            return view;
        }

        FrameworkElement sample;
        if (m.Kind == MediaKind.Photo)
        {
            var image = new Image { Stretch = Stretch.Uniform, MaxHeight = 420, HorizontalAlignment = HorizontalAlignment.Left };
            if (File.Exists(m.AssetPath)) image.Source = new BitmapImage(new Uri(m.AssetPath));
            sample = Named(image, "media-image", "Sample photo: " + m.Title);
        }
        else
        {
            double seconds = 0;
            try
            {
                var (rate, pcm) = Wav.ReadMono(m.AssetPath);
                seconds = pcm.Length / (double)rate;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                AppPaths.LogError($"Read {m.Asset}", exception);
            }
            view.Play = Named(Secondary(PlayLabel), "media-play", $"{PlayLabel} for {m.Title}");
            view.Play.IsEnabled = seconds > 0;
            view.Play.Click += (_, _) => TogglePlayback(view);
            sample = CardBorder(Lead(12, Glyph("\uE767", 22),
                Stack(8, Text(seconds > 0 ? $"Voice note · {Format.Seconds(seconds)}" : "The recording is missing from this copy of the kit.", 14, Ink, FontWeights.SemiBold),
                    view.Play)), 16, Faint);
        }

        view.Run = Named(Primary("Run on this Surface"), "run-media-" + m.Id, "Run " + m.Title);
        view.Run.Click += async (_, _) => await RunMediaAsync(view);
        view.Stop = Named(Secondary("Stop"), "stop-media-" + m.Id, "Stop " + m.Title);
        view.Stop.Click += (_, _) => view.Cts?.Cancel();
        view.Ring = new ProgressRing { IsActive = false, Width = 22, Height = 22 };
        view.ModelLine = Id(Small(""), "media-model-line");
        var left = CardBorder(Stack(12,
            Text(m.Kind == MediaKind.Photo ? "The photo" : "The recording", 15, Ink, FontWeights.SemiBold),
            sample,
            Small(m.SampleNote),
            Row(10, view.Run, view.Stop, view.Ring),
            view.ModelLine), 20);

        view.Heard = Id(new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 150,
            MaxHeight = 280,
            FontSize = 13,
            PlaceholderText = m.Kind == MediaKind.Photo
                ? "What the vision model reads on the photo appears here, as it reads."
                : "What the speech model hears appears here, part by part.",
        }, "media-heard");
        ScrollViewer.SetVerticalScrollBarVisibility(view.Heard, ScrollBarVisibility.Auto);
        view.Output = Id(new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 260,
            FontSize = 13,
            PlaceholderText = "Then the workflow writes the draft from it, live on this Surface. A professional reviews it before it's used.",
        }, "media-output");
        ScrollViewer.SetVerticalScrollBarVisibility(view.Output, ScrollBarVisibility.Auto);
        view.Metrics = Id(Set(Small("", AccentDeep), t => t.FontWeight = FontWeights.SemiBold), "media-metrics");
        var right = CardBorder(Stack(12,
            Text(m.Kind == MediaKind.Photo ? "What the model read" : "What the model heard", 15, Ink, FontWeights.SemiBold),
            view.Heard,
            Text("Draft", 15, Ink, FontWeights.SemiBold),
            view.Output,
            view.Metrics), 20);
        view.Root = Stack(16, head, say, new AdaptiveGrid(460, 2).With(left, right));
        return view;
    }

    private void RefreshMediaControls()
    {
        var writer = _engine?.Role(IndustryRunner.Role);
        foreach (var view in _mediaViews.Values)
        {
            if (view.Run is null || view.Stop is null || view.Ring is null || view.ModelLine is null) continue;
            var m = view.Media;
            var reader = _engine?.Role(m.Role);
            // The plan can load a model this sample doesn't take (with downloads off, say); the line says which one it needs.
            bool takes = reader is null || m.Accepts(reader.Inner.Choice.Alias);
            bool running = view.Cts is not null;
            view.Run.IsEnabled = !_demoBusy && reader is not null && takes && writer is not null && _sample is null;
            view.Stop.IsEnabled = running;
            view.Ring.IsActive = running;
            view.ModelLine.Text = true switch
            {
                _ when _sample is not null => _assessment.Expected.GetValueOrDefault(m.Role) is { } r && _assessment.Industry is { } i
                    ? $"Simulated device: a real one reads it with {r.Summary} and drafts with {i.Summary}. Live runs need a real Surface."
                    : "Simulated device: live runs need a real Surface.",
                _ when reader is not null && !takes => m.NeedsReader(reader.Label),
                _ when reader is not null && writer is not null =>
                    $"{(m.Kind == MediaKind.Photo ? "Reads" : "Listens")} with {reader.Short}; drafts with {writer.Short}. Ready.",
                _ when reader is null && _roles.TryGetValue(m.Role, out var readerStatus) => readerStatus.Text,
                _ when writer is null && _roles.TryGetValue(IndustryRunner.Role, out var writerStatus) => "Workflow model: " + writerStatus.Text,
                _ => "Waiting for local AI.",
            };
        }
    }

    /// <summary>Reads the sample with the vision or speech model, streaming what it reads, then streams the workflow's draft from it.
    /// The reading is scored against the sample's real words, and the reading and the draft must both keep the sample's key facts.</summary>
    private async Task RunMediaAsync(MediaView view)
    {
        if (_demoBusy || view.Heard is null || view.Output is null || view.Metrics is null) return;
        var m = view.Media;
        var writer = _engine?.Role(IndustryRunner.Role);
        bool thinks = writer is not null && IndustryRunner.Thinks(writer);
        StopPlayback();
        _demoBusy = true;
        view.Cts = new CancellationTokenSource();
        view.Error = null;
        view.Last = null;
        view.Heard.Text = "";
        view.Output.Text = "";
        view.Metrics.Foreground = AccentDeep;
        view.Metrics.Text = m.Kind == MediaKind.Photo ? "Reading the photo on this Surface..." : "Listening to the recording on this Surface...";
        RefreshDemoControls();
        RefreshIndustryControls();

        var heardBox = view.Heard;
        var output = view.Output;
        var metrics = view.Metrics;
        var heard = new StringBuilder();
        var draft = new StringBuilder();
        int heardPending = 0;
        int draftPending = 0;
        void OnHeard(string piece)
        {
            lock (heard) heard.Append(piece);
            if (Interlocked.Exchange(ref heardPending, 1) == 0)
                DispatcherQueue.TryEnqueue(() =>
                {
                    Volatile.Write(ref heardPending, 0);
                    lock (heard) heardBox.Text = heard.ToString();
                });
        }
        void OnDraft(string piece)
        {
            lock (draft) draft.Append(piece);
            if (Interlocked.Exchange(ref draftPending, 1) == 0)
                DispatcherQueue.TryEnqueue(() =>
                {
                    Volatile.Write(ref draftPending, 0);
                    lock (draft) output.Text = draft.ToString();
                });
        }
        void OnStage(string stage)
        {
            if (stage != "draft") return;
            DispatcherQueue.TryEnqueue(() =>
            {
                lock (heard) heardBox.Text = heard.ToString();
                if (view.Cts is not null)
                    metrics.Text = thinks ? "Thinking it through on this Surface, then writing the draft..." : "Writing the draft on this Surface...";
            });
        }

        var engine = _sample is null ? _engine : null;
        var token = view.Cts.Token;
        using var awake = new KeepAwake();
        try
        {
            var run = await Task.Run(() => MediaRunner.RunAsync(engine, m, OnHeard, OnDraft, OnStage, token), token);
            view.Last = run;
            view.Heard.Text = run.Heard;
            view.Output.Text = run.Draft?.Text ?? "";
            var lines = new List<string> { run.ReadSummary };
            if (run.Draft?.Result is { } result) lines.Add("Draft: " + result.Summary + (result.Cancelled ? " · stopped" : " · nothing left this PC"));
            if (run.Note.Length > 0) lines.Add(run.Note);
            view.Metrics.Text = string.Join("\n", lines);
            if (!run.Ok) view.Metrics.Foreground = AmberInk;
        }
        catch (OperationCanceledException)
        {
            view.Metrics.Text = "Stopped.";
        }
        catch (Exception exception)
        {
            AppPaths.LogError($"Media {m.Id}", exception);
            view.Error = exception.Message;
            view.Metrics.Text = Format.FirstLine(exception.Message);
            view.Metrics.Foreground = RedInk;
        }
        finally
        {
            view.Cts.Dispose();
            view.Cts = null;
            _demoBusy = false;
            RefreshDemoControls();
            RefreshIndustryControls();
        }
    }

    /// <summary>Plays the sample recording through the PC's speakers, or stops it.</summary>
    private void TogglePlayback(MediaView view)
    {
        bool same = _playing == view;
        StopPlayback();
        if (same || view.Play is null || !File.Exists(view.Media.AssetPath)) return;
        try
        {
            if (_player is null)
            {
                _player = new Windows.Media.Playback.MediaPlayer();
                _player.MediaEnded += (_, _) => DispatcherQueue.TryEnqueue(StopPlayback);
                _player.MediaFailed += (_, e) =>
                {
                    AppPaths.Log($"Playing the recording failed: {e.Error} {e.ErrorMessage}");
                    DispatcherQueue.TryEnqueue(StopPlayback);
                };
            }
            _playerSource = Windows.Media.Core.MediaSource.CreateFromUri(new Uri(view.Media.AssetPath));
            _player.Source = _playerSource;
            _player.Play();
            _playing = view;
            view.Play.Content = "Stop playing";
        }
        catch (Exception exception)
        {
            AppPaths.LogError("Play recording", exception);
            StopPlayback();
        }
    }

    private void StopPlayback()
    {
        if (_playing?.Play is { } button) button.Content = PlayLabel;
        _playing = null;
        try
        {
            if (_player is not null)
            {
                _player.Pause();
                _player.Source = null;
            }
            _playerSource?.Dispose();
        }
        catch (Exception exception) { AppPaths.LogError("Stop recording", exception); }
        _playerSource = null;
    }

    private void ShutdownMedia()
    {
        foreach (var view in _mediaViews.Values) view.Cts?.Cancel();
        if (_player is null) return;
        try
        {
            _player.Pause();
            _player.Source = null;
            _playerSource?.Dispose();
            _player.Dispose();
        }
        catch (Exception exception) { AppPaths.LogError("Close player", exception); }
        _player = null;
        _playerSource = null;
    }
}
