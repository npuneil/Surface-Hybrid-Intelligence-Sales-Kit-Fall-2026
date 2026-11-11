using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static SalesKit.UI.Ui;

namespace SalesKit.UI;

internal sealed partial class MainWindow
{
    private sealed class IndustryView
    {
        internal required Workflow Workflow { get; init; }
        internal FrameworkElement Root { get; set; } = new Grid();
        internal FrameworkElement? Result { get; set; }
        internal TextBox? Input { get; set; }
        internal TextBox? Output { get; set; }
        internal TextBlock? Metrics { get; set; }
        internal TextBlock? ModelLine { get; set; }
        internal Button? Run { get; set; }
        internal Button? Stop { get; set; }
        internal ProgressRing? Ring { get; set; }
        internal CancellationTokenSource? Cts { get; set; }
        internal IndustryRun? Last { get; set; }
        internal string? Error { get; set; }
    }

    private readonly Dictionary<string, IndustryView> _industryViews = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Button> _industryChips = new(StringComparer.Ordinal);
    private readonly ContentControl _industryHost = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch };
    private string _industrySelected = Industries.All[0].Id;
    private TextBlock? _industryModelText;

    /// <summary>Eight everyday jobs, one per industry, run live with fictional data; and which model runs them on each Surface.</summary>
    private FrameworkElement BuildIndustriesPage()
    {
        var chips = new AdaptiveGrid(230, 4).With(Industries.All.Select(IndustryChip).ToArray());
        _industryModelText = Id(Body(IndustryModelText(), Ink), "industry-model-text");
        var model = Id(CardBorder(Lead(12, Glyph("\uE950", 20),
            Stack(4, Text("The workflow model on this Surface", 13, AccentDeep, FontWeights.SemiBold), _industryModelText)), 16, AccentTint, AccentTint), "industry-model");
        SelectIndustry(_industrySelected);
        return Page(Stack(20,
            Stack(4, Id(H2("Industry workflows"), "industries-title"),
                Body((_assessment.Industry is null
                        ? $"Eight everyday jobs, one per industry, that run live on {MemoryTiers.WorkflowsRunOn()}. "
                        : "Eight everyday jobs, one per industry, run live on this Surface. ") +
                    "Every company, person and record in them is fictional, nothing leaves the PC, and each answer is a draft for a professional to review. " +
                    "Four of them also start from a photo of handwritten notes or a voice note: see Photo and voice.")),
            model,
            chips,
            _industryHost,
            BuildMediaSection(),
            Section("Where the workflows run",
                "The same eight workflows on every Surface Laptop Ultra split and on Intel and Snapdragon Surfaces. Worked out from the device kit's " +
                "catalog the same way the kit plans this Surface; Memory tiers shows each split.", WorkflowTable())));
    }

    /// <summary>", shared with everyday drafting": the other demo whose model the workflows use on this Surface, if any.</summary>
    private string SharedWith(Placement p)
    {
        string? role = new[] { "draft", "code", "npu" }.FirstOrDefault(r => _assessment.Expected.GetValueOrDefault(r)?.Key == p.Key);
        return role is null ? "" : $", shared with {RoleCatalog.PurposeMidSentence(role)}";
    }

    /// <summary>Why the workflows don't run on this Surface, and where to show them instead.</summary>
    private string WorkflowsElsewhere(string them) =>
        $"{MemoryTiers.WorkflowsMissing(_assessment.IndustryAlone)} Show {them} on {MemoryTiers.WorkflowsRunOn()}.";

    private string IndustryModelText()
    {
        if (_sample is not null)
            return _assessment.Industry is { } p
                ? $"Simulated device: a real one runs the workflows with {p.Summary}{SharedWith(p)}. Live runs need a real Surface."
                : "Simulated device: " + WorkflowsElsewhere("them");
        if (_engine?.Role(IndustryRunner.Role) is { } model)
            return $"{model.Short}. Ready." + (IndustryRunner.Thinks(model) ? " It thinks before it writes, so each draft starts after a short pause." : "");
        if (_roles.TryGetValue(IndustryRunner.Role, out var status)) return status.Text;
        return _assessment.Industry is { } e
            ? $"Planned: {e.Summary}{SharedWith(e)}. Use Get ready on the Your Surface page."
            : WorkflowsElsewhere("them");
    }

    private FrameworkElement IndustryChip(Workflow w)
    {
        var button = ChipButton(Stack(6,
            Row(8, Glyph(w.Glyph, 18), Text(w.Industry, 15, Ink, FontWeights.SemiBold)),
            Text(w.Title, 12, AccentDeep, FontWeights.SemiBold),
            Small(w.OneLiner)));
        button.Click += (_, _) => SelectIndustry(w.Id);
        _industryChips[w.Id] = button;
        return Named(button, "industry-chip-" + w.Id, $"{w.Industry}: {w.Title}");
    }

    /// <summary>A card-like button for picking a workflow; the selected one gets an accent border.</summary>
    private static Button ChipButton(UIElement content) => new()
    {
        Content = content,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Left,
        VerticalContentAlignment = VerticalAlignment.Top,
        Padding = new Thickness(16, 14, 16, 14),
        CornerRadius = new CornerRadius(12),
        Background = Card,
        BorderBrush = Line,
        BorderThickness = new Thickness(1),
    };

    internal void SelectIndustry(string id)
    {
        var workflow = Industries.Find(id) ?? Industries.All[0];
        _industrySelected = workflow.Id;
        if (!_industryViews.TryGetValue(workflow.Id, out var view))
        {
            view = BuildIndustryView(workflow);
            _industryViews[workflow.Id] = view;
        }
        _industryHost.Content = view.Root;
        foreach (var (chipId, chip) in _industryChips)
        {
            bool selected = chipId == workflow.Id;
            chip.BorderBrush = selected ? Accent : Line;
            chip.BorderThickness = new Thickness(selected ? 2 : 1);
        }
        RefreshIndustryControls();
    }

    private IndustryView BuildIndustryView(Workflow w)
    {
        var view = new IndustryView { Workflow = w };
        var head = Stack(8,
            Row(12, Glyph(w.Glyph, 26), Id(H2(w.Title), "industry-title")),
            Row(8, Pill(w.Industry, AccentTint, AccentDeep), Pill(w.Company + " (fictional)", GreyTint, GreyInk)),
            Body(w.OneLiner, Ink),
            Small("For " + w.Personas.ToLowerInvariant() + "."));
        var say = CardBorder(Lead(12, Glyph("\uE8F2", 18),
            Stack(4, Text("Say this", 13, AccentDeep, FontWeights.SemiBold), Body(w.Say, Ink))), 16, AccentTint, AccentTint);
        var why = CardBorder(Stack(8, new UIElement[] { Text("Why it runs on the PC", 15, Ink, FontWeights.SemiBold) }
            .Concat(w.WhyLocal.Select(line => (UIElement)Bullet(line, Ink)))
            .Append(Lead(10, Glyph("\uE943", 16), Body(w.Builder, Ink))).ToArray()), 20);

        if (_assessment.Industry is null)
        {
            var locked = CardBorder(Lead(14, Glyph("\uE72E", 22, GreyInk),
                Stack(6, H3("Not on this Surface"), Id(Body(WorkflowsElsewhere("it"), Ink), "industry-locked-text"))), 20, Faint);
            view.Root = Stack(16, head, say, locked, why);
            return view;
        }

        view.Input = Id(new TextBox
        {
            Header = w.InputLabel,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 260,
            Text = w.Preset.Text,
            FontSize = 13,
            MaxLength = Demos.MaxInputChars,
        }, "industry-input");
        ScrollViewer.SetVerticalScrollBarVisibility(view.Input, ScrollBarVisibility.Auto);
        var sample = Named(Secondary("Use the sample"), "sample-industry-" + w.Id, "Use the sample for " + w.Title);
        sample.Click += (_, _) => view.Input!.Text = w.Preset.Text;
        view.Run = Named(Primary("Run on this Surface"), "run-industry-" + w.Id, "Run " + w.Title);
        view.Run.Click += async (_, _) => await RunIndustryAsync(view);
        view.Stop = Named(Secondary("Stop"), "stop-industry-" + w.Id, "Stop " + w.Title);
        view.Stop.Click += (_, _) => view.Cts?.Cancel();
        view.Ring = new ProgressRing { IsActive = false, Width = 22, Height = 22 };
        view.ModelLine = Id(Small(""), "industry-model-line");
        var left = CardBorder(Stack(12,
            Text("Try it", 15, Ink, FontWeights.SemiBold),
            Small($"The sample ({w.Preset.Title}) is fictional. Edit it or paste your own notes."),
            view.Input, Row(10, view.Run, view.Stop, sample, view.Ring), view.ModelLine), 20);

        view.Output = Id(new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 320,
            FontSize = 13,
            PlaceholderText = "The draft appears here, written live by the model on this Surface. A professional reviews it before it's used.",
        }, "industry-output");
        ScrollViewer.SetVerticalScrollBarVisibility(view.Output, ScrollBarVisibility.Auto);
        view.Metrics = Id(Set(Small("", AccentDeep), t => t.FontWeight = FontWeights.SemiBold), "industry-metrics");
        var right = CardBorder(Stack(12, Text("Draft", 15, Ink, FontWeights.SemiBold), view.Output, view.Metrics), 20);
        view.Result = new AdaptiveGrid(460, 2).With(left, right);
        view.Root = Stack(16, head, say, view.Result, why);
        return view;
    }

    private void RefreshIndustryControls()
    {
        if (_industryModelText is not null) _industryModelText.Text = IndustryModelText();
        var model = _engine?.Role(IndustryRunner.Role);
        foreach (var view in _industryViews.Values)
        {
            if (view.Run is null || view.Stop is null || view.Ring is null || view.ModelLine is null) continue;
            bool running = view.Cts is not null;
            view.Run.IsEnabled = !_demoBusy && model is not null && _sample is null;
            view.Stop.IsEnabled = running;
            view.Ring.IsActive = running;
            view.ModelLine.Text = true switch
            {
                _ when _sample is not null => _assessment.Industry is { } expected
                    ? $"Simulated device: a real one runs this with {expected.Summary}. Live runs need a real Surface."
                    : "Simulated device: live runs need a real Surface.",
                _ when model is not null => $"Model: {model.Short}. Ready.",
                _ when _roles.TryGetValue(IndustryRunner.Role, out var status) => status.Text,
                _ => "Waiting for local AI.",
            };
        }
        RefreshMediaControls();
    }

    /// <summary>Runs the workflow with the current input, streaming the draft into the Draft card. The built-in sample is checked: the
    /// draft must use the workflow's sections and copy its facts.</summary>
    private async Task RunIndustryAsync(IndustryView view)
    {
        if (_demoBusy || view.Input is null || view.Output is null || view.Metrics is null) return;
        string input = view.Input.Text.Trim();
        if (input.Length == 0)
        {
            view.Metrics.Text = "Paste notes or use the sample first.";
            return;
        }
        bool check = input == view.Workflow.Preset.Text.Trim();
        var model = _engine?.Role(IndustryRunner.Role);
        bool thinks = model is not null && IndustryRunner.Thinks(model);
        _demoBusy = true;
        view.Cts = new CancellationTokenSource();
        view.Error = null;
        view.Last = null;
        view.Output.Text = "";
        view.Metrics.Foreground = AccentDeep;
        view.Metrics.Text = thinks ? "Thinking it through on this Surface, then writing..." : "Writing on this Surface...";
        RefreshDemoControls();
        RefreshIndustryControls();

        var text = new StringBuilder();
        var output = view.Output;
        var metrics = view.Metrics;
        int pending = 0;
        int started = 0;
        void OnText(string piece)
        {
            lock (text) text.Append(piece);
            bool first = piece.Length > 0 && Interlocked.Exchange(ref started, 1) == 0;
            if (Interlocked.Exchange(ref pending, 1) == 0 || first)
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    Volatile.Write(ref pending, 0);
                    lock (text) output.Text = text.ToString();
                    if (first && view.Cts is not null) metrics.Text = "Writing on this Surface...";
                });
            }
        }

        var engine = _sample is null ? _engine : null;
        var token = view.Cts.Token;
        using var awake = new KeepAwake();
        try
        {
            var run = await Task.Run(() => IndustryRunner.RunAsync(engine, view.Workflow, input, check, OnText, token), token);
            view.Last = run;
            view.Output.Text = run.Text;
            view.Metrics.Text = run.Result is { } result
                ? result.Summary + (result.Cancelled ? " · stopped" : " · nothing left this PC")
                : run.Note;
            if (!run.Ok) view.Metrics.Foreground = AmberInk;
            if (run.Missing.Length > 0) view.Metrics.Text += $" · {run.Note}";
        }
        catch (OperationCanceledException)
        {
            view.Metrics.Text = "Stopped.";
        }
        catch (Exception exception)
        {
            AppPaths.LogError($"Industry {view.Workflow.Id}", exception);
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

    /// <summary>Which model writes the drafts on each Surface Laptop Ultra split and each Intel and Snapdragon Surface: with the demo
    /// models loaded too, and on its own.</summary>
    private FrameworkElement WorkflowTable()
    {
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        int row = 0;
        void Add(FrameworkElement element, int column)
        {
            while (grid.RowDefinitions.Count <= row) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }
        void Line(string id, string label, bool mine, Placement? together, bool shared, Placement? alone)
        {
            var name = Stack(4, Text(label, 13, Ink, mine ? FontWeights.SemiBold : FontWeights.Normal));
            if (mine) name.Children.Add(GlyphPill("\uE73E", "This Surface", GreenTint, GreenInk));
            Add(name, 0);
            Add(Id(Text(MemoryTiers.Where(together) + (shared ? " (shared)" : ""), 13, Ink), "workflow-where-" + id), 1);
            Add(Text(MemoryTiers.Where(alone), 13, Ink), 2);
            row++;
        }

        Add(Text("Surface", 12, AccentDeep, FontWeights.SemiBold), 0);
        Add(Text("With the demo models loaded", 12, AccentDeep, FontWeights.SemiBold), 1);
        Add(Text("On its own", 12, AccentDeep, FontWeights.SemiBold), 2);
        row++;
        foreach (var t in MemoryTiers.Ultra)
            foreach (var s in t.Splits)
                Line(s.ProfileId, $"Surface Laptop Ultra {t.InstalledGb} GB · {MemoryTiers.Gb(s.GpuMemoryGb)} for the GPU{(s.Maximum ? " (maximum)" : "")}",
                    IsThisSurface(t, s), s.Industry, s.IndustryShared, s.IndustryAlone);
        foreach (var n in MemoryTiers.Npu)
            Line(n.ProfileId, $"{n.Surface} · {n.Chip} · {n.InstalledGb} GB", string.Equals(SampleId, n.ProfileId, StringComparison.OrdinalIgnoreCase),
                n.Industry, n.Industry is { } i && (i.Key == n.Draft?.Key || i.Key == n.Npu?.Key), n.IndustryAlone);
        return Id(CardBorder(Stack(12, grid, Small("(shared): the workflows use a model another demo already holds, so nothing more loads for them. " + MemoryTiers.Estimates)), 20),
            "workflow-table");
    }
}
