using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using static SalesKit.UI.Ui;

namespace SalesKit.UI;

internal sealed partial class MainWindow
{
    private readonly StackPanel _modelRows = new() { Spacing = 12 };
    private Button? _getReady;
    private ProgressBar? _prepareBar;
    private TextBlock? _modelsNote;

    private FrameworkElement BuildDevicePage()
    {
        var hw = _assessment.Hardware;
        var silicon = new AdaptiveGrid(240, 4).With(
            SiliconCard("\uE950", "CPU", hw.ShortCpu, $"{hw.SiliconLabel}, {hw.Architecture}", "cpu"),
            SiliconCard("\uE7F4", "GPU", hw.GpuLabel, GpuDetail(hw), "gpu"),
            SiliconCard("\uE945", "NPU", hw.NpuLabel, NpuDetail(hw), "npu"),
            SiliconCard("\uE81E", "Memory", hw.MemoryLabel, hw.HasNvidiaGpu
                ? "Unified memory, shared by the CPU and GPU, so bigger models fit."
                : "Shared by the CPU, GPU and NPU. Local models use part of it.", "memory"));
        var tiers = new AdaptiveGrid(300, 3).With(_assessment.Tiers.Select(TierCard).ToArray());
        return Page(Stack(26,
            BuildHero(),
            Section("The silicon", hw.IsSimulated ? "Sample values for the simulated Surface." : "Read from this PC when the kit opened.", silicon),
            Section("What this Surface can show", "Three tiers of the Surface AI story. Greyed tiers need a different Surface; the card says which.", tiers),
            BuildModelsCard()));
    }

    private static StackPanel Section(string title, string subtitle, UIElement content) =>
        Stack(12, Stack(4, H2(title), Body(subtitle)), content);

    private FrameworkElement BuildHero()
    {
        var hw = _assessment.Hardware;
        var (classBg, classFg) = _assessment.Class switch
        {
            Tiers.ClassBuilder => ((Brush)Accent, (Brush)White),
            Tiers.ClassCopilotPlus => (GreenTint, GreenInk),
            Tiers.ClassNpu => (AmberTint, AmberInk),
            _ => (GreyTint, GreyInk),
        };
        var facts = Row(8,
            Id(Pill(_assessment.Class, classBg, classFg), "class-pill"),
            Pill(hw.Architecture, GreyTint, GreyInk),
            Pill(hw.MemoryLabel + " memory", GreyTint, GreyInk));
        var name = Id(H1(hw.DeviceLabel), "device-name");
        var stack = Stack(10, Eyebrow(_sample is null ? "This Surface" : "Simulated Surface"), name, facts, Set(Body(_assessment.ClassLine, Ink), t => t.FontSize = 16));
        if (_sample is null && !hw.IsSurface)
            stack.Children.Add(Small("This PC is not a Surface. The kit still reads its silicon and shows what it can demo."));
        string open = string.Join(", ", _assessment.Demos.Where(d => d.Available).Select(d => Demos.Get(d.Id).Title));
        stack.Children.Add(Id(Small($"Open on this Surface: {open}{(open.EndsWith('?') ? "" : ".")}", AccentDeep), "open-demos"));
        return CardBorder(stack, 28);
    }

    private static string GpuDetail(HardwareInfo hw) => hw.HasNvidiaGpu
        ? "NVIDIA RTX with CUDA: builds and runs bigger local models."
        : hw.Gpus.Count == 0 ? "No GPU reported." : "Integrated graphics: can help run small local models.";

    private static string NpuDetail(HardwareInfo hw) => true switch
    {
        _ when Tiers.NpuRunsModels(hw) && Tiers.CopilotPlusSilicon(hw) => "Copilot+ class NPU (over 40 TOPS): runs local models.",
        _ when Tiers.NpuRunsModels(hw) => "Runs small local models; below the Copilot+ class.",
        _ when hw.HasNpu && hw.Vendor == "nvidia" => "Local models on this Surface run on the RTX GPU instead.",
        _ when hw.HasNpu => "Present; the local model runtime doesn't use it yet.",
        _ => "Copilot+ PCs add an NPU over 40 TOPS.",
    };

    private static FrameworkElement SiliconCard(string glyph, string label, string value, string detail, string id) =>
        Id(CardBorder(Stack(6,
            Row(8, Glyph(glyph, 16), Text(label, 12, Accent, FontWeights.SemiBold)),
            Id(Text(value, 17, Ink, FontWeights.SemiBold), "silicon-" + id),
            Small(detail)), 18), "silicon-card-" + id);

