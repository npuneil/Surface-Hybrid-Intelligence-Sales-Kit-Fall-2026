using Microsoft.AI.Foundry.Local;
using Microsoft.Extensions.Logging;
using FoundryConfiguration = Microsoft.AI.Foundry.Local.Configuration;
using FoundryLogLevel = Microsoft.AI.Foundry.Local.LogLevel;

namespace SalesKit.Ai;

internal enum EngineState { NotStarted, Starting, Ready, Unavailable }

/// <summary>A model loaded on this PC for one or more demo roles, with what it took to load.</summary>
internal sealed class LoadedModel
{
    internal required IModel Model { get; init; }
    internal string Id => Model.Id;
    internal required string Label { get; init; }
    internal string Params { get; init; } = "";
    internal required string Ep { get; init; }
    internal required string Device { get; init; }
    internal double SizeGb { get; init; }
    internal bool WasCached { get; init; }
    internal double LoadSeconds { get; set; }
    internal double WarmSeconds { get; set; }
    internal List<string> Roles { get; } = [];

    internal string Short => $"{Label} on the {DeviceWord(Device)} ({Ep})";

    internal static string DeviceWord(string device) => device.ToUpperInvariant() switch
    {
        "GPU" => "GPU",
        "NPU" => "NPU",
        "CPU" => "CPU",
        _ => device,
    };

    internal JsonObject Describe() => new()
    {
        ["id"] = Id, ["label"] = Label, ["params"] = Params, ["device"] = Device, ["ep"] = Ep, ["sizeGb"] = Math.Round(SizeGb, 2),
        ["cachedBeforeStart"] = WasCached, ["loadSeconds"] = Math.Round(LoadSeconds, 2), ["warmSeconds"] = Math.Round(WarmSeconds, 2),
        ["roles"] = new JsonArray(Roles.Select(r => (JsonNode)r).ToArray()),
    };
}

/// <summary>The model a role will use on this PC, before it is loaded: what it is, where it runs and whether it must download first.</summary>
internal sealed record RolePlan(string Role, IModel? Model, string Label, string Params, string Device, string Ep, double SizeGb, bool Cached, string Problem)
{
    internal bool Ok => Model is not null;

    internal string Summary => Ok
        ? $"{Label} on the {LoadedModel.DeviceWord(Device)} ({Ep}), {Format.Gb(SizeGb)}{(Cached ? ", on this PC" : ", needs a download")}"
        : Problem;

    internal JsonObject Describe() => new()
    {
        ["role"] = Role, ["ok"] = Ok, ["id"] = Model?.Id, ["label"] = Label, ["device"] = Device, ["ep"] = Ep,
        ["sizeGb"] = Math.Round(SizeGb, 2), ["cached"] = Cached, ["problem"] = Problem,
    };
}

internal static class ModelFacts
{
    private static readonly (string Key, string Label, string Params)[] Known =
    [
        ("qwen2.5-coder-14b", "Qwen2.5-Coder 14B", "14 billion parameters"),
        ("qwen2.5-coder-7b", "Qwen2.5-Coder 7B", "7 billion parameters"),
        ("qwen2.5-7b", "Qwen2.5 7B", "7 billion parameters"),
        ("qwen2.5-1.5b", "Qwen2.5 1.5B", "1.5 billion parameters"),
        ("qwen2.5-0.5b", "Qwen2.5 0.5B", "0.5 billion parameters"),
        ("phi-4-mini", "Phi-4-mini", "3.8 billion parameters"),
        ("phi-3.5-mini", "Phi-3.5-mini", "3.8 billion parameters"),
    ];

    internal static (string Label, string Params) For(IModel model)
    {
        string key = ((model.Alias ?? "") + " " + model.Id).ToLowerInvariant();
        foreach (var (k, label, parameters) in Known)
            if (key.Contains(k, StringComparison.Ordinal)) return (label, parameters);
        string name = string.IsNullOrWhiteSpace(model.Info.DisplayName) ? (model.Alias ?? model.Id) : model.Info.DisplayName;
        return (name, "");
    }

