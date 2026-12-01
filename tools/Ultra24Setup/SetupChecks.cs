using System.Text.Json.Nodes;

namespace Ultra24Setup;

internal static class SetupChecks
{
    internal static int Run()
    {
        int passed = 0, failed = 0;
        const string target = """
            {
              "assessment": {
                "hardware": { "model": "Surface Laptop Ultra", "vendor": "nvidia", "installedGb": 24 },
                "expected": {
                  "draft": { "alias": "phi-4-mini", "lane": "gpu" },
                  "industry": { "alias": "phi-4-mini", "lane": "gpu" },
                  "code": null, "npu": null
                }
              },
              "packageInfo": { "recommended": "NVIDIA-arm64" }
            }
            """;
        const string live = """
            {
              "failed": 0,
              "placements": [
                { "role": "draft", "actual": "phi-4-mini@gpu", "matches": true },
                { "role": "industry", "actual": "phi-4-mini@gpu", "matches": true }
              ]
            }
            """;
        void Check(string name, string fixture, Action<JsonObject> validate, Action<JsonObject>? change = null)
        {
            var report = JsonNode.Parse(fixture)!.AsObject();
            change?.Invoke(report);
            try
            {
                validate(report);
                if (change is not null) throw new Exception("Invalid report was accepted.");
                passed++;
                Console.WriteLine("PASS: " + name);
            }
            catch (Exception exception) when (change is not null && exception is InvalidOperationException or InvalidDataException)
            {
                passed++;
                Console.WriteLine("PASS: " + name + " rejected");
            }
            catch (Exception exception)
            {
                failed++;
                Console.Error.WriteLine("FAIL: " + name + ": " + exception.Message);
            }
        }
        Check("24 GB Ultra with one shared GPU model", target, Program.ValidateTarget);
        Check("Snapdragon host", target, Program.ValidateTarget, r =>
        {
            r["assessment"]!["hardware"]!["model"] = "Surface Laptop for Business Snapdragon";
            r["assessment"]!["hardware"]!["vendor"] = "qualcomm";
        });
        Check("wrong Ultra memory size", target, Program.ValidateTarget,
            r => r["assessment"]!["hardware"]!["installedGb"] = 64);
        Check("emulated package", target, Program.ValidateTarget,
            r => r["packageInfo"]!["recommended"] = "NVIDIA-x64");
        Check("insufficient GPU budget", target, Program.ValidateTarget,
            r => r["assessment"]!["expected"]!["draft"]!["lane"] = "cpu");
        Check("missing industry model", target, Program.ValidateTarget,
            r => r["assessment"]!["expected"]!["industry"] = null);
        Check("unexpected coder", target, Program.ValidateTarget,
            r => r["assessment"]!["expected"]!["code"] = new JsonObject { ["alias"] = "qwen2.5-coder-7b" });
        Check("both live GPU roles", live, Program.ValidateLiveReport);
        Check("a failed workflow", live, Program.ValidateLiveReport, r => r["failed"] = 1);
        Check("a CPU fallback", live, Program.ValidateLiveReport,
            r => r["placements"]![0]!["actual"] = "phi-4-mini@cpu");
        Check("incomplete model loading", live, Program.ValidateLiveReport, r => r["placements"]!.AsArray().RemoveAt(1));
        Check("a swallowed initialization error", live, Program.ValidateLiveReport, r => r["error"] = "CUDA unavailable");
        const string compiler = """{ "exit": 0, "banner": "nvcc: NVIDIA (R) Cuda compiler driver\nCuda compilation tools, release 13.5, V13.5.28", "machine": 43620 }""";
        static void ValidateCompiler(JsonObject r)
        {
            if (!CudaToolkit.IsArm64((ushort)r["machine"]!.GetValue<int>()))
                throw new InvalidDataException("This is not the ARM64 compiler.");
            if (CudaToolkit.ParseVersion(r["exit"]!.GetValue<int>(), r["banner"]!.GetValue<string>()) != "13.5")
                throw new InvalidDataException("Wrong compiler release.");
        }
        Check("installed native compiler reports its version", compiler, ValidateCompiler);
        Check("x64 cross-tool in the native compiler check", compiler, ValidateCompiler, r => r["machine"] = 0x8664);
        Check("compiler version command failed", compiler, ValidateCompiler, r => r["exit"] = 1);
        Check("GPU driver version is not a compiler", compiler, ValidateCompiler, r => r["banner"] = "NVIDIA-SMI 600.00 CUDA Version: 13.5");
        void CheckOffer(string name, bool interactive, string answers, string[] reports, bool shouldOpen, string want,
            bool failedWizard = false)
        {
            var pending = new Queue<string>(reports);
            int opened = 0;
            using var input = new StringReader(answers);
            var result = CudaToolkit.OfferAsync(interactive, () => Task.FromResult(new CompilerReport(pending.Dequeue())),
                () => { opened++; return failedWizard ? Task.FromException(new IOException("test wizard failure")) : Task.CompletedTask; },
                input).GetAwaiter().GetResult();
            bool ok = pending.Count == 0 && result.Status == want && opened == (shouldOpen ? 1 : 0);
            if (ok) passed++; else failed++;
            Console.WriteLine($"{(ok ? "PASS" : "FAIL")}: {name}");
        }
        CheckOffer("installed compiler is reused without a download", true, "", ["verified"], false, "verified");
        CheckOffer("no consent means no download or wizard", true, "\n", ["not-found"], false, "skipped");
        CheckOffer("unattended setup never opens the installer", false, "Y\n", ["not-found"], false, "skipped");
        CheckOffer("setup automatically checks after NVIDIA's wizard", true, "Y\n", ["not-found", "verified"], true, "verified");
        CheckOffer("a still-running wizard can be rechecked", true, "Y\n\n", ["not-found", "not-found", "verified"], true, "verified");
        CheckOffer("a wizard exit alone is not compiler verification", true, "Y\nS\n", ["not-found", "not-found"], true, "not-found");
        CheckOffer("a failed wizard is not reported as skipped or verified", true, "Y\n", ["not-found"], true, "install-failed", failedWizard: true);
        void CheckInstaller(string name, bool staged, byte[] bytes, bool shouldOpen)
        {
            // SHA-256 of the known fixture "abc". No NVIDIA download or subprocess is involved.
            const string digest = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
            string path = Path.Combine(Path.GetTempPath(), $"saleskit-check-{Guid.NewGuid():N}");
            string input = staged ? path + ".partial" : path;
            bool opened = false, rejected = false;
            try
            {
                File.WriteAllBytes(input, bytes);
                NvidiaInstaller.OpenVerifiedAsync(input, path, 3, digest, candidate =>
                    opened = candidate == path && File.Exists(candidate), CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (InvalidDataException) { rejected = true; }
            finally { File.Delete(path); if (staged) File.Delete(input); }
            bool ok = opened == shouldOpen && rejected != shouldOpen;
            if (ok) passed++; else failed++;
            Console.WriteLine($"{(ok ? "PASS" : "FAIL")}: {name}");
        }
        CheckInstaller("complete verified download is promoted before use", true, "abc"u8.ToArray(), true);
        CheckInstaller("original installer beside setup can be used without copying", false, "abc"u8.ToArray(), true);
        CheckInstaller("changed installer is never opened", false, "abd"u8.ToArray(), false);
        CheckInstaller("partial download is never opened", true, "ab"u8.ToArray(), false);
        Console.WriteLine($"Setup self-test: {passed} passed, {failed} failed.");
        return failed == 0 ? 0 : 1;
    }
}
