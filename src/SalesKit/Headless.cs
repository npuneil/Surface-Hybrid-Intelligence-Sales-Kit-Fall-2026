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
            if (options.RestoreWindows) return RestoreWindows(options);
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

    /// <summary>Each model load puts its capped genai_config.json back straight away; this puts back any left behind (the app was stopped
    /// mid-load, for example) in every model folder the kit shares, so the other Surface apps see each build as it shipped.</summary>
    private static int RestoreWindows(AppOptions options)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roots = KitEngine.SharedAppData.Select(name => Path.Combine(local, name, "models")).ToList();
        string? forced = Environment.GetEnvironmentVariable("SALESKIT_FOUNDRY_APPDATA");
        if (!string.IsNullOrWhiteSpace(forced)) roots.Insert(0, Path.Combine(Path.GetFullPath(forced), "models"));
        var restored = SurfaceDeviceKit.FoundryLocal.ModelWindow.RestoreAll(roots);
        foreach (string config in restored) Console.WriteLine($"Put back {config}");
        Console.WriteLine(restored.Count == 0
            ? "Every model's genai_config.json is as it shipped; nothing to put back."
            : $"Put back {restored.Count} genai_config.json file(s).");
        Write(options, new JsonObject
        {
            ["mode"] = "restore-windows",
            ["searched"] = new JsonArray(roots.Select(r => (JsonNode?)JsonValue.Create(r)).ToArray()),
            ["restored"] = new JsonArray(restored.Select(r => (JsonNode?)JsonValue.Create(r)).ToArray()),
        });
        return 0;
    }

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
            foreach (var (role, placement) in new[] { ("npu", sample.NpuModel), ("draft", sample.DraftModel), ("code", sample.CodeModel), ("industry", sample.IndustryModel) })
            {
                string have = a.Expected.GetValueOrDefault(role)?.Key ?? "-";
                checks.Add("models", $"{sample.Id} {role}", have == (placement ?? "-"), $"got {have}, expected {placement ?? "-"}");
            }
            checks.Add("tiers", $"{sample.Id} router always open", a.Demo(DemoId.Router).Available);
            foreach (var d in a.Demos.Where(d => !d.Available))
                checks.Add("tiers", $"{sample.Id} {d.Id} greyed with a reason", d.Reason.Length > 10, d.Reason);
            var openRoles = a.Demos.Where(d => d.Available && d.Role.Length > 0).Select(d => d.Role).ToHashSet();
            if (sample.IndustryModel is not null) openRoles.Add("industry");
            checks.Add("tiers", $"{sample.Id} roles match open demos and workflows", openRoles.SetEquals(a.Roles), string.Join(",", a.Roles));
            checks.Add("tiers", $"{sample.Id} industry model loads last", a.Roles.Length == 0 || a.Industry is null || a.Roles[^1] == "industry", string.Join(",", a.Roles));
            if (sample.Npu == 'Y')
                checks.Add("tiers", $"{sample.Id} leads with the NPU demo", a.NpuFirst && a.Ordered[0].Id == DemoId.Npu, string.Join(",", a.Ordered.Select(d => d.Id)));
            checks.Add("package", $"{sample.Id} package", KitPackage.Recommended(sample.Hardware) == PackageFor(sample.Id),
                $"got {KitPackage.Recommended(sample.Hardware)}, expected {PackageFor(sample.Id)}");
        }
        foreach (string id in SimulatedDevices.Unexpected)
            checks.Add("tiers", $"{id} has expectations", false, "The device kit has a profile the expectations table does not cover.");
        foreach (var (alias, target) in SimulatedDevices.Aliases)
            checks.Add("tiers", $"alias {alias} is {target}", ReferenceEquals(SimulatedDevices.Find(alias)?.Hardware, SimulatedDevices.Find(target)?.Hardware));
        // The live engine walks the same ladder when a build is missing, so no lane may offer a model that failed the workflows live.
        var failedModels = SimulatedDevices.Profiles
            .Where(s => s.Hardware.Profile.Lanes.Select(l => (string?)l.Id).Prepend(null)
                .Any(forced => RoleCatalog.Ladder("industry", s.Hardware.Profile, forced).Any(r => RoleCatalog.FailedIndustry.Contains(r.Alias))))
            .Select(s => s.Id).ToList();
        checks.Add("models", "the industry workflows never take a model that failed them live", failedModels.Count == 0, string.Join(",", failedModels));
        string cpuLine = Tiers.Assess(SimulatedDevices.Find("nvidia-n1x-32")!.Hardware).Industry?.Summary ?? "";
        checks.Add("models", "a model line names the chip once when the runtime is named after it",
            cpuLine.EndsWith(" on the CPU", StringComparison.Ordinal) && LoadedModel.OnChip("GPU", "CUDA") == "the GPU (CUDA)", cpuLine);

        var ultra = Tiers.Assess(SimulatedDevices.Find("laptop-ultra")!.Hardware);
        checks.Add("claims", "Ultra is presented as a Builder PC", ultra.Class == Tiers.ClassBuilder && !ultra.ClassLine.Contains("Copilot+", StringComparison.Ordinal));
        checks.Add("claims", "Ultra code generation open, NPU demo greyed", ultra.Demo(DemoId.Code).Available && !ultra.Demo(DemoId.Npu).Available);
        var ultra24 = Tiers.Assess(SimulatedDevices.Find("nvidia-n1x-24")!.Hardware);
        checks.Add("claims", "a 24 GB Ultra claims no code generation and says why",
            ultra.ClassLine.Contains("including code generation", StringComparison.Ordinal)
            && !ultra24.ClassLine.Contains("including code generation", StringComparison.Ordinal) && !ultra24.Demo(DemoId.Code).Available
            && ultra24.Demo(DemoId.Code).Reason.Contains("GPU memory for the code model", StringComparison.Ordinal),
            ultra24.ClassLine + " | " + ultra24.Demo(DemoId.Code).Reason);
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
        checks.Add("claims", "Copilot+ statements cite their source (S5 or S6 for 16 GB or 40 TOPS, S2 for the Ultra)",
            Pitch.TierRows.Concat<object>(Pitch.Glossary).Concat(Pitch.Objections).All(row => row switch
            {
                Pitch.TierRow t when t.Say.Contains("Copilot+", StringComparison.Ordinal) || t.Tier.Contains("Copilot+", StringComparison.Ordinal) => t.Sources.Intersect(["S5", "S6"]).Any(),
                Pitch.Term g when g.Plain.Contains("Copilot+", StringComparison.Ordinal) || g.Word.Contains("Copilot+", StringComparison.Ordinal) => g.Sources.Intersect(["S5", "S6"]).Any(),
                Pitch.Objection o when (o.Question + o.Answer).Contains("Copilot+", StringComparison.Ordinal) =>
                    o.Answer.Contains("16 GB", StringComparison.Ordinal) || o.Answer.Contains("40 TOPS", StringComparison.Ordinal)
                        ? o.Sources.Intersect(["S5", "S6"]).Any()
                        : o.Sources.Intersect(["S2", "S5", "S6"]).Any(),
                _ => true,
            }));
        checks.Add("claims", "talk track sizes", Pitch.Beats.Length == 3 && Pitch.TierRows.Length == 3 && Pitch.FleetSteps.Length >= 3
            && Pitch.Glossary.Length >= 10 && Pitch.Objections.Length >= 5 && Pitch.DemoFlow.Length == 6);

        IndustryChecks(checks);
        HarmonyChecks(checks);
        TokenChecks(checks);
        MemoryChecks(checks);
        WindowChecks(checks);
        return (checks.Failed, checks.Items);
    }

    /// <summary>Eight workflows, each with a talk track, a prompt that names its sections, and a sample that holds the facts it checks.</summary>
    private static void IndustryChecks(Checks checks)
    {
        checks.Add("industries", "eight workflows with unique ids",
            Industries.All.Length == 8 && Industries.All.Select(w => w.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 8);
        foreach (var w in Industries.All)
        {
            checks.Add("industries", $"{w.Id} talk track", w.Title.Length > 3 && w.Industry.Length > 3 && w.Company.Length > 3 && w.Say.Length > 40
                && w.OneLiner.Length > 20 && w.Personas.Length > 10 && w.Builder.Length > 40 && w.WhyLocal.Length >= 2 && w.Glyph.Length == 1);
            checks.Add("industries", $"{w.Id} token budget", w.MaxTokens is > 0 and <= 600, $"{w.MaxTokens}");
            checks.Add("industries", $"{w.Id} prompt names every section",
                w.Sections.Length >= 2 && w.Sections.All(s => Industries.Mentions(w.System, s)), string.Join(", ", w.Sections));
            checks.Add("industries", $"{w.Id} sample holds the checked facts",
                w.Facts.Length >= 2 && w.Facts.All(f => Industries.Mentions(w.Preset.Text, f)), string.Join(", ", w.Facts));
            string complete = string.Join("\n", w.Sections.Select(s => $"**{s}:** see the notes")) + "\n* " + string.Join(", ", w.Facts);
            string[] missed = Industries.Missing(w, complete);
            checks.Add("industries", $"{w.Id} a complete draft passes the check", missed.Length == 0, string.Join(", ", missed));
            checks.Add("industries", $"{w.Id} a draft without its sections fails the check", Industries.Missing(w, string.Join(", ", w.Facts)).Length > 0);
        }
        string cleaned = Industries.Clean("## Summary\n**Bold** text\n* item one\n  * nested\n`code`");
        checks.Add("industries", "Markdown is cleaned from drafts", cleaned == "Summary\nBold text\n- item one\n  - nested\ncode", cleaned);
        // gpt-oss writes IDs with non-breaking hyphens and doses with narrow no-break spaces.
        string typographic = Industries.Clean("Part FB\u20112207, lot L\u20115531: 20\u202Fmg, 1\u00A0200 parts");
        checks.Add("industries", "typographic hyphens and spaces become plain ones", typographic == "Part FB-2207, lot L-5531: 20 mg, 1 200 parts", typographic);
        var factory = Industries.Find("manufacturing")!;
        string[] factoryMissed = Industries.Missing(factory, string.Join("\n", factory.Sections.Select(s => $"{s}: x")) + "\nFB\u20112207, L\u20115531, Die\u00A014");
        checks.Add("industries", "a draft with typographic IDs passes the check", factoryMissed.Length == 0, string.Join(", ", factoryMissed));
        checks.Add("industries", "terms match at the start of a word",
            Industries.Mentions("lacks unit labels", "unit") && Industries.Mentions("no units", "unit") && !Industries.Mentions("an opportunity", "unit")
            && !Industries.Mentions("please sign", "lease") && Industries.Mentions("(9.3) cap", "9.3") && !Industries.Mentions("19.3", "9.3"));
        var legal = Industries.Find("legal")!;
        string signed = Industries.WithFooter(legal, "Changes against the playbook:\n- 9.3\n");
        checks.Add("industries", "the legal draft always ends with the kit's disclaimer, once",
            legal.Footer is { } footer && Industries.Mentions(footer, "not legal advice") && signed.EndsWith(footer, StringComparison.Ordinal)
            && Industries.WithFooter(legal, signed) == signed && Industries.WithFooter(legal, "") == "", signed);
        checks.Add("industries", "only the legal workflow adds a footer",
            Industries.All.Where(w => w.Footer is not null).Select(w => w.Id).SequenceEqual(["legal"])
            && Industries.All.Where(w => w.Footer is null).All(w => Industries.WithFooter(w, "draft") == "draft"));
        var named = Pitch.Objections.FirstOrDefault(o => o.Question.Contains("Which industries", StringComparison.Ordinal));
        checks.Add("claims", "the industries answer names every workflow's industry",
            named is not null && named.Answer.StartsWith("Eight,", StringComparison.Ordinal)
            && Industries.All.All(w => named.Answer.Contains(w.Industry, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>gpt-oss: the Harmony filter keeps only the final answer, however the stream is cut.</summary>
    private static void HarmonyChecks(Checks checks)
    {
        const string harmony = "<|channel|>analysis<|message|>Think it through.<|end|><|start|>assistant<|channel|>final<|message|>Answer<|return|>";
        static (string Text, int Hidden) Filter(IEnumerable<string> pieces)
        {
            var filter = new Dk.FoundryLocal.HarmonyFilter();
            var text = new StringBuilder();
            foreach (string piece in pieces) text.Append(filter.Feed(piece));
            text.Append(filter.Feed("", true));
            return (text.ToString(), filter.HiddenChars);
        }
        var whole = Filter([harmony]);
        checks.Add("harmony", "keeps only the final channel", whole.Text == "Answer", whole.Text);
        checks.Add("harmony", "counts the hidden reasoning", whole.Hidden >= "Think it through.".Length, $"{whole.Hidden}");
        foreach (int size in new[] { 1, 2, 3, 5, 7 })
        {
            var cut = Filter(harmony.Chunk(size).Select(c => new string(c)));
            checks.Add("harmony", $"markers split into {size}-character chunks", cut.Text == "Answer", cut.Text);
        }
        var bare = Filter(["analysis<|message|>Think.<|end|><|start|>assistant<|channel|>final<|message|>Answer<|return|>"]);
        checks.Add("harmony", "a bare channel name at the start", bare.Text == "Answer", bare.Text);
        var plain = Filter(["Plain ", "answer, ", "no markers."]);
        checks.Add("harmony", "plain text passes through", plain.Text == "Plain answer, no markers." && plain.Hidden == 0, plain.Text);
        var shortPlain = Filter(["Hi."]);
        checks.Add("harmony", "a short plain answer is released at the end", shortPlain.Text == "Hi.", shortPlain.Text);
    }

    /// <summary>Speed figures: QNN builds count prefill padding as output, so their count is capped at the streamed chunks.</summary>
    private static void TokenChecks(Checks checks)
    {
        int qnn = Dk.FoundryLocal.FoundryEngine.OutputTokens("qnn", 79, 22);
        checks.Add("tokens", "a QNN build's count is capped at the streamed chunks", qnn == 22, $"{qnn}");
        int cuda = Dk.FoundryLocal.FoundryEngine.OutputTokens("cuda", 100, 80);
        checks.Add("tokens", "other builds keep the runtime's count", cuda == 100, $"{cuda}");
        int none = Dk.FoundryLocal.FoundryEngine.OutputTokens("qnn", 0, 37);
        checks.Add("tokens", "with no runtime count, the streamed chunks are used", none == 37, $"{none}");
    }

    /// <summary>Memory tiers: the splits follow the NVIDIA app table (S17) and the measured 128 GB unit, plans fit their budgets and match the
    /// answers worked out by hand (and re-derived by a separate script), and the talk track quotes the computed numbers.</summary>
    private static void MemoryChecks(Checks checks)
    {
        int[] sizes = [24, 32, 48, 64, 128];
        var most = new Dictionary<int, double> { [24] = 8, [32] = 16, [48] = 32, [64] = 48, [128] = 96 };
        var usual = new Dictionary<int, double> { [24] = 8, [32] = 14, [48] = 22, [64] = 30, [128] = 62 };
        // GPU memory the models hold, and the workflow model each split could load with no demo model next to it.
        var held = new Dictionary<string, double>
        {
            ["nvidia-n1x-24"] = 5.64, ["nvidia-n1x-32"] = 11.36, ["nvidia-n1x-32-gpu16"] = 13.74, ["nvidia-n1x-48"] = 17.00, ["nvidia-n1x-48-gpu32"] = 28.36,
            ["nvidia-n1x-64"] = 28.36, ["nvidia-n1x-64-gpu48"] = 41.74, ["nvidia-n1x-128"] = 41.74, ["nvidia-n1x-128-gpu96"] = 41.74,
        };
        var alone = new Dictionary<string, string>
        {
            ["nvidia-n1x-24"] = "phi-4-mini@gpu", ["nvidia-n1x-32"] = "qwen2.5-14b@gpu", ["nvidia-n1x-32-gpu16"] = "qwen2.5-14b@gpu",
            ["nvidia-n1x-48"] = "gpt-oss-20b@gpu", ["nvidia-n1x-48-gpu32"] = "gpt-oss-20b@gpu", ["nvidia-n1x-64"] = "gpt-oss-20b@gpu",
            ["nvidia-n1x-64-gpu48"] = "gpt-oss-20b@gpu", ["nvidia-n1x-128"] = "gpt-oss-20b@gpu", ["nvidia-n1x-128-gpu96"] = "gpt-oss-20b@gpu",
        };
        checks.Add("memory", "five Surface Laptop Ultra memory sizes", MemoryTiers.Ultra.Select(t => t.InstalledGb).SequenceEqual(sizes),
            string.Join(",", MemoryTiers.Ultra.Select(t => t.InstalledGb)));
        checks.Add("memory", "a 14B-class model needs 11.36 GB on the GPU, KV cache included", MemoryTiers.RoomCost() == 11.36, $"{MemoryTiers.RoomCost()}");
        var gpuAnswer = Pitch.Objections.FirstOrDefault(o => o.Question.Contains("memory can the GPU use", StringComparison.Ordinal))?.Answer ?? "";
        foreach (var t in MemoryTiers.Ultra)
        {
            var top = t.Maximum ?? t.Default;
            checks.Add("memory", $"{t.InstalledGb} GB: the most for the GPU matches the NVIDIA app",
                most.TryGetValue(t.InstalledGb, out double max) && Math.Abs(top.GpuMemoryGb - max) < 0.01, MemoryTiers.Gb(top.GpuMemoryGb));
            checks.Add("memory", $"{t.InstalledGb} GB: the default split matches the NVIDIA app",
                usual.TryGetValue(t.InstalledGb, out double def) && Math.Abs(t.Default.GpuMemoryGb - def) <= 0.5, MemoryTiers.Gb(t.Default.GpuMemoryGb));
            checks.Add("memory", $"{t.InstalledGb} GB: the talk track quotes the most for the GPU",
                gpuAnswer.Contains($"{MemoryTiers.Gb(top.GpuMemoryGb)} on {t.InstalledGb} GB", StringComparison.Ordinal));
            checks.Add("memory", $"{t.InstalledGb} GB: marked measured only when measured", t.Measured == (t.InstalledGb == 128));
            foreach (var s in t.Splits)
            {
                var sample = SimulatedDevices.Find(s.ProfileId)!;
                var hw = sample.Hardware;
                checks.Add("memory", $"{s.ProfileId} has {t.InstalledGb} GB installed", hw.Profile.Memory.Tier == t.InstalledGb, $"{hw.Profile.Memory.Tier}");
                checks.Add("memory", $"{s.ProfileId} leaves Windows at least {MemoryTiers.WindowsKeepsGb:0} GB",
                    t.InstalledGb - s.GpuMemoryGb >= MemoryTiers.WindowsKeepsGb - 0.01, MemoryTiers.Gb(t.InstalledGb - s.GpuMemoryGb));
                checks.Add("memory", $"{s.ProfileId} Windows sees about {MemoryTiers.WindowsReservedGb} GB less than it is left",
                    Math.Abs(t.InstalledGb - s.GpuMemoryGb - s.WindowsGb - MemoryTiers.WindowsReservedGb) <= 0.1, $"{s.WindowsGb}");
                checks.Add("memory", $"{s.ProfileId} models fit the GPU budget", s.GpuBudgetGb > 0 && s.GpuHeldGb <= s.GpuBudgetGb + 0.01,
                    $"{s.GpuHeldGb} of {s.GpuBudgetGb}");
                checks.Add("memory", $"{s.ProfileId} models hold {held.GetValueOrDefault(s.ProfileId):0.00} GB of GPU memory",
                    held.TryGetValue(s.ProfileId, out double h) && Math.Abs(s.GpuHeldGb - h) < 0.005, $"{s.GpuHeldGb}");
                checks.Add("memory", $"{s.ProfileId} code generation as worked out by hand",
                    (s.Code?.Key ?? "-") == (sample.CodeModel ?? "-") && (s.Code is null || s.Code.Lane == "gpu"), s.Code?.Key ?? "-");
                checks.Add("memory", $"{s.ProfileId} industry workflows as worked out by hand", (s.Industry?.Key ?? "-") == (sample.IndustryModel ?? "-"), s.Industry?.Key ?? "-");
                checks.Add("memory", $"{s.ProfileId} biggest workflow model on its own", s.IndustryAlone?.Key == alone.GetValueOrDefault(s.ProfileId), s.IndustryAlone?.Key ?? "-");
                int room = s.ProfileId switch { "nvidia-n1x-128" => 1, "nvidia-n1x-128-gpu96" => 4, _ => 0 };
                checks.Add("memory", $"{s.ProfileId} room for {room} more 14B-class models", s.RoomFor14B == room, $"{s.RoomFor14B}");
            }
        }

        var tops = new Dictionary<string, double>
        {
            ["snapdragon-x2-plus-16"] = 80, ["snapdragon-x2-plus-24"] = 80, ["snapdragon-x2-elite-64"] = 80,
            ["intel-series-3-8"] = 47, ["intel-series-3-24"] = 47, ["intel-series-3-64"] = 50,
        };
        checks.Add("memory", "six Intel and Snapdragon Surfaces", MemoryTiers.Npu.Count == tops.Count && MemoryTiers.Npu.All(n => tops.ContainsKey(n.ProfileId)));
        foreach (var n in MemoryTiers.Npu)
        {
            var sample = SimulatedDevices.Find(n.ProfileId)!;
            checks.Add("memory", $"{n.ProfileId} NPU TOPS match its spec sheet", tops.TryGetValue(n.ProfileId, out double rated) && n.NpuTops == rated, $"{n.NpuTops}");
            checks.Add("memory", $"{n.ProfileId} cites its spec sheet and the 16 GB rule",
                MemoryTiers.NpuSources.TryGetValue(n.ProfileId, out var ids) && ids.Length >= 2 && ids.Contains("S5"));
            checks.Add("memory", $"{n.ProfileId} is Copilot+ class only with {MemoryTiers.CopilotPlusMinGb:0} GB or more",
                n.CopilotPlusClass == (n.InstalledGb >= MemoryTiers.CopilotPlusMinGb), $"{n.InstalledGb} GB");
            checks.Add("memory", $"{n.ProfileId} card plans as worked out by hand",
                (n.Npu?.Key ?? "-") == (sample.NpuModel ?? "-") && (n.Draft?.Key ?? "-") == (sample.DraftModel ?? "-")
                && (n.Industry?.Key ?? "-") == (sample.IndustryModel ?? "-"), n.Runs);
            checks.Add("memory", $"{n.ProfileId} says where the industry workflows run, or why not",
                n.Draft is not null && n.Runs.Contains(n.Industry is null ? "The industry workflows need " : "industry workflows", StringComparison.Ordinal), n.Runs);
        }

        // The talk track's code, gpt-oss and NPU answers say what the computed headlines say.
        var headlines = MemoryTiers.Headlines().ToList();
        checks.Add("memory", "six computed headlines", headlines.Count == 6, string.Join(" | ", headlines));
        checks.Add("claims", "code generation from 32 GB, and why not at 24 GB",
            MemoryTiers.CodeFromGb == 32 && headlines.Any(h => h.Contains(" from 32 GB. At 24 GB, the GPU gets at most 8 GB, too little for a code model.", StringComparison.Ordinal)),
            headlines.FirstOrDefault() ?? "");
        const string after = "next to the code and drafting models ";
        string? gptLine = headlines.FirstOrDefault(h => h.Contains("runs the industry workflows " + after, StringComparison.Ordinal));
        string ways = gptLine is null ? "" : gptLine[(gptLine.IndexOf(after, StringComparison.Ordinal) + after.Length)..].TrimEnd('.');
        checks.Add("claims", "the gpt-oss answer matches the computed tiers",
            ways == "from 64 GB with the NVIDIA app maximum, or at 128 GB by default"
            && Pitch.Objections.Any(o => o.Answer.Contains(after + ways + ".", StringComparison.Ordinal)), ways);
        string? codeWays = MemoryTiers.FlagshipCodeSizes;
        checks.Add("claims", "the Qwen3.8 27B answer matches the computed tiers",
            codeWays == "from 64 GB with the NVIDIA app maximum, or at 128 GB by default" && MemoryTiers.BaseCodeTitle == "Qwen2.5-Coder 14B"
            && headlines.Contains($"{MemoryTiers.FlagshipCodeTitle} takes over code generation next to the industry and drafting models {codeWays}.")
            && Pitch.Objections.Any(o => o.Answer.Contains(
                $"next to the industry and drafting models {codeWays}, and {MemoryTiers.BaseCodeTitle} from {MemoryTiers.CodeFromGb} GB.", StringComparison.Ordinal)),
            codeWays ?? "-");

        var families = MemoryTiers.NpuFamilies;
        string all = string.Join(" | ", families.Select(f => $"{f.Short}: {f.Everyday.Key} from {f.FromGb} GB, workflows {f.Industry?.Key ?? "-"} from {f.IndustryFromGb} GB"));
        checks.Add("memory", "Intel: Phi-4 mini on the NPU from 16 GB, shared by the workflows",
            families.FirstOrDefault(f => f.Short == "Intel") is { FromGb: 16, IndustryFromGb: 16, Shared: true } intel && intel.Everyday.Key == "phi-4-mini@npu", all);
        checks.Add("memory", "Snapdragon: Phi-3.5 mini on the NPU from 16 GB, the workflows on Phi-4 mini on the GPU from 24 GB",
            families.FirstOrDefault(f => f.Short == "Snapdragon") is { FromGb: 16, IndustryFromGb: 24 } snapdragon
            && snapdragon.Everyday.Key == "phi-3.5-mini@npu" && snapdragon.Industry?.Key == "phi-4-mini@gpu", all);
        var npuAnswer = Pitch.Objections.FirstOrDefault(o => o.Question.Contains("Intel and Snapdragon", StringComparison.Ordinal))?.Answer ?? "";
        checks.Add("claims", "the Intel and Snapdragon answer matches the computed tiers",
            families.Count == 2 && families.All(f => npuAnswer.Contains(f.TalkTrack, StringComparison.Ordinal) && headlines.Contains(f.Headline))
            && npuAnswer.Contains($"With {families.Min(f => f.FromGb)} GB or more, the kit runs ", StringComparison.Ordinal), npuAnswer);

        // "Show them on ...": every Surface the line names runs the industry workflows (each family's Copilot+ class samples from the size it
        // names, and every Ultra memory size at the NVIDIA app's default split).
        var misses = families.Where(f => f.Industry is not null)
            .SelectMany(f => SimulatedDevices.Profiles.Where(s => s.Id.StartsWith(MemoryTiers.NpuChips.First(c => c.Short == f.Short).Prefix, StringComparison.Ordinal)
                && !s.Hardware.IsEmulated && s.Hardware.Profile.PcClass == "copilot-plus" && s.Hardware.Profile.Memory.Tier >= f.IndustryFromGb))
            .Where(s => RoleCatalog.Expected(s.Hardware.Profile, RoleCatalog.PlanOrder).GetValueOrDefault("industry") is null).Select(s => s.Id)
            .Concat(MemoryTiers.Ultra.Where(t => t.Default.Industry is null).Select(t => t.Default.ProfileId)).ToList();
        string runOn = MemoryTiers.WorkflowsRunOn();
        checks.Add("claims", "every Surface the 'show them on' line names runs the industry workflows",
            misses.Count == 0 && runOn.StartsWith("Surface Laptop Ultra with the NVIDIA app's default split, or a Surface with ", StringComparison.Ordinal),
            string.Join(",", misses) + " | " + runOn);

        // Every model a role can take has a KV shape, so its plan counts the KV cache.
        var catalog = Dk.Catalog.Default;
        var shapeless = RoleCatalog.NpuModels.Concat(RoleCatalog.CodeModels).Concat(RoleCatalog.DraftModels).Concat(RoleCatalog.IndustryModels)
            .Append(RoleCatalog.IndustrySmallest).Append(RoleCatalog.DraftFallback).Distinct()
            .Where(a => catalog.Models.GetValueOrDefault(a)?.Kv is null).ToList();
        checks.Add("memory", "every model a role can take has a KV shape", shapeless.Count == 0, string.Join(",", shapeless));

        // Qwen3.8 27B writes code only where the biggest workflow model and the first drafting model still fit beside it.
        double flagshipNeed = RoleCatalog.FlagshipNeedGb("gpu");
        var codeLanes = SimulatedDevices.Profiles
            .Where(s => !s.Hardware.IsEmulated && s.Hardware.Profile.Lane("gpu") is { Available: true } g && RoleCatalog.IsCodeLane(g))
            .Select(s => (s.Id, Budget: s.Hardware.Profile.Lane("gpu")!.BudgetGb, Plan: RoleCatalog.Expected(s.Hardware.Profile, RoleCatalog.PlanOrder))).ToList();
        var flagshipOn = codeLanes.Where(x => x.Plan.GetValueOrDefault("code")?.Alias == RoleCatalog.FlagshipCode).Select(x => x.Id).ToList();
        var gateBroken = codeLanes.Where(x => flagshipOn.Contains(x.Id) != (x.Budget + 1e-9 >= flagshipNeed)
                || (flagshipOn.Contains(x.Id) && (x.Plan.GetValueOrDefault("industry")?.Alias != RoleCatalog.IndustryModels[0]
                    || x.Plan.GetValueOrDefault("draft")?.Alias != RoleCatalog.DraftModels[0])))
            .Select(x => x.Id).ToList();
        checks.Add("memory", "Qwen3.8 27B writes code only where gpt-oss 20B and Phi-4 mini still fit beside it (41.74 GB)",
            gateBroken.Count == 0 && Math.Abs(flagshipNeed - 41.74) < 0.001, $"{string.Join(",", gateBroken)} | {flagshipNeed:0.00} GB");
        checks.Add("memory", "Qwen3.8 27B runs on Surface Laptop Ultra 64 GB at the NVIDIA app maximum and 128 GB at both splits",
            flagshipOn.Order(StringComparer.Ordinal).SequenceEqual(["nvidia-n1x-128", "nvidia-n1x-128-gpu96", "nvidia-n1x-64-gpu48"]), string.Join(",", flagshipOn));

        // Its template thinks by default; the kit sends thinking off as a JSON boolean (a template reads the string "false" as true).
        string? qwenKwargs = catalog.Models[RoleCatalog.FlagshipCode].ChatTemplateKwargs is { Count: > 0 } kwargs ? JsonSerializer.Serialize(kwargs) : null;
        string? merged = Dk.FoundryLocal.FoundryEngine.ChatTemplateKwargs(qwenKwargs, "low");
        checks.Add("memory", "Qwen3.8 27B is sent enable_thinking false; other models keep only their reasoning effort",
            Dk.FoundryLocal.FoundryEngine.ChatTemplateKwargs(qwenKwargs, null) == """{"enable_thinking":false}"""
            && merged == """{"enable_thinking":false,"reasoning_effort":"low"}"""
            && Dk.FoundryLocal.FoundryEngine.ChatTemplateKwargs(null, "low") == """{"reasoning_effort":"low"}"""
            && Dk.FoundryLocal.FoundryEngine.ChatTemplateKwargs(null, null) is null, merged ?? "null");
    }

    /// <summary>Context windows: every prompt fits the smallest window the kit gives a model, and the cap the runtime writes into a build's
    /// genai_config.json for one load is the planned one and is put back exactly.</summary>
    private static void WindowChecks(Checks checks)
    {
        var catalog = Dk.Catalog.Default;
        var rule = catalog.KvCache;

        // About 3 characters a token (English prose runs nearer 4), 150 tokens for the chat template, and the whole answer budget.
        static int Tokens(int chars) => (chars + 2) / 3 + 150;
        long least = rule.MinWindow;
        foreach (var d in Demos.All)
        {
            int need = Tokens(d.System.Length + Demos.MaxInputChars) + d.MaxTokens;
            checks.Add("windows", $"{d.Id} fits a {least}-token window with the input box full", need <= least, $"{need}");
            checks.Add("windows", $"{d.Id} presets fit the input box", d.Presets.All(p => p.Text.Length <= Demos.MaxInputChars));
        }
        foreach (var w in Industries.All)
        {
            int need = Tokens(IndustryRunner.ReasoningLow.Length + w.System.Length + Demos.MaxInputChars) + w.MaxTokens;
            checks.Add("windows", $"{w.Id} fits a {least}-token window with the input box full", need <= least, $"{need}");
            checks.Add("windows", $"{w.Id} sample fits the input box", w.Preset.Text.Length <= Demos.MaxInputChars, $"{w.Preset.Text.Length}");
        }
        // A model that thinks first (gpt-oss) runs on the GPU, or on the CPU when a test forces that lane: the smaller window of the two.
        var thinkers = RoleCatalog.IndustryModels.Select(a => catalog.Models.GetValueOrDefault(a)).Where(m => m is { Thinks: true }).ToList();
        long thinkWindow = thinkers.SelectMany(m => new[] { "gpu", "cpu" }.Select(lane => catalog.KvFor(m, lane)?.Window ?? 0)).DefaultIfEmpty(long.MaxValue).Min();
        int longest = Industries.All.Max(w => Tokens(IndustryRunner.ReasoningLow.Length + w.System.Length + Demos.MaxInputChars) + w.MaxTokens) + Industries.ThinkingAllowance;
        checks.Add("windows", "a model that thinks first has room for the longest workflow and its thinking", longest <= thinkWindow, $"{longest} of {thinkWindow}");

        // A build shaped like Foundry Local's Phi-4 mini (32 layers, 8 KV heads of 128, a 128K window), in a scratch folder.
        string root = Path.Combine(Path.GetTempPath(), "saleskit-window-check-" + Guid.NewGuid().ToString("N"));
        static string Config(long window, bool share, int layers = 32, int kvHeads = 8, int headSize = 128) => $$"""
            {
              "model": {
                "context_length": {{window}},
                "decoder": { "head_size": {{headSize}}, "hidden_size": 3072, "num_attention_heads": 24, "num_hidden_layers": {{layers}}, "num_key_value_heads": {{kvHeads}} },
                "type": "phi3"
              },
              "search": { "do_sample": false, "max_length": {{window}}, "past_present_share_buffer": {{(share ? "true" : "false")}} }
            }
            """;
        string Build(string name, string json)
        {
            string folder = Path.Combine(root, name, "v1");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "genai_config.json"), json);
            return Path.Combine(root, name);
        }
        static long? Max(string config) =>
            System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(config))?["search"]?["max_length"]?.GetValue<long>();
        try
        {
            string original = Config(131072, share: true);
            string phi = Build("phi", original);
            string config = Dk.FoundryLocal.ModelWindow.ConfigPath(phi) ?? "";
            var gpu = Dk.FoundryLocal.ModelWindow.Cap(phi, rule, "gpu");
            long planned = catalog.KvFor(catalog.Models["phi-4-mini"], "gpu")?.Window ?? -1;
            checks.Add("windows", "the GPU cap is the window the plan counts", gpu?.Window == planned && Max(config) == planned && planned == 8192, $"{gpu?.Window}, plan {planned}");
            checks.Add("windows", "the build's own file is kept while capped",
                File.Exists(config + Dk.FoundryLocal.ModelWindow.OriginalSuffix) && Dk.FoundryLocal.ModelWindow.FromConfig(config) == 131072);
            var again = Dk.FoundryLocal.ModelWindow.Cap(phi, rule, "gpu");
            checks.Add("windows", "capping twice keeps the build's own file", again?.Window == 8192
                && File.ReadAllText(config + Dk.FoundryLocal.ModelWindow.OriginalSuffix) == original);
            var cpu = Dk.FoundryLocal.ModelWindow.Cap(phi, rule, "cpu");
            checks.Add("windows", "the CPU cap starts from the build's own window (32-bit cache: 4K)",
                cpu?.Window == 4096 && Max(config) == 4096 && catalog.KvFor(catalog.Models["phi-4-mini"], "cpu")?.Window == 4096, $"{cpu?.Window}");
            checks.Add("windows", "putting it back restores the build's own file exactly",
                cpu?.Restore() == true && File.ReadAllText(config) == original && !File.Exists(config + Dk.FoundryLocal.ModelWindow.OriginalSuffix)
                && !Dk.FoundryLocal.ModelWindow.Restore(config));
            checks.Add("windows", "NPU builds are never touched",
                Dk.FoundryLocal.ModelWindow.Cap(phi, rule, "npu") is null && File.ReadAllText(config) == original);

            string unshared = Config(131072, share: false);
            string dynamic = Build("dynamic", unshared);
            checks.Add("windows", "a build without a shared KV buffer keeps its window",
                Dk.FoundryLocal.ModelWindow.Cap(dynamic, rule, "gpu") is null
                && File.ReadAllText(Dk.FoundryLocal.ModelWindow.ConfigPath(dynamic)!) == unshared);
            string small = Config(4096, share: true);
            string fits = Build("small", small);
            checks.Add("windows", "a build that already asks for a small window keeps it",
                Dk.FoundryLocal.ModelWindow.Cap(fits, rule, "gpu") is null && File.ReadAllText(Dk.FoundryLocal.ModelWindow.ConfigPath(fits)!) == small);
            // gpt-oss 20B: 24 layers, 8 KV heads of 64; its cache at 16K is 0.75 GB, so it keeps the full 16K.
            string oss = Build("oss", Config(131072, share: true, layers: 24, kvHeads: 8, headSize: 64));
            checks.Add("windows", "gpt-oss 20B gets 16K on the GPU, as planned",
                Dk.FoundryLocal.ModelWindow.Cap(oss, rule, "gpu")?.Window == 16384 && catalog.KvFor(catalog.Models["gpt-oss-20b"], "gpu")?.Window == 16384);

            // Qwen3.8 27B's build: a paged KV engine whose memory profiles switch to bigger block pools, and a KV cache in 16 of its
            // 64 layers (4 KV heads of 256); the other 48 keep a fixed-size state.
            string layerIds = string.Join(", ", Enumerable.Range(0, 16).Select(i => i * 4 + 3));
            string pagedOriginal = $$"""
                {
                  "model": {
                    "context_length": 262144,
                    "decoder": {
                      "head_size": 256, "hidden_size": 5120, "num_attention_heads": 24, "num_hidden_layers": 64, "num_key_value_heads": 4,
                      "state_groups": [ { "kind": "fixed_recurrent", "layer_ids": [0, 1, 2] }, { "kind": "paged_kv", "layer_ids": [{{layerIds}}] } ]
                    },
                    "type": "qwen3_5"
                  },
                  "engine": { "dynamic_batching": { "block_size": 256, "max_batch_size": 1, "num_blocks": 407, "max_scheduled_tokens": 512 } },
                  "runtime_profiles": [
                    { "id": "small", "eligibility": { "min_free_device_memory_bytes": 8589934592 }, "overlay": { "engine": { "dynamic_batching": { "num_blocks": 1037 } }, "search": { "chunk_size": 512 } } },
                    { "id": "large", "eligibility": { "min_free_device_memory_bytes": 68719476736 }, "overlay": { "engine": { "dynamic_batching": { "num_blocks": 4122 } } } }
                  ],
                  "search": { "max_length": 262144, "past_present_share_buffer": true, "top_k": 20, "top_p": 0.95, "chunk_size": 512 }
                }
                """;
            string qwen = Build("qwen", pagedOriginal);
            string pagedConfig = Dk.FoundryLocal.ModelWindow.ConfigPath(qwen) ?? "";
            var pagedCap = Dk.FoundryLocal.ModelWindow.Cap(qwen, rule, "gpu");
            var qwenKv = catalog.KvFor(catalog.Models[RoleCatalog.FlagshipCode], "gpu");
            var expectedPaged = JsonNode.Parse(pagedOriginal)!;
            expectedPaged["model"]!["context_length"] = 16384;
            expectedPaged["search"]!["max_length"] = 16384;
            expectedPaged["engine"]!["dynamic_batching"]!["num_blocks"] = 64;
            foreach (var profile in expectedPaged["runtime_profiles"]!.AsArray()) profile!["overlay"]!["engine"]!["dynamic_batching"]!["num_blocks"] = 64;
            checks.Add("windows", "Qwen3.8 27B gets 16K in 64 blocks on the GPU in every memory profile, as planned, and nothing else changes",
                pagedCap is { Window: 16384, Plan.Blocks: 64 } && qwenKv is { Window: 16384 } && Math.Abs(pagedCap.Plan.KvGb - qwenKv.Value.Gb) < 1e-9
                && JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(pagedConfig)), expectedPaged),
                $"{pagedCap?.Window} tokens in {pagedCap?.Plan.Blocks} blocks, {pagedCap?.Plan.KvGb:0.00} GB; plan {qwenKv?.Window} tokens, {qwenKv?.Gb:0.00} GB");
            checks.Add("windows", "a capped paged build needs no further cap, and putting it back restores it exactly",
                Dk.FoundryLocal.ModelWindow.PlanCap(File.ReadAllText(pagedConfig), rule, "gpu") is null
                && pagedCap?.Restore() == true && File.ReadAllText(pagedConfig) == pagedOriginal);

            Dk.FoundryLocal.ModelWindow.Cap(phi, rule, "gpu");
            var restored = Dk.FoundryLocal.ModelWindow.RestoreAll([root]);
            checks.Add("windows", "a left-over cap is put back at start-up",
                restored.Count == 2 && File.ReadAllText(config) == original
                && Directory.EnumerateFiles(root, "*" + Dk.FoundryLocal.ModelWindow.OriginalSuffix, SearchOption.AllDirectories).Any() == false,
                string.Join(", ", restored.Select(Path.GetFileName)));
        }
        catch (Exception exception) { checks.Add("windows", "window cap checks ran", false, exception.Message); }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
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
        var real = HardwareProbe.Probe();
        var planAs = SimulatedDevices.Find(options.PlanAs);
        if (options.PlanAs is not null && (planAs is null || KitPackage.Recommended(planAs.Hardware) != KitPackage.Recommended(real)))
        {
            Console.Error.WriteLine($"--plan-as needs a sample device that takes this PC's package ({KitPackage.Recommended(real)}): " +
                string.Join(", ", SimulatedDevices.Profiles.Where(s => KitPackage.Recommended(s.Hardware) == KitPackage.Recommended(real)).Select(s => s.Id)) + ".");
            return 2;
        }
        using var awake = new KeepAwake();
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(options.AllowDownload ? 90 : 30));
        var a = Tiers.Assess(planAs?.Hardware ?? real);
        Console.WriteLine(Describe(a));
        if (planAs is not null) Console.WriteLine($"Test mode: models are planned as on the sample device {planAs.Id} and run on this PC (--plan-as).");
        if (options.Lane is not null) Console.WriteLine($"Test mode: every model runs on the {options.Lane.ToUpperInvariant()} (--lane {options.Lane}).");
        var report = new JsonObject
        {
            ["mode"] = "live-test", ["assessment"] = a.Describe(), ["packageInfo"] = PackageInfo(real), ["forcedLane"] = options.Lane,
            ["plannedAs"] = planAs?.Id, ["powerThrottlingOff"] = Native.PowerThrottlingOff,
        };
        var runs = new JsonArray();
        var plans = new JsonArray();
        var placements = new JsonArray();
        int failed = 0;
        await using var engine = new KitEngine(real, options.Lane) { PlanProfile = planAs?.Hardware.Profile };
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
            foreach (var w in Industries.All)
            {
                if (engine.Role(IndustryRunner.Role) is null)
                {
                    string why = a.Industry is null ? "No model big enough for the industry workflows fits this PC." : engine.Problem(IndustryRunner.Role) ?? "The industry model is not loaded.";
                    runs.Add(new JsonObject { ["workflow"] = w.Id, ["skipped"] = true, ["reason"] = why });
                    Console.WriteLine($"SKIP {w.Industry} / {w.Title}: {why}");
                    continue;
                }
                try
                {
                    var run = await IndustryRunner.RunAsync(engine, w, w.Preset.Text, true, null, cts.Token);
                    // A draft that leaves out a key detail tells the seller to run it again, so the test does that once too.
                    IndustryRun? first = null;
                    if (!run.Ok && run.Missing.Length > 0)
                        (first, run) = (run, await IndustryRunner.RunAsync(engine, w, w.Preset.Text, true, null, cts.Token));
                    bool leaked = run.Text.Contains("<|", StringComparison.Ordinal);
                    var node = run.Describe();
                    node["leakedMarkers"] = leaked;
                    if (first is not null) node["firstTry"] = first.Describe();
                    runs.Add(node);
                    bool ok = run.Ok && !leaked;
                    if (!ok) failed++;
                    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {w.Industry} / {w.Title}: {run.Result?.Summary}" +
                        (first is null ? "" : $" (second try; the first missed: {string.Join(", ", first.Missing)})") +
                        (run.Ok ? "" : " " + run.Note) + (leaked ? " Harmony markers reached the draft." : ""));
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    failed++;
                    runs.Add(new JsonObject { ["workflow"] = w.Id, ["ok"] = false, ["error"] = exception.Message });
                    Console.WriteLine($"FAIL {w.Industry} / {w.Title}: {Format.FirstLine(exception.Message)}");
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