    internal static string LabelFor(string alias)
    {
        foreach (var (k, label, _) in Known)
            if (alias.Contains(k, StringComparison.OrdinalIgnoreCase)) return label;
        return alias;
    }

    internal static string EpShort(string? ep) => Norm(ep) switch
    {
        "cuda" => "CUDA",
        "nvtensorrtrtx" => "TensorRT for RTX",
        "qnn" => "QNN",
        "openvino" => "OpenVINO",
        "vitisai" => "Vitis AI",
        "webgpu" => "WebGPU",
        "dml" => "DirectML",
        "cpu" => "CPU",
        "" => "unknown",
        var other => other,
    };

    internal static string Norm(string? ep) => (ep ?? "").ToLowerInvariant().Replace("executionprovider", "").Replace("-", "").Replace("_", "").Trim();

    internal static string DeviceOf(IModel model) => model.Info.Runtime?.DeviceType.ToString() ?? "?";
}

/// <summary>Which models each demo role tries, smallest-risk first for the PC's memory, and which variants a role may use.</summary>
internal static class RoleCatalog
{
    internal static string[] Candidates(string role, HardwareInfo hw) => role switch
    {
        "draft" => hw.MemoryGb < 12 ? ["qwen2.5-1.5b", "qwen2.5-0.5b", "phi-4-mini"] : ["phi-4-mini", "phi-3.5-mini", "qwen2.5-1.5b"],
        "npu" => hw.MemoryGb < 12 ? ["qwen2.5-1.5b", "phi-3.5-mini", "phi-4-mini", "qwen2.5-0.5b"] : ["phi-4-mini", "phi-3.5-mini", "qwen2.5-7b", "qwen2.5-1.5b", "qwen2.5-0.5b"],
        "code" => hw.MemoryGb >= 32 ? ["qwen2.5-coder-14b", "qwen2.5-coder-7b"] : ["qwen2.5-coder-7b"],
        _ => [],
    };

    /// <summary>The NPU demo must run on the NPU; code generation must run on the NVIDIA GPU; drafting takes the best device
    /// (only the CPU when the x64 kit runs under emulation, where GPU and NPU runtimes don't load).</summary>
    internal static bool Allows(string role, IModel variant, HardwareInfo hw)
    {
        string device = ModelFacts.DeviceOf(variant).ToUpperInvariant();
        string ep = ModelFacts.Norm(variant.Info.Runtime?.ExecutionProvider);
        return role switch
        {
            "npu" => device == "NPU",
            "code" => ep is "cuda" or "nvtensorrtrtx",
            _ when hw.IsEmulated => device == "CPU",
            _ => true,
        };
    }

    internal static string Purpose(string role) => role switch
    {
        "draft" => "Everyday drafting",
        "npu" => "NPU demo",
        "code" => "Code generation",
        _ => role,
    };
}

/// <summary>
/// Foundry Local inside the kit's own process (no service, no Python): one manager, the execution providers this PC offers,
/// one loaded model per demo role and a generation queue so demos take turns on the accelerator.
/// </summary>
internal sealed class KitEngine : IAsyncDisposable
{
    /// <summary>Earlier Surface demo apps on the same PC: reusing their model cache avoids downloading the same models again.</summary>
    internal static readonly string[] AppDataCandidates = ["SurfaceSalesKit", "ASUAgenticShowcase", "SurfaceCES2027"];

    private readonly HardwareInfo _hardware;
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private readonly SemaphoreSlim _modelGate = new(1, 1);
    private readonly Dictionary<string, LoadedModel> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LoadedModel> _byRole = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _problems = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _usableEps = new(StringComparer.OrdinalIgnoreCase) { "cpu" };
    private readonly HashSet<string> _failed = new(StringComparer.OrdinalIgnoreCase);
    private ICatalog? _catalog;
    private EpInfo[] _eps = [];

