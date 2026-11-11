namespace SalesKit.Content;

/// <summary>
/// The condensed talk track (100-200 level). Every claim cites a public source by id or is something the kit measures on
/// the PC in front of the customer. Sources were read on <see cref="CheckedOn"/>; check them again before a big meeting.
/// </summary>
internal static class Pitch
{
    internal const string CheckedOn = "5 November 2026";
    internal const string Tagline = "Hybrid Intelligence";

    internal sealed record Source(string Id, string Title, string Url, string Supports);
    internal sealed record Beat(string Title, string Say, string[] Sources);
    internal sealed record TierRow(string Tier, string Surface, string WhoBuysIt, string Show, string Say, string[] Sources);
    internal sealed record Step(string Title, string Detail, string[] Sources);
    internal sealed record Term(string Word, string Plain, string[] Sources);
    internal sealed record Objection(string Question, string Answer, string[] Sources);

    internal const string OneLiner =
        "Hybrid Intelligence means running each AI job in the right place. Private and everyday work runs on the Surface; big or up-to-the-minute work goes to the cloud. Microsoft gives customers both, on one stack their IT already runs.";

    internal static readonly Beat[] Beats =
    [
        new("Private by default",
            "Local models keep sensitive data on the device and keep working offline. The recap demo is marked internal only, and it never left the PC.",
            ["S7", "S8"]),
        new("Spend cloud on what needs it",
            "Every answer the PC gives is one the cloud doesn't have to. Customers keep the cloud for the big jobs and run the everyday ones locally.",
            ["S4", "S8", "S15"]),
        new("One Microsoft stack",
            "Windows, Intune, Purview, Microsoft 365 Copilot and Azure: the tools IT already runs manage AI on every Surface, from the device to the cloud.",
            ["S11", "S12", "S13", "S14"]),
    ];

    internal static readonly TierRow[] TierRows =
    [
        new("Every Surface", "Any Surface on Windows 11", "Every employee",
            "Meeting recap, Local or cloud?",
            "Copilot in the cloud, plus a small private model on the device for everyday drafting.", ["S7", "S12"]),
        new("Copilot+ PC", "Surface Pro and Surface Laptop with Snapdragon X or Intel Core Ultra (16 GB or more)", "Knowledge workers who use AI all day",
            "Runs on the NPU (with Task Manager open on the NPU graph)",
            "An NPU over 40 TOPS runs AI on the device. Some models are Copilot+ PCs only with 16 GB or more, so confirm on the SKU.", ["S5", "S6"]),
        new("Builder PC", "Surface Laptop Ultra (NVIDIA RTX Spark)", "Developers, data scientists and AI teams",
            "Local code generation",
            "An NVIDIA RTX GPU with CUDA and up to 128 GB of unified memory: build and test bigger models on the laptop.", ["S1", "S3", "S4"]),
    ];

    internal static readonly Step[] FleetSteps =
    [
        new("Build on the Ultra", "Developers try open models on the RTX GPU with Foundry Local and CUDA, on the customer's own data, offline.", ["S3", "S7"]),
        new("Shrink to fit", "They convert and quantize the chosen model (for example to INT4) so it fits the NPU or GPU of a Copilot+ PC.", ["S16"]),
        new("Deploy with Intune", "IT ships the app and model like any Windows app. Windows ML installs and updates the NPU and GPU providers.", ["S8", "S11"]),
        new("Run local, escalate on purpose", "Every PC handles the everyday work. A policy sends only the big, redacted jobs to Azure in Microsoft Foundry.", ["S14", "S15"]),
    ];

    internal static readonly string[] DemoFlow =
    [
        "Your Surface (30 s): \"The kit just read this PC: its CPU, GPU, NPU and memory, and which AI tiers it can show.\"",
        "Meeting recap (45 s): run it, then point at the line under the answer: \"That ran here. Nothing went to the cloud.\"",
        "Local or cloud? (45 s): click Everyday, Needs the web, then Private + big. \"Sensitive data stays local; the cloud gets only what it needs.\"",
        "Industry workflow (60 s): on Industries, pick the customer's industry and run the sample. For retail, manufacturing, healthcare or energy, run its photo or voice version under Photo and voice where this Surface opens it. \"Their kind of notes, a draft for their people to review, and none of it left the PC.\"",
        "Your tier demo (60 s): Runs on the NPU on a Copilot+ PC, or Local code generation on a Surface Laptop Ultra. On the Ultra, open Memory tiers to match the memory size to the models.",
        "Close (30 s): \"Every Surface does hybrid AI. Copilot+ PCs run AI on the NPU. Surface Laptop Ultra builds the models: pick its memory for the biggest model the team needs. One Microsoft stack manages it all.\"",
    ];

