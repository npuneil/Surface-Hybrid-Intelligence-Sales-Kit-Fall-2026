using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace SalesKit.UI;

internal sealed partial class MainWindow
{
    private int _shot;

    /// <summary>
    /// Screenshot mode (--screenshot DIR): waits for local AI, captures every page (scrolling long ones) to
    /// DIR\{profile}-NN-name.png, runs the demos through UI Automation with --run-demos, checks the UI and writes
    /// DIR\{profile}-ui.json. Exits non-zero when a check fails.
    /// </summary>
    private async Task RunScreenshotsAsync()
    {
        string dir = Path.GetFullPath(_options.ScreenshotDirectory!);
        var checks = new JsonArray();
        var captures = new JsonArray();
        var runs = new JsonArray();
        int failed = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (!ok) failed++;
            checks.Add(new JsonObject { ["name"] = name, ["ok"] = ok, ["detail"] = detail });
            if (!ok) AppPaths.Log($"UI check failed: {name} {detail}");
        }
        try
        {
            Directory.CreateDirectory(dir);
            foreach (string old in Directory.GetFiles(dir, Profile + "-*.png")) File.Delete(old);
            await Task.Delay(1200);
            if (_engine is not null && _roles.Count > 0)
            {
                var done = await Task.WhenAny(_autoLoad, Task.Delay(TimeSpan.FromMinutes(15)));
                Check("local AI finished loading", done == _autoLoad, string.Join(" | ", _roles.Values.Select(r => $"{r.Role}: {r.Phase}")));
                if (_options.RunDemos)
                    foreach (var status in _roles.Values)
                        Check($"model ready: {status.Role}", status.Phase == RolePhase.Ready, status.Text);
            }

            // Your Surface
            await CapturePageAsync(dir, "device", "device", captures, Check);
            var hw = _assessment.Hardware;
            Check("device name shown", Find<TextBlock>(_root, "device-name")?.Text == hw.DeviceLabel, hw.DeviceLabel);
            Check("class pill shown", Find<Border>(_root, "class-pill") is not null, _assessment.Class);
            foreach (var tier in _assessment.Tiers)
            {
                var status = Find<TextBlock>(_root, $"tier-status-{tier.Id}");
                Check($"tier card {tier.Id}", Find<Border>(_root, "tier-" + tier.Id) is not null && status?.Text == tier.Status, tier.Status);
            }
            foreach (string id in new[] { "cpu", "gpu", "npu", "memory" })
                Check($"silicon card {id}", Find<TextBlock>(_root, "silicon-" + id)?.Text.Length > 0);
            Check("models card", Find<Border>(_root, "models-card") is not null);
            foreach (var lane in hw.Profile.Lanes)
                Check($"lane card {lane.Id}", Find<Border>(_root, "lane-" + lane.Id) is not null && Find<TextBlock>(_root, "lane-device-" + lane.Id)?.Text.Length > 0);
            Check("NPU-first pill matches the device class", (Find<Border>(_root, "npu-first") is not null) == _assessment.NpuFirst, hw.Profile.DeviceClass);
            Check("package line names this Surface's package",
                Find<TextBlock>(_root, "package-name")?.Text.Contains(KitPackage.Describe(KitPackage.Recommended(hw)), StringComparison.Ordinal) == true
                || (!hw.IsSimulated && (KitPackage.Silicon == "any" || KitPackage.Name == KitPackage.Recommended(hw))),
                Find<TextBlock>(_root, "package-name")?.Text ?? "missing");
            Check("capabilities list", Find<Expander>(_root, "capabilities") is not null);

            // Live demos: every chip, then each demo (run live with --run-demos; the router always, since it needs no model).
            Navigate("demos");
            await Task.Delay(600);
            var firstOpen = _assessment.Ordered.First(d => d.Available).Id;
            // The demo the page opened on: a tester who clicks a chip while the models load changes _selected, not this.
            Check("first open demo selected", _openedOn == firstOpen, $"{_openedOn}, expected {firstOpen}");
            foreach (var spec in Demos.All)
                Check($"demo chip {spec.Id}", Find<Button>(_root, "demo-chip-" + spec.Id) is not null);
            foreach (var spec in Demos.All)
            {
                var state = _assessment.Demo(spec.Id);
                SelectDemo(spec.Id);
                await Task.Delay(500);
                var view = _demoViews[spec.Id];
                string runsOn = (Find<Border>(_root, "demo-runs-on")?.Child as TextBlock)?.Text ?? "";
                if (!state.Available)
                {
                    Check($"{spec.Id} greyed with reason", Find<TextBlock>(_root, "demo-locked-reason")?.Text == state.Reason, state.Reason);
                }
                else Check($"{spec.Id} says where it runs",
                    runsOn.Length > 12 && (spec.Id == DemoId.Router || state.Expected is null || runsOn.Contains(" on the ", StringComparison.Ordinal)), runsOn);
                if (state.Available && (spec.Id == DemoId.Router || _options.RunDemos))
                {
                    var preset = spec.Id == DemoId.Router ? spec.Presets.First(p => p.Title == "Private + big") : spec.Presets[0];
                    view.Input!.Text = preset.Text;
                    var run = Find<Button>(_root, "run-" + spec.Id);
                    Check($"{spec.Id} run button enabled", run?.IsEnabled == true, view.ModelLine?.Text ?? "");
                    if (run?.IsEnabled == true)
                    {
                        Invoke(run);
                        await Task.Delay(300);
                        var until = DateTime.UtcNow.AddMinutes(8);
                        while ((_demoBusy || view.Cts is not null) && DateTime.UtcNow < until) await Task.Delay(400);
                        bool ok = view.Error is null && view.Last?.Ok == true;
                        Check($"{spec.Id} ran", ok, view.Error ?? view.Last?.Note ?? "no result");
                        if (view.Last is { } last)
                        {
                            var node = last.Describe();
                            node["preset"] = preset.Title;
                            runs.Add(node);
                            if (spec.Id == DemoId.Router)
                            {
                                Check("router masks personal details", Find<TextBlock>(_root, "route-payload")?.Text is { } payload
                                    && !payload.Contains("Jane", StringComparison.Ordinal) && !payload.Contains("00451234", StringComparison.Ordinal), last.Route?.CloudPayload ?? "");
                            }
                            else Check($"{spec.Id} answer shown", view.Output!.Text.Length > 20 && view.Metrics!.Text.Contains(" on the ", StringComparison.Ordinal), view.Metrics!.Text);
                        }
                    }
                }
                await CapturePageAsync(dir, "demos", "demo-" + spec.Id.ToString().ToLowerInvariant(), captures, Check, scrollToEnd: state.Available);
            }

            // Industries: the model line, every chip and the workflow table; with --run-demos each workflow runs live and is captured.
            await CapturePageAsync(dir, "industries", "industries", captures, Check);
            Check("industries page shown", Find<TextBlock>(_root, "industries-title") is not null);
            Check("industry model line", _industryModelText?.Text.Length > 20, _industryModelText?.Text ?? "missing");
            foreach (var w in Industries.All)
                Check($"industry chip {w.Id}", Find<Button>(_root, "industry-chip-" + w.Id) is not null);
            foreach (string id in MemoryTiers.Ultra.SelectMany(t => t.Splits).Select(s => s.ProfileId).Concat(MemoryTiers.Npu.Select(n => n.ProfileId)))
                Check($"workflow table row {id}", Find<TextBlock>(_root, "workflow-where-" + id)?.Text.Length > 3, Find<TextBlock>(_root, "workflow-where-" + id)?.Text ?? "missing");
            foreach (var w in Industries.All)
            {
                SelectIndustry(w.Id);
                await Task.Delay(400);
                var view = _industryViews[w.Id];
                Check($"{w.Id} workflow shown", Find<TextBlock>(_root, "industry-title")?.Text == w.Title, w.Title);
                if (_assessment.Industry is null)
                {
                    Check($"{w.Id} says it is not on this Surface", view.Run is null && view.Input is null);
                    continue;
                }
                Check($"{w.Id} model line", view.ModelLine?.Text.Length > 10, view.ModelLine?.Text ?? "missing");
                if (!_options.RunDemos) continue;
                view.Input!.Text = w.Preset.Text;
                var run = Find<Button>(_root, "run-industry-" + w.Id);
                Check($"{w.Id} run button enabled", run?.IsEnabled == true, view.ModelLine?.Text ?? "");
                if (run?.IsEnabled != true) continue;
                async Task RunAndWaitAsync()
                {
                    Invoke(run);
                    await Task.Delay(300);
                    var until = DateTime.UtcNow.AddMinutes(8);
                    while ((_demoBusy || view.Cts is not null) && DateTime.UtcNow < until) await Task.Delay(400);
                }
                await RunAndWaitAsync();
                // A draft that leaves out a key detail says "Run it again", so the check does that once, as a seller would.
                IndustryRun? first = null;
                if (view.Error is null && view.Last is { Ok: false, Missing.Length: > 0 } missed)
                {
                    first = missed;
                    await RunAndWaitAsync();
                }
                Check($"{w.Id} ran", view.Error is null && view.Last?.Ok == true, (view.Error ?? view.Last?.Note ?? "no result") +
                    (first is null ? "" : $" (second try; the first missed: {string.Join(", ", first.Missing)})"));
                if (view.Last is { } last)
                {
                    var node = last.Describe();
                    if (first is not null) node["firstTry"] = first.Describe();
                    runs.Add(node);
                    Check($"{w.Id} draft shown", view.Output!.Text.Length > 80 && !view.Output.Text.Contains("<|", StringComparison.Ordinal)
                        && view.Metrics!.Text.Contains(" on the ", StringComparison.Ordinal), view.Metrics!.Text);
                }
                await CapturePageAsync(dir, "industries", "industry-" + w.Id, captures, Check, focus: view.Root);
            }

            // Photo and voice: every chip and each sample, or why it isn't on this Surface; with --run-demos each one is read (or heard)
            // and drafted live, and captured.
            Check("photo and voice section shown", Find<FrameworkElement>(_root, "media-section") is not null);
            foreach (var m in MediaWorkflows.All)
                Check($"media chip {m.Id}", Find<Button>(_root, "media-chip-" + m.Id) is not null);
            foreach (var m in MediaWorkflows.All)
            {
                SelectMedia(m.Id);
                await Task.Delay(400);
                var view = _mediaViews[m.Id];
                Check($"{m.Id} shown", Find<TextBlock>(_root, "media-title")?.Text == m.Title, m.Title);
                if (view.Run is null)
                {
                    string why = Find<TextBlock>(_root, "media-locked-text")?.Text ?? "missing";
                    Check($"{m.Id} says why it is not on this Surface",
                        why.Length > 40 && MemoryTiers.MediaLocked(m, _assessment.Industry, _assessment.Expected.GetValueOrDefault(m.Role)) == why, why);
                    continue;
                }
                Check($"{m.Id} sample shown",
                    m.Kind == MediaKind.Photo ? Find<Image>(_root, "media-image")?.Source is not null : view.Play?.IsEnabled == true, m.Asset);
                Check($"{m.Id} model line", view.ModelLine?.Text.Length > 10, view.ModelLine?.Text ?? "missing");
                if (!_options.RunDemos) continue;
                if (_engine?.Role(m.Role) is { } loadedReader && !m.Accepts(loadedReader.Inner.Choice.Alias))
                {
                    Check($"{m.Id} says which model it needs", view.ModelLine?.Text == m.NeedsReader(loadedReader.Label), view.ModelLine?.Text ?? "");
                    continue;
                }
                var run = Find<Button>(_root, "run-media-" + m.Id);
                Check($"{m.Id} run button enabled", run?.IsEnabled == true, view.ModelLine?.Text ?? "");
                if (run?.IsEnabled != true) continue;
                async Task RunMediaAndWaitAsync()
                {
                    Invoke(run);
                    await Task.Delay(300);
                    var until = DateTime.UtcNow.AddMinutes(8);
                    while ((_demoBusy || view.Cts is not null) && DateTime.UtcNow < until) await Task.Delay(400);
                }
                await RunMediaAndWaitAsync();
                // When only the draft left a detail out, the note says "Run it again", so the check does that once, as a seller would.
                MediaRun? first = null;
                if (view.Error is null && view.Last is { Ok: false, Cancelled: false, MissedInReading.Length: 0, MissedInDraft.Length: > 0 } missed
                    && missed.Heard.Length > 0)
                {
                    first = missed;
                    await RunMediaAndWaitAsync();
                }
                Check($"{m.Id} ran", view.Error is null && view.Last?.Ok == true, (view.Error ?? view.Last?.Note ?? "no result") +
                    (first is null ? "" : $" (second try; the first draft missed: {string.Join(", ", first.MissedInDraft)})"));
                if (view.Last is { } last)
                {
                    var node = last.Describe();
                    if (first is not null) node["firstTry"] = first.Describe();
                    runs.Add(node);
                    Check($"{m.Id} reading and draft shown", view.Heard!.Text.Length > 80 && view.Output!.Text.Length > 80
                        && !view.Output.Text.Contains("<|", StringComparison.Ordinal) && view.Metrics!.Text.Contains(" on the ", StringComparison.Ordinal),
                        view.Metrics!.Text);
                }
                await CapturePageAsync(dir, "industries", "media-" + m.Id, captures, Check, focus: view.Root);
            }

            // Memory tiers: every Surface Laptop Ultra size and split, the Intel and Snapdragon cards, and at most one "This Surface" mark.
            await CapturePageAsync(dir, "tiers", "tiers", captures, Check);
            Check("memory tiers page shown", Find<TextBlock>(_root, "tiers-title") is not null);
            string thisText = Find<TextBlock>(_root, "tiers-this-text")?.Text ?? "";
            Check("this Surface's memory explained", thisText.Length > 30, thisText);
            Check("say-this headlines", Find<Border>(_root, "tiers-say") is not null);
            Check("planning estimates shown", Find<TextBlock>(_root, "tiers-estimates")?.Text == MemoryTiers.Estimates);
            int marks = 0;
            string? marked = null;
            foreach (var t in MemoryTiers.Ultra)
            {
                Check($"tier card {t.InstalledGb} GB", Find<Border>(_root, $"tier-card-{t.InstalledGb}") is not null);
                foreach (var s in t.Splits)
                {
                    foreach (string row in new[] { "gpu", "code", "industry", "vision", "speech" })
                        Check($"tier {s.ProfileId} {row} row", Find<TextBlock>(_root, $"tier-{s.ProfileId}-{row}")?.Text.Length > 3,
                            Find<TextBlock>(_root, $"tier-{s.ProfileId}-{row}")?.Text ?? "missing");
                    if (Find<FrameworkElement>(_root, "tier-this-" + s.ProfileId) is not null) (marks, marked) = (marks + 1, s.ProfileId);
                }
            }
            foreach (var n in MemoryTiers.Npu)
            {
                Check($"NPU card {n.ProfileId}", Find<Border>(_root, "npu-tier-" + n.ProfileId) is not null);
                Check($"NPU card {n.ProfileId} photo and voice line", Find<TextBlock>(_root, "npu-media-" + n.ProfileId)?.Text == n.MediaRuns,
                    Find<TextBlock>(_root, "npu-media-" + n.ProfileId)?.Text ?? "missing");
            }
            string? simulatedSplit = MemoryTiers.Ultra.SelectMany(t => t.Splits).Select(s => s.ProfileId)
                .FirstOrDefault(id => string.Equals(id, SampleId, StringComparison.OrdinalIgnoreCase));
            Check("at most one split marked This Surface", simulatedSplit is null ? marks <= 1 : marks == 1 && marked == simulatedSplit, marked ?? "none");

            // Talk track
            await CapturePageAsync(dir, "talk", "talk", captures, Check);
            Check("talk track shown", Find<TextBlock>(_root, "talk-title") is not null);
            Check("no unhandled UI exceptions", Program.UnhandledCount == 0, Program.UnhandledCount.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception exception)
        {
            AppPaths.LogError("Screenshots", exception);
            Check("screenshot run", false, exception.Message);
        }
        try
        {
            AppPaths.WriteJsonAtomic(Path.Combine(dir, Profile + "-ui.json"), new JsonObject
            {
                ["profile"] = Profile,
                ["at"] = DateTimeOffset.Now.ToString("o", CultureInfo.InvariantCulture),
                ["runDemos"] = _options.RunDemos,
                ["passed"] = checks.Count - failed,
                ["failed"] = failed,
                ["assessment"] = _assessment.Describe(),
                ["engine"] = _engine?.Describe(),
                ["checks"] = checks,
                ["runs"] = runs,
                ["captures"] = captures,
            });
            AppPaths.Log($"Screenshots for {Profile}: {checks.Count - failed}/{checks.Count} UI checks passed; written to {dir}");
        }
        catch (Exception exception) { AppPaths.LogError("Write UI report", exception); failed++; }
        Exit(failed == 0 ? 0 : 1);
    }