    internal KitEngine(HardwareInfo hardware)
    {
        _hardware = hardware;
        EpOrder = DefaultEpOrder(hardware);
    }

    internal SemaphoreSlim Gpu { get; } = new(1, 1);
    internal EngineState State { get; private set; } = EngineState.NotStarted;
    internal string Status { get; private set; } = "Local AI not started.";
    internal event Action? Changed;
    internal string AppDataDirectory { get; private set; } = "";
    internal CudaSupplementStatus? Cuda { get; private set; }
    internal string[] EpOrder { get; }
    internal List<string> EpNotes { get; } = [];
    internal IReadOnlyCollection<string> UsableEps => _usableEps;
    internal IEnumerable<LoadedModel> Loaded => _byId.Values;
    internal ICatalog Catalog => _catalog ?? throw new InvalidOperationException("Foundry Local has not started yet.");

    internal LoadedModel? Role(string role) => _byRole.GetValueOrDefault(role);

    internal string? Problem(string role) => _problems.GetValueOrDefault(role);

    internal static string[] DefaultEpOrder(HardwareInfo hardware)
    {
        var order = new List<string>();
        if (hardware.HasNvidiaGpu) order.AddRange(["cuda", "nvtensorrtrtx"]);
        switch (hardware.Vendor)
        {
            case "qualcomm": order.Add("qnn"); break;
            case "intel": order.Add("openvino"); break;
            case "amd": order.Add("vitisai"); break;
        }
        order.AddRange(["webgpu", "dml", "cpu"]);
        return order.Distinct().ToArray();
    }

    internal void Report(EngineState state, string status)
    {
        State = state;
        Status = status;
        try { Changed?.Invoke(); }
        catch (Exception exception) { AppPaths.LogError("Engine Changed handler", exception); }
    }

