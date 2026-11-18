using Fl = SurfaceDeviceKit.FoundryLocal;

namespace SalesKit.Ai;

internal enum EngineState { NotStarted, Starting, Ready, Unavailable }

/// <summary>A model loaded on this PC for one or more demo roles, with what it took to load.</summary>
internal sealed class LoadedModel(Fl.LoadedModel inner)
{
    internal Fl.LoadedModel Inner { get; } = inner;
    internal string Id => Inner.Id;
    internal string Label => Inner.Label;
    internal string Params => RolePlan.ParamsText(Inner.Choice.ParamsB);
    internal string Ep => Inner.Ep;
    internal string Device => Inner.Device;
    internal string Lane => Inner.Choice.Lane;
    internal double SizeGb => Inner.Choice.FileGb;
    internal bool WasCached => Inner.WasCached;
    internal double LoadSeconds => Inner.LoadSeconds;
    internal double WarmSeconds => Inner.WarmSeconds;
    /// <summary>The photo reading model's extra warm-up on the sample photos' shapes (zero for other models).</summary>
    internal double MediaWarmSeconds { get; set; }
    internal double ReadySeconds => LoadSeconds + WarmSeconds + MediaWarmSeconds;
    internal List<string> Roles { get; } = [];

    internal string Short => $"{Label} on {OnChip(Device, Ep)}";

    internal static string DeviceWord(string device) => device.ToUpperInvariant() switch
    {
        "GPU" => "GPU",
        "NPU" => "NPU",
        "CPU" => "CPU",
        _ => device,
    };

    /// <summary>"the GPU (CUDA)", or just "the CPU" when the runtime is named after the chip.</summary>
    internal static string OnChip(string device, string? ep)
    {
        string word = DeviceWord(device);
        return string.IsNullOrEmpty(ep) || string.Equals(ep, word, StringComparison.OrdinalIgnoreCase) ? $"the {word}" : $"the {word} ({ep})";
    }

    internal JsonObject Describe() => new()
    {
        ["id"] = Id, ["label"] = Label, ["params"] = Params, ["lane"] = Lane, ["device"] = Device, ["ep"] = Ep, ["sizeGb"] = Math.Round(SizeGb, 2),
        ["cachedBeforeStart"] = WasCached, ["loadSeconds"] = Math.Round(LoadSeconds, 2), ["warmSeconds"] = Math.Round(WarmSeconds, 2),
        ["mediaWarmSeconds"] = Math.Round(MediaWarmSeconds, 2),
        ["roles"] = new JsonArray(Roles.Select(r => (JsonNode)r).ToArray()),
    };
}

/// <summary>The model a role will use on this PC, before it is loaded: what it is, where it runs and whether it must download first.</summary>
internal sealed record RolePlan(string Role, Fl.ResolvedModel? Model, string Problem)
{
    internal bool Ok => Model is not null;
    internal string Label => Model?.Title ?? "";
    internal string Params => ParamsText(Model?.ParamsB ?? 0);
    internal string Device => Model?.Device ?? "";
    internal string Lane => Model?.Lane ?? "";
    internal string Ep => Model?.EpLabel ?? "";
    internal double SizeGb => Model?.FileGb ?? 0;
    internal bool Cached => Model?.Cached ?? false;

    internal string Summary => Ok
        ? $"{Label} on {LoadedModel.OnChip(Device, Ep)}, {Format.Gb(SizeGb)}{(Cached ? ", on this PC" : ", needs a download")}"
        : Problem;

    internal static string ParamsText(double billions) => billions > 0 ? $"{billions:0.#} billion parameters" : "";

    internal JsonObject Describe() => new()
    {
        ["role"] = Role, ["ok"] = Ok, ["id"] = Model?.VariantId, ["alias"] = Model?.Alias, ["label"] = Label, ["lane"] = Lane, ["device"] = Device,
        ["ep"] = Ep, ["sizeGb"] = Math.Round(SizeGb, 2), ["requiredGb"] = Model is null ? null : Math.Round(Model.RequiredGb, 2), ["cached"] = Cached,
        ["problem"] = Problem,
    };
}

