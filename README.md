# Surface Hybrid Intelligence Sales Kit

**Hybrid Intelligence** in one app for Surface sellers. It is a WinUI 3 app that runs on any Surface on Windows 11, shipped as one package per silicon family: Snapdragon, Intel and NVIDIA. When it opens, it reads the device and its silicon, opens the live demos that device can run, and greys out the rest with the Surface that runs them. It picks the local model for each demo and the chip it runs on (NPU, GPU or CPU) so that the models fit in the device's memory together, and it measures every demo on the device in front of the customer. On a Copilot+ PC the demos run on the NPU; on Surface Laptop Ultra they run on the NVIDIA RTX GPU.

The content is 100 to 200 level: three tiers, four demos and a short talk track. Everything shown is either measured live or cited from a public source in the app (Talk track > Sources).

## Presenter quick start

1. Download the package for your Surface from the repo's Releases (see the table below). Right-click the zip, select **Properties**, tick **Unblock**, then **OK**. The kit isn't code-signed yet. Extract it to a local folder such as `C:\Demos`, not a OneDrive-synced folder.
2. Double-click `Install-Shortcut.cmd` once. This adds **Surface Hybrid Intelligence Sales Kit** to Start.
3. Before the meeting, open the kit on **Your Surface** and select **Get ready**. This downloads any models not already on the PC, once, over Wi-Fi. When the header shows **Local AI ready**, the demos work offline.
4. Rehearse: double-click `Test-ThisPC.cmd`. It runs every check for this PC, including every open demo, and saves a results zip to the Desktop. `Test-Kit.cmd` on its own is a quick check that loads no models.

| Package | For |
| --- | --- |
| Snapdragon-arm64 | Surface Pro and Surface Laptop with Snapdragon X or Snapdragon X2, and Surface Pro 9 with 5G (Microsoft SQ3) |
| Intel-x64 | Surfaces with an Intel processor (Core Ultra, Core or Pentium) or an AMD processor, and no NVIDIA GPU |
| NVIDIA-arm64 | Surface Laptop Ultra (NVIDIA RTX Spark) |
| NVIDIA-x64 | Surface Laptop Studio, Surface Laptop Studio 2 and Surface Book with an NVIDIA GPU |

The two Arm64 packages hold the same app, and so do the two x64 packages. The family stamped into each one sets the notes it shows and what its test expects. Any package opens on any Surface, and **Your Surface** names the package that PC takes. An x64 package on an Arm64 Surface runs under emulation with the CPU only, and says to use the Arm64 package. Each package also holds `README-FIRST.txt`, which lists its sample devices and what each should show, and `TEST-PLAN.md`, the plan for testing on real Surfaces.

| Page | What it is for |
| --- | --- |
| Your Surface | What the kit read from this PC, where local AI runs on it (NPU, GPU, CPU), its class, the three tiers (ready, partly or greyed with the reason) and the local models. |
| Live demos | The four demos. Each one has a "Say this" line, sample input and live metrics: the model, the chip, time to the first words and tokens per second. |
| Talk track | The 60-second story, which demos to show on this device, answers to common questions, words to avoid, and sources. |

## The three tiers

| Tier | Surface | What it shows | Demo |
| --- | --- | --- | --- |
| Every Surface | Any Surface on Windows 11 with 8 GB or more | Hybrid AI: Microsoft 365 Copilot in the cloud plus a small private model on the device for everyday drafting | Private meeting recap; Local or cloud? |
| Copilot+ PC | Surface Pro and Surface Laptop with Snapdragon X or Intel Core Ultra 200V and later, 16 GB or more | An NPU with 40+ TOPS runs AI on the device, privately and offline | Runs on the NPU |
| Builder PC | Surface Laptop Ultra (NVIDIA RTX Spark) | Builds, tests and runs bigger local models and code generation on an RTX GPU | Local code generation |

