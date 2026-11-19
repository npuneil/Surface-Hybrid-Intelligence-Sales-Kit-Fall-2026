# Device test plan: Surface Hybrid Intelligence - Sales Kit Fall 2026 (3.0.0)

The kit reads the Surface it runs on and picks the local model and the chip (NPU, GPU or CPU) for each demo. It comes in
four packages, one per silicon family. This plan checks each package on real Surfaces. Allow about an hour per Surface
for the first run, mostly model downloads; later runs take minutes.

What's new in 3.0.0:

- **Industries:** eight everyday jobs, one per industry, each drafted live on the Surface from a fictional sample. The
  test runs all eight.
- **Memory tiers:** what each Surface Laptop Ultra memory size (24 to 128 GB) runs with the NVIDIA app's default GPU
  memory split and its maximum, next to the Snapdragon X2 and Intel Core Ultra Series 3 Surface Laptops.
- **A model for the industry workflows:** gpt-oss 20B, Qwen2.5 14B or Qwen2.5 7B on an NVIDIA GPU with room for it;
  otherwise the workflows share the everyday drafting model, or load Phi-4 mini where drafting runs a smaller model.
- **Plans that count each model's KV cache**, the memory that holds the conversation. Foundry Local's builds reserve it
  for their whole context window (up to 128K tokens), so the kit gives each model it loads a smaller window: up to 16K
  tokens, 4K on an NPU, and less where the cache would pass 1 GB. It edits the build's `genai_config.json` for the load
  and puts it back as soon as the model has loaded. Some plans changed with this: a 24 GB Surface Laptop Ultra has no
  code demo, and Snapdragon Surfaces run Phi-3.5 mini on the NPU (Foundry Local has no Phi-4 mini build for it).
- **Fall 2026 sample devices and talk track**, and `SELLER-GUIDE.md` in each package.
- **Qwen3.8 27B for code generation on Surface Laptop Ultra** (new in 3.0.0-rc2), with CUDA, where gpt-oss 20B and
  Phi-4 mini still fit beside it: 128 GB, or 64 GB at the NVIDIA app maximum. It needs Foundry Local 2.3.1, so the
  NVIDIA-arm64 package now runs 2.3.1, keeps Foundry Local's runtime in the kit's own folder, and downloads NVIDIA's
  CUDA runtime and cuBLAS (about 160 MB) on first run. The other packages stay on Foundry Local 2.1.0.
- **Full speed in the background** (rc2): the kit opts out of Windows power throttling (EcoQoS), so models don't slow
  down while the window is behind slides or during a test with no window.
- **NPU speeds that count only what the model wrote** (rc2): Foundry Local's Qualcomm QNN builds report more tokens
  than they write (79 tokens for a 79-character answer, with the 2.0.0 kit on a Snapdragon Surface Laptop), so on the
  NPU the kit now counts no more tokens than it received. NPU speeds from earlier versions read high.
- **A second load before a fallback** (rc2): when a model loads on the GPU but its first answer fails, the kit loads it
  once more before it falls back. Qwen3.8 27B failed that way once in nine loads in testing; a second load in the same
  run takes about 16 s.
- **Photo and voice** (new in rc3): under **Photo and voice** on the **Industries** page, four of the workflows start
  from a photo of handwritten notes or a voice note. Qwen3-VL reads the photos and Whisper transcribes the voice notes,
  with CUDA on an NVIDIA GPU with room and otherwise on the CPU. Then the workflow writes its draft from what was read.
  They load only where the industry workflows run, after every other model, so they never push another demo's model
  down. The test runs every one this Surface opens and compares what was read with the sample's own words.
- **The dictation needs Whisper large-v3 turbo** (rc3): in our tests Whisper small wrote "lisinopril" and "metformin"
  wrong, and turbo got both right, on the GPU and on the CPU. Where the kit plans Whisper small, the dictation's card
  is greyed and says why; the energy voice note still runs.
- **Leaner GPU memory on Surface Laptop Ultra** (rc5): the NVIDIA-arm64 package loads Phi-4 mini, Qwen2.5 1.5B,
  Qwen2.5-Coder 14B and Qwen2.5 14B with CUDA's memory pool, and Phi-4 mini reads each prompt 256 tokens at a time.
  Where the GPU has 8 GB or less for models, as on a 24 GB Ultra, Phi-4 mini gets a 4K context window. On the 128 GB
  Ultra, the 24 GB plan now uses at most 5.6 GB of GPU memory, inside the 6.0 GB the kit lets models use (8.3 GB with
  rc4). The plans and the models they pick are unchanged.