/// <summary>
/// Local AI for the kit: the Surface device kit's Foundry Local engine (in this process, no service) plus the kit's demo roles.
/// Roles are planned together with <see cref="RoleCatalog"/> so the models a PC loads at once fit its memory; a role that cannot start
/// on its first choice falls back down its ladder (for example, the same model on another lane).
/// </summary>
internal sealed class KitEngine : IAsyncDisposable
{
    private readonly object _sync = new();
    private readonly Dictionary<string, LoadedModel> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LoadedModel> _byRole = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _problems = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RolePlan> _plans = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Folders under %LOCALAPPDATA% whose downloaded models the kit reuses, own folder first.</summary>
    internal static readonly string[] SharedAppData = ["SurfaceSalesKitFall2026", "SurfaceSalesKit", "ASUAgenticShowcase", "SurfaceCES2027", "OfflinePptxForge"];

    /// <param name="hardware">The PC the kit runs on (the engine always uses the real PC).</param>
    /// <param name="forcedLane">npu, gpu or cpu to run every role on one lane (testing); null for each role's own lanes.</param>
    internal KitEngine(HardwareInfo hardware, string? forcedLane = null)
    {
        Hardware = hardware;
        ForcedLane = forcedLane;
        // Diagnostics only: reproduces a PC without the NVIDIA libraries to exercise the model fallback.
        if (Environment.GetEnvironmentVariable("SALESKIT_SKIP_GPU_LIBS") == "1")
            Environment.SetEnvironmentVariable(Fl.FoundryEngine.SkipGpuLibrariesEnvironmentVariable, "1");
        string? appData = Environment.GetEnvironmentVariable("SALESKIT_FOUNDRY_APPDATA");
        Foundry = new Fl.FoundryEngine(options: new Fl.EngineOptions
        {
            AppName = "SurfaceSalesKitFall2026",
            AppDataDirectory = string.IsNullOrWhiteSpace(appData) ? null : Path.GetFullPath(appData),
            // Same Foundry Local SDK as Sales Kit 2.0 and the Offline PPTX Forge, so the apps reuse models the others downloaded.
            SharedAppData = SharedAppData,
            LogsDirectory = AppPaths.LogsDirectory,
            Log = AppPaths.Log,
            SpeechWarmUp = MediaRunner.WarmUpSpeech,
        });
        Foundry.StatusChanged += (_, _) => RaiseChanged();
    }

    internal HardwareInfo Hardware { get; }

    /// <summary>Test mode (--plan-as): plans with a sample device's lanes and budgets instead of this PC's; models still run on this PC,
    /// counted and windowed as on the sample device.</summary>
    internal SurfaceDeviceKit.DeviceProfile? PlanProfile { get => Foundry.PlanProfile; init => Foundry.PlanProfile = value; }

    internal Fl.FoundryEngine Foundry { get; }

    internal string? ForcedLane { get; }

    internal EngineState State => Foundry.State switch
    {
        Fl.EngineState.Starting => EngineState.Starting,
        Fl.EngineState.Ready => EngineState.Ready,
        Fl.EngineState.Unavailable => EngineState.Unavailable,
        _ => EngineState.NotStarted,
    };

    internal string Status => Foundry.Status;

    internal string AppDataDirectory => Foundry.AppDataDirectory;

    internal event Action? Changed;

    internal IReadOnlyList<LoadedModel> Loaded
    {
        get { lock (_sync) return _byId.Values.ToList(); }
    }

    internal LoadedModel? Role(string role)
    {
        lock (_sync) return _byRole.GetValueOrDefault(role);
    }

    internal string? Problem(string role)
    {
        lock (_sync) return _problems.GetValueOrDefault(role);
    }

    internal RolePlan? PlanFor(string role)
    {
        lock (_sync) return _plans.GetValueOrDefault(role);
    }

    private void SetProblem(string role, string problem)
    {
        lock (_sync) _problems[role] = problem;
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        try { Changed?.Invoke(); }
        catch (Exception exception) { AppPaths.LogError("Engine Changed handler", exception); }
    }

