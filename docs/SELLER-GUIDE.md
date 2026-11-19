# Seller guide: Surface Hybrid Intelligence - Sales Kit Fall 2026

For SSPs and PDMs. The kit is one Windows app that shows Hybrid Intelligence live on the Surface in front of the customer. It reads the device, loads the local models that fit in its memory, and runs every demo and industry workflow on that Surface. Nothing in it calls a cloud AI service. Every number it shows is measured on the device, worked out from the kit's model catalog, or cited in the app (Talk track > Sources).

> "Hybrid Intelligence means running each AI job in the right place. Private and everyday work runs on the Surface; big or up-to-the-minute work goes to the cloud. Microsoft gives customers both, on one stack their IT already runs."

## Get ready the day before

1. Get the zip for your Surface from wherever your team shared the kit (it's also on the kit's [v3.0.0-rc5 release](https://github.com/npuneil/Surface-Hybrid-Intelligence-Sales-Kit-Fall-2026/releases/tag/v3.0.0-rc5) on GitHub, for those with access). Right-click it, select **Properties**, tick **Unblock**, then **OK**, and extract it to a local folder such as `C:\Demos`, not a OneDrive-synced folder.

   | Your Surface | Zip |
   | --- | --- |
   | Surface Laptop Ultra | `SurfaceSalesKitFall2026-NVIDIA-arm64-3.0.0.zip` |
   | Surface Pro or Surface Laptop with Snapdragon X or X2 | `SurfaceSalesKitFall2026-Snapdragon-arm64-3.0.0.zip` |
   | Surfaces with Intel Core Ultra, another Intel processor or AMD | `SurfaceSalesKitFall2026-Intel-x64-3.0.0.zip` |
   | Surface Laptop Studio or Surface Book with an NVIDIA GPU | `SurfaceSalesKitFall2026-NVIDIA-x64-3.0.0.zip` |

2. Double-click `Install-Shortcut.cmd` to add the kit to Start.
3. On Wi-Fi, open the kit and select **Get ready** on **Your Surface**. The first time, it downloads the models this Surface needs: about 40 GB on a 128 GB Surface Laptop Ultra (Phi-4 mini, Qwen3.8 27B, gpt-oss 20B, Qwen3-VL 8B and Whisper large-v3 turbo), and less on the others. When the header shows **Local AI ready**, the kit works offline.
4. Double-click `Test-ThisPC.cmd` and wait for **READY**. Kit windows open and close by themselves; leave the PC alone until it finishes.
5. On **Industries**, run the customer's workflow once on this Surface and read the draft, so you know what it will show (see [Which model writes the draft](#which-model-writes-the-draft)). If their industry has a photo or voice note under **Photo and voice**, run that too.
6. Before the meeting, plug in, and close other AI apps: they share the GPU or NPU with the kit.
7. Open the kit a few minutes before you present. It loads its models when it opens, and on a Surface Laptop Ultra that runs Qwen3.8 27B (128 GB, or 64 GB at the NVIDIA app maximum) that model alone takes about 2 minutes. Start when the header shows **Local AI ready**.

## The five-minute demo

This is the demo flow on the app's **Talk track** page.

| Step | Do | Say |
| --- | --- | --- |
| Your Surface (30 s) | Open the kit. | "The kit just read this PC: its CPU, GPU, NPU and memory, and which AI tiers it can show." |
| Meeting recap (45 s) | **Live demos** > **Private meeting recap** > **Run on this Surface**. Point at the line under the answer. | "That ran here. Nothing went to the cloud." |
| Local or cloud? (45 s) | Select **Everyday**, **Needs the web**, then **Private + big**. Each one decides as soon as you select it. | "Sensitive data stays local; the cloud gets only what it needs." |
| Industry workflow (60 s) | **Industries** > the customer's industry > **Run on this Surface**. For retail, manufacturing, healthcare or energy, run its photo or voice note under **Photo and voice** instead, where it's open. | "Their kind of notes, a draft for their people to review, and none of it left the PC." With a photo or voice note: "This Surface read the handwriting (or heard the voice note), then wrote the draft. None of it left the PC." |
| Your tier demo (60 s) | Copilot+ PC: **Runs on the NPU**, with Task Manager open on Performance > NPU. Surface Laptop Ultra: **Local code generation** (32 GB or more), then **Memory tiers**. | Copilot+ PC: "That is AI running on the device's own AI chip." Surface Laptop Ultra: lead with Builder PC. |
| Close (30 s) | | "Every Surface does hybrid AI. Copilot+ PCs run AI on the NPU. Surface Laptop Ultra builds the models: pick its memory for the biggest model the team needs. One Microsoft stack manages it all." |

## Surface Laptop Ultra at every memory size

Lead with **Builder PC**. Surface Laptop Ultra shares one pool of memory between Windows and its RTX GPU, and the NVIDIA app sets how much the GPU gets. The **Memory tiers** page shows each memory size with the app's default split and its maximum, and the models the kit loads with each. The card for the Surface in front of you is marked **This Surface**.

| Memory | GPU memory: default (maximum) | Code generation | Everyday drafting | Industry workflows |
| --- | --- | --- | --- | --- |
| 24 GB | 8 GB (8 GB) | Greyed: too little GPU memory for a code model | Phi-4 mini, GPU | Shares Phi-4 mini, GPU |
| 32 GB | 14.5 GB (16 GB) | Qwen2.5-Coder 14B, GPU | Phi-4 mini, CPU (at the maximum: Qwen2.5 1.5B, GPU) | Shares Phi-4 mini, CPU (greyed at the maximum) |
| 48 GB | 22.5 GB (32 GB) | Qwen2.5-Coder 14B, GPU | Phi-4 mini, GPU | Shares Phi-4 mini (at the maximum: Qwen2.5 14B, GPU) |
| 64 GB | 30.5 GB (48 GB) | Qwen2.5-Coder 14B, GPU (at the maximum: Qwen3.8 27B, GPU) | Phi-4 mini, GPU | Qwen2.5 14B, GPU (at the maximum: gpt-oss 20B, GPU) |
| 128 GB | 62.5 GB (96 GB) | Qwen3.8 27B, GPU | Phi-4 mini, GPU | gpt-oss 20B, GPU |

Photo reading and voice notes load after the other models and take the memory they leave:

| Memory | GPU memory | Photo reading | Voice notes |
| --- | --- | --- | --- |
| 24 GB | 8 GB | Qwen3-VL 4B, CPU | Whisper small, CPU: the energy voice note runs, and the dictation is greyed |
| 32 GB | 14.5 GB or 16 GB | None: no memory left | None |
| 48 GB | 22.5 GB or 32 GB | Qwen3-VL 4B, CPU | Whisper large-v3 turbo, GPU |
| 64 GB | 30.5 GB (default) | Qwen3-VL 4B, CPU | Whisper large-v3 turbo, CPU |
| 64 GB | 48 GB (maximum) | Qwen3-VL 4B, CPU | Whisper large-v3 turbo, GPU |
| 128 GB | 62.5 GB or 96 GB | Qwen3-VL 8B, GPU | Whisper large-v3 turbo, GPU |

GPU means the RTX GPU with CUDA. In our tests on the 128 GB Ultra, each of these models, run where this table puts it, read both photos or heard both voice notes with every key detail; Whisper small ran the energy voice note, since the dictation is greyed with it.

Lines to say, worked out on the page from these plans:

- "Surface Laptop Ultra runs local code generation on its RTX GPU with Qwen2.5-Coder 14B from 32 GB. At 24 GB, the GPU gets at most 8 GB, too little for a code model."
- "Qwen3.8 27B takes over code generation next to the industry and drafting models from 64 GB with the NVIDIA app maximum, or at 128 GB by default."
- "gpt-oss 20B runs the industry workflows next to the code and drafting models from 64 GB with the NVIDIA app maximum, or at 128 GB by default."
- "At 128 GB with 96 GB for the GPU, 42.9 GB of GPU memory is still free with all five demo models loaded: room for about 3 more 14B-class models."
- "Photo reading and voice notes run on every Surface Laptop Ultra from 48 GB, next to the code, drafting and workflow models. At 128 GB, Qwen3-VL 8B reads the photos and Whisper large-v3 turbo transcribes the voice notes, both on the RTX GPU with CUDA."

Qwen3.8 27B is the coding model Microsoft optimized in Foundry Local for NVIDIA GPUs (S25). On the Ultra it runs on the RTX GPU with CUDA, NVIDIA's own GPU platform, as the kit's other GPU models do. If a customer asks how big a coding model the Ultra runs, the **Talk track** page has the answer.

To change the split: open the NVIDIA app, go to **System** > **Advanced** > **Dedicated GPU Memory (GB)**, pick the split (Windows keeps at least 16 GB), then restart. On a 32 GB Ultra, keep the default: at the maximum, Windows keeps 16 GB, Phi-4 mini no longer fits, and the industry workflows are greyed.

Be precise about the numbers. The splits for 24 to 64 GB come from a third-party test of the NVIDIA app (S17), not from a Surface; both 128 GB splits were measured on a Surface Laptop Ultra. The model plans are catalog estimates. They count each model's memory for the conversation at the context window the kit gives it, which is smaller than the model's own so that it fits. The 42.9 GB is the plan's figure: the kit plans models into 94 of the 96 GB. On the 128 GB Ultra with 96 GB for the GPU, with all five models loaded and every demo and workflow run, the kit used at most 55.8 GB of GPU memory, 4.7 GB more than the 51.1 GB the plan counts. That still leaves 38.2 GB of the 94 GB, room for three more 14B-class models at 11.4 GB each. Confirm memory options on the exact SKU.

## Snapdragon and Intel Surfaces

- Lead with the NPU. Surface Laptops with Snapdragon X2 have an NPU rated up to 80 TOPS (S20, S21). With Intel Core Ultra (Series 3) the rating is up to 47 or 50 TOPS, by chip (S22, S23). Quote TOPS only with the spec sheet for that chip.
- With Intel Core Ultra and 16 GB or more, the kit runs Phi-4 mini on the NPU for the NPU demo and everyday drafting, and the industry workflows share it.
- With Snapdragon X or X2 and 16 GB or more, the kit runs Phi-3.5 mini on the NPU for the NPU demo and everyday drafting; Foundry Local has no Phi-4 mini build for the Qualcomm NPU. With 24 GB or more, the industry workflows run Phi-4 mini on the GPU. With 16 GB they're greyed, because it doesn't fit next to Phi-3.5 mini.
- Open Task Manager on Performance > NPU before you select **Runs on the NPU**.
- On the 8 GB Surface Laptop 13-inch with Intel Core Ultra 5 325, only the smallest model (Qwen2.5 0.5B) fits, and it's below the 16 GB that Copilot+ PC features need. It runs the meeting recap, but the industry workflows are greyed: in our tests that model left key details out of every workflow.
- Where the workflows are greyed, the **Industries** page names the Surfaces that run them, as the kit plans them: Surface Laptop Ultra with the NVIDIA app's default split, Intel Core Ultra with 16 GB or more, and Snapdragon X or X2 with 24 GB or more.
- Don't lead with Copilot+ for Snapdragon X2 Plus Surfaces. Some Surface models are Copilot+ PCs only with 16 GB or more, so confirm on the SKU.
- Code generation needs an NVIDIA GPU. On these Surfaces it's greyed and names the Surface that runs it: pitch the pair. The Ultra builds; Copilot+ PCs run.

## Pick the industry

Every draft is for a professional to review, never a decision. The samples are fictional. With the built-in sample, the kit checks that the draft copies the sample's key names, IDs and numbers.

| Industry | Workflow | For | Point at |
| --- | --- | --- | --- |
| Financial services | Client review brief | Financial advisors, private bankers, branch managers | Daniel Okafor and the account ending 4417, copied exactly; topics for the advisor to raise, with no investment advice. |
| Healthcare | After-visit summary | Clinicians, nurses, care coordinators | The lisinopril change to 20 mg and metformin, in plain words for the patient; the clinician approves it. |
| Retail | Store walk action list | Store managers, district managers | The pallet blocking the fire exit, under Before opening; SKU 88213 and ticket INC-4471 as written. |
| Manufacturing | Quality incident report | Quality engineers, line supervisors, plant managers | Part FB-2207, lot L-5531 and Die 14 as written; the cause only as something to verify. |
| Energy and utilities | Substation inspection report | Field technicians, crew leads, operations supervisors | Transformer T2 and breaker D-3, each rated high, medium or low, with the T2 valve check due before Thursday's rain. |
| Public sector | Caseworker visit note | Caseworkers, social workers, benefits staff | Case 2026-11873 and the documents still needed (the lease, the W-9); no eligibility decisions. |
| Legal | Contract redline review | In-house counsel, contract managers, procurement | Each change next to the playbook's position, for example 11.4 governing law: Delaware, where the playbook says Washington. It ends with "Note: This is a first-pass comparison, not legal advice." |
| Education | Rubric feedback draft | Teachers, instructional coaches | Feedback on each rubric line, quoting the student's work, with no grade. |

### Photo and voice

Text only is one way in. Under **Photo and voice**, four workflows start from a photo of handwritten notes or a recording instead. The Surface reads the sample, shows what it read and how much of it matches the sample's own words, then writes the draft. Neither the sample nor the draft leaves the PC.

| Card | What the Surface reads | Point at |
| --- | --- | --- |
| Clipboard photo to action list (retail) | A store manager's handwritten clipboard | The pallet at the fire exit, SKU 88213, ticket INC-4471 and the walk-in cooler, read from handwriting and carried into the action list. |
| Shift log photo to incident report (manufacturing) | A handwritten night-shift log | Part FB-2207, lot L-5531 and Die 14, read from handwriting. |
| Dictation to after-visit summary (healthcare) | A clinician's 55-second dictation | Lisinopril, metformin and potassium spelled right, and the line under the transcript: how many times faster than real time it ran. |
| Voice note to inspection report (energy and utilities) | A technician's 50-second voice note at a substation | Transformer T2, breaker D-3 and Thursday's deadline, heard and carried into the report. |

In our tests on the 128 GB Surface Laptop Ultra, with the built-in samples:

- Qwen3-VL 8B on the RTX GPU read each photo in 6 to 9 seconds, every word matching the sample. Qwen3-VL 4B on the CPU, as smaller Ultras run it, took 13.3 to 17.3 seconds, with 98 to 100% of words matching and every key detail.
- Whisper large-v3 turbo transcribed the 54.8-second dictation in 1.4 to 7.4 seconds on the RTX GPU and 7.4 to 8.0 seconds on the CPU, with 96% of words matching and both medicines right.
- Whisper small, which the kit plans on a 24 GB Ultra and on 16 GB Surfaces that run the workflows with Phi-4 mini, heard "lisinopril" and "metformin" wrong. So the kit greys the dictation where it plans Whisper small, says why, and names the Ultra that runs it; the energy voice note still runs.
- The drafts written from a full reading kept every key detail on the first run 125 times in 126: gpt-oss 20B 43 of 44, Qwen2.5 14B 32 of 32 and Phi-4 mini 50 of 50. Once gpt-oss 20B's after-visit summary had every fact but headed two sections "Medicated" and "Plan" instead of **Medicines** and **Your next steps**; the kit said what the draft missed, and the next run was right.

Each card shows what was read before the draft, so point at the reading first: the handwriting or the recording became text on this Surface.

### Which model writes the draft

The kit runs the workflows with the biggest model that fits the Surface, and the **Industries** page names it. We ran all eight workflows live with the built-in samples on a Surface Laptop Ultra, two to 23 times with each model:

| Surface | Model that writes the drafts | Drafts with every key detail on the first run |
| --- | --- | --- |
| Surface Laptop Ultra 128 GB, or 64 GB with the NVIDIA app maximum | gpt-oss 20B, GPU | 182 of 184, and 112 of 112 since version 3.0.0-rc2 |
| Surface Laptop Ultra 64 GB at the default, or 48 GB with the NVIDIA app maximum | Qwen2.5 14B, GPU | 64 of 64 |
| Surface Laptop Ultra 24 GB, or 32 or 48 GB at the default; Intel Core Ultra with 16 GB or more; Snapdragon X or X2 with 24 GB or more; other Surfaces with 16 GB or more | Phi-4 mini, on the NPU (Intel), the GPU or the CPU | 88 of 88 on the GPU and 56 of 56 on the CPU; not yet tested on an NPU or a Snapdragon GPU |
| Snapdragon X or X2 with 16 GB, Surface Laptop Ultra 32 GB at the NVIDIA app maximum, and Surfaces with 8 GB | None: the workflows are greyed | Smaller models missed key details in our tests (Phi-3.5 mini in 4 of 16 drafts, Qwen2.5 0.5B in all 16), so the workflows need Phi-4 mini at the least |

Even gpt-oss 20B slips now and then: twice in its 184 drafts, both before version 3.0.0-rc2, and once in its 44 photo and voice drafts (see [Photo and voice](#photo-and-voice)). Once the legal draft marked every change "Not covered", though the playbook covers five of the six; once the retail draft left out the restock of SKU 88213. Each time the kit named what the draft missed ("The draft missed: 88213. Run it again."), and the next run was right.

The kit's check confirms the key names, IDs and numbers are there; it can't judge the rest. Where the kit doesn't run gpt-oss 20B:

- Lead with financial services, healthcare, manufacturing, energy and utilities, public sector or legal.
- Read the retail draft before you point at it, and with Phi-4 mini the education draft too. In our tests they had every key detail but got something else wrong. Qwen2.5 14B read "36 on hand" as a restock target and dropped the cashier gap. Phi-4 mini turned the cashier gap into "hire a temporary cashier", left **Escalate** empty, and said the student's conclusion named no source of error when it did.
- If a slip shows up in front of the customer, make it the point: "That's why it's a draft. The store manager reviews it before anyone acts on it."

## The Offline PPTX Forge

If your team also shares the Offline PPTX Forge, which builds a slide deck from a brief on the Surface: it's a separate app, unchanged for Fall 2026 (version 2.0.0). We checked it again on the 128 GB Surface Laptop Ultra on November 10: its test passed with 45 of 45 live decks, and the seven decks we graded, built with the models it plans across Surfaces, each had 12 valid slides. Qwen2.5 14B and 7B wrote decks that passed the Forge's own checks (grades A+ and A). The others left findings its repairs couldn't fix, such as a "replacing Microsoft 365 Copilot" claim from Phi-4 mini.

- Use a 7B model or bigger for decks you share.
- When the Forge shows **Checks left** other than None, read every slide before you share the deck.
- On the Forge's 16 GB Snapdragon X Elite and Intel Core Ultra 200V samples, it plans Qwen2.5 7B on the NPU. That hasn't run on a Surface yet, so build and read a deck there before you show it.

## Do and don't

Do:

- Run a demo live on the customer's own Surface model when you can.
- Point at the device line under each answer: it is measured on the PC, not a slide.
- Pitch the pair: the Ultra builds, Copilot+ PCs run.
- Keep Copilot in the story. Hybrid means device and cloud.
- Say "confirm on the SKU" for Copilot+ status and memory options.

Don't:

- Claim one Surface or chip beats another on speed. Show the measured line instead.
- Promise battery or cost savings you can't show on the customer's numbers.
- Say local AI replaces the cloud.
- Lead with Copilot+ for Surface Laptop Ultra (it is the Builder PC) or for Snapdragon X2 Plus Surfaces (lead with the NPU's TOPS).
- Present an industry draft as a decision.

## If something goes wrong

| What you see | What to do |
| --- | --- |
| The header doesn't say **Local AI ready** | Select **Get ready** on **Your Surface**, on Wi-Fi. |
| "The draft missed: ... Run it again." | Select **Run on this Surface** again. The model writes live, so each run differs a little, and the kit flags a draft that leaves out a key detail. |
| On Surface Laptop Ultra, an industry draft starts after a pause | That's expected. gpt-oss 20B thinks before it writes ("Thinking it through on this Surface"), for up to about 30 seconds; the retail list thinks longest. Fill the pause with the "Say this" line. |
| A demo is greyed | It says why and names the Surface that runs it. |
| A model loads slowly | Plug in, and close other AI apps. On Surface Laptop Ultra, Qwen3.8 27B takes about 2 minutes to load each time the kit opens. |
| "The photo reading missed: ..." or "The transcript missed: ..." | The model misread a key detail. Run it again once. If it misses again, run the card's typed workflow on **Industries** instead. |
| A voice note's first transcript takes several seconds | That's expected now and then: on the Ultra's GPU, the 54.8 s dictation took 1.4 to 7.4 s in our runs. Fill the pause with the card's **Say this** line. |
| The **Photo and voice** cards are greyed | Each card says why: the industry workflows don't run on this Surface, no memory is left beside the other models, or (the dictation) the kit plans Whisper small. It names the Surface Laptop Ultra that runs it. |
| The kit falls back to another model or chip, such as Qwen2.5-Coder 14B in place of Qwen3.8 27B | Close other AI apps, then close the kit and open it again. A model that couldn't start isn't tried again until the kit opens again. |
| "Windows protected your PC" | The zip wasn't unblocked. Select **More info** > **Run anyway**, or unblock the zip and extract it again. |

The full test plan for each Surface is in `TEST-PLAN.md`, and `README.md` explains how the kit plans its models.
