using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using static SalesKit.UI.Ui;

namespace SalesKit.UI;

internal enum RolePhase { Waiting, Checking, NeedsDownload, Downloading, Loading, Ready, Failed }

/// <summary>Where one demo role's model is on this PC, as shown on the Your Surface page.</summary>
internal sealed class RoleStatus(string role)
{
    internal string Role { get; } = role;
    internal RolePhase Phase { get; set; } = RolePhase.Waiting;
    internal string Text { get; set; } = "Waiting for local AI to start.";
    internal RolePlan? Plan { get; set; }
}

/// <summary>
/// The kit: reads the Surface it runs on, shows the tiers it can demo (greying the rest, with the Surface that runs them),
/// loads the local models those demos need and runs them live. Five pages: Your Surface, Live demos, Industries (eight workflows
/// run live), Memory tiers (what each Surface Laptop Ultra memory size and split runs, and Intel and Snapdragon Surfaces), Talk track.
/// </summary>
internal sealed partial class MainWindow : Window
{
    private readonly AppOptions _options;
    private readonly Assessment _assessment;
    private readonly SimulatedDevices.Sample? _sample;
    private readonly KitEngine? _engine;
    private readonly Dictionary<string, RoleStatus> _roles = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _closing = new();
    private readonly Grid _root = new();
    private readonly NavigationView _nav = new();
    private readonly TextBlock _engineText = Text("", 12, Muted, FontWeights.SemiBold);
    private readonly Dictionary<string, NavigationViewItem> _navItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FrameworkElement> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly double _scale;
    private bool _preparing;
    private bool _shutDown;
    private Task _autoLoad = Task.CompletedTask;

    internal MainWindow(AppOptions options)
    {
        _options = options;
        _sample = SimulatedDevices.Find(options.Simulate);
        var hardware = Program.Hardware(options);
        _assessment = Tiers.Assess(hardware);
        AppPaths.Log($"Kit started on {hardware.DeviceLabel} ({_assessment.Class}){(_sample is null ? "" : $", simulating {_sample.Id}")}");
        _engine = _sample is null ? new KitEngine(hardware, options.Lane) : null;
        foreach (string role in _assessment.Roles)
            _roles[role] = new RoleStatus(role)
            {
                Text = options.Lane is null && _assessment.Expected.GetValueOrDefault(role) is { } planned
                    ? $"Planned: {planned.Summary}. Waiting for local AI to start."
                    : "Waiting for local AI to start.",
            };
        if (_engine is not null) _engine.Changed += () => DispatcherQueue.TryEnqueue(RefreshEngine);
        uint dpi = Native.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
        _scale = dpi > 0 ? dpi / 96.0 : 1.0;

        BuildShell();
        Content = _root;
        SetUpWindow();
        Closed += (_, _) => Shutdown();
        _root.Loaded += OnLoaded;
    }

    private string Profile => _sample?.Id ?? "this-pc";

    private void SetUpWindow()
    {
        Title = AppIdentity.Title;
        string icon = Path.Combine(AppPaths.AssetsDirectory, "AppIcon.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        int width = (int)(_options.WindowWidth * _scale), height = (int)(_options.WindowHeight * _scale);
        // Screenshots keep the requested size even on a smaller screen, so every capture has the same layout.
        if (_options.ScreenshotDirectory is null)
        {
            width = Math.Min(width, area.Width);
            height = Math.Min(height, area.Height);
        }
        AppWindow.MoveAndResize(new RectInt32(area.X + Math.Max(0, (area.Width - width) / 2), area.Y + Math.Max(0, (area.Height - height) / 2), width, height));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(900 * _scale);
            presenter.PreferredMinimumHeight = (int)(600 * _scale);
            if (!_options.Windowed) presenter.Maximize();
        }
    }