    /// <summary>Starts Foundry Local and registers the execution providers this PC's lanes need (downloads only when allowed).
    /// Turning downloads on after a start restarts Foundry Local, which unloads every model; the roles are cleared to match.</summary>
    internal async Task InitAsync(bool allowDownload, CancellationToken ct)
    {
        try { await Foundry.InitializeAsync(allowDownload, null, ct); }
        finally { Reconcile(); }
    }

    private void Reconcile()
    {
        var live = Foundry.LoadedModels;
        lock (_sync)
        {
            foreach (var (id, model) in _byId.ToList())
            {
                if (live.Any(l => ReferenceEquals(l, model.Inner))) continue;
                _byId.Remove(id);
                foreach (string role in model.Roles) _byRole.Remove(role);
            }
        }
        RaiseChanged();
    }

    internal async Task<RolePlan> PlanAsync(string role, bool allowDownload, CancellationToken ct) =>
        (await PlanRolesAsync([role], allowDownload, ct))[role];

    /// <summary>
    /// Picks the model for each role, together: models already loaded and other roles' plans hold their memory first, then the NPU demo,
    /// code and drafting each take the first rung of their ladder that this PC's catalog has, that fits next to the others and (with
    /// downloads off) is already on the PC. Photo reading and voice notes go last, in the order that runs more of their workflows
    /// (see <see cref="RoleCatalog.MediaOrders"/>). A role that already has a model keeps it.
    /// </summary>
    internal async Task<IReadOnlyDictionary<string, RolePlan>> PlanRolesAsync(IEnumerable<string> roles, bool allowDownload, CancellationToken ct)
    {
        var wanted = roles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var profile = PlanProfile ?? Foundry.Hardware.Profile;
        var ledger = new MemoryLedger();
        var loaded = Foundry.LoadedModels;
        foreach (var model in loaded)
            if (profile.Lane(model.Choice.Lane) is { } lane) ledger.Hold(MemoryLedger.Key(model.Choice.Alias, lane.Id), lane, model.Choice.RequiredGb);
        lock (_sync)
            foreach (var (role, plan) in _plans)
                if (!wanted.Contains(role) && plan.Model is { } m && profile.Lane(m.Lane) is { } lane)
                    ledger.Hold(MemoryLedger.Key(m.Alias, m.Lane), lane, m.RequiredGb);

        var result = new Dictionary<string, RolePlan>(StringComparer.OrdinalIgnoreCase);
        foreach (string role in RoleCatalog.PlanOrder.Where(wanted.Contains)) Record(result[role] = await PlanRoleAsync(role, ledger));

        // Photo reading and voice notes in both orders (RoleCatalog.MediaOrders); the first unless the other runs more media workflows.
        string[] media = [.. RoleCatalog.MediaRoles.Where(wanted.Contains)];
        Dictionary<string, RolePlan>? best = null;
        foreach (string[] order in RoleCatalog.MediaOrders(media))
        {
            var trial = ledger.Clone();
            var plans = new Dictionary<string, RolePlan>(StringComparer.OrdinalIgnoreCase);
            foreach (string role in order) plans[role] = await PlanRoleAsync(role, trial);
            if (best is null || Opened(plans) > Opened(best)) best = plans;
        }
        foreach (string role in media) Record(result[role] = best![role]);
        RaiseChanged();
        return result;

        async Task<RolePlan> PlanRoleAsync(string role, MemoryLedger held)
        {
            if (Role(role) is { } ready) return new RolePlan(role, ready.Inner.Choice, "");
            if (RoleCatalog.MediaRoles.Contains(role) && !IndustryPlanned(result)) return new RolePlan(role, null, RoleCatalog.MediaNeedsIndustry);
            var notes = new List<string>();
            foreach (var (alias, laneId) in RoleCatalog.Ladder(role, profile, ForcedLane))
            {
                var lane = profile.Lane(laneId)!;
                var (model, why) = await Foundry.ResolveModelAsync(alias, laneId, ct);
                if (model is null)
                {
                    notes.Add(why);
                    continue;
                }
                string key = MemoryLedger.Key(alias, laneId);
                if (!held.Fits(key, lane, model.RequiredGb))
                {
                    notes.Add($"{model.Title} would not fit on the {model.LaneLabel} next to the other demo models.");
                    continue;
                }
                if (!model.Cached && !allowDownload && !loaded.Any(l => l.Id == model.VariantId))
                {
                    notes.Add($"{model.Title} for the {model.LaneLabel} is not downloaded yet.");
                    continue;
                }
                held.Hold(key, lane, model.RequiredGb);
                return new RolePlan(role, model, "");
            }
            string problem = notes.Count > 0 ? string.Join(" ", notes.Where(n => n.Length > 0).Distinct().Take(3))
                : RoleCatalog.Ladder(role, profile, ForcedLane).Any() ? "No model is configured for this demo."
                : $"This PC has no lane for {RoleCatalog.PurposeMidSentence(role)}.";
            return new RolePlan(role, null, problem);
        }

        void Record(RolePlan plan)
        {
            lock (_sync)
            {
                _plans[plan.Role] = plan;
                if (plan.Ok) _problems.Remove(plan.Role);
                else _problems[plan.Role] = plan.Problem;
            }
        }

        static int Opened(Dictionary<string, RolePlan> plans) => MediaWorkflows.Opened(r => plans.GetValueOrDefault(r)?.Model?.Alias);
    }