    /// <summary>Starts Foundry Local and registers the execution providers already on this PC (downloads only when allowed).</summary>
    internal async Task InitAsync(bool allowEpDownload, CancellationToken ct)
    {
        await _initGate.WaitAsync(ct);
        try
        {
            if (_catalog is null)
            {
                Report(EngineState.Starting, "Starting Foundry Local...");
                if (AppDataDirectory.Length == 0) ChooseAppData();
            }
            // NVIDIA libraries must be in the process before Foundry Local or the CUDA provider loads cuDNN.
            await EnsureCudaAsync(allowEpDownload, ct);
            if (_catalog is null)
            {
                if (!FoundryLocalManager.IsInitialized)
                {
                    var config = new FoundryConfiguration
                    {
                        AppName = new DirectoryInfo(AppDataDirectory).Name,
                        AppDataDir = AppDataDirectory,
                        ModelCacheDir = Path.Combine(AppDataDirectory, "models"),
                        LogsDir = AppPaths.LogsDirectory,
                        LogLevel = FoundryLogLevel.Warning,
                        DisableNonessentialTelemetry = true,
                    };
                    await FoundryLocalManager.CreateAsync(config, new FileLogger(Path.Combine(AppPaths.LogsDirectory, "foundry-local.log")), ct);
                }
                try { _eps = FoundryLocalManager.Instance.DiscoverEps(); }
                catch (Exception exception)
                {
                    AppPaths.LogError("DiscoverEps", exception);
                    EpNotes.Add("Could not list execution providers: " + Format.FirstLine(exception.Message));
                }
            }
            await RegisterEpsAsync(allowEpDownload, ct);
            if (_catalog is null)
            {
                Report(EngineState.Starting, "Opening the model catalog...");
                _catalog = await FoundryLocalManager.Instance.GetCatalogAsync(ct);
                AppPaths.Log($"Foundry Local ready; app data {AppDataDirectory}; usable EPs {string.Join(",", _usableEps)}");
            }
            Report(EngineState.Ready, "Foundry Local is ready.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception)
        {
            AppPaths.LogError("Engine init", exception);
            Report(EngineState.Unavailable, "Local AI could not start: " + Format.FirstLine(exception.Message));
            throw;
        }
        finally { _initGate.Release(); }
    }

    private async Task EnsureCudaAsync(bool allowDownload, CancellationToken ct)
    {
        if (!CudaSupplement.Applies(_hardware) || Cuda?.State is "active" or "not_needed" or "skipped") return;
        if (Environment.GetEnvironmentVariable("SALESKIT_SKIP_GPU_LIBS") == "1")
        {
            // Diagnostics only: reproduces a PC without the NVIDIA libraries to exercise the model fallback.
            Cuda = new CudaSupplementStatus("skipped", "NVIDIA GPU libraries skipped (SALESKIT_SKIP_GPU_LIBS=1).");
            AppPaths.Log(Cuda.Detail);
            return;
        }
        Report(EngineState.Starting, "Checking the NVIDIA GPU libraries...");
        try
        {
            var others = AppDataCandidates.Select(c => Path.Combine(AppPaths.LocalAppData, c))
                .Where(d => !string.Equals(d, AppDataDirectory, StringComparison.OrdinalIgnoreCase));
            Cuda = await CudaSupplement.EnsureAsync(AppDataDirectory, others, allowDownload, s => Report(EngineState.Starting, s), ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            AppPaths.LogError("NVIDIA GPU libraries", exception);
            Cuda = new CudaSupplementStatus("error", "NVIDIA GPU libraries could not load: " + Format.FirstLine(exception.Message));
        }
        AppPaths.Log($"NVIDIA GPU libraries: {Cuda.State} - {Cuda.Detail}");
        if (Cuda.State is not ("active" or "not_needed")) EpNotes.Add(Cuda.Detail);
    }

    private void ChooseAppData()
    {
        string? forced = Environment.GetEnvironmentVariable("SALESKIT_FOUNDRY_APPDATA");
        string chosen = !string.IsNullOrWhiteSpace(forced)
            ? Path.GetFullPath(forced)
            : AppDataCandidates.Select(c => Path.Combine(AppPaths.LocalAppData, c)).FirstOrDefault(HasModels)
              ?? Path.Combine(AppPaths.LocalAppData, AppDataCandidates[0]);
        AppDataDirectory = chosen;
        Directory.CreateDirectory(Path.Combine(chosen, "models"));

        static bool HasModels(string directory)
        {
            string models = Path.Combine(directory, "models");
            return Directory.Exists(models) && Directory.EnumerateFileSystemEntries(models).Any();
        }
    }

    private async Task RegisterEpsAsync(bool allowDownload, CancellationToken ct)
    {
        var manager = FoundryLocalManager.Instance;
        // The model cache is shared with the Arm64 kit: an x64 copy must not register or download its GPU and NPU runtimes.
        if (_hardware.IsEmulated)
        {
            const string note = "The x64 kit runs under emulation here, so local models use the CPU. Open the Arm64 kit for the GPU and NPU.";
            if (!EpNotes.Contains(note)) EpNotes.Add(note);
            return;
        }
        foreach (string wanted in EpOrder.Where(e => e != "cpu" && !_usableEps.Contains(e)))
        {
            var info = _eps.FirstOrDefault(e => ModelFacts.Norm(e.Name) == wanted);
            if (info is null) continue;
            string name = ModelFacts.EpShort(info.Name);
            if (info.IsRegistered)
            {
                _usableEps.Add(wanted);
                EpNotes.Add($"{name} ready.");
                continue;
            }
            if (!allowDownload && !EpCached(wanted)) continue;
            Report(EngineState.Starting, $"Preparing {name}...");
            try
            {
                var result = await manager.DownloadAndRegisterEpsAsync([info.Name], (ep, pct) => Report(EngineState.Starting, $"Preparing {ModelFacts.EpShort(ep)}: {pct:0}%"), ct);
                bool ok = result.Success || (result.RegisteredEps?.Contains(info.Name, StringComparer.OrdinalIgnoreCase) ?? false);
                if (ok) _usableEps.Add(wanted);
                EpNotes.Add(ok ? $"{name} registered." : $"{name} registration reported '{result.Status}'.");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                AppPaths.LogError("Register " + info.Name, exception);
                EpNotes.Add($"{name} could not register: {Format.FirstLine(exception.Message)}");
            }
        }
    }

    private bool EpCached(string wanted)
    {
        if (WinMlEpInstalled(wanted)) return true;
        string root = Path.Combine(AppDataDirectory, "ep");
        if (!Directory.Exists(root)) return false;
        foreach (string directory in Directory.GetDirectories(root))
        {
            string name = Regex.Replace(Path.GetFileName(directory).ToLowerInvariant(), "[^a-z0-9]", "");
            if (name.EndsWith("ep", StringComparison.Ordinal)) name = name[..^2];
            if (name == wanted) return true;
        }
        return false;
    }

    // Windows ML installs some providers system-wide (for example "MicrosoftCorporationII.WinML.Qualcomm.QNN.EP.1"); those register offline.
    private static readonly Dictionary<string, string> WinMlEpTokens = new(StringComparer.Ordinal)
    {
        ["nvtensorrtrtx"] = "trtrtx", ["openvino"] = "openvino", ["qnn"] = "qnn", ["vitisai"] = "vitisai",
    };
    private static string[]? _winMlEpPackages;

    private static bool WinMlEpInstalled(string wanted)
    {
        if (!WinMlEpTokens.TryGetValue(wanted, out string? token)) return false;
        _winMlEpPackages ??= ListWinMlEpPackages();
        return _winMlEpPackages.Any(name => name.Contains(token, StringComparison.Ordinal));
    }

    private static string[] ListWinMlEpPackages()
    {
        try
        {
            return new Windows.Management.Deployment.PackageManager().FindPackagesForUser(string.Empty)
                .Select(package => package.Id.Name)
                .Where(name => name.StartsWith("MicrosoftCorporationII.WinML.", StringComparison.OrdinalIgnoreCase))
                .Select(name => Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]", ""))
                .ToArray();
        }
        catch (Exception exception)
        {
            AppPaths.LogError("Windows ML EP packages", exception);
            return [];
        }
    }

    private int EpRank(IModel model)
    {
        int index = Array.IndexOf(EpOrder, ModelFacts.Norm(model.Info.Runtime?.ExecutionProvider));
        return index < 0 ? 99 : index;
    }

    private bool Usable(IModel model) => _usableEps.Contains(ModelFacts.Norm(model.Info.Runtime?.ExecutionProvider));

    /// <summary>
    /// Picks the model a role will use: the first candidate with a variant this PC can run, preferring the best execution
    /// provider and then one that is already downloaded. With allowDownload false only downloaded variants count.
    /// </summary>
    internal async Task<RolePlan> PlanAsync(string role, bool allowDownload, CancellationToken ct)
    {
        var notes = new List<string>();
        foreach (string candidate in RoleCatalog.Candidates(role, _hardware))
        {
            try
            {
                var model = await Catalog.GetModelAsync(candidate, ct);
                if (model is null) { notes.Add($"{ModelFacts.LabelFor(candidate)} is not in this PC's catalog."); continue; }
                IModel? best = null;
                bool bestCached = false;
                int bestScore = int.MaxValue;
                foreach (var variant in model.Variants)
                {
                    if (!Usable(variant) || !RoleCatalog.Allows(role, variant, _hardware) || _failed.Contains(variant.Id)) continue;
                    bool cached = await variant.IsCachedAsync(ct);
                    if (!cached && !allowDownload) continue;
                    int score = EpRank(variant) * 2 + (cached ? 0 : 1);
                    if (score < bestScore) { best = variant; bestScore = score; bestCached = cached; }
                }
                if (best is null)
                {
                    notes.Add(allowDownload
                        ? $"{ModelFacts.LabelFor(candidate)} has no {(role == "npu" ? "NPU " : role == "code" ? "NVIDIA GPU " : "")}version for this PC."
                        : $"{ModelFacts.LabelFor(candidate)} is not downloaded yet.");
                    continue;
                }
                var (label, parameters) = ModelFacts.For(best);
                return new RolePlan(role, best, label, parameters, ModelFacts.DeviceOf(best), ModelFacts.EpShort(best.Info.Runtime?.ExecutionProvider),
                    (best.Info.FileSizeMb ?? 0) / 1024d, bestCached, "");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                AppPaths.LogError($"Plan {role} {candidate}", exception);
                notes.Add($"{ModelFacts.LabelFor(candidate)}: {Format.FirstLine(exception.Message)}");
            }
        }
        string problem = notes.Count == 0 ? "No model is configured for this demo." : string.Join(" ", notes.Distinct().Take(3));
        return new RolePlan(role, null, "", "", "", "", 0, false, problem);
    }

    /// <summary>Downloads (when needed), loads and warms the planned model for a role; roles that plan the same model share it.</summary>
    internal async Task<LoadedModel?> LoadAsync(RolePlan plan, Action<string>? progress, CancellationToken ct)
    {
        if (_byRole.TryGetValue(plan.Role, out var ready)) return ready;
        if (plan.Model is null)
        {
            _problems[plan.Role] = plan.Problem;
            return null;
        }
        await _modelGate.WaitAsync(ct);
        var model = plan.Model;
        try
        {
            if (_byId.TryGetValue(model.Id, out var shared))
            {
                shared.Roles.Add(plan.Role);
                _byRole[plan.Role] = shared;
                _problems.Remove(plan.Role);
                return shared;
            }
            bool cached = await model.IsCachedAsync(ct);
            if (!cached)
            {
                progress?.Invoke($"Downloading {plan.Label} ({Format.Gb(plan.SizeGb)})...");
                await model.DownloadAsync(p => progress?.Invoke($"Downloading {plan.Label}: {p:0}%"), ct);
            }
            progress?.Invoke($"Loading {plan.Label} on the {LoadedModel.DeviceWord(plan.Device)}...");
            var clock = Stopwatch.StartNew();
            if (!await model.IsLoadedAsync(ct)) await model.LoadAsync(ct);
            var loaded = new LoadedModel
            {
                Model = model,
                Label = plan.Label,
                Params = plan.Params,
                Ep = plan.Ep,
                Device = plan.Device,
                SizeGb = plan.SizeGb,
                WasCached = cached,
                LoadSeconds = clock.Elapsed.TotalSeconds,
            };
            loaded.Roles.Add(plan.Role);
            progress?.Invoke($"Warming up {plan.Label}...");
            clock.Restart();
            await Chat.RunAsync(this, loaded, "", "Reply with OK.", new GenOptions { MaxTokens = 4, AllowEmpty = true, Temperature = 0 }, null, ct);
            loaded.WarmSeconds = clock.Elapsed.TotalSeconds;
            _byId[model.Id] = loaded;
            _byRole[plan.Role] = loaded;
            _problems.Remove(plan.Role);
            AppPaths.Log($"Loaded {model.Id} for {plan.Role} on {plan.Device}/{plan.Ep}: load {loaded.LoadSeconds:0.0} s, warm {loaded.WarmSeconds:0.0} s");
            return loaded;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception)
        {
            AppPaths.LogError($"Load {model.Id} for {plan.Role}", exception);
            _failed.Add(model.Id);
            _problems[plan.Role] = $"{plan.Label} could not start on the {LoadedModel.DeviceWord(plan.Device)}: {Format.FirstLine(exception.Message)}";
            try { if (await model.IsLoadedAsync(CancellationToken.None)) await model.UnloadAsync(CancellationToken.None); }
            catch (Exception unload) { AppPaths.LogError("Unload after failure", unload); }
            return null;
        }
        finally { _modelGate.Release(); }
    }

    /// <summary>
    /// Loads the planned model; if it will not start (a driver or provider problem), plans the next option for the role,
    /// such as the same model on another device, and tries that. The first failure stays as the problem if none start.
    /// </summary>
    internal async Task<(RolePlan Plan, LoadedModel? Model)> LoadWithFallbackAsync(RolePlan plan, bool allowDownload, Action<string>? progress, CancellationToken ct)
    {
        string? first = null;
        for (int attempt = 0; ; attempt++)
        {
            var loaded = await LoadAsync(plan, progress, ct);
            if (loaded is not null) return (plan, loaded);
            if (plan.Model is null || attempt == 2) break;
            first ??= _problems.GetValueOrDefault(plan.Role);
            var next = await PlanAsync(plan.Role, allowDownload, ct);
            if (!next.Ok) break;
            AppPaths.Log($"Falling back for {plan.Role}: {plan.Model.Id} -> {next.Model!.Id}");
            progress?.Invoke($"{plan.Label} did not start on the {LoadedModel.DeviceWord(plan.Device)}; trying {next.Summary}...");
            plan = next;
        }
        if (first is not null) _problems[plan.Role] = first;
        return (plan, null);
    }

    internal JsonObject Describe() => new()
    {
        ["state"] = State.ToString(),
        ["status"] = Status,
        ["appData"] = AppDataDirectory,
        ["epOrder"] = new JsonArray(EpOrder.Select(e => (JsonNode)e).ToArray()),
        ["epsOffered"] = new JsonArray(_eps.Select(e => (JsonNode)$"{e.Name}{(e.IsRegistered ? " (registered)" : "")}").ToArray()),
        ["epsUsable"] = new JsonArray(_usableEps.Select(e => (JsonNode)e).ToArray()),
        ["epNotes"] = new JsonArray(EpNotes.Select(e => (JsonNode)e).ToArray()),
        ["cuda"] = Cuda is null ? null : new JsonObject { ["state"] = Cuda.State, ["detail"] = Cuda.Detail, ["path"] = Cuda.Path },
        ["failedVariants"] = new JsonArray(_failed.Select(e => (JsonNode)e).ToArray()),
        ["models"] = new JsonArray(_byId.Values.Select(m => (JsonNode)m.Describe()).ToArray()),
        ["problems"] = new JsonObject(_problems.Select(p => new KeyValuePair<string, JsonNode?>(p.Key, p.Value))),
    };

    public async ValueTask DisposeAsync()
    {
        foreach (var model in _byId.Values.ToArray())
        {
            try { await model.Model.UnloadAsync(); }
            catch (Exception exception) { AppPaths.LogError("Unload " + model.Id, exception); }
        }
        _byId.Clear();
        _byRole.Clear();
        try { if (FoundryLocalManager.IsInitialized) FoundryLocalManager.Instance.Dispose(); }
        catch (Exception exception) { AppPaths.LogError("Foundry Local dispose", exception); }
        _catalog = null;
    }
}

/// <summary>Minimal append-only logger for Foundry Local diagnostics.</summary>
internal sealed class FileLogger(string path) : ILogger
{
    private readonly object _gate = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => logLevel >= Microsoft.Extensions.Logging.LogLevel.Information;

    public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;
        try
        {
            lock (_gate) File.AppendAllText(path, $"[{DateTimeOffset.Now:O}] {logLevel}: {formatter(state, exception)}{(exception is null ? "" : " " + exception)}\n");
        }
        catch (IOException) { }
    }
}
