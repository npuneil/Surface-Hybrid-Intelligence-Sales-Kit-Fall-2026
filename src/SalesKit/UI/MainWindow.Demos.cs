using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using static SalesKit.UI.Ui;

namespace SalesKit.UI;

internal sealed partial class MainWindow
{
    private sealed class DemoView
    {
        internal required DemoSpec Spec { get; init; }
        internal required DemoState State { get; init; }
        internal FrameworkElement Root { get; set; } = new Grid();
        internal TextBox? Input { get; set; }
        internal TextBox? Output { get; set; }
        internal TextBlock? Metrics { get; set; }
        internal TextBlock? ModelLine { get; set; }
        internal TextBlock? RunsOn { get; set; }
        internal Button? Run { get; set; }
        internal Button? Stop { get; set; }
        internal ProgressRing? Ring { get; set; }
        internal StackPanel? RouteHost { get; set; }
        internal CancellationTokenSource? Cts { get; set; }
        internal DemoRun? Last { get; set; }
        internal string? Error { get; set; }
    }

    private readonly Dictionary<DemoId, DemoView> _demoViews = [];
    private readonly Dictionary<DemoId, Button> _chips = [];
    private readonly ContentControl _demoHost = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch };
    private DemoId _selected = DemoId.Recap;
    private DemoId? _openedOn;
    private bool _demoBusy;

    private FrameworkElement BuildDemosPage()
    {
        var chips = new AdaptiveGrid(240, 4).With(_assessment.Ordered.Select(d => DemoChip(Demos.Get(d.Id))).ToArray());
        SelectDemo(_assessment.Ordered.First(d => d.Available).Id);
        _openedOn = _selected;
        return Page(Stack(20,
            Stack(4, H2("Live demos"),
                Body("Each demo runs on this Surface and is measured live. Demos this Surface can't run are greyed out, with the Surface that runs them." +
                    (_assessment.NpuFirst ? " This Surface leads with its NPU, so the NPU demo comes first." : ""))),
            chips,
            _demoHost));
    }

    private string ShortReason(DemoState state) => true switch
    {
        _ when NeedsArm64Kit(state.Reason) => "This Surface runs it with the Arm64 kit.",
        _ when BiggerUltra(state) is { } ultra => $"Runs on {ultra}.",
        _ when state.Tier == TierId.Builder => "Runs on Surface Laptop Ultra.",
        _ when state.Tier == TierId.CopilotPlus => "Runs on a Copilot+ PC with Snapdragon X or Intel Core Ultra.",
        _ => "Needs 8 GB of memory or more.",
    };

    /// <summary>Where the demo's model runs: the loaded model, else the live plan, else the plan worked out from the device catalog.</summary>
    private string RunsOnText(DemoView view)
    {
        var spec = view.Spec;
        if (!view.State.Available) return spec.WhereItRuns;
        string role = DemoRunner.RoleFor(spec.Id);
        string? where = _engine?.Role(role) is { } model ? $"{model.Label} on the {LoadedModel.DeviceWord(model.Device)}"
            : _engine?.PlanFor(role) is { Ok: true } plan ? $"{plan.Label} on the {LoadedModel.DeviceWord(plan.Device)}"
            : view.State.Expected is { } expected ? $"{expected.Title} on the {expected.Device}"
            : null;
        if (spec.Id == DemoId.Router) return where is null ? spec.WhereItRuns : $"Policy instantly; local answers: {where}";
        return where ?? spec.WhereItRuns;
    }

    /// <summary>"Surface Laptop Ultra with 32 GB or more" for the code demo on a Surface Laptop Ultra too small for a code model, else null.</summary>
    private string? BiggerUltra(DemoState state) =>
        state.Id == DemoId.Code && _assessment.Hardware.Profile.PcClass == "builder" && MemoryTiers.CodeFromGb is { } gb
            ? $"Surface Laptop Ultra with {gb} GB or more"
            : null;

    /// <summary>Where to show a greyed demo: the tier's device, or a bigger Surface Laptop Ultra when this one is too small for the code model.</summary>
    private string ShowOn(DemoState state, Tier tier) => BiggerUltra(state) ?? tier.Device;

    private FrameworkElement DemoChip(DemoSpec spec)
    {
        var state = _assessment.Demo(spec.Id);
        var tier = _assessment.TierOf(state.Tier);
        var content = Stack(6,
            Row(8, Glyph(spec.Glyph, 18, state.Available ? Accent : GreyInk), Text(spec.Title, 15, Ink, FontWeights.SemiBold)),
            Text(tier.Name, 12, state.Available ? AccentDeep : GreyInk, FontWeights.SemiBold),
            Small(state.Available ? spec.OneLiner : ShortReason(state)));
        content.Opacity = state.Available ? 1 : 0.55;
        var body = Stack(8, content);
        if (!state.Available) body.Children.Add(GlyphPill("\uE72E", NeedsArm64Kit(state.Reason) ? "Needs the Arm64 kit" : "Not on this Surface", GreyTint, GreyInk));
        var button = new Button
        {
            Content = body,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(16, 14, 16, 14),
            CornerRadius = new CornerRadius(12),
            Background = state.Available ? Card : Faint,
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
        };
        button.Click += (_, _) => SelectDemo(spec.Id);
        _chips[spec.Id] = button;
        return Named(button, "demo-chip-" + spec.Id, spec.Title + (state.Available ? "" : " (not on this Surface)"));
    }

    internal void SelectDemo(DemoId id)
    {
        _selected = id;
        if (!_demoViews.TryGetValue(id, out var view))
        {
            view = BuildDemoView(Demos.Get(id));
            _demoViews[id] = view;
        }
        _demoHost.Content = view.Root;
        foreach (var (chipId, chip) in _chips)
        {
            bool selected = chipId == id;
            chip.BorderBrush = selected ? Accent : Line;
            chip.BorderThickness = new Thickness(selected ? 2 : 1);
        }
        RefreshDemoControls();
    }

    private DemoView BuildDemoView(DemoSpec spec)
    {
        var state = _assessment.Demo(spec.Id);
        var tier = _assessment.TierOf(state.Tier);
        var view = new DemoView { Spec = spec, State = state };
        var runsOn = Pill("Runs on: " + RunsOnText(view), GreyTint, GreyInk);
        view.RunsOn = (TextBlock)runsOn.Child;
        var head = Stack(8,
            Row(12, Glyph(spec.Glyph, 26), Id(H2(spec.Title), "demo-title")),
            Row(8, Pill(tier.Name, AccentTint, AccentDeep), Id(runsOn, "demo-runs-on")),
            Body(spec.OneLiner, Ink));
        var say = CardBorder(Lead(12, Glyph("\uE8F2", 18),
            Stack(4, Text("Say this", 13, AccentDeep, FontWeights.SemiBold), Body(spec.Say, Ink))), 16, AccentTint, AccentTint);

        if (!state.Available)
        {
            bool arm64 = NeedsArm64Kit(state.Reason);
            var locked = CardBorder(Lead(14, Glyph("\uE72E", 22, GreyInk),
                Stack(6, H3(arm64 ? "Needs the Arm64 kit" : "Not on this Surface"), Id(Body(state.Reason, Ink), "demo-locked-reason"),
                    Small(arm64 ? "This Surface runs it with the win-arm64 kit." : $"Show it on: {ShowOn(state, tier)}."))), 20, Faint);
            view.Root = Stack(16, head, locked, say);
            return view;
        }

        view.Input = Id(new TextBox
        {
            Header = spec.InputLabel,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = spec.Id == DemoId.Router ? 120 : 200,
            Text = spec.Presets[0].Text,
            FontSize = 13,
            MaxLength = Demos.MaxInputChars,
        }, "demo-input");
        ScrollViewer.SetVerticalScrollBarVisibility(view.Input, ScrollBarVisibility.Auto);
        var presets = new AdaptiveGrid(150, 5, 8).With(spec.Presets.Select((p, i) =>
        {
            var b = Secondary(p.Title);
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.Click += (_, _) =>
            {
                view.Input!.Text = p.Text;
                if (spec.Id == DemoId.Router) _ = RunDemoAsync(view);
            };
            return (FrameworkElement)Named(b, $"preset-{spec.Id}-{i}", p.Title);
        }).ToArray());
        view.Run = Named(Primary(spec.Id == DemoId.Router ? "Decide" : "Run on this Surface"), "run-" + spec.Id, "Run " + spec.Title);
        view.Run.Click += async (_, _) => await RunDemoAsync(view);
        view.Stop = Named(Secondary("Stop"), "stop-" + spec.Id, "Stop " + spec.Title);
        view.Stop.Click += (_, _) => view.Cts?.Cancel();
        view.Ring = new ProgressRing { IsActive = false, Width = 22, Height = 22 };
        view.ModelLine = Id(Small(""), "demo-model-line");
        var left = CardBorder(Stack(12,
            Text("Try it", 15, Ink, FontWeights.SemiBold),
            Small(spec.Presets.Length > 1 ? "Pick a preset or type your own." : "Use the sample or type your own."),
            presets, view.Input, Row(10, view.Run, view.Stop, view.Ring), view.ModelLine), 20);

        view.RouteHost = new StackPanel { Spacing = 8 };
        view.Output = Id(new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = spec.Id == DemoId.Router ? 120 : 260,
            FontSize = 13,
            PlaceholderText = spec.Id == DemoId.Router
                ? "When a request stays on this PC, the local answer appears here."
                : "The answer appears here, written live by the model on this Surface.",
        }, "demo-output");
        if (spec.Id == DemoId.Code) view.Output.FontFamily = Mono;
        ScrollViewer.SetVerticalScrollBarVisibility(view.Output, ScrollBarVisibility.Auto);
        view.Metrics = Id(Set(Small("", AccentDeep), t => t.FontWeight = FontWeights.SemiBold), "demo-metrics");
        var right = CardBorder(Stack(12, Text("Result", 15, Ink, FontWeights.SemiBold), view.RouteHost, view.Output, view.Metrics), 20);
        view.Root = Stack(16, head, say, new AdaptiveGrid(460, 2).With(left, right));
        return view;
    }

    private void RefreshDemoControls()
    {
        foreach (var view in _demoViews.Values)
        {
            if (view.RunsOn is not null) view.RunsOn.Text = "Runs on: " + RunsOnText(view);
            if (view.Run is null || view.Stop is null || view.Ring is null || view.ModelLine is null) continue;
            string role = DemoRunner.RoleFor(view.Spec.Id);
            var model = _engine?.Role(role);
            bool running = view.Cts is not null;
            bool router = view.Spec.Id == DemoId.Router;
            view.Run.IsEnabled = !_demoBusy && (router || (model is not null && _sample is null));
            view.Stop.IsEnabled = running;
            view.Ring.IsActive = running;
            view.ModelLine.Text = true switch
            {
                _ when router && model is not null => $"The policy needs no model. Local answers: {model.Short}.",
                _ when router => "The policy needs no model. Local answers use the everyday model once it's loaded.",
                _ when _sample is not null => view.State.Expected is { } expected
                    ? $"Simulated device: a real one runs this with {expected.Summary}. Live demos run only on a real Surface."
                    : "Simulated device: live demos run only on a real Surface.",
                _ when model is not null => $"Model: {model.Short}. Ready.",
                _ when _roles.TryGetValue(role, out var status) => status.Text,
                _ => "Waiting for local AI.",
            };
        }
    }

    /// <summary>Runs the demo with the current input, streaming the answer into the Result card.</summary>
    private async Task RunDemoAsync(DemoView view)
    {
        if (_demoBusy || view.Input is null || view.Output is null || view.Metrics is null || view.RouteHost is null) return;
        string input = view.Input.Text.Trim();
        if (input.Length == 0)
        {
            view.Metrics.Text = "Type a request or pick a preset first.";
            return;
        }
        bool check = view.Spec.Presets.Any(p => p.Text.Trim() == input);
        _demoBusy = true;
        view.Cts = new CancellationTokenSource();
        view.Error = null;
        view.Last = null;
        view.Output.Text = "";
        view.RouteHost.Children.Clear();
        view.Metrics.Foreground = AccentDeep;
        bool router = view.Spec.Id == DemoId.Router;
        if (router)
        {
            var decision = Router.Decide(input);
            ShowRoute(view, decision);
            view.Metrics.Text = decision.Route == Route.Local ? "Stays on this PC." : "";
        }
        else view.Metrics.Text = "Writing on this Surface...";
        RefreshDemoControls();
        RefreshIndustryControls();

        var text = new StringBuilder();
        int pending = 0;
        void OnText(string piece)
        {
            lock (text) text.Append(piece);
            if (Interlocked.Exchange(ref pending, 1) == 0)
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    Volatile.Write(ref pending, 0);
                    lock (text) view.Output.Text = text.ToString();
                });
            }
        }

        var engine = _sample is null ? _engine : null;
        var token = view.Cts.Token;
        using var awake = new KeepAwake();
        try
        {
            var run = await Task.Run(() => DemoRunner.RunAsync(engine, view.Spec, input, check, OnText, token), token);
            view.Last = run;
            if (run.Text.Length > 0) view.Output.Text = run.Text;
            view.Metrics.Text = run.Result is { } result
                ? result.Summary + (result.Cancelled ? " · stopped" : " · nothing left this PC")
                : router && _sample is not null && run.Route?.Route == Route.Local
                    ? "Stays on this PC. Simulated device: the answer would come from the everyday model."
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
            AppPaths.LogError($"Demo {view.Spec.Id}", exception);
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

    private static void ShowRoute(DemoView view, RouteDecision decision)
    {
        var host = view.RouteHost!;
        var (bg, fg, glyph) = decision.Route switch
        {
            Route.Local => ((Brush)GreenTint, (Brush)GreenInk, "\uE7F8"),
            Route.Cloud => (AccentTint, AccentDeep, "\uE753"),
            _ => (AmberTint, AmberInk, "\uE8AB"),
        };
        host.Children.Add(Id(GlyphPill(glyph, decision.Label, bg, fg), "route-pill"));
        host.Children.Add(H3(decision.Headline));
        foreach (string reason in decision.Reasons) host.Children.Add(Bullet(reason, Ink));
        if (decision.CloudPayload.Length > 0)
        {
            host.Children.Add(Text(decision.Route == Route.Hybrid
                ? $"What would leave the PC ({decision.Redactions} detail{(decision.Redactions == 1 ? "" : "s")} masked). Nothing is sent in this demo:"
                : "What would leave the PC. Nothing is sent in this demo:", 12, Ink, FontWeights.SemiBold));
            host.Children.Add(CardBorder(Id(Set(Text(decision.CloudPayload, 13, Ink), t => t.FontFamily = Mono), "route-payload"), 12, Faint));
        }
    }
}
