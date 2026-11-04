using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using static SalesKit.UI.Ui;
using Dk = SurfaceDeviceKit;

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
            SiliconCard("\uE81E", "Memory", hw.MemoryLabel, MemoryDetail(hw), "memory"));
        var lanes = new AdaptiveGrid(280, 3).With(hw.Profile.Lanes.Select(LaneCard).ToArray());
        var tiers = new AdaptiveGrid(300, 3).With(_assessment.Tiers.Select(TierCard).ToArray());
        return Page(Stack(26,
            BuildHero(),
            Section("The silicon", hw.IsSimulated ? "Sample values for the simulated Surface." : "Read from this PC when the kit opened.", silicon),
            Section("Where local AI runs", LanesSubtitle(hw), lanes),
            Section("What this Surface can show", "Three tiers of the Surface AI story. Greyed tiers need a different Surface; the card says which.", tiers),
            BuildModelsCard(),
            BuildCapabilities()));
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
            Tiers.ClassGpu => (AccentTint, AccentDeep),
            Tiers.ClassNpu => (AmberTint, AmberInk),
            _ => (GreyTint, GreyInk),
        };
        var facts = Row(8,
            Id(Pill(_assessment.Class, classBg, classFg), "class-pill"),
            Pill(hw.Architecture, GreyTint, GreyInk),
            Pill(hw.MemoryLabel + " memory", GreyTint, GreyInk));
        if (_assessment.NpuFirst) facts.Children.Add(Id(GlyphPill("\uE945", "NPU first", GreenTint, GreenInk), "npu-first"));
        var name = Id(H1(hw.DeviceLabel), "device-name");
        var stack = Stack(10, Eyebrow(_sample is null ? "This Surface" : "Simulated Surface"), name, facts, Set(Body(_assessment.ClassLine, Ink), t => t.FontSize = 16));
        if (_sample is null && !hw.IsSurface)
            stack.Children.Add(Small("This PC is not a Surface. The kit still reads its silicon and shows what it can demo."));
        var open = _assessment.Ordered.Where(d => d.Available).Select(d => Demos.Get(d.Id).Title).ToList();
        string list = string.Join(", ", open);
        stack.Children.Add(Id(Small($"Open on this Surface{(_assessment.NpuFirst ? ", NPU demo first" : "")}: {list}{(list.EndsWith('?') ? "" : ".")}", AccentDeep), "open-demos"));
        stack.Children.Add(Id(Small(PackageLine(hw)), "package-name"));
        return CardBorder(stack, 28);
    }

    private static string PackageLine(HardwareInfo hw)
    {
        string want = KitPackage.Recommended(hw);
        if (hw.IsSimulated) return $"Kit package for this Surface: {KitPackage.Describe(want)}.";
        string line = $"Kit package: {KitPackage.Describe(KitPackage.Name)}";
        return KitPackage.Silicon == "any" || KitPackage.Name == want ? line + "." : $"{line}. This PC matches the {KitPackage.Describe(want)} package.";
    }

    private static string GpuDetail(HardwareInfo hw)
    {
        var lane = hw.Lane("gpu");
        var gpu = hw.Gpus.FirstOrDefault(g => g.Name == lane.Device);
        if (hw.Gpus.Count == 0) return "No GPU reported.";
        if (!lane.Available) return lane.Note;
        return lane.Kind switch
        {
            "gpu-unified" when lane.Vendor == "nvidia" => "NVIDIA RTX with CUDA and unified memory: builds and runs bigger local models.",
            "gpu-discrete" when lane.Vendor == "nvidia" => $"NVIDIA RTX with CUDA and {gpu?.VramGb ?? 0:0} GB of its own memory: runs local models fast.",
            "gpu-discrete" => $"Dedicated graphics with {gpu?.VramGb ?? 0:0} GB of its own memory: runs small local models.",
            _ => "Integrated graphics: runs small local models from system memory.",
        };
    }

    private static string NpuDetail(HardwareInfo hw)
    {
        var lane = hw.Lane("npu");
        if (lane.Available)
            return $"{(lane.RatedTops is { } tops ? $"Rated {tops:0} TOPS (vendor figure)" : "Copilot+ class")}: runs local language models with {EpList(lane)}.";
        if (!hw.IsEmulated && hw.Profile.Cpu.Vendor == "nvidia") return "Local models on this Surface run on the RTX GPU instead.";
        if (!hw.HasNpu) return hw.Profile.Cpu.Vendor is "qualcomm" or "intel" ? lane.Note : "Copilot+ PCs add an NPU with 40+ TOPS.";
        return lane.Note;
    }

    private static string MemoryDetail(HardwareInfo hw)
    {
        var gpuLane = hw.Lane("gpu");
        if (hw.Profile.Cpu.UnifiedMemory) return "Unified memory, shared by the CPU and GPU, so bigger models fit.";
        if (gpuLane.Kind == "gpu-discrete") return "System memory for the CPU; the GPU has its own memory for models.";
        return "Shared by the CPU, GPU and NPU. Local models use part of it.";
    }

    private static string EpList(Dk.LaneInfo lane) =>
        lane.Eps.Count == 0 ? "no runtime" : string.Join(" or ", lane.Eps.Select(RoleCatalog.EpLabel).Distinct());

    private static string LanesSubtitle(HardwareInfo hw) => hw.Profile.DeviceClass switch
    {
        "npu-first" => "This Surface leads with its NPU: the demos run there first, quietly and on battery. The GPU and CPU are the fallback.",
        "gpu-first" => "This Surface leads with its NVIDIA GPU (CUDA) for speed and bigger models. The CPU is the fallback.",
        "igpu-first" => "This Surface runs small models on its integrated GPU first, then the CPU.",
        _ => "This Surface runs small models on its CPU.",
    } + (hw.IsSimulated ? "" : " Where each model really lands shows under Local AI below.");

    private FrameworkElement LaneCard(Dk.LaneInfo lane)
    {
        var hw = _assessment.Hardware;
        string glyph = lane.Id switch { "npu" => "\uE945", "gpu" => "\uE7F4", _ => "\uE950" };
        bool leads = lane.Available && hw.Profile.Lanes.First(l => l.Available).Id == lane.Id;
        var head = Row(8, Glyph(glyph, 16, lane.Available ? Accent : GreyInk),
            Text(lane.Id.ToUpperInvariant(), 12, lane.Available ? Accent : GreyInk, FontWeights.SemiBold));
        string device = lane.Device.Length > 0 ? HardwareInfo.Clean(lane.Device) : lane.Id == "npu" ? "No NPU found" : "Not found";
        var body = Stack(6, head, Id(Text(device, 16, Ink, FontWeights.SemiBold), $"lane-device-{lane.Id}"));
        if (lane.Available)
        {
            body.Children.Add(Small($"Up to {lane.BudgetGb:0.#} GB for models, through {EpList(lane)}."));
            var here = _assessment.Expected.Values.Where(p => p is not null && p.Lane == lane.Id).Select(p => p!)
                .GroupBy(p => p.Title)
                .Select(g => $"{g.Key} for {string.Join(" and ", g.Select(p => RoleCatalog.PurposeMidSentence(p.Role)))}")
                .ToList();
            body.Children.Add(Id(Small(here.Count > 0 ? "Planned here: " + string.Join("; ", here) + "." : "Fallback for this Surface's demos.", here.Count > 0 ? AccentDeep : Muted),
                $"lane-plan-{lane.Id}"));
        }
        else body.Children.Add(Small(lane.Note));
        body.Opacity = lane.Available ? 1 : 0.6;
        var (label, bg, fg, statusGlyph) = !lane.Available
            ? ("Not available", GreyTint, GreyInk, "\uE72E")
            : leads ? ("Leads on this Surface", GreenTint, GreenInk, "\uE73E") : ("Available", AccentTint, AccentDeep, "\uE73E");
        return Id(CardBorder(Stack(12, body, GlyphPill(statusGlyph, label, bg, fg)), 18, lane.Available ? Card : Faint), "lane-" + lane.Id);
    }

    private FrameworkElement BuildCapabilities()
    {
        var caps = _assessment.Hardware.Profile.Capabilities;
        int available = caps.Count(c => c.Status == Dk.CapabilityMatrix.Available);
        var grid = new AdaptiveGrid(300, 3).With(caps.Select(CapabilityCard).ToArray());
        var expander = new Expander
        {
            Header = Stack(2, H3("Everything the device kit found"),
                Small($"{available} of {caps.Count} capabilities available. Each one says whether it was detected, estimated from memory, or is a vendor rating.")),
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsExpanded = false,
        };
        return Named(expander, "capabilities", "Everything the device kit found");
    }

    private FrameworkElement CapabilityCard(Dk.Capability capability)
    {
        var (glyph, color) = capability.Status switch
        {
            Dk.CapabilityMatrix.Available => ("\uE73E", (Brush)GreenInk),
            Dk.CapabilityMatrix.Limited => ("\uE7BA", AmberInk),
            _ => ("\uE711", GreyInk),
        };
        string basis = capability.Basis switch
        {
            "detected" => _sample is null ? "Detected on this PC" : "From the sample profile",
            "estimated" => "Estimated from memory and model sizes",
            "vendor-rated" => "Vendor rating, not measured here",
            _ => "From the device catalog",
        };
        return Id(CardBorder(Stack(4,
            Row(8, Glyph(glyph, 14, color), Text(capability.Title, 13, Ink, FontWeights.SemiBold)),
            Small(capability.Detail, Ink),
            Small(basis)), 14), "capability-" + capability.Id);
    }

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
            if (_assessment.Roles.Length == 0)
                _modelRows.Children.Add(Body("Simulated device. That Surface would show the cloud side and the routing policy.", Ink));
            else
            {
                _modelRows.Children.Add(Body("Simulated device. On a real one, the kit would load:", Ink));
                foreach (string role in _assessment.Roles)
                {
                    string text = _assessment.Expected.GetValueOrDefault(role) is { } p
                        ? $"{p.Summary}, about {p.RequiredGb:0.#} GB while loaded." : "No model fits.";
                    _modelRows.Children.Add(ModelRow(new RoleStatus(role) { Phase = RolePhase.Waiting, Text = text }));
                }
            }
            _getReady.IsEnabled = false;
            return;
        }
        if (_roles.Count == 0)
            _modelRows.Children.Add(Body("This PC has too little memory for local models. It still shows the routing policy and the cloud side of the story.", Ink));
        foreach (var status in _roles.Values) _modelRows.Children.Add(ModelRow(status));
        _getReady.IsEnabled = !_preparing && _roles.Values.Any(s => s.Phase != RolePhase.Ready);
        _getReady.Content = _roles.Count > 0 && _roles.Values.All(s => s.Phase == RolePhase.Ready) ? "All set" : "Get ready";
        _prepareBar.Visibility = _preparing ? Visibility.Visible : Visibility.Collapsed;
        _modelsNote.Text = _engine?.State == EngineState.Unavailable ? _engine.Status
            : _engine?.ForcedLane is { } lane ? $"Test mode: every model runs on the {lane.ToUpperInvariant()} (--lane {lane})." : "";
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