    internal static readonly Term[] Glossary =
    [
        new("CPU", "The general-purpose processor. Every PC has one, and it can run small models.", []),
        new("GPU", "The graphics processor. Its thousands of small cores are good at the math AI uses. The Ultra has an NVIDIA RTX GPU.", ["S1"]),
        new("NPU", "Neural processing unit: a processor built for AI. Copilot+ PCs have one rated over 40 TOPS.", ["S6"]),
        new("TOPS", "Trillions of operations per second: the headline measure of what an NPU can do.", ["S6"]),
        new("Unified memory", "One pool of memory shared by the CPU and GPU, so bigger models fit. The GPU can use a large share of it, not all of it.", ["S2"]),
        new("SLM", "Small language model: a few billion parameters, small enough to run on a PC. Phi-4-mini has 3.8 billion.", []),
        new("Parameters", "The numbers a model learned in training. More usually means more capable, and more memory.", []),
        new("Token", "A piece of a word. Models read and write tokens, cloud AI is usually billed per token, and tokens per second is how fast a model writes.", []),
        new("Foundry Local", "Microsoft's runtime for local models. It picks the NPU, GPU or CPU and uses the same request format as cloud models.", ["S7"]),
        new("Windows ML", "The AI runtime built into Windows. Windows installs and updates the NPU, GPU and CPU providers it needs.", ["S8"]),
        new("CUDA", "NVIDIA's platform for GPU computing, which many AI tools are built on. It runs natively on the Ultra; NVIDIA publishes no macOS installer.", ["S3", "S10"]),
        new("Copilot+ PC", "A Windows 11 PC with an NPU over 40 TOPS that unlocks extra on-device AI features. Some Surface models qualify only with 16 GB or more.", ["S5", "S6"]),
        new("Builder PC", "A new class of Windows PC with powerful silicon and unified memory for demanding local AI work. Surface Laptop Ultra is one.", ["S4"]),
        new("GPU memory split", "How much of Surface Laptop Ultra's unified memory the GPU gets. Set it in the NVIDIA app; Windows keeps at least 16 GB, and a change takes effect after a restart.", ["S17", "S19"]),
    ];

    internal static readonly Objection[] Objections =
    [
        new("\"We already pay for Microsoft 365 Copilot. Why local AI?\"",
            "Keep Copilot: it works in Word, Outlook and Teams on the company's own data. Local AI adds private, offline work on the device. Hybrid is both, not either.",
            ["S12", "S8"]),
        new("\"Isn't the cloud simpler?\"",
            "For big jobs, yes, and the cloud stays in the story. For everyday, repeated jobs, each answer the PC gives is one the cloud doesn't bill. Show the router.",
            ["S8", "S15"]),
        new("\"Why not a MacBook Pro for our AI developers?\"",
            "Be fair: it also goes to 128 GB of unified memory. The difference is the stack: CUDA runs natively on the Ultra, and the Ultra runs the same Windows, Windows ML and Intune as the fleet the models ship to.",
            ["S9", "S3", "S10", "S8"]),
        new("\"Is Surface Laptop Ultra a Copilot+ PC?\"",
            "Microsoft's product page says yes, but lead with Builder PC: that is what it was built for. Confirm details on the exact SKU.",
            ["S2", "S4"]),
        new("\"How do models get to thousands of PCs?\"",
            "The same way apps do: package with Intune and assign to groups. Windows ML installs and updates the NPU and GPU providers on each PC.",
            ["S11", "S8"]),
        new("\"Is local AI governed?\"",
            "It runs on a managed Windows PC under the same Intune policies, and Purview data loss prevention also governs what Copilot can process in the cloud.",
            ["S11", "S13"]),
        new("\"How much of the memory can the GPU use?\"",
            "Up to 8 GB on 24 GB, 16 GB on 32 GB, 32 GB on 48 GB, 48 GB on 64 GB and 96 GB on 128 GB. Windows always keeps at least 16 GB. " +
            "Set it in the NVIDIA app under System > Advanced, then restart. Memory tiers shows what each split runs.",
            ["S17", "S18", "S19"]),
        new("\"What about Intel and Snapdragon Surfaces?\"",
            "Yes, they run local AI on the NPU. Snapdragon X2 Surfaces have an NPU rated up to 80 TOPS, and Intel Core Ultra (Series 3) Surfaces up to 47 or 50 TOPS, by chip. " +
            "With 16 GB or more, the kit runs Phi-4 mini on Intel NPUs, shared by the industry workflows, and Phi-3.5 mini on Snapdragon NPUs, with the workflows on " +
            "Phi-4 mini on the GPU from 24 GB. Some Surfaces are Copilot+ PCs only with 16 GB or more, so confirm on the SKU.",
            ["S20", "S21", "S22", "S23", "S5"]),
        new("\"Which industries does the kit show?\"",
            "Eight, one everyday job each: financial services, healthcare, retail, manufacturing, energy and utilities, public sector, legal and education. " +
            "They run live on the Surface with fictional data, and each answer is a draft for a professional to review.",
            ["S7"]),
        new("\"Can the Ultra run a model like gpt-oss-20b?\"",
            "Yes. Microsoft brought a GPU-optimized gpt-oss-20b to Windows in Foundry Local, and the kit loads it next to the code and drafting models " +
            "from 64 GB with the NVIDIA app maximum, or at 128 GB by default. Memory tiers shows every size.",
            ["S24", "S17"]),
        new("\"How big a coding model can the Ultra run?\"",
            "Qwen3.8 27B, which Microsoft optimized in Foundry Local for NVIDIA GPUs. The kit runs it with CUDA next to the industry and drafting models " +
            "from 64 GB with the NVIDIA app maximum, or at 128 GB by default, and Qwen2.5-Coder 14B from 32 GB. Memory tiers shows every size.",
            ["S25", "S17"]),
    ];

