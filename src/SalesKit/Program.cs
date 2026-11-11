using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace SalesKit;

internal sealed record AppOptions(
    string? Simulate, bool SelfTest, bool LiveTest, bool Probe, bool ListProfiles, string? ReportPath, string? ScreenshotDirectory,
    string? Page, bool RunDemos, bool AllowDownload, bool Windowed, int WindowWidth, int WindowHeight, string? DataDirectory, bool NoAutoLoad)
{
    private static readonly string[] Flags = ["--self-test", "--live-test", "--probe", "--list-profiles", "--run-demos", "--allow-download", "--windowed", "--no-auto-load", "--restore-windows", "--media-only"];
    private static readonly string[] Valued = ["--simulate", "--report", "--screenshot", "--page", "--window-size", "--data-dir", "--lane", "--plan-as"];

    internal bool Headless => SelfTest || LiveTest || Probe || ListProfiles || RestoreWindows;

    internal string[] Problems { get; private init; } = [];

    /// <summary>Test mode: every model runs on this lane (npu, gpu or cpu) when it can, instead of where the device kit puts it.</summary>
    internal string? Lane { get; private init; }

    /// <summary>Test mode for --live-test: plans the models as on this sample device (another memory size of this PC's family) and runs them here.</summary>
    internal string? PlanAs { get; private init; }

    /// <summary>Puts back any genai_config.json the kit left with a capped context window, then exits.</summary>
    internal bool RestoreWindows { get; private init; }

    /// <summary>Test mode for --live-test: plans every model as usual, then loads and runs only what the photo and voice workflows need.</summary>
    internal bool MediaOnly { get; private init; }

    internal static AppOptions Parse(string[] args)
    {
        var problems = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (Flags.Contains(args[i], StringComparer.OrdinalIgnoreCase)) continue;
            if (Valued.Contains(args[i], StringComparer.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal)) problems.Add($"{args[i]} needs a value.");
                else i++;
                continue;
            }
            problems.Add($"Unknown option '{args[i]}'.");
        }
        string? Value(string name)
        {
            int i = Array.FindIndex(args, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
        bool Flag(string name) => args.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        int width = 1600, height = 1000;
        bool sized = false;
        string? size = Value("--window-size");
        if (size?.Split('x', 'X') is [var w, var h]
            && int.TryParse(w, out int pw) && int.TryParse(h, out int ph) && pw is >= 1024 and <= 4000 && ph is >= 640 and <= 3000)
        {
            (width, height, sized) = (pw, ph, true);
        }
        else if (size is not null && !size.StartsWith("--", StringComparison.Ordinal)) problems.Add($"--window-size '{size}' must be WIDTHxHEIGHT, at least 1024x640.");
        string? page = Value("--page");
        if (page is not null && !page.StartsWith("--", StringComparison.Ordinal) && page is not ("device" or "demos" or "industries" or "tiers" or "talk"))
            problems.Add($"--page '{page}' must be device, demos, industries, tiers or talk.");
        string? screenshots = Value("--screenshot");
        string? lane = Value("--lane")?.ToLowerInvariant();
        if (lane is not null && !lane.StartsWith("--", StringComparison.Ordinal) && lane is not ("npu" or "gpu" or "cpu"))
            problems.Add($"--lane '{lane}' must be npu, gpu or cpu.");
        string? planAs = Value("--plan-as");
        if (planAs is not null && !Flag("--live-test")) problems.Add("--plan-as works only with --live-test.");
        if (Flag("--media-only") && !Flag("--live-test")) problems.Add("--media-only works only with --live-test.");
        return new AppOptions(
            Value("--simulate"), Flag("--self-test"), Flag("--live-test"), Flag("--probe"), Flag("--list-profiles"), Value("--report"),
            screenshots, page, Flag("--run-demos"), Flag("--allow-download"), sized || screenshots is not null || Flag("--windowed"),
            width, height, Value("--data-dir"), Flag("--no-auto-load"))
        {
            Problems = problems.ToArray(), Lane = lane is "npu" or "gpu" or "cpu" ? lane : null, RestoreWindows = Flag("--restore-windows"),
            PlanAs = planAs is null || planAs.StartsWith("--", StringComparison.Ordinal) ? null : planAs, MediaOnly = Flag("--media-only"),
        };
    }
}

internal static class AppIdentity
{
    internal const string AppUserModelId = "Microsoft.Surface.HybridIntelligence.SalesKit.Fall2026";
    internal const string Title = "Surface Hybrid Intelligence - Sales Kit Fall 2026";
}

internal static class Program
{
    internal static int ExitCode { get; set; }

    internal static int UnhandledCount;

    [STAThread]
    private static int Main(string[] args)
    {
        _ = Native.SetCurrentProcessExplicitAppUserModelID(AppIdentity.AppUserModelId);
        var options = AppOptions.Parse(args);
        if (options.Problems.Length > 0)
        {
            _ = Native.AttachConsole(-1);
            foreach (string problem in options.Problems) Console.Error.WriteLine(problem);
            Console.Error.WriteLine("Options: --simulate ID, --list-profiles, --probe, --self-test, --live-test [--allow-download] [--plan-as ID] [--media-only], --report FILE, " +
                "--screenshot DIR [--run-demos], --page device|demos|industries|tiers|talk, --lane npu|gpu|cpu, --windowed, --window-size WxH, --no-auto-load, --data-dir DIR, " +
                "--restore-windows");
            return 2;
        }
        AppPaths.OverrideData(options.DataDirectory);
        Native.OptOutOfPowerThrottling();
        try
        {
            if (options.Headless)
            {
                _ = Native.AttachConsole(-1);
                // Thread pool: Foundry Local and WinRT continuations must not need this STA thread.
                return Task.Run(() => Headless.RunAsync(options)).GetAwaiter().GetResult();
            }
            if (options.Simulate is not null && SimulatedDevices.Find(options.Simulate) is null)
            {
                _ = Native.AttachConsole(-1);
                Console.Error.WriteLine($"Unknown --simulate profile '{options.Simulate}'. Use one of: {string.Join(", ", SimulatedDevices.Profiles.Select(s => s.Id))} " +
                    "(or a short id from --list-profiles).");
                return 2;
            }
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(_ =>
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
                GC.KeepAlive(new KitApp(options));
            });
            return ExitCode;
        }
        catch (Exception exception)
        {
            AppPaths.LogError("Main", exception);
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    /// <summary>The PC the kit runs on, or a sample device when --simulate is given.</summary>
    internal static HardwareInfo Hardware(AppOptions options) =>
        SimulatedDevices.Find(options.Simulate)?.Hardware ?? HardwareProbe.Probe();
}

public sealed partial class KitApp : Application
{
    private readonly AppOptions _options;
    private UI.MainWindow? _window;

    internal KitApp(AppOptions options)
    {
        _options = options;
        UnhandledException += (_, e) =>
        {
            Interlocked.Increment(ref Program.UnhandledCount);
            AppPaths.LogError("Unhandled UI exception", e.Exception);
            e.Handled = true;
        };
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new UI.MainWindow(_options);
        // Screenshot runs show the window without taking focus, so they never interrupt whoever is using the PC.
        if (_options.ScreenshotDirectory is not null) _window.AppWindow.Show(false);
        else _window.Activate();
    }
}
