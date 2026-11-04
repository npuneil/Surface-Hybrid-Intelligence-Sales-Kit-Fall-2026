# Device test plan: Sales Kit 2.0 and Offline PPTX Forge 2.0

Both apps read the Surface they run on and pick the local model and the chip (NPU, GPU or CPU) for it. Each app comes
in four packages, one per silicon family. This plan checks each package on real Surfaces. Allow about an hour per
Surface for the first run, mostly model downloads; later runs take minutes.

- **Surface Hybrid Intelligence Sales Kit 2.0.0:** the seller kit (tiers, four live demos, talk track).
- **Offline PPTX Forge 2.0.0:** writes a PowerPoint deck on the device with local AI.

Downloads: the private release
[v2.0.0-rc1](https://github.com/npuneil/Surface-Hybrid-Intelligence-Sales-Kit/releases/tag/v2.0.0-rc1)
(sign in to GitHub first), or copy the zips over by USB.

## 1. Pick the packages

| Surface | Package | Zips |
| --- | --- | --- |
| Surface Pro and Surface Laptop with Snapdragon X or X2; Surface Pro 9 with 5G (Microsoft SQ3) | Snapdragon-arm64 | `SurfaceSalesKit-Snapdragon-arm64-2.0.0.zip`, `OfflinePptxForge-Snapdragon-arm64-2.0.0.zip` |
| Intel (Core Ultra, Core or Pentium) or AMD, no NVIDIA GPU | Intel-x64 | `SurfaceSalesKit-Intel-x64-2.0.0.zip`, `OfflinePptxForge-Intel-x64-2.0.0.zip` |
| Surface Laptop Studio, Surface Laptop Studio 2, Surface Book with an NVIDIA GPU | NVIDIA-x64 | `SurfaceSalesKit-NVIDIA-x64-2.0.0.zip`, `OfflinePptxForge-NVIDIA-x64-2.0.0.zip` |
| Surface Laptop Ultra (NVIDIA RTX Spark) | NVIDIA-arm64 | `SurfaceSalesKit-NVIDIA-arm64-2.0.0.zip`, `OfflinePptxForge-NVIDIA-arm64-2.0.0.zip` |

Not sure? Any package opens on any Surface. Its **Your Surface** (Sales Kit) or **This PC** (Forge) page names the
package the PC takes, and the test's Package check fails with "this PC takes ..." on the wrong one. An x64 package on
an Arm64 Surface runs under emulation with the CPU only, and says to use the Arm64 package.

## 2. Before you start

On each Surface:

- Plug in and join Wi-Fi that isn't metered. Keep about 25 GB free on C: (each model is several GB).
- Close apps that use the GPU or NPU: other AI demos, AI Toolkit, Ollama, LM Studio, games, video editors.
- Write down the model, processor and memory (Settings > System > About) and the Windows version (`winver`).
- No admin rights are needed, and nothing is installed.

## 3. Run the checks

1. Download both zips for the Surface. For each one: right-click, **Properties**, tick **Unblock**, then **OK**. The
   apps aren't code-signed yet; without this, Windows asks before each part runs.
2. Extract both to a local folder such as `C:\Demos`, not a OneDrive-synced Desktop or Documents folder.
3. **Sales Kit first:** in `SurfaceSalesKit-<package>`, double-click `Test-ThisPC.cmd`. It runs the self-test, reads the
   PC, downloads the models the PC needs (first run only), runs every open demo, and checks every page. Kit windows open
   and close by themselves without taking focus: watch, but don't click in them. Wait for **READY** or **NOT READY**,
   then press a key.
4. **Then the Forge:** in `OfflinePptxForge-<package>`, double-click `Test-ThisPC.cmd`. The Forge window opens and
   makes two decks by itself (a pre-staged brief, then one it drafts). Wait for **READY** or **NOT READY**.
5. Do the hands-on checks in section 5.
6. Send back both results zips from the Desktop, `SurfaceSalesKit-results-<PC>-<time>.zip` and
   `OfflinePptxForge-results-<PC>-<time>.zip`, plus your notes. Send them even when the result is NOT READY.

Run the Sales Kit first. The Forge then reuses the Foundry Local runtime and model cache the Sales Kit set up. The
order still works the other way round; the apps share each other's models either way.

## 4. Read the results

Each test prints one line per check, and the results zip holds `summary.txt` with the same lines, the JSON reports,
logs and screenshots.

**Sales Kit** (the Surface Laptop Ultra run, models already downloaded):

```text
PASS  Self-test                    373 of 373 checks
PASS  This PC                      Surface Laptop Ultra -> Builder PC; demos: Recap, Router, Code
PASS  Package                      NVIDIA-arm64; this PC takes NVIDIA-arm64
PASS  Live demos                   7 passed, 0 failed, 1 skipped (greyed on this PC) in 40.3 s
PASS  Model: draft                 phi-4-mini@gpu via CUDA, loaded in 7.1 s (as planned)
PASS  Model: code                  qwen2.5-coder-14b@gpu via CUDA, loaded in 13.7 s (as planned)
PASS  Screens: this-pc             50 of 50 UI checks, 11 screenshots

READY: all 7 checks passed.
```

**Offline PPTX Forge** (the same Ultra):

```text
PASS  Self-test                    14 of 14 checks
PASS  This PC                      Surface Laptop Ultra -> Builder PC; decks: Qwen2.5-Coder 14B on the GPU
PASS  Package                      NVIDIA-arm64; this PC takes NVIDIA-arm64
PASS  Window                       71 of 71 page checks, 27 screenshots
PASS  Model                        Qwen2.5-Coder 14B on the GPU (CUDA), 8.8 GB, on this PC
PASS  Deck: pre-staged brief       101 s end to end, 1 min 35 s drafting, A- 90.9; Qwen2.5-Coder 14B on the GPU via CUDA, already on this PC, loaded in 5.6 s
PASS  Deck: drafted brief          42 s end to end, 36 s drafting, A+ 97.3; Qwen2.5 7B on the GPU via CUDA, already on this PC, loaded in 3.7 s
PASS  Live decks                   45 of 45 live checks, 2 decks saved

READY: all 8 checks passed.
```

| Check | Passes when |
| --- | --- |
| Self-test | The built-in checks pass. They need no model. |
| This PC | The app reads the Surface, names its class, and plans the demos (Sales Kit) or the deck model (Forge). |
| Package | The package is the one this PC takes. |
| Live demos (Sales Kit) | Every open demo runs. Greyed demos are skipped, and that is expected. |
| Model lines | Each model loads on the planned chip. "(as planned)" or a passing Model check means it did; otherwise the line says what it fell back to. |
| Screens (Sales Kit), Window (Forge) | Every page passes its UI Automation checks; screenshots are in the zip. |
| Deck lines (Forge) | Each deck is made, with its time, its grade, and the model and chip that wrote it. The first deck uses the recommended model. The drafted brief switches to a second model only if one is already on the PC, so on a fresh PC both decks use the same model. |

## 5. Hands-on checks

The automated checks can't judge everything. On each Surface:

**Sales Kit**

- **Your Surface** names the right Surface, processor and memory, and the right class. A Copilot+ class PC says to
  confirm the badge on the exact SKU. Surface Laptop Ultra leads with **Builder PC**.
- Run each open demo once with Task Manager open (Performance tab). The NPU or GPU graph should rise on the chip the
  demo names. NPU graphs show on Snapdragon and on Intel Core Ultra 200V and later.
- Greyed demos say why and name a Surface that runs them.

**Offline PPTX Forge**

- **This PC** shows the deck model and chip from the table in section 6.
- On **Make a deck**, pick a brief and select **Make the deck**. Open the deck from `Documents\Offline PPTX Forge` in
  PowerPoint. The titles, bullets and speaker notes should read sensibly, with no broken text.
- Write a one-sentence brief of your own, select **Draft the brief**, then make that deck too.

**Offline**

- Turn on Airplane mode. Run one Sales Kit demo and make one Forge deck: both should work with no network. Turn
  Airplane mode off afterwards.

## 6. What each Surface should show

These are the apps' own plans for their sample devices; `README-FIRST.txt` in each package lists the ones for that
package. A real Surface rarely matches a sample exactly: memory and the GPU decide the model, so compare with the
closest row and note any difference. Confirm Copilot+ PC features on the exact SKU.

Sales Kit tiers are Everyday, Copilot+ and Builder: Y open, P partly open, N greyed.

| Sample Surface | Package | Class | Tiers | Everyday model | NPU demo | Code demo | Forge decks |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Surface Laptop 7, Snapdragon X Plus, 16 GB | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-4-mini, NPU | Phi-4-mini, NPU | greyed | Qwen2.5 7B, NPU |
| Surface Pro 11, Snapdragon X Elite, 16 GB | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-4-mini, NPU | Phi-4-mini, NPU | greyed | Qwen2.5 7B, NPU |
| Surface Laptop 7, Snapdragon X Elite, 32 or 64 GB | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-4-mini, NPU | Phi-4-mini, NPU | greyed | Qwen2.5 7B, NPU |
| Snapdragon X2 Plus Surface, 8 GB (representative) | Snapdragon-arm64 | AI PC with an NPU | Y P N | Qwen2.5 0.5B, NPU | Qwen2.5 0.5B, NPU | greyed | Qwen2.5 0.5B, NPU |
| Snapdragon X2 Plus Surface, 16 GB (representative) | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-4-mini, NPU | Phi-4-mini, NPU | greyed | Qwen2.5 7B, NPU |
| Snapdragon X2 Elite Surface, 24 or 64 GB (representative) | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-4-mini, NPU | Phi-4-mini, NPU | greyed | Qwen2.5 7B, NPU |
| Surface Pro 9 5G, Microsoft SQ3, 16 GB | Snapdragon-arm64 | Windows 11 PC | Y N N | Phi-4-mini, GPU | greyed | greyed | Qwen2.5 7B, GPU |
| Intel Core Ultra 7 268V (Lunar Lake), 16 or 32 GB (representative) | Intel-x64 | Copilot+ PC class | Y Y N | Phi-4-mini, NPU | Phi-4-mini, NPU | greyed | Qwen2.5 7B, NPU |
| Intel Core Ultra X7 358H or X9 388H (Series 3), 24 or 64 GB (representative) | Intel-x64 | Copilot+ PC class | Y Y N | Phi-4-mini, NPU | Phi-4-mini, NPU | greyed | Qwen2.5 7B, NPU |
| Surface Laptop 6 for Business, Core Ultra 7 165H, 16 GB | Intel-x64 | AI PC with an NPU | Y N N | Phi-4-mini, GPU | greyed | greyed | Qwen2.5 7B, GPU |
| Surface Pro 9, Core i7-1255U, 16 GB | Intel-x64 | Windows 11 PC | Y N N | Phi-4-mini, GPU | greyed | greyed | Qwen2.5 7B, GPU |
| Surface Go 3, Pentium Gold 6500Y, 8 GB | Intel-x64 | Windows 11 PC | Y N N | Qwen2.5 0.5B, CPU | greyed | greyed | Qwen2.5 0.5B, CPU |
| Surface Laptop 4, AMD Ryzen 7 4980U, 16 GB | Intel-x64 | Windows 11 PC | Y N N | Phi-4-mini, GPU | greyed | greyed | Qwen2.5 7B, GPU |
| Surface Laptop Studio 2, RTX 4050 6 GB, 16 GB | NVIDIA-x64 | AI PC with an NVIDIA GPU | Y N N | Phi-4-mini, GPU | greyed | greyed | Phi-4 mini, GPU |
| Surface Laptop Studio 2, RTX 4060 or RTX 2000 Ada 8 GB, 32 or 64 GB | NVIDIA-x64 | AI PC with an NVIDIA GPU | Y N P | Phi-4-mini, CPU | greyed | Qwen2.5-Coder 7B, GPU | Qwen2.5 7B, GPU |
| RTX 4070 Laptop 8 GB, 24 GB (representative) | NVIDIA-x64 | AI PC with an NVIDIA GPU | Y N P | Phi-4-mini, CPU | greyed | Qwen2.5-Coder 7B, GPU | Qwen2.5 7B, GPU |
| Surface Laptop Ultra-class, RTX Spark N1X, 32 GB (assumed split) | NVIDIA-arm64 | Builder PC | Y N Y | Phi-3.5-mini, GPU | greyed | Qwen2.5-Coder 14B, GPU | Qwen2.5-Coder 14B, GPU |
| Surface Laptop Ultra, RTX Spark N1X, 128 GB (measured) or 64 GB (assumed split) | NVIDIA-arm64 | Builder PC | Y N Y | Phi-4-mini, GPU | greyed | Qwen2.5-Coder 14B, GPU | Qwen2.5-Coder 14B, GPU |

On an NVIDIA Surface Laptop Studio 2 with 8 GB of video memory, the code model takes the GPU, so the everyday model
runs on the CPU. On Surface Laptop Ultra the NPU demo stays greyed: show it on a Snapdragon or Intel Copilot+ PC.

## 7. What's verified so far

| What | How | Result |
| --- | --- | --- |
| Sales Kit, NVIDIA-arm64 package | Live on Surface Laptop Ultra (RTX Spark N1X), `Test-ThisPC.cmd` | READY, 7 of 7 checks, 93 s with models already downloaded. The final 2.0.0 build passed again (7 of 7, 251 s) while another AI app shared the GPU, which roughly halved tokens per second. |
| Forge, NVIDIA-arm64 package | Live on the same Ultra, `Test-ThisPC.cmd` | READY, 8 of 8 checks, 228 s with models already downloaded. The first run caught a bug, now fixed: after showing another Surface's model, the app kept it selected instead of the recommended one. The final 2.0.0 build passed again (8 of 8, 297 s, decks graded A- and A+) while another AI app shared the GPU. |
| All eight packages | Built and start-checked on the Ultra: self-test, the probe names the package, and the window passes its UI checks on a sample device for its family (42 for the Sales Kit, 71 for the Forge) | Pass. The x64 packages ran under emulation, which proves they start and draw, not their GPU or NPU paths. |
| Every sample device in section 6 | Simulated on the Ultra (`--simulate`). Sales Kit: the self-test checks each sample's class, tiers, models and package, and the window passed its UI checks (41 or 42) on all 25. Forge: the device kit's checks plan every sample and pin the class and deck model for 15 of them, `--list` gives the deck models above, and the window is checked on five samples (two Snapdragon, one Intel, one NVIDIA, one AMD). | Pass. This checks the planning logic and the windows, not the hardware. |

Not yet checked on real hardware, in priority order:

1. **Snapdragon NPU:** Phi-4-mini (Sales Kit) and Qwen2.5 7B (Forge) on the NPU through Qualcomm QNN.
2. **Intel Core Ultra 200V or Series 3 NPU:** the same models on the NPU through OpenVINO.
3. **NVIDIA on x64** (Surface Laptop Studio 2): CUDA on an x64 PC with a discrete GPU.
4. **Intel GPU and AMD** (Surface Laptop 6, Surface Pro 9, Surface Laptop 4).
5. **8 GB Surfaces** (Snapdragon X2 Plus 8 GB, Surface Go 3): the smallest models.

Which NPU models are available depends on the Foundry Local catalog for each chip. When the planned model can't run,
the apps fall back to the next variant (for example the GPU or CPU) and say so. Note any fallback.

## 8. Troubleshooting

| What you see | What to do |
| --- | --- |
| "Windows protected your PC" | The zip wasn't unblocked. Select **More info** > **Run anyway**, or delete the folder, unblock the zip and extract it again. |
| Smart App Control or "blocked by your organization" | Unsigned apps can't run with Smart App Control on or under an app-control policy. Note it and use another Surface. Don't change these settings on a managed or customer PC. |
| Package FAIL: "this PC takes ..." | Download the package it names. |
| A long wait on the first run | The first run downloads each model (several GB) and the runtime for the GPU or NPU. NVIDIA PCs also get the CUDA runtime (about 600 MB), and Surface Laptop Ultra the NVIDIA cuDNN and NVRTC libraries (about 210 MB). Leave it running. |
| A download fails | Check the network and run `Test-ThisPC.cmd` again. Models that finished downloading are reused. |
| A model line says it fell back, or not as planned | Another app may hold the GPU or NPU. Close it and run the test again. If it still falls back, send the zip. |
| The test stops at a timeout | Send the zip. It holds the logs up to that point. |

Logs are in `%LOCALAPPDATA%\SurfaceSalesKit\logs` and `%LOCALAPPDATA%\OfflinePptxForge`. Test reports are in the
`checks` folder under each.

## 9. Afterwards

- To present: double-click `Install-Shortcut.cmd` in each folder once to add the app to Start.
- To remove: delete the extracted folders and the Start shortcuts. The models stay under `%LOCALAPPDATA%` (in the
  `models` folder of `SurfaceSalesKit`, `OfflinePptxForge`, or an earlier Surface demo app's folder) so they aren't
  downloaded again. Delete that folder to free the space.

## 10. Results

| Surface (model, processor, memory) | Package | Sales Kit | Forge | Hands-on and offline | Notes |
| --- | --- | --- | --- | --- | --- |
| | | READY / NOT READY | READY / NOT READY | | |
| | | | | | |
| | | | | | |
