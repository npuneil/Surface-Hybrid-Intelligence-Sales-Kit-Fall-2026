using Dk = SurfaceDeviceKit;

namespace SalesKit;

/// <summary>Command-line modes for rehearsal and testing. Each writes a JSON report with --report and sets the exit code.</summary>
internal static class Headless
{
    internal static async Task<int> RunAsync(AppOptions options)
    {
        try
        {
            if (options.Simulate is not null && SimulatedDevices.Find(options.Simulate) is null)
            {
                Console.Error.WriteLine($"Unknown --simulate profile '{options.Simulate}'. Use --list-profiles.");
                return 2;
            }
            if (options.ListProfiles) return ListProfiles(options);
            if (options.SelfTest) return SelfTest(options);
            if (options.LiveTest) return await LiveTestAsync(options);
            return Probe(options);
        }
        catch (Exception exception)
        {
            AppPaths.LogError("Headless", exception);
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static void Write(AppOptions options, JsonObject report)
    {
        report["app"] = AppIdentity.Title;
        report["version"] = typeof(Headless).Assembly.GetName().Version?.ToString(3);
        report["package"] = KitPackage.Name;
        report["at"] = DateTimeOffset.Now.ToString("o");
        if (options.ReportPath is null) return;
        AppPaths.WriteJsonAtomic(Path.GetFullPath(options.ReportPath), report);
        Console.WriteLine($"Report: {Path.GetFullPath(options.ReportPath)}");
    }

    /// <summary>Y ready, P partly, N greyed, for the Every Surface, Copilot+ and Builder tiers.</summary>
    internal static string Marks(Assessment a) =>
        string.Concat(a.Tiers.OrderBy(t => t.Id).Select(t => t.Available ? t.Partial ? 'P' : 'Y' : 'N'));

    private static JsonObject PackageInfo(HardwareInfo hw) => new()
    {
        ["name"] = KitPackage.Name,
        ["silicon"] = KitPackage.Silicon,
        ["recommended"] = KitPackage.Recommended(hw),
        ["note"] = KitPackage.Mismatch(hw)?.Message,
    };

    private static int ListProfiles(AppOptions options)
    {
        var list = new JsonArray();
        foreach (var sample in SimulatedDevices.All)
        {
            var a = Tiers.Assess(sample.Hardware);
            string marks = Marks(a);
            Console.WriteLine($"{sample.Id,-31} {a.Class,-25} {marks}  {(sample.IsAlias ? "= " + sample.AliasOf : sample.Title)}");
            list.Add(new JsonObject
            {
                ["id"] = sample.Id, ["title"] = sample.Title, ["class"] = a.Class, ["tiers"] = marks, ["alias"] = sample.AliasOf,
                ["package"] = KitPackage.Recommended(sample.Hardware),
                ["expected"] = new JsonObject(a.Expected.Select(e => new KeyValuePair<string, JsonNode?>(e.Key, e.Value?.Key))),
            });
        }
        Write(options, new JsonObject { ["mode"] = "list-profiles", ["profiles"] = list });
        return 0;
    }

    private static int Probe(AppOptions options)
    {
        var hw = Program.Hardware(options);
        var a = Tiers.Assess(hw);
        Console.WriteLine(Describe(a));
        Write(options, new JsonObject
        {
            ["mode"] = "probe", ["assessment"] = a.Describe(), ["packageInfo"] = PackageInfo(hw),
            ["deviceKit"] = JsonNode.Parse(Dk.DeviceJson.Serialize(hw.Report, false)),
        });
        return 0;
    }

    internal static string Describe(Assessment a)
    {
        var hw = a.Hardware;
        var text = new StringBuilder();
        text.AppendLine($"{hw.DeviceLabel}{(hw.IsSimulated ? $" (simulated: {hw.SimulatedAs})" : "")}: {a.Class}");
        text.AppendLine($"  CPU     {hw.ShortCpu} ({hw.Architecture})");
        text.AppendLine($"  GPU     {hw.GpuLabel}");
        text.AppendLine($"  NPU     {hw.NpuLabel}");
        text.AppendLine($"  Memory  {hw.MemoryLabel}{(hw.VisibleGb > 0 && Math.Abs(hw.VisibleGb - hw.InstalledGb) > 1 ? $" installed, {Math.Round(hw.VisibleGb):0} GB visible to Windows" : "")}");
        foreach (var lane in hw.Profile.Lanes)
            text.AppendLine($"  Lane    {lane.Id.ToUpperInvariant()}  " + (lane.Available
                ? $"{HardwareInfo.Clean(lane.Device)}: up to {lane.BudgetGb:0.#} GB for models via {string.Join(" or ", lane.Eps.Select(RoleCatalog.EpLabel))}"
                : $"not available. {lane.Note}"));
        foreach (var t in a.Tiers)
            text.AppendLine($"  [{(t.Available ? t.Partial ? "partly" : "ready" : "greyed"),-6}] {t.Name}: {t.Status}");
        foreach (string role in RoleCatalog.PlanOrder)
            if (a.Expected.GetValueOrDefault(role) is { } p)
                text.AppendLine($"  Model   {RoleCatalog.Purpose(role)}: {p.Summary}, about {p.RequiredGb:0.#} GB loaded");
        text.AppendLine($"  Order   {string.Join(", ", a.Ordered.Where(d => d.Available).Select(d => d.Id))}{(a.NpuFirst ? " (NPU first)" : "")}");
        text.AppendLine($"  Package {(hw.IsSimulated ? "" : $"this copy is {KitPackage.Name}; ")}this Surface takes {KitPackage.Recommended(hw)}");
        return text.ToString().TrimEnd();
    }

    // ---------------------------------------------------------------- self-test

    private sealed class Checks
    {
        internal readonly JsonArray Items = [];
        internal int Failed;

        internal void Add(string group, string name, bool ok, string detail = "")
        {
            if (!ok) Failed++;
            Items.Add(new JsonObject { ["group"] = group, ["name"] = name, ["ok"] = ok, ["detail"] = detail });
            if (!ok) Console.WriteLine($"FAIL {group}: {name} {detail}");
        }
    }

    /// <summary>The package a sample needs, from its family alone (independent of how KitPackage works it out).</summary>
    private static string PackageFor(string id) => id switch
    {
        _ when id.StartsWith("snapdragon-", StringComparison.Ordinal) => "Snapdragon-arm64",
        _ when id.StartsWith("nvidia-n1x-", StringComparison.Ordinal) => "NVIDIA-arm64",
        _ when id.StartsWith("nvidia-", StringComparison.Ordinal) => "NVIDIA-x64",
        _ => "Intel-x64",
    };

    internal static (int Failed, JsonArray Items) RunSelfChecks()
    {
        var checks = new Checks();

        // Every device kit profile lands in the class, tiers, model placements and package worked out by hand for it.
        foreach (var sample in SimulatedDevices.Profiles)
        {
            var a = Tiers.Assess(sample.Hardware);
            checks.Add("tiers", $"{sample.Id} class", a.Class == sample.ExpectedClass, $"got '{a.Class}', expected '{sample.ExpectedClass}'");
            string want = $"{sample.Everyday}{sample.Npu}{sample.Builder}", got = Marks(a);
            checks.Add("tiers", $"{sample.Id} tiers", got == want, $"got {got}, expected {want}");
            foreach (var (role, placement) in new[] { ("npu", sample.NpuModel), ("draft", sample.DraftModel), ("code", sample.CodeModel) })
            {
                string have = a.Expected.GetValueOrDefault(role)?.Key ?? "-";
                checks.Add("models", $"{sample.Id} {role}", have == (placement ?? "-"), $"got {have}, expected {placement ?? "-"}");
            }
            checks.Add("tiers", $"{sample.Id} router always open", a.Demo(DemoId.Router).Available);
            foreach (var d in a.Demos.Where(d => !d.Available))
                checks.Add("tiers", $"{sample.Id} {d.Id} greyed with a reason", d.Reason.Length > 10, d.Reason);
            var openRoles = a.Demos.Where(d => d.Available && d.Role.Length > 0).Select(d => d.Role).ToHashSet();
            checks.Add("tiers", $"{sample.Id} roles match open demos", openRoles.SetEquals(a.Roles), string.Join(",", a.Roles));
            if (sample.Npu == 'Y')
                checks.Add("tiers", $"{sample.Id} leads with the NPU demo", a.NpuFirst && a.Ordered[0].Id == DemoId.Npu, string.Join(",", a.Ordered.Select(d => d.Id)));
            checks.Add("package", $"{sample.Id} package", KitPackage.Recommended(sample.Hardware) == PackageFor(sample.Id),
                $"got {KitPackage.Recommended(sample.Hardware)}, expected {PackageFor(sample.Id)}");
        }
        foreach (string id in SimulatedDevices.Unexpected)
            checks.Add("tiers", $"{id} has expectations", false, "The device kit has a profile the expectations table does not cover.");
        foreach (var (alias, target) in SimulatedDevices.Aliases)
            checks.Add("tiers", $"alias {alias} is {target}", ReferenceEquals(SimulatedDevices.Find(alias)?.Hardware, SimulatedDevices.Find(target)?.Hardware));

        var ultra = Tiers.Assess(SimulatedDevices.Find("laptop-ultra")!.Hardware);
        checks.Add("claims", "Ultra is presented as a Builder PC", ultra.Class == Tiers.ClassBuilder && !ultra.ClassLine.Contains("Copilot+", StringComparison.Ordinal));
        checks.Add("claims", "Ultra code generation open, NPU demo greyed", ultra.Demo(DemoId.Code).Available && !ultra.Demo(DemoId.Npu).Available);
        var pro = Tiers.Assess(SimulatedDevices.Find("pro-snapdragon")!.Hardware);
        checks.Add("claims", "Snapdragon Pro: code generation greyed toward the Ultra",
            !pro.Demo(DemoId.Code).Available && pro.Demo(DemoId.Code).Reason.Contains("Laptop Ultra", StringComparison.Ordinal));
        checks.Add("claims", "Copilot+ class line asks to confirm the exact SKU", pro.ClassLine.Contains("exact SKU", StringComparison.Ordinal));
        var x2Plus8 = Tiers.Assess(SimulatedDevices.Find("snapdragon-x2-plus-8")!.Hardware);
        checks.Add("claims", "X2 Plus with 8 GB is not called Copilot+", x2Plus8.Class != Tiers.ClassCopilotPlus
            && x2Plus8.ClassLine.Contains("16 GB or more", StringComparison.Ordinal) && x2Plus8.TierOf(TierId.CopilotPlus).Partial);

        // The x64 kit on an Arm64 Surface keeps the device class but steers GPU and NPU demos to the Arm64 kit.
        var ultraDevice = Dk.SimulatedProfiles.All.First(d => d.Id == "nvidia-n1x-128");
        var emulatedPairs = new (string Name, Assessment Emulated, Assessment Native)[]
        {
            ("snapdragon-x-elite-16", Tiers.Assess(SimulatedDevices.Find("snapdragon-x-elite-16-emulated")!.Hardware), Tiers.Assess(SimulatedDevices.Find("snapdragon-x-elite-16")!.Hardware)),
            ("nvidia-n1x-128", Tiers.Assess(HardwareProbe.Simulate(ultraDevice with { Raw = ultraDevice.Raw with { ProcessArch = "x64" } })), ultra),
        };
        foreach (var (name, emulated, native) in emulatedPairs)
        {
            checks.Add("tiers", $"{name} under emulation keeps its class", emulated.Hardware.IsEmulated && emulated.Class == native.Class, emulated.Class);
            checks.Add("tiers", $"{name} under emulation: GPU and NPU demos point to the Arm64 kit",
                emulated.Demos.Where(d => d.Id is DemoId.Code or DemoId.Npu && native.Demo(d.Id).Available)
                    .All(d => !d.Available && d.Reason.Contains("Arm64 kit", StringComparison.Ordinal))
                && emulated.ClassLine.Contains("Arm64 kit", StringComparison.Ordinal));
            checks.Add("tiers", $"{name} under emulation: drafting still runs, on the CPU",
                emulated.Demo(DemoId.Recap).Available && emulated.Expected.GetValueOrDefault("draft")?.Lane == "cpu");
            checks.Add("package", $"{name} under emulation asks for the Arm64 package",
                KitPackage.Recommended(emulated.Hardware).EndsWith("-arm64", StringComparison.Ordinal));
        }

        // The device kit's own checks: catalog, classifier and golden vectors.
        foreach (var result in Dk.DeviceKitSelfTest.Run())
            checks.Add("devicekit", result.Name, result.Passed, result.Detail);

        // The PC the test runs on must assess without errors.
        try
        {
            var real = Tiers.Assess(HardwareProbe.Probe());
            checks.Add("tiers", "this PC assesses", real.Tiers.Count == 3 && real.Ordered.Any(d => d.Available), $"{real.Class}, {Marks(real)}");
        }
        catch (Exception exception) { checks.Add("tiers", "this PC assesses", false, exception.Message); }

        // Demos: every demo has content and a check.
        foreach (DemoId id in Enum.GetValues<DemoId>())
        {
            var spec = Demos.All.FirstOrDefault(d => d.Id == id);
            checks.Add("demos", $"{id} defined", spec is not null);
            if (spec is null) continue;
            checks.Add("demos", $"{id} has presets and talk track", spec.Presets.Length > 0 && spec.Say.Length > 40 && spec.OneLiner.Length > 20);
            checks.Add("demos", $"{id} token budget", spec.MaxTokens is > 0 and <= 600);
            if (id != DemoId.Router)
                checks.Add("demos", $"{id} has an answer check", spec.MustContain.Length > 0 && spec.Presets.All(p => p.Text.Length > 20));
            if (id is DemoId.Recap or DemoId.Npu)
                checks.Add("demos", $"{id} preset holds the checked facts",
                    spec.MustContain.All(m => spec.Presets[0].Text.Contains(m, StringComparison.Ordinal)));
        }

        // Router: each preset lands where the talk track says, and nothing personal survives redaction.
        var expected = new Dictionary<string, Route>
        {
            ["Everyday"] = Route.Local, ["Private"] = Route.Local, ["Needs the web"] = Route.Cloud, ["Big job"] = Route.Cloud, ["Private + big"] = Route.Hybrid,
        };
        foreach (var preset in Demos.Get(DemoId.Router).Presets)
        {
            var decision = Router.Decide(preset.Text);
            bool known = expected.TryGetValue(preset.Title, out var want);
            checks.Add("router", $"'{preset.Title}' routes", known && decision.Route == want, $"got {decision.Route}");
            checks.Add("router", $"'{preset.Title}' explains why", decision.Reasons.Count > 0);
        }
        var hybrid = Router.Decide(Demos.Get(DemoId.Router).Presets.First(p => p.Title == "Private + big").Text);
        foreach (string secret in new[] { "Jane", "Doe", "00451234", "425-555-0142" })
            checks.Add("router", $"redacts '{secret}'", !hybrid.CloudPayload.Contains(secret, StringComparison.Ordinal), hybrid.CloudPayload);
        var extra = new (string Text, Route Want)[]
        {
            ("Draft a thank-you note to the team.", Route.Local),
            ("Email jane.doe@contoso.com the payroll summary, card 4111 1111 1111 1111.", Route.Local),
            ("What is the weather in Seattle today?", Route.Cloud),
            ("Summarize my inbox from this week.", Route.Cloud),
            ("Review patient records for unreleased trial results across all 40 sites.", Route.Hybrid),
        };
        foreach (var (text, want) in extra)
        {
            var d = Router.Decide(text);
            checks.Add("router", $"routes: {text}", d.Route == want, $"got {d.Route}");
        }
        var redacted = Router.Redact("Email jane.doe@contoso.com, card 4111 1111 1111 1111, SSN 123-45-6789, call (425) 555-0100.").Text;
        foreach (string secret in new[] { "jane.doe", "4111", "123-45", "555-0100" })
            checks.Add("router", $"redaction removes {secret}", !redacted.Contains(secret, StringComparison.Ordinal), redacted);
        checks.Add("router", "plain words are not redacted", Router.Redact("Check the patient records and member states.").Count == 0);

        // Claims: no banned phrases, every citation resolves, every source is used, the tagline is present.
        foreach (var (where, text) in Pitch.AllText())
            foreach (string banned in Pitch.Banned)
                if (text.Contains(banned, StringComparison.OrdinalIgnoreCase))
                    checks.Add("claims", $"no '{banned}'", false, where);
        checks.Add("claims", "banned phrase scan ran", Pitch.AllText().Count() > 40);
        var cited = new HashSet<string>();
        foreach (var (where, ids) in Pitch.Citations())
            foreach (string id in ids)
            {
                cited.Add(id);
                if (Pitch.Find(id) is null) checks.Add("sources", $"{where} cites {id}", false, "unknown source id");
            }
        foreach (var source in Pitch.Sources)
        {
            checks.Add("sources", $"{source.Id} has an https link and support text",
                source.Url.StartsWith("https://", StringComparison.Ordinal) && source.Supports.Length > 20 && source.Title.Length > 5);
            checks.Add("sources", $"{source.Id} is cited", cited.Contains(source.Id));
        }
        checks.Add("sources", "ids are unique", Pitch.Sources.Select(s => s.Id).Distinct().Count() == Pitch.Sources.Length);
        checks.Add("claims", "Hybrid Intelligence tagline", Pitch.OneLiner.Contains(Pitch.Tagline, StringComparison.Ordinal) && AppIdentity.Title.Contains(Pitch.Tagline, StringComparison.Ordinal));
        checks.Add("claims", "Copilot+ statements cite the 16 GB or 40 TOPS source",
            Pitch.TierRows.Concat<object>(Pitch.Glossary).All(row => row switch
            {
                Pitch.TierRow t when t.Say.Contains("Copilot+", StringComparison.Ordinal) || t.Tier.Contains("Copilot+", StringComparison.Ordinal) => t.Sources.Intersect(["S5", "S6"]).Any(),
                Pitch.Term g when g.Plain.Contains("Copilot+", StringComparison.Ordinal) || g.Word.Contains("Copilot+", StringComparison.Ordinal) => g.Sources.Intersect(["S5", "S6"]).Any(),
                _ => true,
            }));
        checks.Add("claims", "talk track sizes", Pitch.Beats.Length == 3 && Pitch.TierRows.Length == 3 && Pitch.FleetSteps.Length >= 3
            && Pitch.Glossary.Length >= 10 && Pitch.Objections.Length >= 5 && Pitch.DemoFlow.Length == 5);
        return (checks.Failed, checks.Items);
    }

    private static int SelfTest(AppOptions options)
    {
        var (failed, items) = RunSelfChecks();
        Console.WriteLine($"Self-test: {items.Count - failed}/{items.Count} checks passed.");
        Write(options, new JsonObject { ["mode"] = "self-test", ["passed"] = items.Count - failed, ["failed"] = failed, ["checks"] = items });
        return failed == 0 ? 0 : 3;
    }

    // ---------------------------------------------------------------- live test

    /// <summary>Loads the models this PC's open demos need and runs each open demo's built-in preset, checking the answers.
    /// Reports where each model was expected to run (from the device catalog) and where it really ran.</summary>
    private static async Task<int> LiveTestAsync(AppOptions options)
    {
        if (options.Simulate is not null)
        {
            Console.Error.WriteLine("--live-test runs on the real PC; it cannot be combined with --simulate.");
            return 2;
        }
        using var awake = new KeepAwake();
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(options.AllowDownload ? 90 : 20));
        var a = Tiers.Assess(HardwareProbe.Probe());
        Console.WriteLine(Describe(a));
        if (options.Lane is not null) Console.WriteLine($"Test mode: every model runs on the {options.Lane.ToUpperInvariant()} (--lane {options.Lane}).");
        var report = new JsonObject
        {
            ["mode"] = "live-test", ["assessment"] = a.Describe(), ["packageInfo"] = PackageInfo(a.Hardware), ["forcedLane"] = options.Lane,
        };
        var runs = new JsonArray();
        var plans = new JsonArray();
        var placements = new JsonArray();
        int failed = 0;
        await using var engine = new KitEngine(a.Hardware, options.Lane);
        var clock = Stopwatch.StartNew();
        try
        {
            await engine.InitAsync(options.AllowDownload, cts.Token);
            report["initSeconds"] = Math.Round(clock.Elapsed.TotalSeconds, 1);
            var planned = await engine.PlanRolesAsync(a.Roles, options.AllowDownload, cts.Token);
            foreach (string role in a.Roles)
            {
                var plan = planned[role];
                plans.Add(plan.Describe());
                Console.WriteLine($"{RoleCatalog.Purpose(role)}: {plan.Summary}");
                var (used, loaded) = await engine.LoadWithFallbackAsync(plan, options.AllowDownload, p => Console.WriteLine("  " + p), cts.Token);
                if (used != plan) plans.Add(used.Describe());
                string want = options.Lane is null ? a.Expected.GetValueOrDefault(role)?.Key ?? "-" : "-";
                string got = loaded is null ? "-" : MemoryLedger.Key(loaded.Inner.Choice.Alias, loaded.Lane);
                placements.Add(new JsonObject
                {
                    ["role"] = role, ["expected"] = want, ["actual"] = got, ["matches"] = want == got,
                    ["device"] = loaded?.Device, ["ep"] = loaded?.Ep, ["loadSeconds"] = loaded is null ? null : Math.Round(loaded.LoadSeconds + loaded.WarmSeconds, 1),
                });
                if (loaded is null)
                {
                    failed++;
                    Console.WriteLine($"FAIL {role}: {engine.Problem(role)}");
                    continue;
                }
                Console.WriteLine($"  ready: {loaded.Short}, load {Format.Seconds(loaded.LoadSeconds)}, warm {Format.Seconds(loaded.WarmSeconds)}");
                if (options.Lane is null)
                    Console.WriteLine(want == got ? $"  placement: {got}, as planned" : $"  NOTE placement: {got}, planned {want} (fell back; see the plan notes)");
            }
            foreach (var state in a.Ordered)
            {
                var spec = Demos.Get(state.Id);
                if (!state.Available)
                {
                    runs.Add(new JsonObject { ["demo"] = spec.Id.ToString(), ["skipped"] = true, ["reason"] = state.Reason });
                    Console.WriteLine($"SKIP {spec.Title}: {state.Reason}");
                    continue;
                }
                var presets = spec.Id == DemoId.Router ? spec.Presets : spec.Presets.Take(1);
                foreach (var preset in presets)
                {
                    if (engine.Role(DemoRunner.RoleFor(spec.Id)) is null && spec.Id != DemoId.Router) break;
                    try
                    {
                        var run = await DemoRunner.RunAsync(engine, spec, preset.Text, true, null, cts.Token);
                        var node = run.Describe();
                        node["preset"] = preset.Title;
                        runs.Add(node);
                        if (!run.Ok) failed++;
                        Console.WriteLine($"{(run.Ok ? "PASS" : "FAIL")} {spec.Title} / {preset.Title}: " +
                            (run.Result is { } r ? r.Summary : run.Route is { } rt ? $"{rt.Label}. {run.Note}" : run.Note) +
                            (run.Ok ? "" : " " + run.Note));
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        failed++;
                        runs.Add(new JsonObject { ["demo"] = spec.Id.ToString(), ["preset"] = preset.Title, ["ok"] = false, ["error"] = exception.Message });
                        Console.WriteLine($"FAIL {spec.Title} / {preset.Title}: {Format.FirstLine(exception.Message)}");
                    }
                }
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || cts.IsCancellationRequested)
        {
            failed++;
            report["error"] = exception.Message;
            Console.WriteLine($"FAIL live test: {Format.FirstLine(exception.Message)}");
        }
        report["plans"] = plans;
        report["placements"] = placements;
        report["runs"] = runs;
        report["engine"] = engine.Describe();
        report["failed"] = failed;
        report["seconds"] = Math.Round(clock.Elapsed.TotalSeconds, 1);
        Write(options, report);
        Console.WriteLine(failed == 0 ? $"Live test passed in {Format.Seconds(clock.Elapsed.TotalSeconds)}." : $"Live test: {failed} failure(s).");
        return failed == 0 ? 0 : 4;
    }
}