    /// <summary>The industry workflows have a model: planned in this round, loaded, or planned earlier.</summary>
    private bool IndustryPlanned(IReadOnlyDictionary<string, RolePlan> round)
    {
        if (round.TryGetValue("industry", out var now)) return now.Ok;
        if (Role("industry") is not null) return true;
        lock (_sync) return _plans.TryGetValue("industry", out var earlier) && earlier.Ok;
    }

    /// <summary>Downloads (only when allowed), loads and warms the planned model; roles that plan the same model share it.</summary>
    internal async Task<LoadedModel?> LoadAsync(RolePlan plan, bool allowDownload, Action<string>? progress, CancellationToken ct)
    {
        if (Role(plan.Role) is { } ready) return ready;
        if (plan.Model is null)
        {
            SetProblem(plan.Role, plan.Problem);
            return null;
        }
        try
        {
            var inner = await Foundry.LoadAsync(plan.Model, allowDownload, progress, ct);
            LoadedModel model;
            bool created = false;
            lock (_sync)
            {
                if (!_byId.TryGetValue(inner.Id, out model!) || !ReferenceEquals(model.Inner, inner))
                {
                    model = new LoadedModel(inner);
                    created = true;
                }
            }
            if (created && inner.Choice.IsVision)
            {
                progress?.Invoke($"Warming up {plan.Label} on the sample photos...");
                if (await WarmPhotosAsync(model, ct) is { } failure)
                {
                    await Foundry.UnloadAsync(inner, CancellationToken.None);
                    SetProblem(plan.Role, $"{plan.Label} loaded on the {LoadedModel.DeviceWord(plan.Device)} but could not read a photo: {failure}");
                    return null;
                }
            }
            lock (_sync)
            {
                _byId[inner.Id] = model;
                if (!model.Roles.Contains(plan.Role)) model.Roles.Add(plan.Role);
                _byRole[plan.Role] = model;
                _problems.Remove(plan.Role);
            }
            AppPaths.Log($"{plan.Role}: {model.Short}, load {model.LoadSeconds:0.0} s, warm {model.WarmSeconds:0.0} s" +
                (model.MediaWarmSeconds > 0 ? $", photo warm-up {model.MediaWarmSeconds:0.0} s" : ""));
            RaiseChanged();
            return model;
        }
        catch (OperationCanceledException) { throw; }
        catch (Fl.DownloadRequiredException)
        {
            SetProblem(plan.Role, $"{plan.Label} is not on this PC yet ({Format.Gb(plan.SizeGb)}). Select Get ready to download it.");
        }
        catch (Fl.ModelLoadException exception)
        {
            SetProblem(plan.Role, exception.Message);
        }
        catch (Exception exception)
        {
            AppPaths.LogError($"Load {plan.Model.VariantId} for {plan.Role}", exception);
            SetProblem(plan.Role, $"{plan.Label} could not start on the {LoadedModel.DeviceWord(plan.Device)}: {Format.FirstLine(exception.Message)}");
        }
        return null;
    }