A tier shows **partly** when its demo runs but the PC isn't the class the tier is named for. Examples are the NPU on an 8 GB Snapdragon X2 Plus (Copilot+ PCs need 16 GB), or code generation with Qwen2.5-Coder 7B on a Surface Laptop Studio 2's RTX GPU.

## How the kit reads the device

The kit is built on the Surface device kit in `src\SurfaceDeviceKit`. The Offline PPTX Forge and the Hybrid Intelligence Studio use the same kit, so all three agree on what a Surface can do. It reads the processor, model, GPUs and their video memory, NPU and memory from Windows: the registry, SetupAPI and the memory APIs. It runs `nvidia-smi` only when the registry has no video memory figure. It needs no admin rights and makes no network calls to do this.

| Class | What puts a PC in it |
| --- | --- |
| Builder PC | Surface Laptop Ultra (NVIDIA RTX Spark). |
| Copilot+ PC class | Copilot+ class silicon (Snapdragon X or X2, Intel Core Ultra 200V or Series 3, AMD Ryzen AI) with an NPU of 40 TOPS or more, and 16 GB or more. The kit says "Copilot+ class": confirm the Copilot+ PC badge on the exact SKU. |
| AI PC with an NVIDIA GPU | An NVIDIA GPU with room for models, for example Surface Laptop Studio 2. |
| AI PC with an NPU | An NPU below the Copilot+ class, or Copilot+ silicon with less than 16 GB. |
| Windows 11 PC | Any other PC. |

Each PC has up to three places to run models: the NPU, the GPU and the CPU. Each gets a memory budget for models. Dedicated video memory is one pool; the NPU, an integrated GPU and the CPU share system memory. The kit tries them in this order:

- **NVIDIA PCs:** the GPU, then the CPU.
- **PCs whose NPU can run language models** (40 TOPS or more, with a Foundry Local runtime for it): the NPU, then the GPU, then the CPU.
- **Other PCs:** the GPU, then the CPU.

On Surface Laptop Ultra the NPU demo stays greyed, because local models run on the RTX GPU there. Show the NPU demo on a Snapdragon or Intel Copilot+ PC.

**Wrong package for the processor:** if an x64 package is opened on an Arm64 Surface, it runs under emulation. The kit says so, keeps the device class, uses only the CPU for the everyday model, and points the GPU and NPU demos to the Arm64 package.

## Which model runs where

The kit plans its three model roles together from the device kit's catalog, so that the models a PC loads at once fit in its memory. A model that two roles share is loaded once.

| Role | Models, best first | Where |
| --- | --- | --- |
| NPU demo | Phi-4-mini, Phi-3.5-mini, Qwen2.5 1.5B, Qwen2.5 0.5B | The NPU only |
| Code generation | Qwen2.5-Coder 14B, Qwen2.5-Coder 7B | An NVIDIA GPU only |
| Everyday drafting: the meeting recap, and local answers in Local or cloud? | Phi-4-mini, Phi-3.5-mini, Qwen2.5 1.5B; Qwen2.5 0.5B as the last resort | The PC's chips, in the order above |

The NPU demo is planned first, then code, then drafting. Results for the kit's sample devices:

- **Snapdragon X or X2, or Intel Core Ultra 200V or Series 3, with 16 GB or more:** Phi-4-mini on the NPU, for drafting and the NPU demo.
- **Snapdragon X2 Plus with 8 GB:** Qwen2.5 0.5B on the NPU.
- **Surface Laptop Studio 2 with 8 GB of video memory:** Qwen2.5-Coder 7B takes the GPU, so drafting runs Phi-4-mini on the CPU. With a 6 GB RTX 4050 there is no code demo, and drafting runs on the GPU.
- **Surface Laptop Ultra with 64 or 128 GB:** Phi-4-mini and Qwen2.5-Coder 14B, both on the RTX GPU. With 32 GB, drafting drops to Phi-3.5-mini.
- **Intel Core without a Copilot+ NPU (12th gen, Meteor Lake), AMD Ryzen and Microsoft SQ3:** Phi-4-mini on the GPU.
- **Surface Go 3 (8 GB):** Qwen2.5 0.5B on the CPU.