    internal static readonly string[] Dos =
    [
        "Run a demo live on the customer's own Surface model when you can.",
        "Point at the device line under each answer: it is measured on the PC, not a slide.",
        "Pitch the pair: the Ultra builds, Copilot+ PCs run.",
        "Keep Copilot in the story. Hybrid means device and cloud.",
        "Say \"confirm on the SKU\" for Copilot+ status and memory options.",
        "On Surface Laptop Ultra, use Memory tiers to match the memory size to the models the customer wants to run.",
    ];

    internal static readonly string[] Donts =
    [
        "Don't claim one Surface or chip beats another on speed; show the measured line instead.",
        "Don't promise battery or cost savings you can't show on the customer's numbers.",
        "Don't say local AI replaces the cloud.",
        "Don't lead with Copilot+ for Surface Laptop Ultra (it is the Builder PC) or Snapdragon X2 Plus Surfaces (lead with the NPU's TOPS).",
        "Don't quote TOPS for a specific SKU without its spec sheet.",
        "Don't present an industry draft as a decision: a professional reviews it.",
    ];

    internal static readonly Source[] Sources =
    [
        new("S1", "Surface Laptop Ultra tech specs (Microsoft Learn)", "https://learn.microsoft.com/en-us/surface/tech-specs/surface-laptop-ultra-1stedition",
            "NVIDIA RTX Spark N1X with up to a 6144-core Blackwell RTX GPU; 24, 32, 48, 64 or 128 GB LPDDR5x unified memory; Windows 11 Pro."),
        new("S2", "Surface Laptop Ultra product page (Microsoft)", "https://www.microsoft.com/en-us/surface/devices/surface-laptop-ultra",
            "128 GB is shared by CPU and GPU; the GPU-addressable amount is less than the total. FAQ: \"Is Surface Laptop Ultra a Copilot+ PC? Yes.\""),
        new("S3", "NVIDIA RTX Spark (NVIDIA)", "https://www.nvidia.com/en-us/products/rtx-spark/",
            "\"NVIDIA CUDA ... runs natively on RTX Spark.\" Up to 128 GB LPDDR5X; Windows 11."),
        new("S4", "Building Windows for hybrid intelligence (Windows Experience Blog, 7 Oct 2026)", "https://blogs.windows.com/windowsexperience/2026/10/07/building-windows-for-hybrid-intelligence/",
            "Introduces Builder PCs (powerful silicon, unified memory, demanding local workloads); customers \"want to make every AI token count\"."),
        new("S5", "Copilot+ PCs and Windows 11 PCs from Surface (Microsoft Support)", "https://support.microsoft.com/en-us/surface/drivers-firmware/learn-more-about-copilot-pcs-and-windows-11-pcs-from-surface",
            "Lists Surface Copilot+ PCs; Surface Pro 12-inch and Surface Laptop 13-inch are Copilot+ PCs only with 16GB memory or greater."),
        new("S6", "Copilot+ PCs developer guide: NPU devices (Microsoft Learn)", "https://learn.microsoft.com/en-us/windows/ai/npu-devices/",
            "Copilot+ PCs include an NPU that can perform more than 40 trillion operations per second (TOPS)."),
        new("S7", "What is Foundry Local? (Microsoft Learn)", "https://learn.microsoft.com/en-us/azure/foundry-local/what-is-foundry-local",
            "Runs models on device, selects a GPU, NPU or CPU execution provider, and supports OpenAI request and response formats."),
        new("S8", "Windows ML overview (Microsoft Learn)", "https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/overview",
            "Built-in Windows inferencing runtime; execution providers installed and updated by Windows; \"keeping data private, eliminating cloud costs, and working without an internet connection.\""),
        new("S9", "MacBook Pro with M5 Pro or M5 Max tech specs (Apple Support)", "https://support.apple.com/en-us/126319",
            "Configurable to 128GB unified memory (M5 Max); macOS."),
        new("S10", "CUDA installation guide for Microsoft Windows (NVIDIA)", "https://docs.nvidia.com/cuda/cuda-installation-guide-microsoft-windows/index.html",
            "CUDA needs a CUDA-capable NVIDIA GPU; NVIDIA publishes CUDA toolkit installers for Windows and Linux, not macOS."),
        new("S11", "Win32 app management in Microsoft Intune (Microsoft Learn)", "https://learn.microsoft.com/en-us/intune/app-management/deployment/win32",
            "Package Windows apps for Intune and assign them to Microsoft Entra ID groups."),
        new("S12", "Microsoft 365 Copilot (Microsoft)", "https://www.microsoft.com/en-us/copilot",
            "Copilot works inside Word, Excel, PowerPoint, Outlook and Teams, grounded in the company's work context."),
        new("S13", "Purview data loss prevention for Microsoft 365 Copilot (Microsoft Learn)", "https://learn.microsoft.com/en-us/purview/dlp-microsoft365-copilot-location-learn-about",
            "DLP policies can stop Copilot from processing sensitive information in prompts."),
        new("S14", "Microsoft Foundry (Azure)", "https://azure.microsoft.com/en-us/products/ai-foundry",
            "Microsoft's AI platform for models, agents and tools in Azure, including Azure OpenAI and Foundry Local."),
        new("S15", "Pre-order our most powerful Surface devices ever (Surface blog, 7 Oct 2026)", "https://blogs.windows.com/devices/2026/10/07/pre-order-our-most-powerful-surface-devices-ever/",
            "\"When experimentation happens locally, teams can ... reduce cloud dependency, and reserve cloud resources for the workloads that truly need them.\""),
        new("S16", "Convert a model with Foundry Toolkit for VS Code (Visual Studio Code docs)", "https://code.visualstudio.com/docs/intelligentapps/modelconversion",
            "Converts models to ONNX and quantizes them (for example INT4 or INT8) for NPU, GPU or CPU targets."),
        new("S17", "NVIDIA RTX Spark N1X in test, AI page (ComputerBase, 15 Oct 2026, German)", "https://www.computerbase.de/artikel/notebooks/nvidia-rtx-spark-n1x-test.99679/seite-3",
            "NVIDIA app GPU memory by installed memory, default (range): 24 GB 8 (4-8), 32 GB 14 (4-16), 48 GB 22 (4-32), 64 GB 30 (4-48), 128 GB 62 (4-96); at least 16 GB stays system memory; a change needs a restart."),
        new("S18", "NVIDIA app release highlights (NVIDIA)", "https://www.nvidia.com/en-us/software/nvidia-app/release-highlights/",
            "NVIDIA app 11.0.9 adds support for RTX Spark, including manual GPU memory allocation."),
        new("S19", "Qwen3.8-27B on a Lenovo laptop: run it on RTX Spark, watch it in Azure Monitor (Microsoft Community Hub, 26 Oct 2026)",
            "https://techcommunity.microsoft.com/blog/appsonazureblog/qwen3-8-27b-on-a-lenovo-laptop-run-it-on-rtx-spark-watch-it-in-azure-monitor/4567828",
            "In the NVIDIA app, System > Advanced, Dedicated GPU Memory (GB) sets the GPU's share of memory; the change takes effect after a restart."),
        new("S20", "Surface Laptop 13.8-inch and 15-inch, 8th Edition, with Snapdragon tech specs (Microsoft Learn)",
            "https://learn.microsoft.com/en-us/surface/tech-specs/surface-laptop-138inch-15inch-8thedition-snapdragon",
            "Snapdragon X2 Plus or X2 Elite with an NPU rated up to 80 TOPS; 16, 32 or 64 GB of memory."),
        new("S21", "Surface Laptop 13-inch, 2nd Edition, with Snapdragon tech specs (Microsoft Learn)",
            "https://learn.microsoft.com/en-us/surface/tech-specs/surface-laptop-13inch-2ndedition-snapdragon",
            "Snapdragon X2 Plus (6-core) with an NPU rated up to 80 TOPS; 16 or 24 GB of memory."),
        new("S22", "Surface Laptop 13-inch, 1st Edition, with Intel tech specs (Microsoft Learn)",
            "https://learn.microsoft.com/en-us/surface/tech-specs/surface-laptop-13inch-1stedition-intel",
            "Intel Core Ultra 5 325 with an NPU rated up to 47 TOPS; 8, 16 or 24 GB of memory; a Copilot+ PC only with 16 GB or more."),
        new("S23", "Surface Laptop 13.8-inch and 15-inch, 8th Edition, with Intel tech specs (Microsoft Learn)",
            "https://learn.microsoft.com/en-us/surface/tech-specs/surface-laptop-138inch-15inch-8thedition-intel",
            "Intel Core Ultra 5 335 (NPU up to 47 TOPS), Core Ultra 7 366H or Core Ultra X7 368H (NPU up to 50 TOPS); 16, 32 or 64 GB of memory."),
        new("S24", "Available today: gpt-oss-20B model on Windows with GPU acceleration (Windows Developer Blog, 5 Aug 2025)",
            "https://blogs.windows.com/windowsdeveloper/2025/08/05/available-today-gpt-oss-20b-model-on-windows-with-gpu-acceleration-further-pushing-the-boundaries-on-the-edge/",
            "Brings GPU-optimized gpt-oss-20B model variants to Windows devices; try it in Foundry Local or AI Toolkit."),
        new("S25", "Bring Agentic Coding On-Device with Foundry Local (Microsoft Foundry Blog, 5 Nov 2026)",
            "https://devblogs.microsoft.com/foundry/foundry-local-agentic-coding-qwen3-8-27b/",
            "Foundry Local \"optimizes the full Qwen3.8-27B inference pipeline on Nvidia GPUs\", with CUDA graph fusions tuned for the SM121 architecture; about 18 GB at 4 bits; Macs and AMD GPUs are planned next."),
    ];

