# Surface Hybrid Intelligence Sales Kit

**Hybrid Intelligence** in one app for Surface sellers. It is a WinUI 3 app that runs on any Surface on Windows 11. When it opens, it reads the device and its silicon, opens the live demos that device can run, and greys out the rest with the Surface that runs them. It loads the local models the open demos need, and measures every demo on the device in front of the customer.

The content is 100 to 200 level: three tiers, four demos and a short talk track. Everything shown is either measured live or cited from a public source in the app (Talk track > Sources).

## Presenter quick start

1. Download the zip for your Surface from the repo's Releases and extract it. Use **win-arm64** for Snapdragon and Surface Laptop Ultra, and **win-x64** for Intel.
2. Double-click `Install-Shortcut.cmd` once. This adds **Surface Hybrid Intelligence Sales Kit** to Start.
3. Before the meeting, open the kit on **Your Surface** and select **Get ready**. This downloads any models not already on the PC, once, over Wi-Fi. When the header shows **Local AI ready**, the demos work offline.
4. Optional rehearsal: double-click `Test-Kit.cmd`. For a full check, run `Test-Kit.cmd -Live`, which loads the models and runs every open demo once.

| Page | What it is for |
| --- | --- |
| Your Surface | What the kit read from this PC, its class, the three tiers (ready, partly or greyed with the reason) and the local models. |
| Live demos | The four demos. Each one has a "Say this" line, sample input and live metrics: the model, the chip, time to the first words and tokens per second. |
| Talk track | The 60-second story, which demos to show on this device, answers to common questions, words to avoid, and sources. |

## The three tiers

| Tier | Surface | What it shows | Demo |
| --- | --- | --- | --- |
| Every Surface | Any Surface on Windows 11 with 8 GB or more | Hybrid AI: Microsoft 365 Copilot in the cloud plus a small private model on the device | Private meeting recap; Local or cloud? |
| Copilot+ PC | Surface Pro and Surface Laptop with Snapdragon X or Intel Core Ultra 200V and later, 16 GB or more | An NPU over 40 TOPS runs AI on the device | Runs on the NPU |
| Builder PC | Surface Laptop Ultra (NVIDIA RTX Spark) | Builds, tests and runs bigger local models and code generation with CUDA | Local code generation |

## How the kit reads the device

The kit reads the processor, model, GPUs, NPU and memory from Windows (the registry and the memory APIs). It needs no admin rights and makes no network calls to do this.

- **Builder PC:** an NVIDIA RTX GPU and 24 GB or more of memory. Code generation runs on CUDA, using Qwen2.5-Coder 14B with 32 GB or more, or 7B below that.
- **Copilot+ PC class:** a Snapdragon X, Intel Core Ultra 200V or Series 3, or AMD Ryzen AI 300 processor with an NPU, and 16 GB or more. The kit says "Copilot+ class". Confirm the Copilot+ PC badge on the exact SKU, since some Surface models are Copilot+ only with 16 GB.
- **NPU demo:** opens when Foundry Local can run language models on the NPU (Qualcomm, Intel or AMD). On Surface Laptop Ultra it stays greyed. Local models run on the RTX GPU there; show the NPU demo on a Snapdragon or Intel Copilot+ PC.
- **Everyday model:** the best device on the PC, by default Phi-4-mini (Qwen2.5 1.5B under 12 GB). If a model can't start on a device, the kit falls back to the next variant, for example the CPU, and says so.
- **Local or cloud?:** a policy demo that needs no model. It shows the route and the redacted payload; nothing is sent.
- **Wrong kit for the processor:** if the x64 kit is opened on an Arm64 Surface, it runs under emulation. The kit says so, keeps the device class, uses only the CPU for the everyday model, and points the GPU and NPU demos to the Arm64 kit.

Models come from Foundry Local, which runs inside the app; there is no separate service and no Python. The kit reuses model caches from earlier Surface demo apps on the PC (`%LOCALAPPDATA%\SurfaceSalesKit`, `ASUAgenticShowcase` or `SurfaceCES2027`) so models aren't downloaded twice.

