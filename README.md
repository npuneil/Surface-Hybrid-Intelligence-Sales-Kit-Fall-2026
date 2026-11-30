# Surface Hybrid Intelligence - Sales Kit Fall 2026

**Hybrid Intelligence** in one app for Surface sellers. It is a WinUI 3 app that runs on any Surface on Windows 11, shipped as one package per silicon family: Snapdragon, Intel and NVIDIA. When it opens, it reads the device and its silicon, opens the live demos that device can run, and greys out the rest with the Surface that runs them. It picks the local model for each demo and the chip it runs on (NPU, GPU or CPU) so that the models fit in the device's memory together, and it measures every demo on the device in front of the customer. On a Copilot+ PC the demos run on the NPU; on Surface Laptop Ultra they run on the NVIDIA RTX GPU.

The content is 100 to 200 level: three tiers, four demos, eight industry workflows, four of them also from a photo or a voice note, what each Surface Laptop Ultra memory size runs next to the Intel and Snapdragon Surface Laptops, and the Fall 2026 talk track. Everything shown is measured live on the device, worked out from the kit's model catalog, or cited from a public source in the app (Talk track > Sources).

## Presenter quick start

1. Get the package for your Surface (see the table below) from wherever your team shared the kit, or from the repo's Releases if you have access. Right-click the zip, select **Properties**, tick **Unblock**, then **OK**. The kit isn't code-signed yet. Extract it to a local folder such as `C:\Demos`, not a OneDrive-synced folder.
2. Double-click `Install-Shortcut.cmd` once. This adds **Surface Hybrid Intelligence - Sales Kit Fall 2026** to Start.
3. Before the meeting, open the kit on **Your Surface** and select **Get ready**. This downloads any models not already on the PC, once, over Wi-Fi. When the header shows **Local AI ready**, the demos work offline.
4. Rehearse: double-click `Test-ThisPC.cmd`. It runs every check for this PC, including every open demo, and saves a results zip to the Desktop. `Test-Kit.cmd` on its own is a quick check that loads no models.

| Package | For |
| --- | --- |
| Snapdragon-arm64 | Surface Pro and Surface Laptop with Snapdragon X or Snapdragon X2, and Surface Pro 9 with 5G (Microsoft SQ3) |
| Intel-x64 | Surfaces with an Intel processor (Core Ultra, Core or Pentium) or an AMD processor, and no NVIDIA GPU |
| NVIDIA-arm64 | Surface Laptop Ultra (NVIDIA RTX Spark) |
| NVIDIA-x64 | Surface Laptop Studio, Surface Laptop Studio 2 and Surface Book with an NVIDIA GPU |

The two Arm64 packages hold the same app, and so do the two x64 packages. The family stamped into each one sets the notes it shows and what its test expects. Any package opens on any Surface, and **Your Surface** names the package that PC takes. An x64 package on an Arm64 Surface runs under emulation with the CPU only, and says to use the Arm64 package. Each package also holds `README-FIRST.txt`, which lists its sample devices and what each should show, `TEST-PLAN.md`, the plan for testing on real Surfaces, and `SELLER-GUIDE.md`, the five-minute demo, what to say for each Surface and industry, and what to avoid.

| Page | What it is for |
| --- | --- |
| Your Surface | What the kit read from this PC, where local AI runs on it (NPU, GPU, CPU), its class, the three tiers (ready, partly or greyed with the reason) and the local models. |
| Live demos | The four demos. Each one has a "Say this" line, sample input and live metrics: the model, the chip, time to the first words and tokens per second. |
| Industries | Eight everyday jobs, one per industry, each with the people it's for, a "Say this" line and a fictional sample. Each one drafts live on this Surface, with the same metrics as the demos. Under **Photo and voice**, four of them start from a photo of handwritten notes or a voice note instead, read on the Surface by a vision or speech model. |
| Memory tiers | What each Surface Laptop Ultra memory size (24 to 128 GB) runs with the NVIDIA app's default split and its maximum, photo and voice models included, the Snapdragon X2 and Intel Core Ultra Surface Laptops next to it, how to change the split, and lines to say. |
| Talk track | The 60-second story, which demos to show on this device, answers to common questions, words to avoid, and sources. |

## The three tiers

| Tier | Surface | What it shows | Demo |
| --- | --- | --- | --- |
| Every Surface | Any Surface on Windows 11 with 8 GB or more | Hybrid AI: Microsoft 365 Copilot in the cloud plus a small private model on the device for everyday drafting | Private meeting recap; Local or cloud? |
| Copilot+ PC | Surface Pro and Surface Laptop with Snapdragon X or Intel Core Ultra 200V and later, 16 GB or more | An NPU with 40+ TOPS runs AI on the device, privately and offline | Runs on the NPU |
| Builder PC | Surface Laptop Ultra (NVIDIA RTX Spark) | Builds, tests and runs bigger local models and code generation on an RTX GPU | Local code generation |

A tier shows **partly** when its demo runs but the PC isn't the class the tier is named for. Examples are the NPU on an 8 GB Snapdragon X2 Plus (Copilot+ PCs need 16 GB), or code generation with Qwen2.5-Coder 7B on a Surface Laptop Studio 2's RTX GPU. A tier is greyed when its demo doesn't fit: a 24 GB Surface Laptop Ultra is a Builder PC, but its GPU gets at most 8 GB, too little for a code model, so the code demo names the Ultra with 32 GB or more.

## Industry workflows

The **Industries** page has one everyday job per industry. Each names the people it's for, gives a "Say this" line, says why it runs on the device, and says how a developer builds it on Surface Laptop Ultra and runs it on Copilot+ PCs. Select **Run on this Surface** to draft it live from the fictional sample. The sample can be edited, and **Use the sample** puts it back.

| Industry | Workflow | Fictional sample |
| --- | --- | --- |
| Financial services | Client review brief | Woodgrove Bank advisor notes |
| Healthcare | After-visit summary | Lamna Healthcare visit note |
| Retail | Store walk action list | Tailwind Traders store walk |
| Manufacturing | Quality incident report | Fabrikam night-shift notes |
| Energy and utilities | Substation inspection report | City Power & Light inspection notes |
| Public sector | Caseworker visit note | Contoso County home-visit notes |
| Legal | Contract redline review | Proseware supplier redlines |
| Education | Rubric feedback draft | Contoso High School lab report |

Every output is a draft for a professional to review, never a decision. The legal draft always ends with the kit's own line, "Note: This is a first-pass comparison, not legal advice." With the built-in sample, the kit checks that the draft uses the workflow's sections and copies the sample's key names, IDs and numbers; if one is missing, it says "The draft missed: ... Run it again."

