namespace SalesKit.Content;

internal sealed record Preset(string Title, string Text);

internal sealed record DemoSpec(
    DemoId Id, string Title, string Glyph, string OneLiner, string Say, string InputLabel, Preset[] Presets,
    string System, int MaxTokens, string[] MustContain, string WhereItRuns);

/// <summary>The four live demos. Sample data is fictional (Contoso, Fabrikam); nothing in the kit calls a cloud service.</summary>
internal static class Demos
{
    /// <summary>The longest input the demo and workflow boxes take. With the longest system prompt and answer it still fits the 4K-token
    /// window the kit gives a model at the least (the self-test checks it).</summary>
    internal const int MaxInputChars = 6000;

    internal const string RecapNotes =
        "Weekly account sync - Fabrikam renewal (internal only)\n" +
        "Attendees: Priya (account exec), Marcus (solution engineer), Jen (customer success)\n" +
        "- Fabrikam wants 400 Surface Laptop devices for the field team by March; budget approved in principle.\n" +
        "- Their CISO asked how local AI keeps client data on the device. Marcus to send the Windows ML and Intune overview.\n" +
        "- They asked for a volume quote. Priya to get partner pricing by Friday.\n" +
        "- Pilot: 25 devices for two weeks starting February 3. Jen owns the pilot plan.\n" +
        "- Risk: their IT team is short-staffed; propose Windows Autopilot to cut setup time.\n" +
        "- Next sync Tuesday.";

    internal const string NpuEmail =
        "Rewrite this email so it is friendly, clear and under 120 words:\n\n" +
        "hi team, the pilot devices are late again. vendor says next week. need everyone to stop asking me and check the tracker. " +
        "if your users are blocked tell Jen. thanks";

    internal static readonly DemoSpec[] All =
    [
        new(DemoId.Recap, "Private meeting recap", "\uE8BD",
            "Turn rough meeting notes into a recap and action items, on this PC.",
            "These notes are marked internal only, and they never leave the laptop. Point at the line under the answer: that is the model, the chip it ran on and its speed, measured live.",
            "Meeting notes", [new("Account sync notes", RecapNotes)],
            "You write meeting recaps for a sales team. Use only facts from the notes. Copy due dates exactly as the notes give them " +
            "(for example \"Friday\" or \"February 3\"); write TBD when the notes give none. Never invent dates, names or numbers. " +
            "Reply in exactly this shape, with no preamble:\n" +
            "Summary:\n- (three short bullets)\nAction items:\n- Owner - task - due date (or TBD)",
            260, ["Priya", "Marcus"], "The best chip on this PC (NPU, GPU or CPU)"),
        new(DemoId.Router, "Local or cloud?", "\uE8AB",
            "A simple policy decides where each AI request should run, and shows exactly what would leave the PC.",
            "IT writes this policy once. Private and everyday work stays on the device; big or up-to-the-minute work goes to the cloud, and only a redacted version leaves. Nothing is sent in this demo.",
            "Request",
            [
                new("Everyday", "Rewrite this note so it sounds friendlier: 'Send me the deck by 3.'"),
                new("Private", "Summarize these Fabrikam contract notes for account number FAB-448122 and flag any pricing risks: 400 Surface Laptops at $1,150 each; " +
                    "price held for 12 months; 5% volume discount only if 350 or more ship by June; 45-day payment terms."),
                new("Needs the web", "What did Microsoft announce for Surface this week?"),
                new("Big job", "Using our SharePoint sales files, forecast next year's Surface demand across all 40 regions."),
                new("Private + big", "Patient Jane Doe, MRN 00451234, phone 425-555-0142: draft a discharge summary, then compare it with the latest clinical guidelines."),
            ],
            "You are a helpful assistant on a work PC. Answer in at most four short sentences. Use only the details in the request; " +
            "if something you would need is missing, say so instead of guessing.",
            160, [], "Policy runs instantly; local answers use the everyday model"),
        new(DemoId.Npu, "Runs on the NPU", "\uE950",
            "Copilot+ PCs add an NPU, a processor built for AI. This demo runs a language model on it.",
            "Open Task Manager, Performance, NPU before you run it: the graph moves while the model writes. That is AI running on the device's own AI chip.",
            "Email to rewrite", [new("Rough email", NpuEmail)],
            "You rewrite emails. Return only the rewritten email, with a greeting and a sign-off.",
            220, ["Jen"], "The NPU"),
        new(DemoId.Code, "Local code generation", "\uE943",
            "A coding model writes working code on this laptop's NVIDIA RTX GPU, with nothing sent to the cloud.",
            "This is the Builder PC story: developers build and test AI on Surface Laptop Ultra with CUDA, then ship smaller models to the Copilot+ PCs in the fleet.",
            "What to build",
            [
                new("Python: top customers", "Write a Python function top_customers(csv_path, n=5) that reads a CSV with columns customer and revenue, totals revenue per customer and returns the top n as a list of (customer, total) tuples. Include a short usage example."),
                new("PowerShell: big files", "Write a PowerShell script that lists the 10 largest files under a folder given as a parameter, with sizes in MB, sorted largest first."),
                new("C#: email check", "Write a C# method IsValidEmail(string value) that uses a regular expression, plus three example calls with the expected result."),
            ],
            "You are a senior developer. Return one fenced code block with brief comments, then one sentence on how to run it. No other text.",
            450, ["```"], "An NVIDIA RTX GPU (CUDA)"),
    ];

    internal static DemoSpec Get(DemoId id) => All.First(d => d.Id == id);
}