    private void BuildShell()
    {
        _root.Background = Paper;
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        if (_sample is not null)
        {
            _root.Children.Add(Id(new InfoBar
            {
                IsOpen = true,
                IsClosable = false,
                Severity = InfoBarSeverity.Warning,
                Title = "Simulated device",
                Message = $"{_sample.Title}. Tiers and demos show what that Surface would see. Live AI runs only on a real Surface.",
            }, "simulated-banner"));
        }
        else if (KitPackage.Mismatch(_assessment.Hardware) is { } package)
        {
            _root.Children.Add(Id(new InfoBar
            {
                IsOpen = true,
                IsClosable = !package.Warning,
                Severity = package.Warning ? InfoBarSeverity.Warning : InfoBarSeverity.Informational,
                Title = package.Title,
                Message = package.Message,
            }, "package-banner"));
        }
        _nav.PaneDisplayMode = NavigationViewPaneDisplayMode.Top;
        _nav.IsSettingsVisible = false;
        _nav.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
        _nav.Background = Paper;
        _nav.PaneHeader = new Border
        {
            Margin = new Thickness(16, 0, 24, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Row(10, Glyph("\uE7F8", 18), Set(Text(AppIdentity.Title, 15, Ink, FontWeights.SemiBold), t => t.TextWrapping = TextWrapping.NoWrap)),
        };
        _nav.PaneFooter = new Border { Margin = new Thickness(12, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center, Child = Id(_engineText, "engine-status") };
        AddNav("device", "Your Surface", "\uE7F8");
        AddNav("demos", "Live demos", "\uE768");
        AddNav("industries", "Industries", "\uE821");
        AddNav("tiers", "Memory tiers", "\uE81E");
        AddNav("talk", "Talk track", "\uE8BD");
        _nav.SelectionChanged += (_, e) =>
        {
            if (e.SelectedItemContainer?.Tag is string tag) ShowPage(tag);
        };
        Grid.SetRow(_nav, 1);
        _root.Children.Add(_nav);
        RefreshEngineText();
    }

    private void AddNav(string tag, string label, string glyph)
    {
        var item = Named(new NavigationViewItem
        {
            Content = label,
            Tag = tag,
            Icon = new FontIcon { Glyph = glyph, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets") },
        }, "nav-" + tag, label);
        _navItems[tag] = item;
        _nav.MenuItems.Add(item);
    }

    internal void Navigate(string tag)
    {
        if (!_navItems.TryGetValue(tag, out var item)) item = _navItems["device"];
        if (!ReferenceEquals(_nav.SelectedItem, item)) _nav.SelectedItem = item;
        else ShowPage((string)item.Tag);
    }

    private void ShowPage(string tag)
    {
        if (!_pages.TryGetValue(tag, out var page))
        {
            page = tag switch
            {
                "demos" => BuildDemosPage(),
                "industries" => BuildIndustriesPage(),
                "tiers" => BuildTiersPage(),
                "talk" => BuildTalkPage(),
                _ => BuildDevicePage(),
            };
            _pages[tag] = page;
        }
        _nav.Content = page;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _root.Loaded -= OnLoaded;
        Navigate(_options.Page ?? "device");
        if (_engine is not null && !_options.NoAutoLoad && _roles.Count > 0) _autoLoad = PrepareAsync(getReady: false);
        if (_options.ScreenshotDirectory is not null) _ = RunScreenshotsAsync();
    }

    // ---------------------------------------------------------------- local AI

    private void Update(RoleStatus status, RolePhase phase, string text)
    {
        status.Phase = phase;
        status.Text = text;
        DispatcherQueue.TryEnqueue(RefreshEngine);
    }

    /// <summary>
    /// Starts Foundry Local and loads the models this Surface's open demos need. On launch it loads only models already on
    /// the PC; Get ready also downloads what is missing (execution providers and models), after the presenter confirms.
    /// </summary>
    private async Task PrepareAsync(bool getReady)
    {
        if (_engine is null || _preparing) return;
        _preparing = true;
        RefreshEngine();
        using var awake = new KeepAwake();
        var ct = _closing.Token;
        try
        {
            await Task.Run(async () =>
            {
                await _engine.InitAsync(getReady, ct);
                var open = _roles.Values.Where(s => _engine.Role(s.Role) is null).ToList();
                foreach (var status in open) Update(status, RolePhase.Checking, "Finding the best model for this Surface...");
                // Planned together so the models this Surface loads at once fit its memory.
                var plans = await _engine.PlanRolesAsync(open.Select(s => s.Role), getReady, ct);
                foreach (var status in open)
                {
                    var plan = plans[status.Role];
                    status.Plan = plan;
                    if (plan.Ok) Update(status, plan.Cached ? RolePhase.Waiting : RolePhase.NeedsDownload, plan.Summary + ".");
                    else if (getReady) Update(status, RolePhase.Failed, plan.Problem);
                    else Update(status, RolePhase.NeedsDownload, "Not on this PC yet. Select Get ready to download it.");
                }
            }, ct);

            var toLoad = _roles.Values.Where(s => s.Plan is { Ok: true } && _engine.Role(s.Role) is null).ToList();
            if (getReady)
            {
                var downloads = toLoad.Where(s => !s.Plan!.Cached).Select(s => s.Plan!).GroupBy(p => p.Model!.VariantId).Select(g => g.First()).ToList();
                if (downloads.Count > 0 && !await ConfirmDownloadAsync(downloads))
                {
                    toLoad = toLoad.Where(s => s.Plan!.Cached).ToList();
                }
            }
            await Task.Run(async () =>
            {
                foreach (var status in toLoad)
                {
                    var plan = status.Plan!;
                    Update(status, plan.Cached ? RolePhase.Loading : RolePhase.Downloading,
                        plan.Cached ? $"Loading {plan.Label} on the {LoadedModel.DeviceWord(plan.Device)}..." : $"Downloading {plan.Label} ({Format.Gb(plan.SizeGb)})...");
                    var (used, loaded) = await _engine.LoadWithFallbackAsync(plan, getReady,
                        p => Update(status, p.StartsWith("Downloading", StringComparison.Ordinal) ? RolePhase.Downloading : RolePhase.Loading, p), ct);
                    status.Plan = used;
                    if (loaded is null) Update(status, RolePhase.Failed, _engine.Problem(status.Role) ?? $"{plan.Label} could not load.");
                    else Update(status, RolePhase.Ready, ReadyText(loaded));
                }
            }, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            AppPaths.LogError("Prepare local AI", exception);
            foreach (var status in _roles.Values.Where(s => s.Phase != RolePhase.Ready))
                Update(status, RolePhase.Failed, "Local AI could not start: " + Format.FirstLine(exception.Message));
        }
        finally
        {
            _preparing = false;
            DispatcherQueue.TryEnqueue(RefreshEngine);
        }
    }

    private static string ReadyText(LoadedModel model) =>
        $"{model.Label}{(model.Params.Length > 0 ? $" ({model.Params})" : "")} on {LoadedModel.OnChip(model.Device, model.Ep)}. Ready" +
        (model.LoadSeconds + model.WarmSeconds > 0.5 ? $", loaded in {Format.Seconds(model.LoadSeconds + model.WarmSeconds)}." : ".");

    private async Task<bool> ConfirmDownloadAsync(List<RolePlan> downloads)
    {
        double total = downloads.Sum(p => p.SizeGb);
        var list = Stack(6, downloads.Select(p => (UIElement)Body(
            $"{p.Label} for {RoleCatalog.PurposeMidSentence(p.Role)}: {Format.Gb(p.SizeGb)}, runs on {LoadedModel.OnChip(p.Device, p.Ep)}", Ink)).ToArray());
        var dialog = new ContentDialog
        {
            XamlRoot = _root.XamlRoot,
            Title = $"Download {downloads.Count} model{(downloads.Count == 1 ? "" : "s")} ({Format.Gb(total)})?",
            Content = Stack(12, list, Small("One time per PC, from Microsoft's Foundry Local catalog. Plug in, use a fast network, and do it before the meeting.")),
            PrimaryButtonText = "Download and load",
            CloseButtonText = "Not now",
            DefaultButton = ContentDialogButton.Primary,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private void RefreshEngine()
    {
        if (_shutDown) return;
        RefreshEngineText();
        RefreshModels();
        RefreshDemoControls();
        RefreshIndustryControls();
    }

    private void RefreshEngineText()
    {
        int ready = _roles.Values.Count(r => r.Phase == RolePhase.Ready);
        (string text, Microsoft.UI.Xaml.Media.Brush color) = true switch
        {
            _ when _sample is not null => ("Simulated device: live AI off", AmberInk),
            _ when _roles.Count == 0 => ("Cloud and policy demos on this PC", Muted),
            _ when _engine?.State == EngineState.Unavailable => ("Local AI unavailable", RedInk),
            _ when ready == _roles.Count => ($"Local AI ready: {ready} of {_roles.Count} model{(_roles.Count == 1 ? "" : "s")}", GreenInk),
            _ when _preparing => ($"Getting local AI ready: {ready} of {_roles.Count}", AccentDeep),
            _ => ($"Local AI: {ready} of {_roles.Count} models ready", Muted),
        };
        _engineText.Text = text;
        _engineText.Foreground = color;
    }

    // ---------------------------------------------------------------- shutdown

    internal void Exit(int code)
    {
        Program.ExitCode = code;
        Shutdown();
        Application.Current.Exit();
    }

    private void Shutdown()
    {
        if (_shutDown) return;
        _shutDown = true;
        _closing.Cancel();
        foreach (var view in _demoViews.Values) view.Cts?.Cancel();
        foreach (var view in _industryViews.Values) view.Cts?.Cancel();
        if (_engine is { } engine)
        {
            try { Task.Run(() => engine.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(8)); }
            catch (Exception exception) { AppPaths.LogError("Engine dispose", exception); }
        }
    }
}