When it runs, the kit checks this plan against Foundry Local's catalog for the PC's chips and the real file sizes. If a model can't start, its role falls back down its list (for example, the same model on another chip), and the kit says so. `docs\TEST-PLAN.md` lists the plan for every sample device.

Models come from Foundry Local, which runs inside the app; there is no separate service and no Python. The kit reuses models already on the PC from the Offline PPTX Forge or earlier Surface demo apps, so models aren't downloaded twice. It uses the first of these folders under `%LOCALAPPDATA%` that holds models: `SurfaceSalesKit`, `ASUAgenticShowcase`, `SurfaceCES2027`, `OfflinePptxForge`.

### NVIDIA GPU libraries (Surface Laptop Ultra)

The Arm64 CUDA runtime that Foundry Local downloads leaves out some cuDNN libraries, and Phi-4-mini needs them on the GPU. On first run, **Get ready** downloads pinned cuDNN 9.26 and NVRTC 13.4 wheels from PyPI (about 210 MB) and checks them by SHA-256. The kit then loads them before Foundry Local starts. Without them, a model that needs them falls back down its list and the demos still run.

## Build and test

You need the .NET 10 SDK. Restore uses NuGet.

```powershell
# Build and run (Arm64)
dotnet build src\SalesKit -c Release -r win-arm64 -p:Platform=ARM64
src\SalesKit\bin\ARM64\Release\net10.0-windows10.0.26100.0\win-arm64\SurfaceSalesKit.exe

# Publish the four packages to dist\SurfaceSalesKit-<package>\, start-check each, and zip them
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Kit.ps1 -Zip

# One package, with a .NET SDK that isn't on PATH
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Kit.ps1 -Package Intel-x64 -Dotnet <path>\dotnet.exe

# Check this PC: self-test, probe, live demos, and UI screenshots for this PC and every sample device
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Test-Kit.ps1 -Live -Screenshots -RunDemos
```

`Build-Kit.ps1` publishes each package self-contained, so a Surface needs no .NET or Windows App SDK install. Each package folder also gets `Test-ThisPC.cmd`, `Install-Shortcut` and `Test-Kit` (each with a `.cmd`), this README, `docs\TEST-PLAN.md` and `README-FIRST.txt`. The start check runs the self-test, checks that the probe names the package, and opens the window on a sample device of the package's family to check every page. x64 packages run under emulation on Arm64 Windows. Arm64 packages can't run on x64 Windows, so their start check is skipped there.