    /// <summary>
    /// cuDNN tunes its kernels the first time it sees an image shape, so each sample photo shape gets one throw-away pass while the
    /// model loads rather than in front of a customer. Returns why a photo could not be read, or null.
    /// </summary>
    private async Task<string?> WarmPhotosAsync(LoadedModel model, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            var images = new List<PreparedImage>();
            foreach (var media in MediaWorkflows.Of(MediaKind.Photo).Where(m => File.Exists(m.AssetPath)))
                images.Add(await Images.PrepareAsync(media.AssetPath));
            if (images.Count == 0) images.Add(await Images.PrepareAsync(Images.SolidPng(64, 64), "blank"));
            foreach (var image in images.DistinctBy(i => (i.Width, i.Height)))
                await Chat.RunWithImageAsync(this, model, "", "Reply with OK.", image.Png, new GenOptions { MaxTokens = 1, AllowEmpty = true, Temperature = 0 }, null, ct);
            return null;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception)
        {
            AppPaths.LogError($"Photo warm-up on {model.Id}", exception);
            return Format.FirstLine(exception.Message);
        }
        finally { model.MediaWarmSeconds = clock.Elapsed.TotalSeconds; }
    }

    /// <summary>
    /// Loads the planned model; if it will not start (a driver or provider problem), plans the role again without it, such as the same
    /// model on another lane or a smaller one, and tries that. The first failure stays as the problem if none start.
    /// </summary>
    internal async Task<(RolePlan Plan, LoadedModel? Model)> LoadWithFallbackAsync(RolePlan plan, bool allowDownload, Action<string>? progress, CancellationToken ct)
    {
        string? first = null;
        // Another role may already have found this build broken in this run.
        if (plan.Model is { } planned && Foundry.FailedVariants.Contains(planned.VariantId))
            plan = await PlanAsync(plan.Role, allowDownload, ct);
        for (int attempt = 0; ; attempt++)
        {
            var loaded = await LoadAsync(plan, allowDownload, progress, ct);
            if (loaded is not null) return (plan, loaded);
            if (plan.Model is null || attempt == 2 || !Foundry.FailedVariants.Contains(plan.Model.VariantId)) break;
            first ??= Problem(plan.Role);
            var next = await PlanAsync(plan.Role, allowDownload, ct);
            if (!next.Ok) break;
            AppPaths.Log($"Falling back for {plan.Role}: {plan.Model.VariantId} -> {next.Model!.VariantId}");
            progress?.Invoke($"{plan.Label} did not start on the {LoadedModel.DeviceWord(plan.Device)}; trying {next.Summary}...");
            plan = next;
        }
        if (first is not null) SetProblem(plan.Role, first);
        return (plan, null);
    }

    internal JsonObject Describe()
    {
        lock (_sync)
            return new JsonObject
            {
                ["state"] = State.ToString(),
                ["status"] = Status,
                ["appData"] = AppDataDirectory,
                ["forcedLane"] = ForcedLane,
                ["plans"] = new JsonObject(_plans.Select(p => new KeyValuePair<string, JsonNode?>(p.Key, p.Value.Describe()))),
                ["models"] = new JsonArray(_byId.Values.Select(m => (JsonNode)m.Describe()).ToArray()),
                ["problems"] = new JsonObject(_problems.Select(p => new KeyValuePair<string, JsonNode?>(p.Key, p.Value))),
                ["foundry"] = Foundry.Describe(),
            };
    }

    public async ValueTask DisposeAsync()
    {
        lock (_sync)
        {
            _byId.Clear();
            _byRole.Clear();
        }
        await Foundry.DisposeAsync();
    }
}