    /// <summary>Shows a page and renders it; long pages are captured in several parts, scrolling between them. With a focus element,
    /// one capture with that element at the top.</summary>
    private async Task CapturePageAsync(string dir, string tag, string name, JsonArray captures, Action<string, bool, string> check,
        bool scrollToEnd = false, FrameworkElement? focus = null)
    {
        Navigate(tag);
        await Task.Delay(800);
        var scroller = _pages[tag] as ScrollViewer;
        int parts = 1;
        if (scroller is not null)
        {
            scroller.ChangeView(null, 0, null, true);
            await Task.Delay(300);
            double step = Math.Max(200, scroller.ViewportHeight * 0.9);
            parts = scroller.ScrollableHeight <= 4 ? 1 : Math.Min(MaxCaptureParts, 1 + (int)Math.Ceiling(scroller.ScrollableHeight / step));
            if (focus is not null && parts > 1 && scroller.Content is UIElement content)
            {
                double top = focus.TransformToVisual(content).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
                scroller.ChangeView(null, Math.Clamp(top - 16, 0, scroller.ScrollableHeight), null, true);
                await Task.Delay(500);
                parts = 1;
            }
            else if (scrollToEnd && parts > 1)
            {
                // Demo pages: one capture with the result in view is enough.
                scroller.ChangeView(null, scroller.ScrollableHeight, null, true);
                await Task.Delay(500);
                parts = 1;
            }
        }
        for (int i = 0; i < parts; i++)
        {
            if (i > 0)
            {
                // The last part always shows the end of the page, even when the cap skips some of the middle.
                double offset = i == parts - 1 ? scroller!.ScrollableHeight : Math.Min(scroller!.ScrollableHeight, i * Math.Max(200, scroller.ViewportHeight * 0.9));
                scroller.ChangeView(null, offset, null, true);
                await Task.Delay(500);
            }
            string file = $"{Profile}-{++_shot:00}-{name}{(parts > 1 ? $"-{i + 1}" : "")}.png";
            try
            {
                var (width, height, colors) = await RenderPngAsync(_root, Path.Combine(dir, file));
                captures.Add(new JsonObject { ["file"] = file, ["width"] = width, ["height"] = height, ["colors"] = colors });
                check($"{file} rendered", width > 600 && height > 400 && colors > 12, $"{width}x{height}, {colors} colors");
            }
            catch (Exception exception)
            {
                AppPaths.LogError("Render " + file, exception);
                check($"{file} rendered", false, exception.Message);
            }
        }
        scroller?.ChangeView(null, 0, null, true);
    }