The Offline PPTX Forge isn't part of 3.0.0. It is unchanged, and its 2.0.0 packages stay on the
[v2.0.0-rc1](https://github.com/npuneil/Surface-Hybrid-Intelligence-Sales-Kit/releases/tag/v2.0.0-rc1) release. We
checked it again on the 128 GB Surface Laptop Ultra on November 10. Its NVIDIA-arm64 package passed `Test-Forge`, 8 of 8
checks, with 45 of 45 live decks. Decks built with the models the Forge plans across Surfaces, each run here on the GPU
or the CPU, graded from A+ to C:

| Model the Forge ran | Grade | Findings left after its repairs |
| --- | --- | --- |
| Qwen2.5 14B, GPU (CUDA) | A+ 97.0 | 0 |
| Qwen2.5 7B, GPU (CUDA) | A 96.3 | 0 |
| Phi-4 mini, GPU (CUDA) | A- 92.1 | 5 |
| Qwen2.5-Coder 14B, GPU (CUDA) | A- 90.9 | 7 |
| Phi-4 mini, CPU | B 86.6 | 9 |
| Qwen2.5 0.5B, GPU (CUDA) | B- 82.7 | 16 |
| Qwen2.5 0.5B, CPU | C 74.3 | 26 |

Every deck had 12 valid slides. Use a 7B model or bigger for decks you share, and when the Forge shows **Checks left**
other than None, read every slide before you share the deck: the smaller models' decks kept wording and numbers the
Forge's own checks flag. The Intel-x64, NVIDIA-x64 and Snapdragon-arm64 Forge packages passed their self-test (14 of 14)
and window checks (71 of 71) on sample devices here; their NPU and GPU paths still need their own Surfaces.

Downloads: the private release
[v3.0.0-rc5](https://github.com/npuneil/Surface-Hybrid-Intelligence-Sales-Kit-Fall-2026/releases/tag/v3.0.0-rc5)
(sign in to GitHub first), or copy the zip over by USB.

## 1. Pick the package

| Surface | Package | Zip |
| --- | --- | --- |
| Surface Pro and Surface Laptop with Snapdragon X or X2; Surface Pro 9 with 5G (Microsoft SQ3) | Snapdragon-arm64 | `SurfaceSalesKitFall2026-Snapdragon-arm64-3.0.0.zip` |
| Intel (Core Ultra, Core or Pentium) or AMD, no NVIDIA GPU | Intel-x64 | `SurfaceSalesKitFall2026-Intel-x64-3.0.0.zip` |
| Surface Laptop Studio, Surface Laptop Studio 2, Surface Book with an NVIDIA GPU | NVIDIA-x64 | `SurfaceSalesKitFall2026-NVIDIA-x64-3.0.0.zip` |
| Surface Laptop Ultra (NVIDIA RTX Spark) | NVIDIA-arm64 | `SurfaceSalesKitFall2026-NVIDIA-arm64-3.0.0.zip` |

Not sure? Any package opens on any Surface. Its **Your Surface** page names the package the PC takes, and the test's
Package check fails with "this PC takes ..." on the wrong one. An x64 package on an Arm64 Surface runs under emulation
with the CPU only: the NPU demo is greyed and the models run on the CPU. It says to use the Arm64 package.

## 2. Before you start

On each Surface:

- Plug in and join Wi-Fi that isn't metered. Keep free space on C: for the models: about 50 GB on Surface Laptop Ultra,
  which downloads up to about 40 GB of models (about 33 GB for the three text models, 6.0 GB for Qwen3-VL 8B and 0.8 GB
  for Whisper large-v3 turbo) plus Foundry Local's runtime and the NVIDIA libraries (about 0.7 GB), and about 20 GB on
  other Surfaces. On the CPU, Qwen3-VL 4B is 2.7 GB and turbo 1.3 GB. Stay plugged in for the whole test: in one of our
  runs on battery, low on charge, the models ran at about half their usual speed.
- Close apps that use the GPU or NPU: other AI demos, AI Toolkit, Ollama, LM Studio, games, video editors.
- Write down the model, processor and memory (Settings > System > About) and the Windows version (`winver`).
- **Surface Laptop Ultra:** write down the GPU memory split. Open the NVIDIA app, go to System > Advanced and find
  Dedicated GPU Memory (GB). The kit plans its models from the split, so the results depend on it. Test at the split
  the PC came with first. To test another split, change it, restart, and run the test again.
- No admin rights are needed, and nothing is installed.

## 3. Run the checks

1. Download the zip for the Surface. Right-click it, select **Properties**, tick **Unblock**, then **OK**. The kit isn't
   code-signed yet; without this, Windows asks before each part runs.
2. Extract it to a local folder such as `C:\Demos`, not a OneDrive-synced Desktop or Documents folder.
3. In `SurfaceSalesKitFall2026-<package>`, double-click `Test-ThisPC.cmd`. It runs the self-test, reads the PC,
   downloads the models the PC needs (first run only), and runs every open demo, all eight industry workflows and the
   photo and voice workflows the PC opens, measured. Then it opens the kit window, checks every page, and runs them all
   again through the window.
   Kit windows open and close by themselves without taking focus: watch, but don't click in them. Wait for **READY** or
   **NOT READY**, then press a key.
4. Do the hands-on checks in section 5.
5. Send back the results zip from the Desktop, `SurfaceSalesKitFall2026-results-<PC>-<time>.zip`, plus your notes.
   Send it even when the result is NOT READY.

## 4. Read the results

The test prints one line per check, and the results zip holds `summary.txt` with the same lines, the JSON reports, logs
and screenshots. This is the Surface Laptop Ultra run (128 GB, 96 GB for the GPU) with version 3.0.0-rc5 and the models
already downloaded:

```text
PASS  Self-test                    949 of 949 checks
PASS  This PC                      Surface Laptop Ultra -> Builder PC; demos: Recap, Router, Code
PASS  Package                      NVIDIA-arm64; this PC takes NVIDIA-arm64
PASS  Live demos                   19 passed, 0 failed, 1 skipped (greyed on this PC) in 256.9 s
PASS  Model: draft                 phi-4-mini@gpu via CUDA, loaded in 6.7 s (as planned)
PASS  Model: code                  qwen3.8-27b@gpu via CUDA, loaded in 114.4 s (as planned)
PASS  Model: industry              gpt-oss-20b@gpu via CUDA, loaded in 18.5 s (as planned)
PASS  Model: vision                qwen3-vl-8b-instruct@gpu via CUDA, loaded in 9.4 s (as planned)
PASS  Model: speech                whisper-large-v3-turbo@gpu via CUDA, loaded in 5.3 s (as planned)
PASS  Screens: this-pc             238 of 238 UI checks, 35 screenshots

READY: all 10 checks passed.
```

On the 128 GB Surface Laptop Ultra the test took about 10 minutes with the models downloaded. It loads the models
twice, and Qwen3.8 27B, which the kit also plans at 64 GB with the NVIDIA app maximum, takes about 2 minutes each time.
The first time gpt-oss 20B ran with Foundry Local 2.3.1's runtime, it took 57 s to load and warm up (43 s of it the
warm-up); after that, about 20 s.

| Check | Passes when |
| --- | --- |
| Self-test | The built-in checks pass. They need no model. |
| This PC | The kit reads the Surface, names its class, and plans the demos. |
| Package | The package is the one this PC takes. |
| Live demos | Every open demo, industry workflow and photo or voice workflow runs. Greyed ones are skipped, and that is expected. Each industry draft must use its workflow's sections and keep the sample's key names, IDs and numbers. A photo reading or transcript must keep its sample's key details, and so must the draft written from it. When a draft leaves one out, the test runs it once more, as the app tells a seller to, and the line counts it, for example "(1 on the second try)". Note those. |
| Model lines | One line per model the PC plans: draft (everyday drafting), npu, code, industry, vision (photo reading) and speech (voice notes). "(as planned)" means the model loaded on the planned chip; otherwise the line says what it fell back to. |
| Screens: this-pc | Every page passes its UI Automation checks, and the demos, industry workflows and photo and voice workflows run again through the window. Screenshots are in the zip. |

## 5. Hands-on checks

The automated checks can't judge everything. On each Surface:

- **Your Surface** names the right Surface, processor and memory, and the right class. A Copilot+ class PC says to
  confirm the badge on the exact SKU. Surface Laptop Ultra leads with **Builder PC**.
- **Live demos:** run each open demo once with Task Manager open (Performance tab). The NPU or GPU graph should rise on
  the chip the demo names. NPU graphs show on Snapdragon and on Intel Core Ultra 200V and later. Greyed demos say why
  and name a Surface that runs them.
- **Industries:** run two workflows. Each draft should use the sample's names and numbers, read sensibly, and add no
  people, tasks or numbers that aren't in the notes. Then change a name or a number in the sample and run it again: the
  draft should follow your change. **Use the sample** puts the sample back. On Surface Laptop Ultra with gpt-oss 20B,
  the card says "Thinking it through on this Surface" for up to about 30 seconds before the draft starts; that's
  expected. With 32 GB at the default split, Phi-4 mini writes on the CPU; in our tests its drafts started within
  about 2 seconds.
- **Photo and voice** (on **Industries**): run each card that's open. For a photo, the reading should match the photo
  line by line; for a voice note, select **Play** first, and the transcript should spell "lisinopril" and "metformin"
  right. The line under each reading names the model and the chip, and how long it took; note it. With Task Manager
  open, the GPU graph should rise on Surface Laptop Ultra with 128 GB, and the CPU graph where the kit reads on the
  CPU. A greyed card should say why and name the Surface Laptop Ultra that runs it: where the kit plans Whisper small,
  the dictation is greyed and the energy voice note runs.
- **Memory tiers:** the "On this ..." card names this Surface's memory. On Surface Laptop Ultra it also names the GPU
  memory split (the default, the NVIDIA app maximum, or a custom split) and the models the kit plans with it: compare
  the split with the NVIDIA app. When the split is the default or the maximum, that card in the Ultra list is marked
  **This Surface**.
- **GPU memory on a Surface Laptop Ultra with 24 to 64 GB:** open Task Manager > Performance > GPU before you start the
  kit, then run the meeting recap, two industry workflows, and each photo and voice card that's open. Note the most
  **Dedicated GPU memory** and **Shared GPU memory** it shows, and whether any demo slows down or stops. This matters
  most at 24 GB, where the GPU gets 8 GB: on the 128 GB Ultra, which had memory to spare, the 24 GB plan used up to
  5.6 GB with version 3.0.0-rc5 (8.3 GB with rc4), of the 6.0 GB the kit lets models use. Check 48 GB next, at both
  splits: Whisper large-v3 turbo runs on the GPU there. With rc5 the 48 GB plan used up to 17.0 GB of the 20.5 GB the
  kit lets models use from the 22.5 GB split (20.3 GB with rc4), and at the NVIDIA app maximum up to 26.4 GB of the
  30.0 GB it lets models use from the 32 GB split (30.6 GB with rc4). Section 7 lists every plan.
- **Offline:** turn on Airplane mode. Run one demo, one industry workflow and one photo or voice workflow: all should
  work with no network. Turn Airplane mode off afterwards.

## 6. What each Surface should show

These are the kit's own plans for its sample devices; `README-FIRST.txt` in each package lists the ones for that
package. A real Surface rarely matches a sample exactly: memory and the GPU decide the models, so compare with the
closest row and note any difference. Confirm Copilot+ PC features on the exact SKU.

Tiers are Everyday, Copilot+ and Builder: Y open, P partly open, N greyed. Where the industry workflows name the
everyday model, they share it, and it's loaded once. They need Phi-4 mini at the least, so they're greyed where it
doesn't fit: on the 8 GB Surfaces, and on Snapdragon Surfaces with 16 GB, where the NPU runs Phi-3.5 mini and
Phi-4 mini doesn't fit next to it.

| Sample Surface | Package | Class | Tiers | Everyday model | NPU demo | Code demo | Industry workflows |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Surface Laptop 7, Snapdragon X Plus, 16 GB | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-3.5 mini, NPU | Phi-3.5 mini, NPU | greyed | greyed |
| Surface Pro 11, Snapdragon X Elite, 16 GB | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-3.5 mini, NPU | Phi-3.5 mini, NPU | greyed | greyed |
| Surface Laptop 7, Snapdragon X Elite, 32 or 64 GB | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-3.5 mini, NPU | Phi-3.5 mini, NPU | greyed | Phi-4 mini, GPU |
| Snapdragon X2 Plus, 8 GB (hypothetical) | Snapdragon-arm64 | AI PC with an NPU | Y P N | Qwen2.5 0.5B, NPU | Qwen2.5 0.5B, NPU | greyed | greyed |
| Surface Laptop, 8th Edition, Snapdragon X2 Plus, 16 GB (representative) | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-3.5 mini, NPU | Phi-3.5 mini, NPU | greyed | greyed |
| Surface Laptop 13-inch, 2nd Edition, Snapdragon X2 Plus, 24 GB (representative) | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-3.5 mini, NPU | Phi-3.5 mini, NPU | greyed | Phi-4 mini, GPU |
| Surface Laptop, 8th Edition, Snapdragon X2 Elite, 64 GB (representative) | Snapdragon-arm64 | Copilot+ PC class | Y Y N | Phi-3.5 mini, NPU | Phi-3.5 mini, NPU | greyed | Phi-4 mini, GPU |
| Surface Pro 9 5G, Microsoft SQ3, 16 GB | Snapdragon-arm64 | Windows 11 PC | Y N N | Phi-4 mini, GPU | greyed | greyed | Phi-4 mini, GPU |
| Intel Core Ultra 7 268V, 16 or 32 GB (representative) | Intel-x64 | Copilot+ PC class | Y Y N | Phi-4 mini, NPU | Phi-4 mini, NPU | greyed | Phi-4 mini, NPU |
| Surface Laptop 13-inch, Intel Core Ultra 5 325, 8 GB (representative) | Intel-x64 | AI PC with an NPU | Y P N | Qwen2.5 0.5B, NPU | Qwen2.5 0.5B, NPU | greyed | greyed |
| Surface Laptop 13-inch, Intel Core Ultra 5 325, 24 GB (representative) | Intel-x64 | Copilot+ PC class | Y Y N | Phi-4 mini, NPU | Phi-4 mini, NPU | greyed | Phi-4 mini, NPU |
| Surface Laptop, 8th Edition, Intel Core Ultra X7 368H, 64 GB (representative) | Intel-x64 | Copilot+ PC class | Y Y N | Phi-4 mini, NPU | Phi-4 mini, NPU | greyed | Phi-4 mini, NPU |
| Surface Laptop 6 for Business, Core Ultra 7 165H, 16 GB | Intel-x64 | AI PC with an NPU | Y N N | Phi-4 mini, GPU | greyed | greyed | Phi-4 mini, GPU |
| Surface Pro 9, Core i7-1255U, 16 GB | Intel-x64 | Windows 11 PC | Y N N | Phi-4 mini, GPU | greyed | greyed | Phi-4 mini, GPU |
| Surface Go 3, Pentium Gold 6500Y, 8 GB | Intel-x64 | Windows 11 PC | Y N N | Qwen2.5 0.5B, CPU | greyed | greyed | greyed |
| Surface Laptop 4, AMD Ryzen 7 4980U, 16 GB | Intel-x64 | Windows 11 PC | Y N N | Phi-4 mini, GPU | greyed | greyed | Phi-4 mini, GPU |
| Surface Laptop Studio 2, RTX 4050 6 GB, 16 GB | NVIDIA-x64 | AI PC with an NVIDIA GPU | Y N N | Phi-3.5 mini, GPU | greyed | greyed | Phi-4 mini, CPU |
| Surface Laptop Studio 2, RTX 4060 or RTX 2000 Ada 8 GB, 32 or 64 GB | NVIDIA-x64 | AI PC with an NVIDIA GPU | Y N P | Phi-4 mini, CPU | greyed | Qwen2.5-Coder 7B, GPU | Phi-4 mini, CPU |
| RTX 4070 Laptop 8 GB, 24 GB (representative) | NVIDIA-x64 | AI PC with an NVIDIA GPU | Y N P | Phi-4 mini, CPU | greyed | Qwen2.5-Coder 7B, GPU | Phi-4 mini, CPU |

Surface Laptop Ultra (NVIDIA RTX Spark N1X) takes the NVIDIA-arm64 package. It is a Builder PC, and its plan depends on
the memory and the GPU memory split. From 32 GB its tiers are Y N Y; at 24 GB they're Y N N, because no code model fits
in the 8 GB its GPU gets:

| Memory | GPU memory | Everyday model | Code demo | Industry workflows |
| --- | --- | --- | --- | --- |
| 24 GB | 8 GB (the default and the maximum) | Phi-4 mini, GPU | greyed | Phi-4 mini, GPU |
| 32 GB | 14.5 GB (default) | Phi-4 mini, CPU | Qwen2.5-Coder 14B, GPU | Phi-4 mini, CPU |
| 32 GB | 16 GB (NVIDIA app maximum) | Qwen2.5 1.5B, GPU | Qwen2.5-Coder 14B, GPU | greyed |
| 48 GB | 22.5 GB (default) | Phi-4 mini, GPU | Qwen2.5-Coder 14B, GPU | Phi-4 mini, GPU |
| 48 GB | 32 GB (NVIDIA app maximum) | Phi-4 mini, GPU | Qwen2.5-Coder 14B, GPU | Qwen2.5 14B, GPU |
| 64 GB | 30.5 GB (default) | Phi-4 mini, GPU | Qwen2.5-Coder 14B, GPU | Qwen2.5 14B, GPU |
| 64 GB | 48 GB (NVIDIA app maximum) | Phi-4 mini, GPU | Qwen3.8 27B, GPU | gpt-oss 20B, GPU |
| 128 GB | 62.5 GB (default, measured) | Phi-4 mini, GPU | Qwen3.8 27B, GPU | gpt-oss 20B, GPU |
| 128 GB | 96 GB (NVIDIA app maximum, measured) | Phi-4 mini, GPU | Qwen3.8 27B, GPU | gpt-oss 20B, GPU |

The splits for 24 to 64 GB follow a third-party table of the NVIDIA app (S17 in the app) and weren't measured on a
Surface. On Surface Laptop Ultra the NPU demo stays greyed: show it on a Snapdragon or Intel Copilot+ PC. On a Surface
Laptop Studio 2 with 8 GB of video memory, the code model takes the GPU, so the everyday model and the industry
workflows run on the CPU.

Photo reading and voice notes load after every other model, only where the industry workflows run. Where the kit plans
Whisper small, the dictation is greyed (it needs turbo) and the energy voice note runs:

| Surface | Photo reading | Voice notes |
| --- | --- | --- |
| Surface Laptop Ultra 128 GB, either split | Qwen3-VL 8B, GPU | Whisper large-v3 turbo, GPU |
| Surface Laptop Ultra 48 GB (either split), or 64 GB at the NVIDIA app maximum | Qwen3-VL 4B, CPU | Whisper large-v3 turbo, GPU |
| Surface Laptop Ultra 64 GB at the default | Qwen3-VL 4B, CPU | Whisper large-v3 turbo, CPU |
| Surface Laptop Ultra 24 GB | Qwen3-VL 4B, CPU | Whisper small, CPU |
| Surface Laptop Ultra 32 GB (either split) | greyed | greyed |
| Snapdragon X Elite or X2 Elite with 64 GB; Intel Core Ultra 200V with 32 GB; Intel Core Ultra Series 3 with 64 GB; Surface Laptop Studio 2 with 32 or 64 GB | Qwen3-VL 4B, CPU | Whisper large-v3 turbo, CPU |
| Snapdragon X Elite with 32 GB; RTX 4070 Laptop 8 GB with 24 GB | greyed | Whisper large-v3 turbo, CPU |
| Intel Core Ultra Series 3 with 24 GB | Qwen3-VL 4B, CPU | greyed |
| 16 GB with Phi-4 mini for the workflows: Intel Core Ultra 200V, Core Ultra 7 165H, Core i7-1255U, AMD Ryzen, Microsoft SQ3 | greyed | Whisper small, CPU |
| Every other sample: Snapdragon X and X2 with 24 GB or less, Surface Laptop Studio 2 with a 6 GB RTX 4050, every 8 GB Surface | greyed | greyed |

## 7. What's verified so far

On a Surface Laptop Ultra (NVIDIA RTX Spark N1X, 128 GB, 96 GB for the GPU) with the NVIDIA-arm64 package, on AC power,
version 3.0.0-rc5, which loads the smaller Ultras' models leaner on the GPU:

- **`Test-ThisPC.cmd`:** READY, 10 of 10 checks, in 576 s with the models already downloaded (the run in section 4).
  All five models loaded on the GPU (CUDA) where the plan put them, each with the kit's shorter context window, and
  the NPU demo was greyed, as planned. Afterwards every model's `genai_config.json` was back as it shipped.
- **GPU memory:** with all five models loaded and every demo, workflow, photo and voice card run, the kit used at most
  54.4 GB of the GPU's memory, 3.3 GB more than the 51.1 GB its plan counts: about 50 GB once the models had loaded,
  and the rest while the demos ran. Of these five models rc5 changes only Phi-4 mini; rc4 used at most 53.8 GB.
- **Every plan for the smaller Ultras**, in test mode (`--live-test --plan-as`) with the kit's own GPU memory sampled:
  each passed every demo, workflow, photo and voice card its plan opens, with every model where the plan put it, and
  stayed inside what the kit lets models use. Each run had all of this GPU's memory, so this checks the plans and the
  models, not a smaller GPU.

  | Plan | Passed (greyed) | Kit's GPU count | Most GPU memory used (rc4) | What the kit lets models use |
  | --- | --- | --- | --- | --- |
  | 24 GB, 8 GB GPU | 17 (3), in each of three runs | 5.6 GB | 5.6, 5.4 and 5.3 GB (8.3 GB) | 6.0 GB |
  | 32 GB, 14.5 GB GPU | 15 (5) | 11.4 GB | 10.1 GB (11.5 GB) | 12.5 GB |
  | 32 GB, 16 GB GPU | 7 (13) | 13.7 GB | 11.5 GB (13.5 GB) | 14.0 GB |
  | 48 GB, 22.5 GB GPU | 19 (1) | 18.4 GB | 17.0 GB (20.3 GB) | 20.5 GB |
  | 48 GB, 32 GB GPU | 19 (1) | 29.8 GB | 26.4 GB (30.6 GB) | 30.0 GB |
  | 64 GB, 30.5 GB GPU | 19 (1) | 28.4 GB | 24.6 GB (28.5 GB) | 28.5 GB |
  | 64 GB, 48 GB GPU | 19 (1) | 43.1 GB | 40.6 GB (39.9 GB) | 46.0 GB |

  Six plans used 1.4 to 4.2 GB less than with rc4; the 64 GB plan at the maximum, where rc5 changes only Phi-4 mini,
  used 0.7 GB more, still under its count. The 48 GB plans' photo and voice cards also ran on their own
  (`--media-only`), three runs in all, and passed all four each time.
- **Drafts:** industry, Phi-4 mini 32 of 32 on the GPU and 8 of 8 on the CPU, Qwen2.5 14B 16 of 16 and gpt-oss 20B 24
  of 24; from a photo or voice note, Phi-4 mini 21 of 21, Qwen2.5 14B 12 of 12 and gpt-oss 20B 12 of 12, each with
  every key detail on the first run (gpt-oss 20B's include the 16 and 8 in `Test-ThisPC.cmd`). Phi-4 mini now reads
  each prompt 256 tokens at a time, and gave first words on the GPU in 0.12 to 0.54 s (0.12 to 0.2 s with rc4).
- **All four packages** built and start-checked here: each self-test passes 949 checks, each probe names its package,
  and each window passes 177 to 183 UI checks on a sample device of its family (the x64 packages under emulation).
- **All 32 sample devices** pass the self-test's plan checks and, with `--simulate`, the window's UI checks (172 to 178
  each, with 21 to 23 screenshots), and the NVIDIA-arm64, Snapdragon-arm64 and Intel-x64 packages give each the same
  plan as with rc4. This checks the planning logic and the window, not the hardware.

Version 3.0.0-rc4, on the same PC:

- **`Test-ThisPC.cmd`:** READY, 10 of 10 checks, in 617 s with the models already downloaded.
  All five models loaded on the GPU (CUDA) where the plan put them, each with the kit's shorter context window, and the
  NPU demo was greyed, as planned. Afterwards every model's `genai_config.json` was back as it shipped.
- **GPU memory:** with all five models loaded and every demo, workflow, photo and voice card run, the kit used at most
  53.8 GB of the GPU's memory, 2.7 GB more than the 51.1 GB its plan counts: about 51 GB once the models had loaded,
  and the rest while the demos ran. Version 3.0.0-rc3 used 53.9 to 55.8 GB in three runs. With the three text models
  alone (version 3.0.0-rc2) the kit used at most 38.1 GB of the 41.7 GB counted; with Qwen2.5-Coder 14B in place of
  Qwen3.8 27B (version 3.0.0-rc1), at most 29.9 GB of the 31.0 GB counted, and 46.9 GB before the kit capped the
  context windows.
- **Every plan for the smaller Ultras**, run on this PC in test mode (`--live-test --plan-as`) with the kit's own GPU
  memory sampled: each passed every demo, workflow, photo and voice card its plan opens, every model loaded where the
  plan put it, and every draft kept every key detail on the first run. Each run had all of this GPU's memory, so this
  checks the plans and the models, not a smaller GPU.

  | Plan | Passed (greyed) | Kit's GPU count | Most GPU memory used | What the kit lets models use |
  | --- | --- | --- | --- | --- |
  | 24 GB, 8 GB GPU | 17 (3) | 5.6 GB | 8.3 GB | 6.0 GB |
  | 32 GB, 14.5 GB GPU | 15 (5) | 11.4 GB | 11.5 GB | 12.5 GB |
  | 32 GB, 16 GB GPU | 7 (13) | 13.7 GB | 13.5 GB | 14.0 GB |
  | 48 GB, 22.5 GB GPU | 19 (1) | 18.4 GB | 20.3 GB | 20.5 GB |
  | 48 GB, 32 GB GPU | 19 (1) | 29.8 GB | 30.6 GB | 30.0 GB |
  | 64 GB, 30.5 GB GPU | 19 (1) | 28.4 GB | 28.5 GB | 28.5 GB |
  | 64 GB, 48 GB GPU | 19 (1) | 43.1 GB | 39.9 GB | 46.0 GB |

  Three plans used more than the kit lets models use: 24 GB, where Phi-4 mini reached 8.3 GB (8.5 GB with earlier
  builds), more than the 8 GB a 24 GB Ultra's GPU gets; 48 GB at the maximum, by 0.6 GB; and 64 GB at the default, by
  0.03 GB. With rc5, all three stay inside what the kit lets models use (above). Section 5 says what to check on those
  Ultras. The README's Tested section lists each plan's models and speeds.
- **Photo and voice:** Qwen3-VL 8B on the GPU read each photo with every word matching the sample, and Qwen3-VL 4B on
  the CPU with 98 to 100% matching. Whisper large-v3 turbo matched 96% of the words and spelled both medicines right, on
  the GPU and on the CPU. Qwen3-VL 2B missed a key detail on each photo, and Whisper small heard "lisinopril" and
  "metformin" wrong, so the kit plans Qwen3-VL 4B at the least and greys the dictation where it plans Whisper small.
- **Industry workflows**, live with the built-in samples, counting the drafts that kept every key detail on the first
  run. Version 3.0.0-rc4: gpt-oss 20B 24 of 24, Qwen2.5 14B 16 of 16, and Phi-4 mini 16 of 16 on the GPU and 8 of 8
  on the CPU; from a photo or voice note, 37 of 37 (gpt-oss 20B 12 of 12, Qwen2.5 14B 12 of 12, Phi-4 mini 13 of 13,
  with the runs in section 8). Version 3.0.0-rc3: gpt-oss 20B 32 of 32, Qwen2.5 14B 8 of 8, and Phi-4 mini 8 of 8 on
  the GPU; from a photo or voice note with every key detail read, 43 of 44 (gpt-oss 20B 19 of 20, Qwen2.5 14B 8 of 8,
  Phi-4 mini 16 of 16). The one miss was a gpt-oss 20B after-visit summary with every fact but two section headings
  renamed; the second run was right. Version 3.0.0-rc2: gpt-oss 20B 32 of 32, Qwen2.5 14B 8 of 8, and Phi-4 mini 16 of
  16 on the GPU and 8 of 8 on the CPU. Before that: gpt-oss 20B 70 of 72, Qwen2.5 14B 16 of 16, and Phi-4 mini 16 of
  16 on the GPU and 32 of 32 on the CPU. The two gpt-oss misses were a legal draft that marked every change "Not
  covered" and a retail draft that left out a restock; both times the second run was right. The check can't judge the
  rest of a draft: `SELLER-GUIDE.md` lists the slips we read in the retail and education drafts from Qwen2.5 14B and
  Phi-4 mini.
- **The smallest model for the workflows:** Phi-3.5 mini (12 of 16) and Qwen2.5 0.5B (0 of 16) missed key details even
  on a second run, so the workflows use Phi-4 mini at the least and are greyed where it doesn't fit.
- **Phi-4 mini on the CPU**, as a 32 GB Surface Laptop Ultra runs drafting and the workflows at the default split: in
  the 32 GB plan's runs (versions 3.0.0-rc2 and rc4), with the kit's 4K context window, first words came after 0.4 to
  2.2 s, then 22.3 to 24.4 tokens per second, on this PC's CPU (first words took 9.0 to 13.3 s before the kit capped
  the window).

Not yet checked on real hardware, in priority order:

1. **Snapdragon NPU and GPU** (section 8): Phi-3.5 mini on the NPU through Qualcomm QNN, for the NPU demo and everyday
   drafting, and Phi-4 mini on the Adreno GPU for the industry workflows with 24 GB or more.
2. **Intel Core Ultra 200V or Series 3 NPU** (section 8): Phi-4 mini on the NPU through OpenVINO, for the demos and the
   industry workflows.
3. **Surface Laptop Ultra with 24, 32, 48 or 64 GB:** the NVIDIA app's splits, and whether the models fit the smaller
   GPU memory (section 5), most of all at 24 GB, then 48 GB at both splits. The models, where they run and how much of
   the GPU's memory each plan used on the 128 GB Ultra are checked above.
4. **NVIDIA on x64** (Surface Laptop Studio 2): CUDA on an x64 PC with a discrete GPU.
5. **Intel GPU and AMD** (Surface Laptop 6, Surface Pro 9, Surface Laptop 4).
6. **8 GB Surfaces** (Surface Laptop 13-inch with Intel Core Ultra 5 325 and 8 GB, Surface Go 3): Qwen2.5 0.5B, the
   smallest model, for the meeting recap and Local or cloud?. The Industries page should say the workflows are not on
   this Surface, and the test should skip them.

Which NPU models are available depends on the Foundry Local catalog for each chip. When the planned model can't run, the
kit falls back to the next variant (for example the GPU or CPU) and says so. Note any fallback.

## 8. Snapdragon, then Intel

The Surface Laptop Ultra runs are done (section 7). Test a Snapdragon Surface next, then an Intel one. Everything that
doesn't need their chips was checked on the Ultra (below). What only these Surfaces can show is their NPU and GPU:
Phi-3.5 mini on the Snapdragon NPU through Qualcomm QNN, Phi-4 mini on the Snapdragon GPU through WebGPU, and Phi-4 mini
on the Intel NPU through OpenVINO.

On each Surface:

1. Take two zips: the kit's (`SurfaceSalesKitFall2026-Snapdragon-arm64-3.0.0.zip` or
   `SurfaceSalesKitFall2026-Intel-x64-3.0.0.zip`) and the Offline PPTX Forge's
   (`OfflinePptxForge-Snapdragon-arm64-2.0.0.zip` or `OfflinePptxForge-Intel-x64-2.0.0.zip`, on the
   [v2.0.0-rc1](https://github.com/npuneil/Surface-Hybrid-Intelligence-Sales-Kit/releases/tag/v2.0.0-rc1) release).
2. Run the kit's `Test-ThisPC.cmd` (sections 2 and 3) and wait for READY or NOT READY. The first run downloads the
   models and the runtime for the NPU and GPU.
3. Then run the Forge's `Test-ThisPC.cmd` the same way. Run one at a time: both load models on the NPU or GPU.
4. Do the hands-on checks in section 5 with Task Manager open, and the ones below.
5. Send back both results zips from the Desktop, `SurfaceSalesKitFall2026-results-<PC>-<time>.zip` and
   `OfflinePptxForge-results-<PC>-<time>.zip`, with a row of section 11.

The kit's test prints one Model line per role. These are its plans for the sample devices; each line should end
"(as planned)":

| Surface | Model lines |
| --- | --- |
| Snapdragon X Plus, X Elite or X2 Plus with 16 GB | draft and npu: `phi-3.5-mini@npu via QNN` |
| Snapdragon X2 Plus with 24 GB | draft and npu: `phi-3.5-mini@npu via QNN`; industry: `phi-4-mini@gpu via WebGPU` |
| Snapdragon X Elite with 32 GB | the 24 GB lines, and speech: `whisper-large-v3-turbo@cpu via CPU` |
| Snapdragon X Elite or X2 Elite with 64 GB | the 32 GB lines, and vision: `qwen3-vl-4b-instruct@cpu via CPU` |
| Snapdragon X2 Plus with 8 GB | draft and npu: `qwen2.5-0.5b@npu via QNN` |
| Surface Pro 9 with 5G (Microsoft SQ3) | draft and industry: `phi-4-mini@gpu via WebGPU`; speech: `whisper-small@cpu via CPU` |
| Intel Core Ultra 200V with 16 GB | draft, npu and industry: `phi-4-mini@npu via OpenVINO`; speech: `whisper-small@cpu via CPU` |
| Intel Core Ultra Series 3 with 24 GB | draft, npu and industry: `phi-4-mini@npu via OpenVINO`; vision: `qwen3-vl-4b-instruct@cpu via CPU` |
| Intel Core Ultra 200V with 32 GB, Series 3 with 64 GB | the Series 3 24 GB lines, and speech: `whisper-large-v3-turbo@cpu via CPU` |
| Intel Core Ultra Series 3 with 8 GB | draft and npu: `qwen2.5-0.5b@npu via OpenVINO` |
| Surface Laptop 6 (Core Ultra 7 165H), Surface Pro 9 (Core i7-1255U) | draft and industry: `phi-4-mini@gpu via OpenVINO`; speech: `whisper-small@cpu via CPU` |
| Surface Laptop 4 (AMD Ryzen) | draft and industry: `phi-4-mini@gpu via WebGPU`; speech: `whisper-small@cpu via CPU` |
| Surface Go 3 | draft: `qwen2.5-0.5b@cpu via CPU` |

On Snapdragon:

- **Runs on the NPU:** the NPU graph in Task Manager should rise while it writes. Note the tokens per second it shows.
  Since rc2 the kit counts no more QNN tokens than it received, so the 2.0.0 kit's NPU speeds read high next to these.
- **16 GB:** the Industries page says the workflows aren't on this Surface, and the test skips them and the photo and
  voice cards: Phi-4 mini doesn't fit beside Phi-3.5 mini on the NPU.
- **24 GB or more:** the industry workflows run Phi-4 mini on the GPU while drafting stays on the NPU. Run one with
  Task Manager open: the GPU graph should rise. If a GPU line says DirectML instead of WebGPU, this PC couldn't register
  WebGPU and the kit took the next provider on its list: note it.
- **Photo and voice** (32 and 64 GB) run on the CPU. Note the time on the line under each reading.

On Intel:

- On a Copilot+ class Intel Surface, one model, Phi-4 mini on the NPU, writes everything: drafting, the NPU demo and all
  eight industry workflows. The NPU graph should rise for each. Note the NPU demo's tokens per second, and any industry
  draft that stops part-way.
- On Surface Laptop 6 and Surface Pro 9, Phi-4 mini runs on the Intel GPU through OpenVINO; on Surface Laptop 4, on the
  AMD GPU through WebGPU.
- Where the kit plans Whisper small (16 GB), the dictation is greyed and the energy voice note runs.

The Forge plans Qwen2.5 7B on the NPU for its decks on Snapdragon and Intel Copilot+ class Surfaces with 16 GB or more,
and on the GPU on Surface Pro 9 with 5G, Surface Laptop 6, Surface Pro 9 and Surface Laptop 4 (its `README-FIRST.txt`
lists every sample). On the Ultra's GPU, Qwen2.5 7B's deck graded A (96.3); its decks on an NPU haven't been graded
yet. Note each deck's grade and **Checks left**.

Already checked on the Surface Laptop Ultra for these packages:

- **Plans:** the self-test (949 checks) covers every Snapdragon and Intel sample, and `--probe --simulate` with the
  rc5 packages gives the lines above, the same as with rc4.
- **Windows:** the Snapdragon-arm64 package's window passed 177 UI checks on a Snapdragon sample device, and the
  Intel-x64 package's 179 on an Intel one, under x64 emulation.
- **Photo and voice on Foundry Local 2.1.0**, the version the Snapdragon and Intel packages run, with the same model
  builds they download: on the Ultra's Arm64 CPU, Qwen3-VL 4B read both photos (98 and 100% of the words matching),
  Whisper large-v3 turbo heard both voice notes (96%, with "lisinopril" and "metformin" right), and Whisper small the
  energy note (96%). The seven drafts written from them, by Phi-4 mini and Qwen2.5 14B on the Ultra's GPU, kept every
  key detail on the first run.
- **The Intel-x64 package's CPU path**, under x64 emulation on the Ultra: it planned Phi-4 mini, Qwen3-VL 4B and
  Whisper small on the CPU, and each loaded there. It read the photos with 96 and 100% of the words matching and the
  energy note with 96%, and all three drafts kept every key detail on the first run. Emulation shows that the path
  works, not how fast it runs on an Intel Surface.

## 9. Troubleshooting

| What you see | What to do |
| --- | --- |
| "Windows protected your PC" | The zip wasn't unblocked. Select **More info** > **Run anyway**, or delete the folder, unblock the zip and extract it again. |
| Smart App Control or "blocked by your organization" | Unsigned apps can't run with Smart App Control on or under an app-control policy. Note it and use another Surface. Don't change these settings on a managed or customer PC. |
| Package FAIL: "this PC takes ..." | Download the package it names. |
| A long wait on the first run | The first run downloads each model (several GB) and the runtime for the GPU or NPU. NVIDIA PCs also get the CUDA runtime (about 600 MB), and Surface Laptop Ultra the NVIDIA cuDNN and NVRTC libraries (about 210 MB). Leave it running. |
| A download fails | Check the network and run `Test-ThisPC.cmd` again. Models that finished downloading are reused. |
| A model line says it fell back, or not as planned | Another app may hold the GPU or NPU. Close it and run the test again. If it still falls back, send the zip. A model that loads on the GPU but fails its first answer is loaded once more before it falls back, and the log says "loading it once more": note it when you see it. |
| An industry card says "The draft missed: ... Run it again." | The model left out a key name, ID or number from the sample. Run it again; the test does this once by itself. If a workflow misses twice, note the workflow and the model, and send the zip. |
| An industry draft adds a person, task or number that isn't in the notes | Note the workflow, the model and the line. The drafts are for a professional to review, and the kit says so, but these notes help tune the prompts. |
| A photo or voice card says "The photo reading missed: ..." or "The transcript missed: ..." | The model misread a key detail. Run it again once. If it misses again, note the card, the model and the chip on the line under the reading, and send the zip. |
| A voice note's first transcript takes several seconds | Expected now and then. On the Ultra's GPU, the 54.8 s dictation took 1.4 to 7.4 s in our runs, and the 50.5 s energy note 0.7 to 6.8 s. Note the times. |
| Photo and voice cards are greyed | Each card says why: the industry workflows don't run here, no memory is left beside the other models, or (the dictation) the kit plans Whisper small. Compare with section 6. |
| On Surface Laptop Ultra, Memory tiers marks no card **This Surface** | The split isn't the default or the NVIDIA app maximum. The "On this Surface Laptop Ultra" card calls it a custom split. Note the split. |
| The test stops at a timeout | Send the zip. It holds the logs up to that point. |
| The kit was closed or stopped while it loaded a model | That model's `genai_config.json` may still hold the kit's shorter context window, and other apps that share the models (the Offline PPTX Forge, the Hybrid Intelligence Studio) would load it too. The kit puts it back the next time it starts its models. To do it at once, run `SurfaceSalesKitFall2026.exe --restore-windows` from the package folder: it checks every model folder the kit shares and says what it put back. |

Logs are in `%LOCALAPPDATA%\SurfaceSalesKitFall2026\logs`, and test reports in the `checks` folder next to them.

## 10. Afterwards

- To present: double-click `Install-Shortcut.cmd` once to add the kit to Start, and read `SELLER-GUIDE.md`.
- To remove: delete the extracted folder and the Start shortcut. The models stay under `%LOCALAPPDATA%` (in the
  `models` folder of `SurfaceSalesKitFall2026`, or of the earlier Surface demo app whose models the kit reused) so they
  aren't downloaded again. Delete that folder to free the space.

## 11. Results

| Surface (model, processor, memory) | GPU split (Ultra) | Package | Test-ThisPC | Second tries | NPU demo speed | Forge Test-ThisPC | Hands-on and offline | Notes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| | | | READY / NOT READY | | | READY / NOT READY | | |
| | | | | | | | | |
| | | | | | | | | |