The workflows have their own model, planned after the others (see [Which model runs where](#which-model-runs-where)). gpt-oss 20B thinks before it writes, so its drafts start after a pause of up to about 30 seconds (the retail list thinks longest), and the card says "Thinking it through on this Surface". The kit sets gpt-oss to low reasoning effort through the model's chat template, samples it at temperature 0.6 so names and numbers stay as written, and turns its typographic hyphens and spaces into plain ones, so IDs such as FB-2207 read and match as in the notes.

How each workflow model did in live tests, and which drafts to read before pointing at them, is in [Tested](#tested) and in `docs\SELLER-GUIDE.md` ("Which model writes the draft").

### Photo and voice

Under **Photo and voice** on the **Industries** page, four of the workflows start from a photo or a recording instead of typed notes. A vision or speech model reads the sample on the Surface, then the workflow writes its draft from what was read. Neither the sample nor the draft leaves the PC.

| Sample | Title | What the model reads | Key details the reading and the draft must keep |
| --- | --- | --- | --- |
| Photo, retail | Clipboard photo to action list | A store-walk clipboard note (`Assets\media\store-214-clipboard.png`) | pallet, 88213, INC-4471, cooler |
| Photo, manufacturing | Shift log photo to incident report | A night-shift log (`Assets\media\line-2-shift-log.png`) | FB-2207, L-5531, Die 14 |
| Voice, healthcare | Dictation to after-visit summary | A clinician's dictated visit note, 54.8 s (`Assets\media\lopez-dictation.wav`) | lisinopril, metformin, potassium; the transcript also keeps Lopez |
| Voice, energy and utilities | Voice note to inspection report | A technician's notes at a substation, 50.5 s (`Assets\media\eastgate-voice-note.wav`) | T2, D-3, Thursday |

Every sample is fictional and made for the kit by `tools\Render-MediaAssets.ps1`: the photos are drawn in handwriting fonts, and the voice notes are read by Windows text-to-speech voices. Next to each sample, a `.txt` file holds its exact words. The kit compares what the model read with it word by word and shows the share of words that match, so the score is measured on the PC; the reference holds what the sample says, and isn't changed to suit a model.

- **Photos:** the kit sends the photo as a PNG at most 896 pixels on its longest side and asks the model to write out every line as written, at temperature 0 and up to 700 tokens. A full-size photo, the prompt and a full page of text take 1,733 tokens, inside the 4,096 the smallest vision window holds.
- **Voice notes:** the kit converts the recording to 16 kHz mono, splits it at quiet gaps into parts of at most 28 seconds (Whisper hears 30 seconds at a time), and transcribes each part. The line under the transcript gives the length of the audio, the time it took and how many times faster than real time that is.
- **Checks:** with the built-in samples, the reading must keep the key details, and so must the draft. A hyphen or space inside an ID is optional (T-2, T 2 and T2 are one ID), but an extra digit isn't (INC-44712 isn't INC-4471). When the reading misses one, the card says "The photo reading missed: ..." or "The transcript missed: ..."; when only the draft does, "The draft missed: ... Run it again."

Photo reading and voice notes hand their text to the industry workflows, so the kit loads them only where the workflows run, and plans them after every other role. Foundry Local builds these models for NVIDIA GPUs (CUDA) and for the CPU. On an NVIDIA GPU with room, they run with CUDA: Qwen3-VL 8B or 4B, and Whisper large-v3 turbo. Otherwise they run on the CPU: Qwen3-VL 4B, and Whisper large-v3 turbo, small or base.

- **Qwen3-VL 2B is left out.** In the kit's tests on the CPU, it skipped the clipboard's walk-in cooler line and wrote one line of the shift log over and over until it ran out of tokens. Qwen3-VL 4B on the CPU and 8B with CUDA read both photos.
- **The dictation needs turbo.** In the kit's tests, Whisper small wrote the dictation's "lisinopril" and "metformin" wrong, and turbo spelled both right, on the GPU and on the CPU. So turbo comes first on the CPU too, and where the kit plans Whisper small, the dictation's card is greyed, says why, and names the Surface Laptop Ultra that runs it. The energy voice note still runs with Whisper small.
- **The kit plans the two models in the order that opens more.** The model planned second gets the memory the first leaves, so the kit plans photo reading first, then the other way round, and keeps voice notes first only when that runs more of the four workflows.

Where neither fits, the section says why and names the Surface Laptop Ultra that runs them. [Memory tiers](#memory-tiers) and [Which model runs where](#which-model-runs-where) list the plans.

## Memory tiers

Surface Laptop Ultra shares one pool of memory between Windows and its RTX GPU, and the NVIDIA app sets the split (System > Advanced > Dedicated GPU Memory, then restart). The **Memory tiers** page shows each memory size with the app's default split and its maximum, and the models the kit loads with each. These are worked out from the model catalog the same way the kit plans the Surface it runs on, and the card for the Surface in front of you is marked **This Surface**.

| Memory | GPU memory: default (maximum) | Code generation | Everyday drafting | Industry workflows |
| --- | --- | --- | --- | --- |
| 24 GB | 8 GB (8 GB) | Greyed: the smallest code model needs about 6.8 GB, and the GPU can give models 6 GB | Phi-4 mini, GPU | Shares Phi-4 mini, GPU |
| 32 GB | 14.5 GB (16 GB) | Qwen2.5-Coder 14B, GPU | Phi-4 mini, CPU (at the maximum: Qwen2.5 1.5B, GPU) | Shares Phi-4 mini, CPU (greyed at the maximum) |
| 48 GB | 22.5 GB (32 GB) | Qwen2.5-Coder 14B, GPU | Phi-4 mini, GPU | Shares Phi-4 mini (at the maximum: Qwen2.5 14B, GPU) |
| 64 GB | 30.5 GB (48 GB) | Qwen2.5-Coder 14B, GPU (at the maximum: Qwen3.8 27B, GPU) | Phi-4 mini, GPU | Qwen2.5 14B, GPU (at the maximum: gpt-oss 20B, GPU) |
| 128 GB | 62.5 GB (96 GB) | Qwen3.8 27B, GPU | Phi-4 mini, GPU | gpt-oss 20B, GPU |

At 32 GB with the NVIDIA app maximum, Windows keeps 16 GB, which leaves the CPU too little for Phi-4 mini, and it doesn't fit on the GPU next to the 14B coder either. So drafting runs Qwen2.5 1.5B on the GPU and the industry workflows are greyed: keep the default split on a 32 GB Ultra.

Photo reading and voice notes load beside the workflow model, after the others, so they take what memory is left:

| Memory | GPU memory | Photo reading | Voice notes |
| --- | --- | --- | --- |
| 24 GB | 8 GB (the default and the maximum) | Qwen3-VL 4B, CPU | Whisper small, CPU: the energy voice note runs, and the dictation is greyed |
| 32 GB | 14.5 GB (default) or 16 GB (maximum) | None: no memory left beside the other models (greyed at the maximum with the workflows) | None |
| 48 GB | 22.5 GB (default) or 32 GB (maximum) | Qwen3-VL 4B, CPU | Whisper large-v3 turbo, GPU |
| 64 GB | 30.5 GB (default) | Qwen3-VL 4B, CPU | Whisper large-v3 turbo, CPU |
| 64 GB | 48 GB (maximum) | Qwen3-VL 4B, CPU | Whisper large-v3 turbo, GPU |
| 128 GB | 62.5 GB (default) or 96 GB (maximum) | Qwen3-VL 8B, GPU | Whisper large-v3 turbo, GPU |

GPU here means the RTX GPU with CUDA. At 24 GB the GPU holds only Phi-4 mini, which leaves the CPU room for Qwen3-VL 4B and Whisper small, but not for Qwen3-VL 4B and turbo: the photos first open three of the four workflows, and turbo first would open two. At 32 GB the coder leaves too little of the GPU's share and Phi-4 mini too little of the CPU's; at the maximum the workflows are greyed, and photo and voice with them. At 64 GB with the maximum, the three text models leave 4.3 GB of the GPU's share: too little for Qwen3-VL 4B (5.1 GB), so the CPU reads the photos, and room for turbo (1.4 GB).

Lines the page gives a seller, each worked out from these plans:

- "Surface Laptop Ultra runs local code generation on its RTX GPU with Qwen2.5-Coder 14B from 32 GB. At 24 GB, the GPU gets at most 8 GB, too little for a code model."
- "Qwen3.8 27B takes over code generation next to the industry and drafting models from 64 GB with the NVIDIA app maximum, or at 128 GB by default."
- "gpt-oss 20B runs the industry workflows next to the code and drafting models from 64 GB with the NVIDIA app maximum, or at 128 GB by default."
- "At 128 GB with 96 GB for the GPU, 42.9 GB of GPU memory is still free with all five demo models loaded: room for about 3 more 14B-class models."
- "Photo reading and voice notes run on every Surface Laptop Ultra from 48 GB, next to the code, drafting and workflow models. At 128 GB, Qwen3-VL 8B reads the photos and Whisper large-v3 turbo transcribes the voice notes, both on the RTX GPU with CUDA."

Qwen3.8 27B is the coding model Microsoft optimized in Foundry Local for NVIDIA GPUs (S25), and its only build runs on CUDA. The kit gives it the code demo only where gpt-oss 20B and Phi-4 mini still fit beside it (41.7 GB with all three), so the industry workflows keep their model. It needs Foundry Local 2.3.1, which only the NVIDIA-arm64 package carries; see [NVIDIA GPU libraries](#nvidia-gpu-libraries-surface-laptop-ultra).

A model needs its file size plus 15% and 0.5 GB to load, plus its KV cache, the memory that holds the conversation. Foundry Local's builds reserve that cache when they load, most of them for their whole context window: up to 128K tokens, which for Phi-4 mini alone is 16 GB on the GPU and 32 GB on the CPU. So the kit gives each model a smaller window for the load: up to 16K tokens, 4K on an NPU, and halved toward 4K while the cache would pass 1 GB. On the GPU that's Phi-4 mini at 8K tokens, Qwen2.5-Coder 14B at 4K, and Qwen3.8 27B and gpt-oss 20B at 16K; on the CPU, Phi-4 mini at 4K. Qwen3.8 27B's build reserves its cache in blocks of 256 tokens, so the kit gives it 64 blocks; only 16 of its 64 layers keep a KV cache, so 16K tokens take 1 GB. By the self-test's estimate, every demo and workflow needs under 3,000 tokens with its input box full, and gpt-oss has room on top to think. The plans count each model's cache at that window.

Two more settings keep the smaller Ultras inside their GPU memory (version 3.0.0-rc5). With CUDA, the memory that holds the cache grows in steps, so once a model has answered it can hold up to twice the cache: on the Ultra, Phi-4 mini's first answer added 1.06 GB at a 4K window and 2.06 GB at 8K. So where a Surface Laptop Ultra's GPU has 8 GB or less for models, as at 24 GB, the kit halves the window while the cache would pass 0.5 GB, which gives Phi-4 mini 4K tokens there, and counts the cache plus that growth, up to 1 GB more. And in the NVIDIA-arm64 package, four CUDA builds (Phi-4 mini, Qwen2.5 1.5B, Qwen2.5-Coder 14B and Qwen2.5 14B) load with CUDA's memory pool in place of an arena that can grow well past what the model uses, and Phi-4 mini, whose vocabulary has 200K tokens, reads each prompt 256 tokens at a time. In tests on the Ultra, these settings lowered the most GPU memory six of the seven plans for 24 to 64 GB used, by 1.4 to 4.2 GB; the seventh, 64 GB at the NVIDIA app maximum, where they change only Phi-4 mini, used 0.7 GB more than with rc4. All seven stayed inside what the kit lets models use (see [Tested](#tested)).

Both 128 GB splits were measured on a Surface Laptop Ultra. At 96 GB for the GPU, with all five models loaded (Qwen3.8 27B, gpt-oss 20B, Phi-4 mini, Qwen3-VL 8B and Whisper large-v3 turbo) and every demo, workflow, photo and voice note run, the kit used at most 55.8 GB of GPU memory in six sampled runs (versions 3.0.0-rc3 to rc5), 4.7 GB more than the 51.1 GB the plan counts: about 49 to 52 GB once the models had loaded, and the rest while the demos ran. That still leaves 38.2 GB of the 94 GB, room for three more 14B-class models at 11.4 GB each. With the three text models alone (version 3.0.0-rc2), the same run used at most 38.1 GB, inside the 41.7 GB the plan counts; with Qwen2.5-Coder 14B in place of the 27B (version 3.0.0-rc1), at most 29.9 GB, and 46.9 GB before the kit capped the windows. The 42.9 GB the page calls free is the plan's figure: the kit leaves 2 GB of the GPU's memory alone, and plans models into the other 94 GB. The splits for 24 to 64 GB follow a third-party table of the NVIDIA app (S17) and weren't measured on a Surface. Their plans also ran on the 128 GB Ultra in test mode (`--live-test --plan-as`): every demo, workflow, photo and voice card each plan opens passed, with each model where the plan puts it (see [Tested](#tested)). That checks the plans and the models, not a smaller GPU's memory. Here, with GPU memory to spare, version 3.0.0-rc4's 24 GB plan had Phi-4 mini use up to 8.3 GB, more than the 5.6 GB the kit counts and the 8 GB a 24 GB Ultra's GPU gets, and its 48 GB plan at the NVIDIA app maximum used up to 30.6 GB, 0.6 GB more than the 30.0 GB the kit lets models use. With the settings above (version 3.0.0-rc5), every plan stayed inside what the kit lets models use: the 24 GB plan used at most 5.6 GB in three runs, of its 6.0 GB; the 32 GB plans 10.1 and 11.5 GB, of 12.5 and 14.0 GB; the 48 GB plans 17.0 and 26.4 GB, of 20.5 and 30.0 GB; and the 64 GB plans 24.6 and 40.6 GB, of 28.5 and 46.0 GB (see [Tested](#tested)). Each run had all of this GPU's memory to use, so check 24 GB, then 48 GB at both splits, on those Ultras (`docs\TEST-PLAN.md`). Confirm memory options on the exact SKU.

Below the Ultra cards, the page shows the Surface Laptops with Snapdragon X2 (Plus 16 and 24 GB, Elite 64 GB) and Intel Core Ultra Series 3 (8, 24 and 64 GB):

- **Intel Core Ultra with 16 GB or more:** Phi-4 mini on the NPU runs the NPU demo and everyday drafting, and the industry workflows share it.
- **Snapdragon X or X2 with 16 GB or more:** Phi-3.5 mini on the NPU runs the NPU demo and everyday drafting, because Foundry Local has no Phi-4 mini build for the Qualcomm NPU. With 24 GB or more, the industry workflows run Phi-4 mini on the GPU. With 16 GB it doesn't fit next to Phi-3.5 mini, and they're greyed.
- **The 8 GB Intel model** fits only Qwen2.5 0.5B, which is below the 16 GB that Copilot+ PC features need: it drafts, and the industry workflows are greyed.
- **Photo reading and voice notes** run on the CPU there: Qwen3-VL 4B and Whisper large-v3 turbo with Snapdragon X2 Elite 64 GB and Intel Core Ultra Series 3 64 GB, and Qwen3-VL 4B alone with Series 3 24 GB. With Snapdragon X2 Plus 24 GB, Phi-3.5 mini and Phi-4 mini leave too little memory for either.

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

The kit plans its six model roles together from the device kit's catalog, so that the models a PC loads at once fit in its memory. A model that two roles share is loaded once.

| Role | Models, best first | Where |
| --- | --- | --- |
| NPU demo | Phi-4 mini, Phi-3.5 mini, Qwen2.5 1.5B, Qwen2.5 0.5B | The NPU only |
| Code generation | Qwen3.8 27B, where gpt-oss 20B and Phi-4 mini still fit beside it; Qwen2.5-Coder 14B, Qwen2.5-Coder 7B | An NVIDIA GPU only; Qwen3.8 27B only with Foundry Local 2.3.1 (the NVIDIA-arm64 package) |
| Everyday drafting: the meeting recap, and local answers in Local or cloud? | Phi-4 mini, Phi-3.5 mini, Qwen2.5 1.5B; Qwen2.5 0.5B as the last resort | The PC's chips, in the order above |
| Industry workflows | gpt-oss 20B, Qwen2.5 14B, Qwen2.5 7B; otherwise Phi-4 mini, shared with drafting where drafting runs it | An NVIDIA GPU, next to the code and drafting models; Phi-4 mini on the PC's chips |
| Photo reading | Qwen3-VL 8B, 4B with CUDA; Qwen3-VL 4B on the CPU | An NVIDIA GPU, otherwise the CPU; only where the industry workflows run |
| Voice notes | Whisper large-v3 turbo with CUDA; Whisper large-v3 turbo, Whisper small, Whisper base on the CPU | An NVIDIA GPU, otherwise the CPU; only where the industry workflows run. The dictation runs only with turbo |

The NPU demo is planned first, then code, then drafting, then the industry workflows, then photo reading and voice notes, in the order of the two that opens more of their four workflows (photo reading first on a tie). Results for the kit's sample devices:

- **Intel Core Ultra 200V or Series 3 with 16 GB or more:** Phi-4 mini on the NPU, for drafting, the NPU demo and the industry workflows.
- **Snapdragon X or X2 with 16 GB or more:** Phi-3.5 mini on the NPU, for drafting and the NPU demo; Foundry Local has no Phi-4 mini build for the Qualcomm NPU. With 24 GB or more, the industry workflows run Phi-4 mini on the GPU; with 16 GB they're greyed.
- **Snapdragon X2 Plus or Intel Core Ultra Series 3 with 8 GB:** Qwen2.5 0.5B on the NPU, for drafting and the NPU demo. The industry workflows are greyed.
- **Surface Laptop Studio 2 with 8 GB of video memory:** Qwen2.5-Coder 7B takes the GPU, so drafting and the industry workflows run Phi-4 mini on the CPU. With a 6 GB RTX 4050 there is no code demo, drafting runs Phi-3.5 mini on the GPU, and the industry workflows run Phi-4 mini on the CPU.
- **Surface Laptop Ultra:** see [Memory tiers](#memory-tiers). With 128 GB, or 64 GB at the NVIDIA app maximum, Phi-4 mini, Qwen3.8 27B and gpt-oss 20B all run on the RTX GPU with CUDA.
- **Intel Core without a Copilot+ NPU (12th gen, Meteor Lake), AMD Ryzen and Microsoft SQ3:** Phi-4 mini on the GPU.
- **Surface Go 3 (8 GB):** Qwen2.5 0.5B on the CPU, for drafting. The industry workflows are greyed.

Photo reading and voice notes, for the same devices (Surface Laptop Ultra is in [Memory tiers](#memory-tiers)):

| Photo reading | Voice notes | Sample devices |
| --- | --- | --- |
| Qwen3-VL 4B, CPU | Whisper large-v3 turbo, CPU | Snapdragon X Elite or X2 Elite with 64 GB; Intel Core Ultra 200V with 32 GB; Intel Core Ultra Series 3 with 64 GB; Surface Laptop Studio 2 with 32 or 64 GB |
| None: no memory left | Whisper large-v3 turbo, CPU | Snapdragon X Elite with 32 GB; a laptop with an 8 GB RTX GPU and 24 GB |
| Qwen3-VL 4B, CPU | None: no memory left | Intel Core Ultra Series 3 with 24 GB |
| None: no memory left | Whisper small, CPU: the energy voice note runs, and the dictation is greyed | 16 GB with Phi-4 mini for the workflows: Intel Core Ultra 200V, Meteor Lake and 12th gen, AMD Ryzen, Microsoft SQ3 |
| None | None | Snapdragon X and X2 with 24 GB or less; Surface Laptop Studio 2 with a 6 GB RTX 4050; every 8 GB Surface |

The photo and voice models on these Surfaces run on the CPU and haven't been tested there yet: on this Surface Laptop Ultra's CPU, Qwen3-VL 4B read each photo in 13.6 to 17.3 s, and turbo transcribed the 54.8 s dictation in 7.7 to 7.8 s. Expect different times on other CPUs.

Where the list doesn't name an industry model, the industry workflows share Phi-4 mini with everyday drafting. They don't use the smaller drafting models: in live tests, even on a second try, Phi-3.5 mini left key details out of 2 of the 8 workflows and Qwen2.5 0.5B out of all 8. So where drafting runs a smaller model, the workflows load Phi-4 mini on its own where it fits (on the CPU of a Surface Laptop Studio 2 with a 6 GB RTX 4050, or the GPU of a Snapdragon Surface with 24 GB or more), and they're greyed where it doesn't (8 GB Surfaces, Snapdragon Surfaces with 16 GB, and a 32 GB Surface Laptop Ultra at the NVIDIA app maximum).

When it runs, the kit checks this plan against Foundry Local's catalog for the PC's chips and the real file sizes. If a model can't start, its role falls back down its list (for example, the same model on another chip), and the kit says so; it tries that model again the next time it opens. A model that loads on the GPU but fails its first answer is loaded once more before its role falls back: in testing, Qwen3.8 27B failed its first answer once in nine loads on Surface Laptop Ultra, and a second load in the same run takes about 16 s, against about 2 minutes for the first. `docs\TEST-PLAN.md` lists the plan for every sample device.

Models come from Foundry Local, which runs inside the app; there is no separate service and no Python. The kit reuses models already on the PC from the Offline PPTX Forge or earlier Surface demo apps, so models aren't downloaded twice. It uses the first of these folders under `%LOCALAPPDATA%` that holds models: `SurfaceSalesKitFall2026`, `ASUAgenticShowcase`, `SurfaceCES2027`, `OfflinePptxForge`.

When it loads a model on the GPU or CPU, the kit writes its shorter context window, and the leaner CUDA memory settings where it uses them (see [Memory tiers](#memory-tiers)), into the build's `genai_config.json` and keeps the shipped file beside it as `genai_config.json.original`. As soon as the model has loaded, it puts the shipped file back, so the other apps that share the models load each build as it shipped. If the kit is stopped mid-load, it puts the file back the next time it starts its models, or at once with `--restore-windows`. NPU builds are left as they ship.

### NVIDIA GPU libraries (Surface Laptop Ultra)

The NVIDIA-arm64 package runs Foundry Local 2.3.1, the first release that loads Qwen3.8 27B. The other packages stay on 2.1.0 until they're tested again on their silicon. Foundry Local downloads its CUDA runtime but not all of NVIDIA's libraries (S25 says to install them separately): the 2.3.1 runtime has no CUDA runtime, cuBLAS or cuDNN, and the 2.1.0 runtime leaves out cuDNN libraries that Phi-4 mini needs on the GPU. So on first run, **Get ready** downloads NVIDIA's own wheels, pinned by version and checked by SHA-256:

- CUDA runtime 13.4 and cuBLAS 13.7, about 160 MB (NVIDIA-arm64 package only).
- cuDNN 9.26 and NVRTC 13.4, about 210 MB.

It gets them from PyPI, or from NVIDIA's package index (pypi.nvidia.com) when PyPI's file host can't be reached, and reuses a copy another Surface demo app already has. The kit loads them before Foundry Local starts. Without them, a model that needs them falls back down its list and the demos still run.

Foundry Local 2.3.1 keeps its runtimes in the kit's own folder, `%LOCALAPPDATA%\SurfaceSalesKitFall2026\foundry-runtime`, because it makes its own runtime the active one in the folder it uses and deletes the others there. The models stay in the shared folders, so they aren't downloaded twice.

## Build and test

You need the .NET 10 SDK. Restore uses NuGet.

```powershell
# Build and run (Arm64)
dotnet build src\SalesKit -c Release -r win-arm64 -p:Platform=ARM64
src\SalesKit\bin\ARM64\Release\net10.0-windows10.0.26100.0\win-arm64\SurfaceSalesKitFall2026.exe

# The same build as the NVIDIA-arm64 package, with Foundry Local 2.3.1 (the default is 2.1.0)
dotnet build src\SalesKit -c Release -r win-arm64 -p:Platform=ARM64 -p:KitSilicon=NVIDIA -p:FoundryLocalVersion=2.3.1

# Publish the four packages to dist\SurfaceSalesKitFall2026-<package>\, start-check each, and zip them
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Kit.ps1 -Zip

# One package, with a .NET SDK that isn't on PATH
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Kit.ps1 -Package Intel-x64 -Dotnet <path>\dotnet.exe

# Check this PC: self-test, probe, live demos, and UI screenshots for this PC and every sample device
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Test-Kit.ps1 -Live -Screenshots -RunDemos

# Build the seller one-pager, docs\SELLER-ONE-PAGER.pdf and .png, with Microsoft Edge
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-OnePager.ps1
```

`Build-Kit.ps1` publishes each package self-contained, so a Surface needs no .NET or Windows App SDK install. It builds the NVIDIA-arm64 package with Foundry Local 2.3.1 and the others with 2.1.0, and checks the version of the Foundry Local library in each package folder. Each package folder also gets `Test-ThisPC.cmd`, `Install-Shortcut` and `Test-Kit` (each with a `.cmd`), this README, `docs\TEST-PLAN.md`, `docs\SELLER-GUIDE.md` and `README-FIRST.txt`. The start check runs the self-test, checks that the probe names the package, and opens the window on a sample device of the package's family to check every page. x64 packages run under emulation on Arm64 Windows. Arm64 packages can't run on x64 Windows, so their start check is skipped there.

`Build-OnePager.ps1` prints `docs\SELLER-ONE-PAGER.html`, the one-page overview for SSPs and PDMs, to a US Letter PDF and a PNG preview with Microsoft Edge, and fails if the page runs past one Letter page. The packages don't include the one-pager yet.

| `Test-Kit.ps1` option | What it does |
| --- | --- |
| (none) | Self-test, and the probe: what the kit reads from this PC, the demos it opens, and whether this copy is the package for this PC. |
| `-Live` | Loads the models this PC needs and runs every open demo and industry workflow once, measured. It reports where each model ran against the plan. An industry draft that misses a key detail runs once more, as the app tells a seller to, and the report counts it. |
| `-AllowDownload` | Lets `-Live` download missing models and runtimes. |
| `-Screenshots [-RunDemos]` | Opens the app for this PC and every sample device without taking focus, checks each page, and saves screenshots. `-RunDemos` also runs this PC's demos and industry workflows through the window. |
| `-Profiles this-pc,ID,...` | Limits `-Screenshots` to these devices (comma-separated, no spaces). |
| `-Share` | Writes `summary.txt` and zips the results to the Desktop. |
| `-Exe PATH`, `-Out DIR` | The kit to test (default: the copy beside the script, then a developer build, then `dist\`), and the report folder (default `%LOCALAPPDATA%\SurfaceSalesKitFall2026\checks\<time>`). |

`Test-ThisPC.cmd` runs `Test-Kit.ps1 -Live -AllowDownload -Screenshots -RunDemos -Profiles this-pc -Share`.

| App option | What it does |
| --- | --- |
| `--simulate ID` | Shows the kit as it would appear on a sample Surface. `--list-profiles` lists the 32 sample devices with their class, tiers and package, plus six short names kept from version 1 (laptop-ultra, pro-snapdragon, laptop13-8gb, laptop-intel, pro10-intel, pro9-intel). |
| `--probe` | Prints what the kit reads from this PC (or the simulated one), where local AI runs, its class, the planned models, the demos it opens and the package the PC takes. |
| `--self-test` | Checks tiers, model plans, demo availability, routing, redaction, packages, industry workflows, memory tiers and talk-track sources, and runs the device kit's own self-test. No models needed. Exit code 3 on failure. |
| `--live-test [--allow-download]` | Loads this PC's models and runs every open demo and industry workflow, measured. Exit code 4 on failure. |
| `--plan-as ID` | Test mode for `--live-test`: plans the models as the sample device `ID` would, then loads and runs them on this PC. `ID` must take this PC's package; on a 128 GB Surface Laptop Ultra, that's how to run the smaller Ultra tiers' plans. It doesn't limit the memory the models can use, so it checks the models, windows and placements of a tier, not that they fit. |
| `--lane npu\|gpu\|cpu` | Test mode: runs every model on one chip when it can, instead of where the plan puts it. |
| `--restore-windows` | Puts back any model's `genai_config.json` still holding the kit's shorter context window (if the kit was stopped while it loaded a model), in every model folder the kit shares, then exits. The kit also does this each time it starts its models. |
| `--screenshot DIR [--run-demos]` | Opens the app without taking focus, checks every page through UI Automation, saves screenshots and a `<profile>-ui.json`, then exits. |
| `--report FILE` | Writes the JSON report for the modes above. |
| `--page device\|demos\|industries\|tiers\|talk`, `--windowed`, `--window-size WxH`, `--no-auto-load`, `--data-dir DIR` | Presentation and test options. |

Unknown or incomplete options exit with code 2.

Environment variables:

- `SALESKIT_FOUNDRY_APPDATA` moves Foundry Local's data folder, with its model cache and runtimes, so they're downloaded again there. Leave it unset to share models with the other apps.
- `SALESKIT_SKIP_GPU_LIBS=1` skips the NVIDIA library step, to test the fallback.

Logs are written to `%LOCALAPPDATA%\SurfaceSalesKitFall2026\logs`.

The kit opts its process out of Windows power throttling (EcoQoS), which Windows can apply to a window that's behind slides or minimized and to a test run with no window, so the models run at full speed and the timings hold. The live report says whether it took effect (`powerThrottlingOff`).

The device kit in `src\SurfaceDeviceKit` and `src\SurfaceDeviceKit.FoundryLocal` is a copy of the one in the Surface Hybrid Intelligence Studio repository (`devicekit\`). Change both together, so that every demo built on it reads a Surface the same way.

## Tested

Version 3.0.0-rc5, which loads the smaller Ultras' models leaner on the GPU (see [Memory tiers](#memory-tiers)), tested on the same Surface Laptop Ultra, on AC power:

- **Surface Laptop Ultra (NVIDIA RTX Spark N1X, 128 GB, 96 GB for the GPU), NVIDIA-arm64 package, `Test-ThisPC.cmd`:** READY, 10 of 10 checks, in 576 s with the models already downloaded.
  - 949 self-test checks, and 238 UI checks with 35 screenshots, with every open demo, all eight industry workflows and all four photo and voice cards run again through the window.
  - All five models loaded where the plan put them, on the GPU (CUDA): Phi-4 mini in 6.1 s, Qwen3.8 27B in 113.4 s, gpt-oss 20B in 13.3 s, Qwen3-VL 8B in 9.0 s and Whisper large-v3 turbo in 2.0 s. Each loaded with the kit's shorter context window, each model's `genai_config.json` was put back as soon as it had loaded, and `--restore-windows` afterwards found every one as it shipped.
  - Qwen3.8 27B: 64.7 to 70.2 tokens per second, with first words in 0.16 to 0.19 s. Phi-4 mini: 53.1 to 61.2 tokens per second, with first words in 0.12 to 0.16 s.
  - gpt-oss 20B: 16 of 16 industry drafts and 8 of 8 photo and voice drafts kept every key detail on the first run, at 65.3 to 74.2 tokens per second, with first words in 0.3 to 14.7 s (it thinks first; the retail draft thought longest).
  - Qwen3-VL 8B read each photo in 6.4 to 8.2 s, every word matching the sample. Whisper large-v3 turbo heard the 54.8 s dictation in 6.5 to 6.6 s and the 50.5 s voice note in 0.8 to 3.4 s, with 96% of words matching and both medicines spelled right.
  - The NPU demo is greyed on this PC, as planned.
- **GPU memory, same run, with the kit's own GPU memory sampled:** with all five models loaded and every demo, workflow, photo and voice card run, the kit used at most 54.4 GB, 3.3 GB more than the 51.1 GB its plan counts, of the 94 GB it lets models use. Once the models had loaded it held about 50 GB; the rest came while the demos ran. Of these five models, rc5's settings change only Phi-4 mini; rc4 used at most 53.8 GB, and rc3 53.9 to 55.8 GB in three runs.
- **Every smaller Ultra's plan, same PC and build, `--live-test --plan-as` with the kit's own GPU memory sampled:** every run passed every demo, workflow, photo and voice card its plan opens, with no second tries, and every model loaded where the plan put it, on the GPU (CUDA) unless the table says CPU. Windows' power throttling was off in each run. Each plan picks the same models as with rc4, and each stayed inside what the kit lets models use.

  | Plan | Models | Passed (greyed) | Kit's GPU count | Most GPU memory used (rc4) | What the kit lets models use |
  | --- | --- | --- | --- | --- | --- |
  | 24 GB, 8 GB GPU | Phi-4 mini; Qwen3-VL 4B and Whisper small on the CPU | 17 (3), in each of three runs | 5.6 GB | 5.6, 5.4 and 5.3 GB (8.3 GB) | 6.0 GB |
  | 32 GB, 14.5 GB GPU | Qwen2.5-Coder 14B; Phi-4 mini on the CPU | 15 (5) | 11.4 GB | 10.1 GB (11.5 GB) | 12.5 GB |
  | 32 GB, 16 GB GPU | Qwen2.5-Coder 14B, Qwen2.5 1.5B | 7 (13) | 13.7 GB | 11.5 GB (13.5 GB) | 14.0 GB |
  | 48 GB, 22.5 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini, Whisper large-v3 turbo; Qwen3-VL 4B on the CPU | 19 (1) | 18.4 GB | 17.0 GB (20.3 GB) | 20.5 GB |
  | 48 GB, 32 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini, Qwen2.5 14B, Whisper large-v3 turbo; Qwen3-VL 4B on the CPU | 19 (1) | 29.8 GB | 26.4 GB (30.6 GB) | 30.0 GB |
  | 64 GB, 30.5 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini, Qwen2.5 14B; Qwen3-VL 4B and Whisper large-v3 turbo on the CPU | 19 (1) | 28.4 GB | 24.6 GB (28.5 GB) | 28.5 GB |
  | 64 GB, 48 GB GPU | Qwen3.8 27B, Phi-4 mini, gpt-oss 20B, Whisper large-v3 turbo; Qwen3-VL 4B on the CPU | 19 (1) | 43.1 GB | 40.6 GB (39.9 GB) | 46.0 GB |

  Six plans used 1.4 to 4.2 GB less than with rc4. The 64 GB plan at the maximum, where rc5's settings change only Phi-4 mini, used 0.7 GB more, still under its count. Before these runs, the 48 GB plans' photo and voice cards also ran on their own (`--media-only`), three runs in all, and passed all four each time. This checks the plans and the models, not a smaller GPU's memory: each run had all of this GPU's memory to use. The 128 GB default plans the same five models as `Test-ThisPC.cmd` above, so it wasn't run again.

  Drafts that kept every key detail on the first run: industry, Phi-4 mini 32 of 32 on the GPU and 8 of 8 on the CPU, Qwen2.5 14B 16 of 16 and gpt-oss 20B 8 of 8; from a photo or voice note, Phi-4 mini 21 of 21, Qwen2.5 14B 12 of 12 and gpt-oss 20B 4 of 4. Speeds on this PC: Phi-4 mini 47.9 to 61.3 tokens per second on the GPU, but for two runs at about half that (the private prompt in Local or cloud? at 31.8 in the 48 GB plan at the maximum, where it ran at 55.5 to 60.8 in the other runs on the GPU, and a voice-note draft at 28.8 that ran at 57.6 in a second run), and 22.9 to 25.4 on the CPU (first words in 0.4 to 2.2 s); Qwen2.5-Coder 14B 28.1 to 29.4, Qwen2.5 14B 27.1 to 29.4, gpt-oss 20B 69.0 to 72.4, Qwen3.8 27B 63.7, and Qwen2.5 1.5B 122.4 to 133.5. Phi-4 mini, which now reads each prompt 256 tokens at a time, gave first words on the GPU in 0.13 to 0.54 s (0.12 to 0.2 s with rc4), and gpt-oss 20B, which thinks first, in 0.3 to 13.3 s. Qwen3-VL 4B on the CPU read each photo in 13.3 to 16.0 s, with 98 and 100% of words matching. Whisper small heard the voice note in 2.0 to 2.2 s; Whisper large-v3 turbo heard the dictation in 3.9 to 6.8 s and the voice note in 0.7 to 3.4 s on the GPU, and in 7.4 and 5.3 s on the CPU, each with 96% matching.
- **All four packages:** built and start-checked on the Ultra. Each package's self-test passes 949 checks, its probe names it, and its window passes 177 to 183 UI checks on a sample device of its family. The x64 packages ran under emulation, which shows they start and draw, not their GPU or NPU paths.
- **All 32 sample devices:** the self-test checks each one's class, tiers, models and package (949 checks in all), and with `--simulate` the window passes its UI checks on every one (172 to 178 each, with 21 to 23 screenshots). `--probe --simulate` with the NVIDIA-arm64, Snapdragon-arm64 and Intel-x64 packages gives every sample device the same plan as with rc4: lanes, tiers, and models with their sizes. This checks the planning logic and the window, not the hardware.
- **Not yet on real hardware:** Snapdragon, Intel, AMD and x64 NVIDIA Surfaces, Surface Laptop Ultra with 24 to 64 GB, and any NPU. Test a Snapdragon Surface next, then an Intel one, with `docs\TEST-PLAN.md` (section 8), before you rely on them with a customer.

Version 3.0.0-rc4, whose greyed voice cards now read "voice notes need more memory" (rc3 said "needs"), tested again with every Surface Laptop Ultra plan, on AC power:

- **Surface Laptop Ultra (NVIDIA RTX Spark N1X, 128 GB, 96 GB for the GPU), NVIDIA-arm64 package, `Test-ThisPC.cmd`:** READY, 10 of 10 checks, in 617 s with the models already downloaded.
  - 939 self-test checks, and 238 UI checks with 35 screenshots, with every open demo, all eight industry workflows and all four photo and voice cards run again through the window.
  - All five models loaded where the plan put them, on the GPU (CUDA): Phi-4 mini in 6.6 s, Qwen3.8 27B in 118.0 s, gpt-oss 20B in 14.5 s, Qwen3-VL 8B in 9.6 s and Whisper large-v3 turbo in 2.2 s. Each loaded with the kit's shorter context window, each model's `genai_config.json` was put back as soon as it had loaded, and `--restore-windows` afterwards found every one as it shipped.
  - Qwen3.8 27B: 61.6 to 65.8 tokens per second, with first words in 0.16 to 0.2 s. Phi-4 mini: 49.5 to 55.9 tokens per second, with first words in 0.13 to 0.17 s.
  - gpt-oss 20B: 16 of 16 industry drafts and 8 of 8 photo and voice drafts kept every key detail on the first run, at 64.4 to 70.0 tokens per second, with first words in 0.3 to 30.4 s (it thinks first; the retail draft in the window thought longest).
  - Qwen3-VL 8B read each photo in 7.0 to 8.9 s, every word matching the sample. Whisper large-v3 turbo heard the 54.8 s dictation in 6.9 to 7.4 s and the 50.5 s voice note in 3.5 to 6.8 s, with 96% of words matching and both medicines spelled right.
  - The NPU demo is greyed on this PC, as planned.
- **GPU memory, same PC and build, with the kit's own GPU memory sampled:** in `Test-ThisPC.cmd`'s live test and window, with all five models loaded and every demo, workflow, photo and voice card run, the kit used at most 53.8 GB, 2.7 GB more than the 51.1 GB its plan counts. Once the models had loaded it held about 51 GB; the rest came while the demos ran. Version 3.0.0-rc3's three runs used 53.9 to 55.8 GB.
- **Every smaller Ultra's plan, same PC and build, `--live-test --plan-as` with the kit's own GPU memory sampled:** every run passed every demo, workflow, photo and voice card its plan opens, with no second tries, and every model loaded where the plan put it, on the GPU (CUDA) unless the table says CPU. Windows' power throttling was off in each run. The 128 GB default plans the same five models as the run above, so it wasn't run again.

  | Plan | Models | Passed (greyed) | Kit's GPU count | Most GPU memory used | What the kit lets models use |
  | --- | --- | --- | --- | --- | --- |
  | 24 GB, 8 GB GPU | Phi-4 mini; Qwen3-VL 4B and Whisper small on the CPU | 17 (3) | 5.6 GB | 8.3 GB | 6.0 GB |
  | 32 GB, 14.5 GB GPU | Qwen2.5-Coder 14B; Phi-4 mini on the CPU | 15 (5) | 11.4 GB | 11.5 GB | 12.5 GB |
  | 32 GB, 16 GB GPU | Qwen2.5-Coder 14B, Qwen2.5 1.5B | 7 (13) | 13.7 GB | 13.5 GB | 14.0 GB |
  | 48 GB, 22.5 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini, Whisper large-v3 turbo; Qwen3-VL 4B on the CPU | 19 (1) | 18.4 GB | 20.3 GB | 20.5 GB |
  | 48 GB, 32 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini, Qwen2.5 14B, Whisper large-v3 turbo; Qwen3-VL 4B on the CPU | 19 (1) | 29.8 GB | 30.6 GB | 30.0 GB |
  | 64 GB, 30.5 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini, Qwen2.5 14B; Qwen3-VL 4B and Whisper large-v3 turbo on the CPU | 19 (1) | 28.4 GB | 28.5 GB | 28.5 GB |
  | 64 GB, 48 GB GPU | Qwen3.8 27B, Phi-4 mini, gpt-oss 20B, Whisper large-v3 turbo; Qwen3-VL 4B on the CPU | 19 (1) | 43.1 GB | 39.9 GB | 46.0 GB |

  Drafts that kept every key detail on the first run: industry, gpt-oss 20B 8 of 8, Qwen2.5 14B 16 of 16, and Phi-4 mini 16 of 16 on the GPU and 8 of 8 on the CPU; from a photo or voice note, gpt-oss 20B 4 of 4, Qwen2.5 14B 8 of 8 and Phi-4 mini 7 of 7. Speeds on this PC: Phi-4 mini 49.2 to 61.2 tokens per second on the GPU (first words in 0.12 to 0.2 s) and 22.5 to 24.4 on the CPU (0.4 to 2.2 s), Qwen2.5-Coder 14B 27.1 to 27.4, Qwen2.5 14B 26.6 to 27.3, gpt-oss 20B 69.7 to 72.0, Qwen2.5 1.5B 117 to 136.5, and Qwen3.8 27B 66.1. Qwen3-VL 4B on the CPU read each photo in 13.7 to 16.3 s, with 98 and 100% of words matching. Whisper large-v3 turbo heard the dictation in 6.6 to 6.7 s and the voice note in 0.8 to 0.9 s on the GPU, and in 8.0 and 5.5 s on the CPU, with 96% matching; Whisper small heard the voice note in 2.1 s, with 96%.

  This checks the plans and the models, not a smaller GPU's memory: each run had all of this GPU's memory to use. Three plans used more than the kit lets models use: the 24 GB plan's Phi-4 mini reached 8.3 GB (8.5 GB with earlier builds), past its 6.0 GB and the 8 GB a 24 GB Ultra's GPU gets; the 48 GB plan at the maximum used 0.6 GB more than its 30.0 GB; and the 64 GB plan at the default 0.03 GB more than its 28.5 GB. With version 3.0.0-rc5, all three stay inside what the kit lets models use (above). Check 24 GB, then 48 GB at both splits, on those Ultras (`docs\TEST-PLAN.md`, section 5).
- **Foundry Local 2.1.0, which the Snapdragon and Intel packages run:** a test build of this version with Foundry Local 2.1.0 ran the photo and voice cards of the 24 and 64 GB plans on the Ultra (`--live-test --media-only --plan-as`). Qwen3-VL 4B on the CPU read each photo in 13.6 to 16.0 s, with 98 and 100% of words matching; Whisper large-v3 turbo on the CPU heard the dictation in 7.6 s and the voice note in 5.6 s, and Whisper small the voice note in 2.0 s, each with 96%. All seven drafts kept every key detail on the first run: Phi-4 mini 3 of 3 and Qwen2.5 14B 4 of 4, on the GPU.
- **Intel-x64 package under x64 emulation, `--live-test --media-only`:** it planned Phi-4 mini, Qwen3-VL 4B and Whisper small on the CPU, and each loaded there. Qwen3-VL 4B read the photos with 96 and 100% of words matching and Whisper small the voice note with 96%, and all three drafts kept every key detail on the first run. Emulation shows that the path works, not how fast it runs on an Intel Surface, so its times aren't given here.
- **Snapdragon, Intel and AMD plans:** `--probe --simulate` with the packages gives, for all 18 Snapdragon, Intel and AMD sample devices, the model lines listed in `docs\TEST-PLAN.md`, section 8.
- **All four packages:** built and start-checked on the Ultra. Each package's self-test passes 939 checks, its probe names it, and its window passes 177 to 183 UI checks on a sample device of its family. The x64 packages ran under emulation, which shows they start and draw, not their GPU or NPU paths.
- **All 32 sample devices:** the self-test checks each one's class, tiers, models and package (939 checks in all), and with `--simulate` the window passes its UI checks on every one (172 to 178 each, with 21 to 23 screenshots). This checks the planning logic and the window, not the hardware.
- **Not yet on real hardware:** Snapdragon, Intel, AMD and x64 NVIDIA Surfaces, Surface Laptop Ultra with 24 to 64 GB, and any NPU. Test a Snapdragon Surface next, then an Intel one, with `docs\TEST-PLAN.md` (section 8), before you rely on them with a customer. Which NPU models are available depends on the Foundry Local catalog for that silicon.

Version 3.0.0-rc3, which adds photo reading and voice notes (Qwen3-VL and Whisper large-v3 turbo) to the industry workflows:

- **Surface Laptop Ultra (NVIDIA RTX Spark N1X, 128 GB, 96 GB for the GPU), NVIDIA-arm64 package, `Test-ThisPC.cmd`:** READY, 10 of 10 checks, in 595 s with the models already downloaded.
  - 938 self-test checks, and 238 UI checks with 35 screenshots, with every open demo, all eight industry workflows and all four photo and voice cards run again through the window.
  - All five models loaded where the plan put them, on the GPU (CUDA): Phi-4 mini in 6.5 s, Qwen3.8 27B in 118.0 s, gpt-oss 20B in 14.9 s, Qwen3-VL 8B in 9.0 s and Whisper large-v3 turbo in 2.1 s. Each loaded with the kit's shorter context window, and each model's `genai_config.json` was put back as soon as it had loaded.
  - Qwen3.8 27B: 63.7 to 68.5 tokens per second, with first words in 0.17 to 0.23 s. Phi-4 mini: 50.7 to 54.3 tokens per second, with first words in 0.13 to 0.17 s.
  - gpt-oss 20B: 16 of 16 industry drafts and 8 of 8 photo and voice drafts kept every key detail on the first run, at 66.0 to 69.1 tokens per second, with first words in 0.31 to 9.35 s (it thinks first).
  - Qwen3-VL 8B read each photo in 7.1 to 8.9 s, every word matching the sample. Whisper large-v3 turbo heard the 54.8 s dictation in 6.8 to 7.0 s and the 50.5 s voice note in 0.9 to 3.7 s, with 96% of words matching and both medicines spelled right.
  - The NPU demo is greyed on this PC, as planned.
- **GPU memory, same PC and build, with the kit's own GPU memory sampled:** in three runs with all five models loaded and every demo, workflow, photo and voice card run (`Test-ThisPC.cmd`'s live test and window, and a second window run), the kit used at most 53.9, 54.8 and 55.8 GB: 2.8 to 4.7 GB more than the 51.1 GB its plan counts. Once the models had loaded it held about 49 to 52 GB; the rest came while the demos ran. The most, 55.8 GB, leaves 38.2 GB of the 94 GB the kit plans into, and fits in the 60.5 GB it plans into at the 128 GB default split, which plans the same five models.
- **Photo and voice on the smaller Ultras' plans, same PC, `--live-test --plan-as`:** with the final plans, every photo and voice card each plan opens passed, with each model where the plan puts it. Qwen3-VL 4B on the CPU read each photo in 13.6 to 17.3 s, with 98 to 100% of words matching, and Whisper large-v3 turbo heard the dictation in 1.4 to 7.2 s on the GPU and 7.7 to 7.8 s on the CPU, with 96% of words matching. Two smaller models fell short in earlier runs: Qwen3-VL 2B missed "cooler" on the clipboard and "Die 14" on the shift log, and Whisper small heard "lisinopril" and "metformin" wrong. So the kit plans Qwen3-VL 4B at the least, and where it plans Whisper small, as on a 24 GB Ultra, it greys the dictation and runs the energy voice note.
- **GPU memory with Whisper turbo on the GPU, same PC and build, `--live-test --plan-as` with the kit's own GPU memory sampled:** each run passed every demo, workflow, photo and voice card its plan opens, with every model where the plan puts it, and every draft kept every key detail on the first run: Phi-4 mini 12 of 12 (48 GB) and Qwen2.5 14B 12 of 12 (48 GB at the maximum).

  | Plan | Models on the GPU | Kit's GPU count | Most GPU memory used | What the kit lets models use |
  | --- | --- | --- | --- | --- |
  | 48 GB, 22.5 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini, Whisper large-v3 turbo | 18.4 GB | 19.4 GB | 20.5 GB |
  | 48 GB, 32 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini, Qwen2.5 14B, Whisper large-v3 turbo | 29.8 GB | 29.3 GB | 30.0 GB |

  An earlier build of this version used up to 20.5 GB with the 48 GB plan, so check that tier on a 48 GB Ultra (`docs\TEST-PLAN.md`, section 5). The 64 GB plan at the maximum adds turbo (1.4 GB) to the three text models that used at most 39.8 GB with version 3.0.0-rc2, of the 46.0 GB the kit lets models use; its run with turbo was stopped when this PC ran low on battery, so it isn't sampled yet. The 48 GB run at the maximum also ran on battery, at about half the usual speed, so none of its speeds are counted here.
- **Drafts, same PC, built-in samples, counting those that kept every key detail on the first run:** gpt-oss 20B 32 of 32 industry drafts (`Test-ThisPC.cmd`'s live test and window, a second live test and a second window run), Qwen2.5 14B 8 of 8 and Phi-4 mini on the GPU 8 of 8. From a photo or voice note with every key detail read, 43 of 44: gpt-oss 20B 19 of 20, Qwen2.5 14B 8 of 8 and Phi-4 mini 16 of 16. Once gpt-oss 20B's after-visit summary had every fact but headed two sections "Medicated" and "Plan" instead of Medicines and Your next steps; the kit said what the draft missed, and the second run was right.
- **All four packages:** built and start-checked on the Ultra. Each package's self-test passes 938 checks, its probe names it, and its window passes 177 to 183 UI checks on a sample device of its family. The x64 packages ran under emulation, which shows they start and draw, not their GPU or NPU paths.
- **All 32 sample devices:** the self-test checks each one's class, tiers, models and package (938 checks in all), and with `--simulate` the window passes its UI checks on every one (172 to 178 each, with 21 to 23 screenshots). This checks the planning logic and the window, not the hardware.
- **Not yet on real hardware:** Snapdragon, Intel, AMD and x64 NVIDIA Surfaces, Surface Laptop Ultra with 24 to 64 GB, and any NPU. Follow `docs\TEST-PLAN.md` on each before you rely on it with a customer. Which NPU models are available depends on the Foundry Local catalog for that silicon.

Version 3.0.0-rc2, with Qwen3.8 27B for code generation and Foundry Local 2.3.1 in the NVIDIA-arm64 package:

- **Surface Laptop Ultra (NVIDIA RTX Spark N1X, 128 GB, 96 GB for the GPU), NVIDIA-arm64 package, `Test-ThisPC.cmd`:** READY, 8 of 8 checks, in 455 s with the models already downloaded.
  - 785 self-test checks, and 177 UI checks with 29 screenshots, with every open demo and all eight industry workflows run again through the window.
  - All three models loaded where the plan put them, on the GPU (CUDA): Phi-4 mini in 6.4 to 6.5 s, Qwen3.8 27B in 116.2 to 117.3 s and gpt-oss 20B in 13.9 to 14.2 s. Each loaded with the kit's shorter context window, and each model's `genai_config.json` was put back as soon as it had loaded.
  - Qwen3.8 27B: 62.4 to 62.9 tokens per second, with first words in 0.17 to 0.18 s.
  - Phi-4 mini: 50.7 to 59.3 tokens per second, with first words in 0.13 to 0.17 s.
  - gpt-oss 20B: 16 of 16 industry drafts kept every key detail on the first run, at 67.8 to 70.2 tokens per second.
  - The NPU demo is greyed on this PC, as planned.
- **GPU memory, same PC and build, `--live-test` with the kit's own GPU memory sampled:** with all three models loaded and every demo and workflow run, the kit used at most 38.1 GB, inside the 41.7 GB its plan counts for them. In that run Qwen3.8 27B wrote 63.8 tokens per second, and gpt-oss 20B kept every key detail in all eight drafts on the first run. The first time gpt-oss 20B ran with Foundry Local 2.3.1's runtime, its warm-up took 43 s; in every later run it took 5.3 to 5.4 s.
- **Each smaller Ultra's plan, same PC and build, `--live-test --plan-as`:** the kit planned its models as on the sample Ultra with that memory and split, ran them on this PC, and its own GPU memory was sampled. Every run passed with no second tries, and every model loaded where the plan put it, on the GPU (CUDA) unless the table says CPU. The 48 GB maximum plans the same models as the 64 GB default, and the 128 GB default the same as its maximum, so those two weren't run again.

  | Plan | Models | Passed (greyed) | Kit's GPU count | Most GPU memory used |
  | --- | --- | --- | --- | --- |
  | 24 GB, 8 GB GPU | Phi-4 mini (drafting and workflows) | 14 (2) | 5.6 GB | 8.5 GB, and 8.4 GB in a second run |
  | 32 GB, 14.5 GB GPU | Qwen2.5-Coder 14B; Phi-4 mini on the CPU | 15 (1) | 11.4 GB | 10.8 GB |
  | 32 GB, 16 GB GPU | Qwen2.5-Coder 14B, Qwen2.5 1.5B | 7 (9: the workflows are greyed) | 13.7 GB | 13.6 GB |
  | 48 GB, 22.5 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini | 15 (1) | 17.0 GB | 17.5 GB |
  | 64 GB, 30.5 GB GPU | Qwen2.5-Coder 14B, Phi-4 mini, Qwen2.5 14B | 15 (1) | 28.4 GB | 28.6 GB |
  | 64 GB, 48 GB GPU | Qwen3.8 27B, Phi-4 mini, gpt-oss 20B | 15 (1) | 41.7 GB | 39.8 GB |

  Speeds on this PC: Qwen2.5-Coder 14B 27.4 to 27.7 tokens per second, Qwen2.5 14B 27.2 to 27.7 with 8 of 8 drafts right on the first run, Phi-4 mini on the CPU 22.3 to 24.4 (first words in 0.4 to 2.2 s, 8 of 8 drafts), Qwen2.5 1.5B 96.6 to 143, and Qwen3.8 27B 63.1. This checks the plans and the models, not a smaller GPU's memory: each run had all of this GPU's memory to use. Two plans used a little more than the kit counts: 48 GB by 0.47 GB (the kit lets models use 20.5 GB of that split) and 64 GB by 0.25 GB (0.11 GB past the 28.5 GB it lets models use). The 24 GB plan's Phi-4 mini held 4.1 GB once loaded, then took about 2 GB more at its warm-up and 2 GB more at the first recap, although its KV cache, at the 8K window the kit gave it, is 1 GB. A 24 GB Ultra's GPU gets 8 GB, so check that tier on one (`docs\TEST-PLAN.md`, section 5).

Version 3.0.0-rc1, with Qwen2.5-Coder 14B for code generation and Foundry Local 2.1.0 in every package:

- **Surface Laptop Ultra (NVIDIA RTX Spark N1X, 128 GB, 96 GB for the GPU), NVIDIA-arm64 package, `Test-ThisPC.cmd`:** READY, 8 of 8 checks, in 238 s with the models already downloaded.
  - 776 self-test checks, and 177 UI checks with 29 screenshots, with every open demo and all eight industry workflows run again through the window.
  - All three models loaded where the plan put them, on the GPU (CUDA): Phi-4 mini in 6.5 s, Qwen2.5-Coder 14B in 10.6 s and gpt-oss 20B in 18 s. Each loaded with the kit's shorter context window, and each model's `genai_config.json` was put back as soon as it had loaded.
  - Phi-4 mini: 58.1 to 61.4 tokens per second, with first words in 0.13 to 0.18 s. Qwen2.5-Coder 14B: 27.6 to 29.2 tokens per second, with first words in 0.30 to 0.32 s.
  - gpt-oss 20B: 15 of 16 industry drafts kept every key detail on the first run, at 67.9 to 75.1 tokens per second. The retail draft in the live test left out the restock of SKU 88213; the test ran it again, as the app tells a seller to, and the second draft was right.
  - The NPU demo is greyed on this PC, as planned.
- **GPU memory, same PC and build, `--live-test` with the GPU's dedicated memory sampled:** with all three models loaded and every demo and workflow run, the kit used at most 29.9 GB, inside the 31.0 GB its plan counts for them. Before the kit capped the context windows, the same run used 46.9 GB.
- **Phi-4 mini on the CPU, same PC and build, in test mode (`--live-test --lane cpu`, twice),** as a 32 GB Surface Laptop Ultra runs drafting and the workflows at the default split: with the kit's 4K context window, 16 of 16 drafts kept every key detail on the first run, first words came in 1.3 to 2.1 s, and it wrote 23.5 to 25.3 tokens per second. The kit's process used at most 5.3 GB of memory, inside the 7.0 GB its plan counts. In this mode the code demo stops with "not downloaded yet": the CPU build of Qwen2.5-Coder 7B isn't on this PC, and the kit plans code generation on the GPU.
- **Industry workflows, live on the same PC with the built-in samples.** Each model ran all eight workflows two to nine times. gpt-oss 20B ran as the kit plans it on this PC; the others ran in test builds or test mode that gave them the workflows. The count is of drafts that kept every key detail on the first run:

  | Model | Chip | Drafts | First words | Tokens per second |
  | --- | --- | --- | --- | --- |
  | gpt-oss 20B | GPU (CUDA) | 70 of 72: twice the second run was needed, once for a legal draft that marked every change "Not covered" and once for a retail draft that left out a restock | 0.3 to 20.3 s (it thinks first) | 67.9 to 75.1 |
  | Qwen2.5 14B | GPU (CUDA) | 16 of 16 | 0.4 s | 29.1 to 29.5 |
  | Phi-4 mini | GPU (CUDA) | 16 of 16 | 0.2 to 0.3 s | 59.0 to 62.9 |
  | Phi-4 mini | CPU | 32 of 32 | 1.3 to 2.1 s with the final build; 9.0 to 13.3 s before its window was capped | 22.1 to 25.3 |
  | Phi-3.5 mini | GPU (CUDA) | 12 of 16: financial services and legal missed details every time, even on a second try | 0.4 s | 78.1 to 87.5 |
  | Qwen2.5 0.5B | GPU (CUDA) | 0 of 16, even on a second try | under 0.1 s | 161.3 to 172.1 |

  That's why the workflows use Phi-4 mini at the least and are greyed where it doesn't fit. gpt-oss 20B ran the workflows six times before the kit capped each model's context window and three times with the final build (23 of 24), and Phi-4 mini on the CPU twice each way; the other rows were measured before the cap. The check confirms the key names, IDs and numbers, not the judgment in the draft: `docs\SELLER-GUIDE.md` lists the slips we read in the Qwen2.5 14B and Phi-4 mini drafts.
- **All four packages:** built and start-checked on the Ultra. Each package's self-test passes 776 checks, its probe names it, and its window passes 138 or 139 UI checks on a sample device of its family. The x64 packages ran under emulation, which shows they start and draw, not their GPU or NPU paths.
- **All 32 sample devices:** the self-test checks each one's class, tiers, models and package (776 checks in all), and with `--simulate` the window passes its UI checks on every one (138 or 139 each, with 24 or 25 screenshots). This checks the planning logic and the window, not the hardware.
- **Not yet on real hardware:** Snapdragon, Intel, AMD and x64 NVIDIA Surfaces, Surface Laptop Ultra with 24 to 64 GB, and any NPU. Follow `docs\TEST-PLAN.md` on each before you rely on it with a customer. Which NPU models are available depends on the Foundry Local catalog for that silicon.

Version 2.0.0, the kit this one builds on:

- **Surface Laptop Ultra (NVIDIA RTX Spark N1X, 128 GB), NVIDIA-arm64 package, `Test-ThisPC.cmd`:** READY, 7 of 7 checks, in 93 s with the models already downloaded.
  - 373 self-test checks and 50 UI checks with every open demo run through the window.
  - Both models loaded where the plan put them.
  - Phi-4 mini on the GPU (CUDA): 57.6 to 58.7 tokens per second, with first words in 0.22 to 0.28 s.
  - Qwen2.5-Coder 14B on the GPU (CUDA): 24 tokens per second, with first words in 0.36 s.
  - The NPU demo is greyed on this PC, as planned.
- **Same PC, final 2.0.0 build, with another AI app using the GPU at the same time:** READY, 7 of 7, in 251 s. Phi-4 mini ran at 31.9 to 33.0 tokens per second and Qwen2.5-Coder 14B at 17.3, and models took 50 to 60 s to load. Close other AI apps before a demo or a timed test.
- **All four packages:** built and start-checked on the Ultra. Each package's probe names it, and its window passes 42 UI checks on a sample device of its family. The x64 packages ran under emulation, which shows they start and draw, not their GPU or NPU paths.
- **All 25 sample devices:** the self-test checks each one's class, tiers, models and package, and the window passes its UI checks (41 or 42) on every one with `--simulate`. This checks the planning logic and the window, not the hardware.
- **Not yet on real hardware:** Snapdragon, Intel, AMD and x64 NVIDIA Surfaces. Follow `docs\TEST-PLAN.md` on each before you rely on it with a customer. Which NPU models are available depends on the Foundry Local catalog for that silicon.

## Rules for what the kit says

- Every number is measured live on the device, worked out from the kit's model catalog, or cited (S1 to S25 in the app).
- No speed or battery comparisons, and no savings figures.
- Lead with **Builder PC** for Surface Laptop Ultra, and don't lead with Copilot+ for it or for Snapdragon X2 Plus.
- Say "confirm on the exact SKU" for configuration-dependent features and memory options.

Sample data is fictional (Microsoft's sample names such as Contoso, Fabrikam, Woodgrove Bank and Tailwind Traders) and nothing in the kit calls a cloud AI service.
