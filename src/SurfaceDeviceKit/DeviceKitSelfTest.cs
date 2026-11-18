namespace SurfaceDeviceKit;

public sealed record SelfTestResult(string Name, bool Passed, string Detail);

/// <summary>Checks the catalog's internal consistency and a set of known-answer cases, so a change to the catalog or the rules that moves an answer is noticed.</summary>
public static class DeviceKitSelfTest
{
    public static List<SelfTestResult> Run(Catalog? catalog = null)
    {
        catalog ??= Catalog.Default;
        var results = new List<SelfTestResult>();
        void Check(string name, bool ok, string detail = "") => results.Add(new SelfTestResult(name, ok, detail));

        // Catalog consistency
        var missing = catalog.Workloads.Values.SelectMany(w => w.Candidates.Where(a => !catalog.Models.ContainsKey(a)).Select(a => $"{w.Id}:{a}")).ToList();
        Check("catalog: every workload candidate is a known model", missing.Count == 0, string.Join(", ", missing));
        var badFrom = catalog.Workloads.Values.Where(w => !w.Candidates.Contains(w.AvailableFrom)).Select(w => w.Id).ToList();
        Check("catalog: availableFrom is one of the candidates", badFrom.Count == 0, string.Join(", ", badFrom));
        var badOrder = catalog.LaneOrder.Values.SelectMany(o => o).Where(l => !catalog.Lanes.ContainsKey(l)).Distinct().ToList();
        Check("catalog: lane orders only name known lanes", badOrder.Count == 0, string.Join(", ", badOrder));
        string[] kinds = ["gpu-discrete", "gpu-unified", "gpu-integrated", "npu", "cpu"];
        var noCap = kinds.Where(k => !catalog.ModelClasses.LaneCap.ContainsKey(k) || catalog.Budget.Rule(k).Fraction <= 0).ToList();
        Check("catalog: every lane kind has a class cap and a budget rule", noCap.Count == 0, string.Join(", ", noCap));
        var badClass = catalog.Models.Values.Where(m => !catalog.ModelClasses.Order.Contains(m.Class)).Select(m => m.Alias).ToList();
        Check("catalog: model classes are known", badClass.Count == 0, string.Join(", ", badClass));
        Check("simulated profile ids are unique", SimulatedProfiles.All.Select(d => d.Id).Distinct().Count() == SimulatedProfiles.All.Count);

        var reports = new Dictionary<string, DeviceReport>();
        foreach (var d in SimulatedProfiles.All) reports[d.Id] = DeviceDetectionService.Analyze(d.Raw, catalog, "simulated", d.Id, d.Label); // a repeated id is reported by the check above, not thrown

        // Every device gets an answer, and every ladder obeys the rules
        var noJson = reports.Where(r => r.Value.Plans["structured-json"].Primary is null).Select(r => r.Key).ToList();
        Check("every simulated device has a structured-json model", noJson.Count == 0, string.Join(", ", noJson));
        var breaks = new List<string>();
        foreach (var (id, r) in reports)
            foreach (var (wid, plan) in r.Plans)
                foreach (var lane in plan.Lanes)
                {
                    var info = r.Profile.Lane(lane.Lane)!;
                    int cap = catalog.ModelClasses.Rank(info.ClassCap);
                    var order = catalog.Workloads[wid].Candidates;
                    int last = -1;
                    foreach (var m in lane.Ladder)
                    {
                        int at = order.IndexOf(m.Alias);
                        if (m.RequiredGb > lane.BudgetGb + 0.001 || catalog.ModelClasses.Rank(m.Class) > cap || at <= last) breaks.Add($"{id}/{wid}/{lane.Lane}/{m.Alias}");
                        last = at;
                    }
                }
        Check("ladders are ordered, within the class cap and within budget", breaks.Count == 0, string.Join(", ", breaks.Take(5)));

        // Known answers
        void Expect(string id, string deviceClass, string pcClass, string? lane, string? alias)
        {
            var r = reports[id];
            var plan = r.Plans["structured-json"];
            bool ok = r.Profile.DeviceClass == deviceClass && r.Profile.PcClass == pcClass && plan.PrimaryLane == lane && plan.Primary?.Alias == alias;
            Check($"{id}: {deviceClass} / {pcClass} / {lane}:{alias}", ok,
                ok ? "" : $"got {r.Profile.DeviceClass} / {r.Profile.PcClass} / {plan.PrimaryLane}:{plan.Primary?.Alias}");
        }
        Expect("nvidia-n1x-128", "gpu-first", "builder", "gpu", "qwen2.5-coder-14b");
        Expect("nvidia-n1x-64", "gpu-first", "builder", "gpu", "qwen2.5-coder-14b");
        Expect("nvidia-n1x-32", "gpu-first", "builder", "gpu", "qwen2.5-coder-14b");
        Expect("nvidia-n1x-24", "gpu-first", "builder", "gpu", "phi-4-mini");
        Expect("nvidia-dgpu-64", "gpu-first", "gpu", "gpu", "qwen2.5-7b");
        Expect("nvidia-dgpu-32", "gpu-first", "gpu", "gpu", "qwen2.5-7b");
        Expect("nvidia-dgpu-24", "gpu-first", "gpu", "gpu", "qwen2.5-7b");
        Expect("nvidia-dgpu-16", "gpu-first", "gpu", "gpu", "qwen2.5-1.5b");
        Expect("snapdragon-x-elite-64", "npu-first", "copilot-plus", "npu", "qwen2.5-7b");
        Expect("snapdragon-x-elite-16", "npu-first", "copilot-plus", "npu", "qwen2.5-7b");
        Expect("snapdragon-x2-plus-8", "npu-first", "npu", "npu", "qwen2.5-0.5b");
        Expect("snapdragon-x-elite-16-emulated", "cpu-only", "copilot-plus", "cpu", "phi-4-mini");
        Expect("snapdragon-sq3-16", "igpu-first", "windows", "gpu", "qwen2.5-7b");
        Expect("intel-lunar-lake-16", "npu-first", "copilot-plus", "npu", "qwen2.5-7b");
        Expect("intel-meteor-lake-16", "igpu-first", "npu", "gpu", "qwen2.5-7b");
        Expect("intel-12th-gen-16", "igpu-first", "windows", "gpu", "qwen2.5-7b");

        var n1x = reports["nvidia-n1x-128"].Profile;
        Check("n1x: the NPU is listed but not used", n1x.Npus.Count == 1 && !n1x.Npus[0].LlmCapable && !n1x.Lane("npu")!.Available);
        Check("n1x: graphics memory comes from the GPU, not the visible RAM", n1x.Lane("gpu")!.BudgetGb > 55 && n1x.Lane("cpu")!.BudgetGb < 35, $"gpu {n1x.Lane("gpu")!.BudgetGb}, cpu {n1x.Lane("cpu")!.BudgetGb}");
        Check("n1x: the RAM tier uses installed memory", n1x.Memory.Tier == 128);
        Check("meteor lake: a 11 TOPS NPU is not used for language models", !reports["intel-meteor-lake-16"].Profile.Lane("npu")!.Available);
        Check("emulated build reports limited native-build", reports["snapdragon-x-elite-16-emulated"].Profile.Capabilities.First(c => c.Id == "native-build").Status == CapabilityMatrix.Limited);
        Check("x2 plus with 8 GB is not Copilot+ class", reports["snapdragon-x2-plus-8"].Profile.Capabilities.First(c => c.Id == "copilot-plus").Status == CapabilityMatrix.Unavailable);
        Check("16 GB CPU lane budget: phi-4-mini fits, qwen2.5-7b does not",
            reports["snapdragon-x-elite-16-emulated"].Plans["chat"].Lanes.First(l => l.Lane == "cpu").Ladder.Select(m => m.Alias).ToList() is var cpuChat
            && cpuChat.Contains("phi-4-mini") && !cpuChat.Contains("qwen2.5-7b"), "");

        // KV cache: windows and costs worked out by hand from each model's config (layers x KV heads x head size, 2 bytes a value on a
        // GPU or NPU and 4 on the CPU) and the catalog's rule.
        var kvMissing = catalog.Workloads.Values.SelectMany(w => w.Candidates).Distinct()
            .Where(a => catalog.Models.TryGetValue(a, out var m) && m.Task == "chat" && m.Kv is null).ToList();
        Check("kv: every chat model a workload plans has a KV shape", kvMissing.Count == 0, string.Join(", ", kvMissing));
        void Kv(string alias, string lane, long window, double cost)
        {
            var model = catalog.Models[alias];
            var kv = catalog.KvFor(model, lane);
            double got = model.SizeFor(lane) is { } size ? Math.Round(catalog.LoadCost(model, lane, size.Gb), 2, MidpointRounding.AwayFromZero) : -1;
            Check($"kv: {alias} on the {lane}: {window} tokens, {cost:0.00} GB to load", kv?.Window == window && Math.Abs(got - cost) < 0.001,
                $"got {kv?.Window} tokens, {got:0.00} GB");
        }
        Kv("phi-4-mini", "gpu", 8192, 5.64);
        Kv("phi-4-mini", "cpu", 4096, 7.02);
        Kv("phi-4-mini", "npu", 4096, 5.14);
        Kv("qwen2.5-coder-14b", "gpu", 4096, 11.36);
        Kv("gpt-oss-20b", "gpu", 16384, 14.01);
        Kv("qwen3.8-27b", "gpu", 16384, 22.09);
        Kv("qwen2.5-7b", "cpu", 8192, 8.46);
        Kv("qwen2.5-0.5b", "npu", 4096, 1.14);
        Check("kv: the window never goes below the minimum or above the model's own",
            KvRule.Window(catalog.KvCache, 131072, 1L << 30, false) == catalog.KvCache.MinWindow
            && KvRule.Window(catalog.KvCache, 2048, 1L << 30, false) == 2048
            && KvRule.Window(catalog.KvCache, 131072, 1024, false) == catalog.KvCache.MaxWindow
            && KvRule.Window(catalog.KvCache, 131072, 1024, true) == catalog.KvCache.NpuWindow);
        Check("kv: the model-free cost is unchanged", Math.Abs(catalog.LoadCost(4.0) - (4.0 * 1.15 + 0.5)) < 1e-9
            && Math.Abs(catalog.LoadCost(null, "gpu", 4.0) - catalog.LoadCost(4.0)) < 1e-9);

        // Small NVIDIA GPU lanes: a smaller cache target, and the cache counted with the CUDA arena's growth past it.
        var rule = catalog.KvCache;
        var tightLane = reports["nvidia-n1x-24"].Profile.Lane("gpu")!;
        var phi = catalog.Models["phi-4-mini"];
        double tightCost = Math.Round(catalog.LoadCost(phi, tightLane, phi.SizeFor("gpu")!.Value.Gb), 2, MidpointRounding.AwayFromZero);
        Check("kv: phi-4-mini on a 24 GB Surface Laptop Ultra's GPU: 4096 tokens, 5.64 GB to load",
            KvRule.IsTight(rule, tightLane) && catalog.KvFor(phi, tightLane)?.Window == 4096 && Math.Abs(tightCost - 5.64) < 0.001,
            $"got {catalog.KvFor(phi, tightLane)?.Window} tokens, {tightCost:0.00} GB");
        var roomy = new[] { "nvidia-n1x-32", "nvidia-n1x-64", "nvidia-n1x-128" }.Where(id => KvRule.IsTight(rule, reports[id].Profile.Lane("gpu"))).ToList();
        Check("kv: bigger GPU lanes and the CPU lane keep the normal rule",
            roomy.Count == 0 && !KvRule.IsTight(rule, reports["nvidia-n1x-24"].Profile.Lane("cpu")), string.Join(", ", roomy));
        var discrete = reports["nvidia-dgpu-16"].Profile.Lane("gpu");
        Check("kv: a small discrete NVIDIA GPU keeps the normal rule (only the unified GPU was measured)",
            discrete is { Kind: "gpu-discrete", Available: true } && discrete.BudgetGb <= (rule.Tight?.MaxBudgetGb ?? 0) && !KvRule.IsTight(rule, discrete),
            $"{discrete?.Kind} {discrete?.BudgetGb:0.0} GB");

        // Lean CUDA settings: the CUDA memory pool for the listed models, prefill chunks only for those that list them too.
        var leanPhi = KvRule.Lean(rule, "phi-4-mini", "gpu", "cuda", "Arm64");
        var leanQwen = KvRule.Lean(rule, "qwen2.5-14b", "gpu", "cuda", "Arm64");
        Check("lean cuda: listed models on the GPU with CUDA in an Arm64 process; prefill chunks only for phi-4-mini",
            leanPhi is { ChunkSize: 256 } && leanPhi.ProviderOptions.GetValueOrDefault("arena.use_cuda_mempool") == "1"
            && leanQwen is { ChunkSize: 0 } && leanQwen.ProviderOptions.Count == 1);
        Check("lean cuda: nothing for an x64 process, the CPU lane, another provider or an unlisted model",
            KvRule.Lean(rule, "phi-4-mini", "gpu", "cuda", "X64") is null && KvRule.Lean(rule, "phi-4-mini", "cpu", "cpu", "Arm64") is null
            && KvRule.Lean(rule, "phi-4-mini", "gpu", "webgpu", "Arm64") is null && KvRule.Lean(rule, "qwen3.8-27b", "gpu", "cuda", "Arm64") is null);
        var leanUnknown = (rule.LeanCuda?.Models ?? []).Concat(rule.LeanCuda?.ChunkModels ?? []).Where(a => !catalog.Models.ContainsKey(a)).ToList();
        Check("lean cuda: every listed model is in the catalog, and chunked models are lean models",
            leanUnknown.Count == 0 && (rule.LeanCuda?.ChunkModels ?? []).All(a => rule.LeanCuda!.Models.Contains(a)), string.Join(", ", leanUnknown));

        // Foundry Local has no Phi-4 mini build for the Qualcomm NPU (it has one for Intel's), so Snapdragon NPU ladders skip it.
        static List<string> NpuChat(DeviceReport r) => r.Plans["chat"].Lanes.First(l => l.Lane == "npu").Ladder.Select(m => m.Alias).ToList();
        var snapdragonNpu = NpuChat(reports["snapdragon-x-elite-64"]);
        var intelNpu = NpuChat(reports["intel-lunar-lake-32"]);
        Check("snapdragon: no phi-4-mini on the Qualcomm NPU",
            snapdragonNpu.Count > 0 && !snapdragonNpu.Contains("phi-4-mini"), string.Join(",", snapdragonNpu));
        Check("intel: phi-4-mini stays on the Intel NPU", intelNpu.Contains("phi-4-mini"), string.Join(",", intelNpu));
        static string PackageById(string id) =>
            id.StartsWith("snapdragon-", StringComparison.Ordinal) ? SiliconPackage.SnapdragonArm64
            : id.StartsWith("nvidia-n1x-", StringComparison.Ordinal) ? SiliconPackage.NvidiaArm64
            : id.StartsWith("nvidia-", StringComparison.Ordinal) ? SiliconPackage.NvidiaX64
            : SiliconPackage.IntelX64;
        var wrongPackage = reports.Where(r => SiliconPackage.For(r.Value.Profile) != PackageById(r.Key))
            .Select(r => $"{r.Key} got {SiliconPackage.For(r.Value.Profile)}").ToList();
        Check("every simulated device maps to its silicon package", wrongPackage.Count == 0, string.Join(", ", wrongPackage));
        Check("build stamps name packages in any case", SiliconPackage.Name("snapdragon", "arm64") == SiliconPackage.SnapdragonArm64
            && SiliconPackage.Name("NVIDIA", "x64") == SiliconPackage.NvidiaX64 && SiliconPackage.Name("any", "x64") == "dev-x64" && SiliconPackage.Name(null, "arm64") == "dev-arm64");
        return results;
    }
}