    private const int MaxCaptureParts = 8;

    private static readonly TimeSpan RenderTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Renders an element to a PNG and returns its size and a sample of distinct colors (a blank render has very few).</summary>
    internal static async Task<(int Width, int Height, int Colors)> RenderPngAsync(UIElement element, string path)
    {
        var bitmap = new RenderTargetBitmap();
        await Bounded(bitmap.RenderAsync(element).AsTask(), path);
        var pixels = (await Bounded(bitmap.GetPixelsAsync().AsTask(), path)).ToArray();
        var distinct = new HashSet<int>();
        for (int i = 0; i + 3 < pixels.Length && distinct.Count < 500; i += 4 * 97)
            distinct.Add(BitConverter.ToInt32(pixels, i));
        double dpi = 96 * (element.XamlRoot?.RasterizationScale ?? 1.0);
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, dpi, dpi, pixels);
        await encoder.FlushAsync();
        stream.Seek(0);
        var bytes = new byte[stream.Size];
        await stream.ReadAsync(bytes.AsBuffer(), (uint)stream.Size, InputStreamOptions.None);
        string temp = path + ".tmp";
        await File.WriteAllBytesAsync(temp, bytes);
        File.Move(temp, path, true);
        return (bitmap.PixelWidth, bitmap.PixelHeight, distinct.Count);
    }

    /// <summary>A window that stopped rendering never completes a render; fail instead of waiting forever.</summary>
    private static async Task Bounded(Task task, string path)
    {
        if (await Task.WhenAny(task, Task.Delay(RenderTimeout)) != task)
            throw new TimeoutException($"Rendering {Path.GetFileName(path)} did not finish within {RenderTimeout.TotalSeconds:0} s.");
        await task;
    }

    private static async Task<T> Bounded<T>(Task<T> task, string path)
    {
        await Bounded((Task)task, path);
        return await task;
    }

    /// <summary>Clicks a button through UI Automation, as a screen reader or test would (no injected input).</summary>
    internal static void Invoke(ButtonBase button)
    {
        var peer = FrameworkElementAutomationPeer.FromElement(button) ?? FrameworkElementAutomationPeer.CreatePeerForElement(button);
        if (peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke) invoke.Invoke();
    }

    /// <summary>Finds a descendant by AutomationId.</summary>
    internal static T? Find<T>(DependencyObject root, string automationId) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match && child is FrameworkElement element && Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(element) == automationId) return match;
            if (Find<T>(child, automationId) is { } found) return found;
        }
        return null;
    }
}