| `Test-Kit.ps1` option | What it does |
| --- | --- |
| (none) | Self-test, and the probe: what the kit reads from this PC, the demos it opens, and whether this copy is the package for this PC. |
| `-Live` | Loads the models this PC needs and runs every open demo once, measured. It reports where each model ran against the plan. |
| `-AllowDownload` | Lets `-Live` download missing models and runtimes. |
| `-Screenshots [-RunDemos]` | Opens the app for this PC and every sample device without taking focus, checks each page, and saves screenshots. `-RunDemos` also runs this PC's demos through the window. |
| `-Profiles this-pc,ID,...` | Limits `-Screenshots` to these devices (comma-separated, no spaces). |
| `-Share` | Writes `summary.txt` and zips the results to the Desktop. |
| `-Exe PATH`, `-Out DIR` | The kit to test (default: the copy beside the script, then a developer build, then `dist\`), and the report folder (default `%LOCALAPPDATA%\SurfaceSalesKit\checks\<time>`). |

`Test-ThisPC.cmd` runs `Test-Kit.ps1 -Live -AllowDownload -Screenshots -RunDemos -Profiles this-pc -Share`.

| App option | What it does |
| --- | --- |
| `--simulate ID` | Shows the kit as it would appear on a sample Surface. `--list-profiles` lists the 25 sample devices with their class, tiers and package, plus six short names kept from version 1 (laptop-ultra, pro-snapdragon, laptop13-8gb, laptop-intel, pro10-intel, pro9-intel). |
| `--probe` | Prints what the kit reads from this PC (or the simulated one), where local AI runs, its class, the planned models, the demos it opens and the package the PC takes. |
| `--self-test` | Checks tiers, model plans, demo availability, routing, redaction, packages and talk-track sources, and runs the device kit's own self-test. No models needed. Exit code 3 on failure. |
| `--live-test [--allow-download]` | Loads this PC's models and runs every open demo, measured. Exit code 4 on failure. |
| `--lane npu\|gpu\|cpu` | Test mode: runs every model on one chip when it can, instead of where the plan puts it. |
| `--screenshot DIR [--run-demos]` | Opens the app without taking focus, checks every page through UI Automation, saves screenshots and a `<profile>-ui.json`, then exits. |
| `--report FILE` | Writes the JSON report for the modes above. |
| `--page device\|demos\|talk`, `--windowed`, `--window-size WxH`, `--no-auto-load`, `--data-dir DIR` | Presentation and test options. |

Unknown or incomplete options exit with code 2.

Environment variables:

- `SALESKIT_FOUNDRY_APPDATA` moves Foundry Local's data folder, with its model cache and runtimes, so they're downloaded again there. Leave it unset to share models with the other apps.
- `SALESKIT_SKIP_GPU_LIBS=1` skips the NVIDIA library step, to test the fallback.

Logs are written to `%LOCALAPPDATA%\SurfaceSalesKit\logs`.

The device kit in `src\SurfaceDeviceKit` and `src\SurfaceDeviceKit.FoundryLocal` is a copy of the one in the Surface Hybrid Intelligence Studio repository (`devicekit\`). Change both together, so that every demo built on it reads a Surface the same way.

## Tested

Version 2.0.0:

- **Surface Laptop Ultra (NVIDIA RTX Spark N1X, 128 GB), NVIDIA-arm64 package, `Test-ThisPC.cmd`:** READY, 7 of 7 checks, in 93 s with the models already downloaded.
  - 373 self-test checks and 50 UI checks with every open demo run through the window.
  - Both models loaded where the plan put them.
  - Phi-4-mini on the GPU (CUDA): 57.6 to 58.7 tokens per second, with first words in 0.22 to 0.28 s.
  - Qwen2.5-Coder 14B on the GPU (CUDA): 24 tokens per second, with first words in 0.36 s.
  - The NPU demo is greyed on this PC, as planned.
- **Same PC, final 2.0.0 build, with another AI app using the GPU at the same time:** READY, 7 of 7, in 251 s. Phi-4-mini ran at 31.9 to 33.0 tokens per second and Qwen2.5-Coder 14B at 17.3, and models took 50 to 60 s to load. Close other AI apps before a demo or a timed test.
- **All four packages:** built and start-checked on the Ultra. Each package's probe names it, and its window passes 42 UI checks on a sample device of its family. The x64 packages ran under emulation, which shows they start and draw, not their GPU or NPU paths.
- **All 25 sample devices:** the self-test checks each one's class, tiers, models and package, and the window passes its UI checks (41 or 42) on every one with `--simulate`. This checks the planning logic and the window, not the hardware.
- **Not yet on real hardware:** Snapdragon, Intel, AMD and x64 NVIDIA Surfaces. Follow `docs\TEST-PLAN.md` on each before you rely on it with a customer. Which NPU models are available depends on the Foundry Local catalog for that silicon.

## Rules for what the kit says

- Every number is measured live on the device or cited (S1 to S16 in the app).
- No speed or battery comparisons, and no savings figures.
- Lead with **Builder PC** for Surface Laptop Ultra.
- Say "confirm on the exact SKU" for configuration-dependent features.

Sample data is fictional (Contoso, Fabrikam) and nothing in the kit calls a cloud AI service.