    private FrameworkElement TierCard(Tier tier)
    {
        string glyph = tier.Id switch { TierId.Everyday => "\uE7F8", TierId.CopilotPlus => "\uE945", _ => "\uE943" };
        string demos = string.Join(", ", _assessment.Demos.Where(d => d.Tier == tier.Id).Select(d => Demos.Get(d.Id).Title));
        var top = Stack(8,
            Row(10, Glyph(glyph, 22, tier.Available ? Accent : GreyInk), H3(tier.Name)),
            Small(tier.Device),
            Body(tier.WhatItDoes, Ink),
            Small("Demos: " + demos));
        top.Opacity = tier.Available ? 1 : 0.5;
        var (label, bg, fg, statusGlyph) = !tier.Available
            ? (NeedsArm64Kit(tier.Status) ? "Needs the Arm64 kit" : "Show on another Surface", GreyTint, GreyInk, "\uE72E")
            : tier.Partial ? ("Partly on this Surface", AmberTint, AmberInk, "\uE7BA") : ("Ready on this Surface", GreenTint, GreenInk, "\uE73E");
        var status = Stack(8, GlyphPill(statusGlyph, label, bg, fg), Id(Small(tier.Status, tier.Available ? fg : Ink), $"tier-status-{tier.Id}"));
        return Id(CardBorder(Stack(16, top, status), 20, tier.Available ? Card : Faint), "tier-" + tier.Id);
    }

    /// <summary>Greyed only because the x64 kit runs under emulation on this Arm64 Surface (see Tiers.Assess).</summary>
    internal static bool NeedsArm64Kit(string reason) => reason.Contains("Arm64 kit", StringComparison.Ordinal);

    internal static Border GlyphPill(string glyph, string text, Brush background, Brush foreground) => new()
    {
        Background = background,
        CornerRadius = new CornerRadius(999),
        Padding = new Thickness(10, 3, 12, 4),
        HorizontalAlignment = HorizontalAlignment.Left,
        Child = Row(6, Set(Glyph(glyph, 12, foreground), g => g.VerticalAlignment = VerticalAlignment.Center), Text(text, 12, foreground, FontWeights.SemiBold)),
    };

    private FrameworkElement BuildModelsCard()
    {
        _getReady = Named(Primary("Get ready"), "get-ready", "Get ready: download and load the models for this Surface");
        _getReady.Click += async (_, _) => await PrepareAsync(getReady: true);
        _prepareBar = new ProgressBar { IsIndeterminate = true, Width = 220, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        _modelsNote = Small("");
        var header = Stack(4, H2("Local AI on this Surface"),
            Body("The kit loads the models this Surface's demos need when it opens. Get ready downloads any that are missing: one time per PC, a few GB."));
        RefreshModels();
        return Id(CardBorder(Stack(16, header, _modelRows, Row(14, _getReady, _prepareBar), _modelsNote), 24), "models-card");
    }

    private void RefreshModels()
    {
        if (_getReady is null || _prepareBar is null || _modelsNote is null) return;
        _modelRows.Children.Clear();
        if (_sample is not null)
        {
            string roles = string.Join(", ", _assessment.Roles.Select(r => RoleCatalog.Purpose(r).ToLowerInvariant()));
            _modelRows.Children.Add(Body(roles.Length == 0
                ? "Simulated device. That Surface would show the cloud side and the routing policy."
                : $"Simulated device. On a real one, the kit would load models for: {roles}.", Ink));
            _getReady.IsEnabled = false;
            return;
        }
        if (_roles.Count == 0)
            _modelRows.Children.Add(Body("This PC has too little memory for local models. It still shows the routing policy and the cloud side of the story.", Ink));
        foreach (var status in _roles.Values) _modelRows.Children.Add(ModelRow(status));
        _getReady.IsEnabled = !_preparing && _roles.Values.Any(s => s.Phase != RolePhase.Ready);
        _getReady.Content = _roles.Count > 0 && _roles.Values.All(s => s.Phase == RolePhase.Ready) ? "All set" : "Get ready";
        _prepareBar.Visibility = _preparing ? Visibility.Visible : Visibility.Collapsed;
        _modelsNote.Text = _engine?.State == EngineState.Unavailable ? _engine.Status : "";
    }

    private static FrameworkElement ModelRow(RoleStatus status)
    {
        var (glyph, color) = status.Phase switch
        {
            RolePhase.Ready => ("\uE73E", (Brush)GreenInk),
            RolePhase.Failed => ("\uE783", RedInk),
            RolePhase.NeedsDownload => ("\uE896", Accent),
            RolePhase.Checking or RolePhase.Loading or RolePhase.Downloading => ("\uE895", Accent),
            _ => ("\uE916", Muted),
        };
        return Id(Lead(12, Glyph(glyph, 18, color),
            Stack(2, Text(RoleCatalog.Purpose(status.Role), 14, Ink, FontWeights.SemiBold), Small(status.Text, status.Phase == RolePhase.Failed ? RedInk : Muted))),
            "model-" + status.Role);
    }
}