### NVIDIA GPU libraries (Surface Laptop Ultra)

The Arm64 CUDA runtime that Foundry Local downloads leaves out two cuDNN libraries, and Phi-4-mini needs them on the GPU. On first run, **Get ready** downloads pinned cuDNN 9.26 and NVRTC 13.4 wheels from PyPI (about 210 MB) and checks them by SHA-256. The kit then loads them before Foundry Local starts. Without them, the everyday model falls back to the CPU and the demos still run.

## Build and test

You need the .NET 10 SDK. Restore uses NuGet.

```powershell
# Build and run (Arm64)
dotnet build src\SalesKit -c Release -r win-arm64 -p:Platform=ARM64
src\SalesKit\bin\ARM64\Release\net10.0-windows10.0.26100.0\win-arm64\SurfaceSalesKit.exe

# Publish self-contained folders and zips for both processor types to dist\
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Kit.ps1 -Zip

# Check this PC: self-test, probe, live demos, and UI screenshots for this PC and every sample device
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Test-Kit.ps1 -Live -Screenshots -RunDemos
```

| Option | What it does |
| --- | --- |
| `--simulate ID` | Shows the kit as it would appear on a sample Surface. `--list-profiles` lists them: laptop-ultra, pro-snapdragon, laptop13-8gb, laptop-intel, pro10-intel, pro9-intel. |
| `--probe` | Prints what the kit reads from this PC (or the simulated one), its class and the demos it opens. |
| `--self-test` | Checks tiers, demo availability, routing, redaction and talk-track sources. No models needed. Exit code 3 on failure. |
| `--live-test [--allow-download]` | Loads this PC's models and runs every open demo, measured. Exit code 4 on failure. |
| `--screenshot DIR [--run-demos]` | Opens the app without taking focus, checks every page through UI Automation, saves screenshots and a `<profile>-ui.json`, then exits. |
| `--report FILE` | Writes the JSON report for the modes above. |
| `--page device\|demos\|talk`, `--windowed`, `--window-size WxH`, `--no-auto-load`, `--data-dir DIR` | Presentation and test options. |

Environment variables:

- `SALESKIT_FOUNDRY_APPDATA` sets the model cache folder.
- `SALESKIT_SKIP_GPU_LIBS=1` skips the NVIDIA library step, to test the CPU fallback.

Logs are written to `%LOCALAPPDATA%\SurfaceSalesKit\logs`.

## Tested

- **Surface Laptop Ultra (NVIDIA RTX Spark N1X, 128 GB), Arm64 kit, live:**
  - `Test-Kit.cmd -Live -Screenshots -RunDemos`: READY, 10 of 10 checks passed. That covers 129 self-test checks and 40 UI checks with every open demo run.
  - Phi-4-mini on CUDA: about 48 to 56 tokens per second, first words in under 0.5 s.
  - Qwen2.5-Coder 14B on CUDA: about 25 tokens per second.
  - The CPU fallback passed with the NVIDIA libraries skipped.
- **x64 kit on the same Ultra (under emulation):**
  - Only the CPU is used: Phi-4-mini runs at about 11 tokens per second, with first words in about 16 s.
  - Recap and Router pass, and 37 of 37 UI checks pass.
  - Code and NPU show "Needs the Arm64 kit".
- **Both published builds:** the window opens and passes 32 UI checks during `Build-Kit.ps1`.
- **All six sample devices:** UI checks and screenshots pass with `--simulate`.
- **Not yet on real hardware:** Snapdragon and Intel Surfaces. Run `Test-Kit.cmd -Live` on each before you rely on it with a customer. NPU model availability depends on the Foundry Local catalog for that silicon.

## Rules for what the kit says

- Every number is measured live on the device or cited (S1 to S16 in the app).
- No speed or battery comparisons, and no savings figures.
- Lead with **Builder PC** for Surface Laptop Ultra.
- Say "confirm on the exact SKU" for configuration-dependent features.

Sample data is fictional (Contoso, Fabrikam) and nothing in the kit calls a cloud AI service.