    /// <summary>Phrases the kit must never say: unsupported comparisons, unverified numbers and absolute claims.</summary>
    internal static readonly string[] Banned =
    [
        "faster than", "slower than", "outperform", "120 TOPS", "Pluton", "no other company", "guarantee", "only company",
        "best in class", "unmatched", "battery life of", "saves you $",
    ];

    /// <summary>Every customer-facing string in the kit, for the self-test's claim checks.</summary>
    internal static IEnumerable<(string Where, string Text)> AllText()
    {
        yield return ("one-liner", OneLiner);
        foreach (var b in Beats) yield return ($"beat {b.Title}", b.Title + " " + b.Say);
        foreach (var t in TierRows) yield return ($"tier {t.Tier}", string.Join(" ", t.Surface, t.WhoBuysIt, t.Show, t.Say));
        foreach (var s in FleetSteps) yield return ($"step {s.Title}", s.Title + " " + s.Detail);
        foreach (var d in DemoFlow) yield return ("demo flow", d);
        foreach (var g in Glossary) yield return ($"term {g.Word}", g.Plain);
        foreach (var o in Objections) yield return ($"objection {o.Question}", o.Question + " " + o.Answer);
        foreach (var d in Dos) yield return ("do", d);
        foreach (var d in Demos.All) yield return ($"demo {d.Id}", string.Join(" ", d.Title, d.OneLiner, d.Say, d.WhereItRuns));
        foreach (var item in Industries.AllText()) yield return item;
        foreach (var item in MediaWorkflows.AllText()) yield return item;
        foreach (var item in MemoryTiers.AllText()) yield return item;
    }

    internal static IEnumerable<(string Where, string[] Ids)> Citations()
    {
        foreach (var b in Beats) yield return ($"beat {b.Title}", b.Sources);
        foreach (var t in TierRows) yield return ($"tier {t.Tier}", t.Sources);
        foreach (var s in FleetSteps) yield return ($"step {s.Title}", s.Sources);
        foreach (var g in Glossary) yield return ($"term {g.Word}", g.Sources);
        foreach (var o in Objections) yield return ($"objection {o.Question}", o.Sources);
        foreach (var c in MemoryTiers.Citations()) yield return c;
    }

    internal static Source? Find(string id) => Sources.FirstOrDefault(s => s.Id == id);
}
