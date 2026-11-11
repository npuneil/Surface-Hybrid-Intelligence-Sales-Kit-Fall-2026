namespace SalesKit.Content;

/// <summary>An everyday job in one industry, run live on the Surface. Sections are labels the answer must use (they are in the system
/// prompt); facts are names, IDs and numbers from the sample that the answer must copy (they are in the preset). A footer is a line
/// the kit itself adds to every draft (such as a disclaimer), so it never depends on the model.</summary>
internal sealed record Workflow(
    string Id, string Industry, string Glyph, string Title, string Company, string Personas, string OneLiner, string Say,
    string InputLabel, Preset Preset, string System, int MaxTokens, string[] Sections, string[] Facts, string[] WhyLocal, string Builder,
    string? Footer = null);

/// <summary>Eight industry workflows. Every company, person and record is fictional; nothing in the kit calls a cloud service.
/// Each output is a draft for a professional to review, never a decision.</summary>
internal static partial class Industries
{
    /// <summary>Extra room for a reasoning model's hidden thinking, on top of a workflow's answer budget.</summary>
    internal const int ThinkingAllowance = 2048;

    private static string Prompt(string role, string rules, string shape) =>
        $"{role} Use only facts from the input; copy names, IDs, numbers and dates exactly, and write TBD when the input gives none. {rules} " +
        "Plain text only: no Markdown, no asterisks, no # headings, no tables. Reply in exactly this shape, with no preamble:\n" + shape;

    internal static readonly Workflow[] All =
    [
        new("fsi", "Financial services", "\uE825", "Client review brief", "Woodgrove Bank",
            "Financial advisors, private bankers, branch managers",
            "Turns an advisor's notes into a client review brief before the meeting.",
            "Client notes and account numbers are data a bank keeps on its own devices. The brief is written right here on the laptop, the notes stay on this PC, and the advisor reviews the brief before the meeting.",
            "Advisor notes",
            new("Okafor review prep",
                "Client review prep - Woodgrove Bank, Bellevue branch (internal)\n" +
                "Client: Daniel Okafor, 58, account ending 4417. Advisor: Grace Liu. Review meeting: Thursday 10:00.\n" +
                "- Plans to retire at 62; still helping his daughter with college costs (two years left).\n" +
                "- Portfolio is 70% equities; said the spring market drop kept him up at night.\n" +
                "- Sold his rental condo in August; about $180,000 is sitting in savings.\n" +
                "- Has not updated his beneficiaries since his divorce in 2023.\n" +
                "- Asked whether to pay off the mortgage early (balance about $96,000).\n" +
                "- Prefers email. His son-in-law Marcus Webb sometimes calls for him, but no authorization is on file."),
            Prompt("You prepare client review briefs for a bank's financial advisors.",
                "Do not give investment, tax or legal advice and do not recommend products; list topics for the advisor to raise. Never " +
                "suggest contacting anyone, or sharing account details with anyone, who has no authorization on file; list confirming that " +
                "with the client instead.",
                "Snapshot: (one sentence: the client's name, age and account ending, and why they are meeting)\n" +
                "Goals:\n- (one line each)\n" +
                "Concerns:\n- (one line each)\n" +
                "Follow-ups for the advisor:\n- (one line each)\n" +
                "Questions to ask the client:\n- (three questions)"),
            450, ["Snapshot", "Goals", "Concerns", "Follow", "Questions"], ["Okafor", "4417", "beneficiar"],
            ["Client names, balances and account numbers stay on the advisor's Surface.", "Works in a client's home or a branch with a weak connection."],
            "A bank's developers can build and test this brief on Surface Laptop Ultra, then run a small model for it on advisors' Copilot+ PCs."),

        new("health", "Healthcare", "\uE95E", "After-visit summary", "Lamna Healthcare",
            "Clinicians, nurses, care coordinators",
            "Drafts a plain-language after-visit summary from the visit note, for the clinician to review.",
            "Visit notes are health information. The draft is written on this Surface and the note stays on it. The clinician edits and approves the summary before the patient sees it.",
            "Visit note",
            new("Lopez follow-up visit",
                "Visit note - Lamna Healthcare, Riverside Family Clinic\n" +
                "Patient: Maria Lopez, 61. Visit: 2026-11-04, follow-up for blood pressure and type 2 diabetes. Clinician: Dr. Sam Patel.\n" +
                "- Blood pressure today 148/92 (last visit 152/95). Home readings mostly in the 140s over 90s.\n" +
                "- A1c 7.4, down from 7.9 in May.\n" +
                "- Plan: increase lisinopril from 10 mg to 20 mg once daily. Continue metformin 500 mg twice daily with meals.\n" +
                "- Blood test for kidney function and potassium in 2 weeks, after the dose change.\n" +
                "- Reports a dry cough some evenings; asked to tell us if it gets worse.\n" +
                "- Walk 30 minutes, 5 days a week; cut back on salty takeout.\n" +
                "- Follow-up visit in 3 months, or sooner if home blood pressure is over 160/100."),
            Prompt("You draft after-visit summaries for a clinic. A clinician reviews and edits every draft before the patient sees it.",
                "Write to the patient in plain words. Do not add advice, diagnoses or instructions that are not in the note.",
                "Summary: (two plain sentences about today's visit)\n" +
                "Medicines:\n- (name - dose - what changed)\n" +
                "Tests:\n- (test - when)\n" +
                "Your next steps:\n- (one line each)\n" +
                "Call us if:\n- (one line each)"),
            450, ["Summary", "Medicines", "Tests", "Next steps", "Call us"], ["lisinopril", "20 mg", "metformin"],
            ["The visit note stays on the clinician's device while the draft is written.", "Works between rooms and on home visits, with or without a network."],
            "A health system's developers can build and test the summary on Surface Laptop Ultra, then run a small model for it on clinicians' Copilot+ PCs."),

        new("retail", "Retail", "\uE7BF", "Store walk action list", "Tailwind Traders",
            "Store managers, district managers",
            "Turns a store walk into a prioritized action list for the shift.",
            "The manager walks the floor with a Surface and has an action list before the doors open. It works where the Wi-Fi is weak, and store issues stay inside the company.",
            "Store walk notes",
            new("Store 214 morning walk",
                "Store walk - Tailwind Traders Store 214 (Redmond), Tuesday 7:40 a.m. Manager: Aisha Khan. Doors open at 9:00.\n" +
                "- Aisle 7 endcap still shows last week's promo signs; the new fall signs are in the back room.\n" +
                "- Out of stock on the shelf: SKU 88213 (20 oz insulated bottle, blue); the system shows 36 on hand.\n" +
                "- A pallet is blocking the fire exit by receiving door 2. Partly moved; must be cleared before opening.\n" +
                "- Self-checkout lanes 5 and 6 down since Sunday; ticket INC-4471 is open with IT.\n" +
                "- Cooler 3 reads 44 F (should be 41 F or below); dairy moved to cooler 4 for now.\n" +
                "- Jordan called out sick; only 3 cashiers until noon.\n" +
                "- A customer asked for a price match on headphones; new staff are unsure of the policy."),
            Prompt("You turn a store manager's walk-through notes into an action list for the shift at Tailwind Traders.",
                "Turn each note into exactly one action (one line per note, no more) that starts with a verb (such as Clear, Replace, Restock, " +
                "Fix, Follow up, Brief, or Cover for a staffing gap), keeping its details (names, SKUs, ticket numbers, door, lane and cooler " +
                "numbers, temperatures) exactly as written. Add nothing the notes don't say: no extra tasks, calls, people, owners, products, " +
                "numbers, dates or suggestions. Put each action in exactly one section: Before opening for blocked exits, other safety issues " +
                "and anything that must be fixed before the doors open; Today for the rest of today's work, including food safety, staffing " +
                "and customer questions; This week for what can wait; Escalate for what a team outside the store must fix, such as an open " +
                "IT ticket.",
                "Before opening:\n- (action)\n" +
                "Today:\n- (action)\n" +
                "This week:\n- (action, or None)\n" +
                "Escalate:\n- (team - issue, with the ticket number if the notes give one)"),
            400, ["Before opening", "Today", "This week", "Escalate"], ["pallet", "88213", "INC-4471", "cooler"],
            ["Store issues and staffing notes stay inside the company.", "Works on the sales floor and in the back room, where Wi-Fi is often weak."],
            "A retailer's developers can build and test the action list on Surface Laptop Ultra, then run a small model for it on store managers' Copilot+ PCs."),

        new("manufacturing", "Manufacturing", "\uE90F", "Quality incident report", "Fabrikam",
            "Quality engineers, line supervisors, plant managers",
            "Turns night-shift notes about a defect into a structured incident report.",
            "Part numbers, lots and customer names stay on the plant's device. The engineer gets a structured report on the floor, with no connection needed.",
            "Shift notes",
            new("Line 2 burr defect",
                "Shift notes - Fabrikam Plant 3, Line 2 (bracket stamping), night shift 2026-11-03. Reporter: Luis Ortega.\n" +
                "- 02:15: operator found burrs on brackets, part FB-2207, during the hourly check.\n" +
                "- Lot L-5531 affected: about 1,200 parts stamped since 23:40; 400 already packed for Contoso Motors.\n" +
                "- Die 14 has run 182,000 hits; sharpening is due at 180,000.\n" +
                "- Line stopped at 02:30; parts from 23:40 onward are on hold in cage B.\n" +
                "- Second check at 03:10 found the same burr on 6 of 20 sampled parts.\n" +
                "- Maintenance swapped in spare die 14B; the first 50 parts after restart passed.\n" +
                "- Needed: a customer notification decision by 08:00, a sort of the held parts, and a root-cause review with tooling."),
            Prompt("You write quality incident reports for Fabrikam's plants from shift notes.",
                "Keep times, part, lot and die numbers, and counts exactly as written. Give the likely cause only as something to verify.",
                "Problem: (one sentence: what, where, when)\n" +
                "Scope:\n- (parts, lots and customers affected)\n" +
                "Containment done:\n- (one line each, with times)\n" +
                "Open actions:\n- (owner or TBD - action - due time or TBD)\n" +
                "Cause to verify: (one sentence, naming the die or machine involved)"),
            450, ["Problem", "Scope", "Containment", "Open actions", "Cause to verify"], ["FB-2207", "L-5531", "Die 14"],
            ["Process details, part numbers and customer names stay on the plant's devices.", "Works on the plant floor, including networks with no internet access."],
            "A manufacturer's developers can build and test the report on Surface Laptop Ultra, then run a small model for it on engineers' Copilot+ PCs."),

        new("energy", "Energy and utilities", "\uE945", "Substation inspection report", "City Power & Light",
            "Field technicians, crew leads, operations supervisors",
            "Turns a technician's notes at a substation into an inspection report and work orders.",
            "Substations are often out of coverage, and details about grid equipment are sensitive. The technician gets the report and work orders on site, and the notes stay on the device.",
            "Inspection notes",
            new("Eastgate substation",
                "Inspection notes - City Power & Light, Eastgate substation, 2026-11-05 09:20. Technician: Priya Nair.\n" +
                "- Transformer T2: oil level low on the sight glass; small oil stain under the radiator valve. Top-oil temperature 71 C at 60% load.\n" +
                "- Transformer T1: normal.\n" +
                "- Breaker D-3: counter at 9,812 operations; last service record is from 2023. Slow close heard on test.\n" +
                "- Fence: gap of about 8 inches under the north gate; animal tracks inside.\n" +
                "- Battery bank: one cell at 2.02 V, the others 2.18 to 2.21 V.\n" +
                "- Rain is expected Thursday; the T2 valve should be checked before then.\n" +
                "- Photos 114 to 121 taken on the tablet."),
            Prompt("You write substation inspection reports for City Power & Light from a field technician's notes.",
                "Rate each finding high, medium or low. Do not invent readings or equipment.",
                "Status: (one sentence on the substation overall)\n" +
                "Safety:\n- (hazards to people or equipment, or None noted)\n" +
                "Findings:\n- (equipment - finding - high, medium or low)\n" +
                "Work orders to open:\n- (one line each)\n" +
                "Do first:\n- (anything due before the next deadline or weather in the notes)"),
            450, ["Status", "Safety", "Findings", "Work orders", "Do first"], ["T2", "D-3", "Thursday"],
            ["Details about grid equipment stay on the utility's device.", "Works at remote sites with no cellular signal."],
            "A utility's developers can build and test the report on Surface Laptop Ultra, then run a small model for it on field crews' Copilot+ PCs."),

        new("public", "Public sector", "\uE716", "Caseworker visit note", "Contoso County",
            "Caseworkers, social workers, benefits staff",
            "Turns home-visit notes into a case note and a document checklist.",
            "Residents' details stay on the county's Surface. The model only organizes the notes; it makes no eligibility decisions, and the caseworker signs off.",
            "Visit notes",
            new("Silva household visit",
                "Home visit - Contoso County Human Services, case 2026-11873. Caseworker: Tom Reyes. Visit: 2026-11-04, 14:00.\n" +
                "- Household: Ana Silva and two children (ages 6 and 9). Moving; the new lease starts December 1.\n" +
                "- Ana started a part-time job at a grocery store on October 20, about 24 hours a week.\n" +
                "- Missing documents: signed lease, last two pay stubs, and a W-9 from the landlord for the rental assistance payment.\n" +
                "- Her daughter needs after-school care on Tuesdays and Thursdays.\n" +
                "- Ana asked about help with the December utility deposit.\n" +
                "- She prefers text messages, in Portuguese or English.\n" +
                "- Next contact: phone check-in in one week."),
            Prompt("You write case notes for Contoso County Human Services caseworkers from home-visit notes.",
                "Do not decide or suggest eligibility for any program; the caseworker decides. Use neutral, respectful language.",
                "Case summary: (the case number, then two sentences)\n" +
                "Household changes:\n- (one line each)\n" +
                "Documents needed:\n- (one line each)\n" +
                "Referrals to consider:\n- (one line each)\n" +
                "Next contact: (when and how, as given)"),
            400, ["Case summary", "Household", "Documents needed", "Referrals", "Next contact"], ["2026-11873", "W-9", "lease"],
            ["Residents' case details stay on the county's device.", "Works on home visits, with no connection needed."],
            "A government's developers can build and test the case note on Surface Laptop Ultra, then run a small model for it on caseworkers' Copilot+ PCs."),

        new("legal", "Legal", "\uE8A5", "Contract redline review", "Proseware",
            "In-house counsel, contract managers, procurement",
            "Compares a supplier's redlines with the company's playbook and flags what needs counsel.",
            "Draft terms are confidential until signing. The comparison runs on the laptop, so the redlines stay on it, and it's a first pass for counsel, not legal advice.",
            "Redlines and playbook",
            new("Contoso MSA draft v3",
                "Redline review - Proseware master services agreement with Contoso Ltd. (draft v3, received 2026-11-02). Reviewer: Elena Fischer.\n" +
                "Playbook: liability cap of at least 12 months of fees; payment terms net 45; governing law Washington; " +
                "termination for convenience on 60 days' notice or less; price increases capped at 3% a year with 90 days' notice.\n" +
                "Supplier changes in v3:\n" +
                "- 9.3 Limitation of liability: cap reduced to 6 months of fees.\n" +
                "- 4.2 Payment: net 30.\n" +
                "- 11.4 Governing law: Delaware.\n" +
                "- 12.1 Termination for convenience: 90 days' notice.\n" +
                "- 7.1 Pricing: annual increase of up to 5% with 30 days' notice.\n" +
                "- 14.2 Notices: email now counts as written notice."),
            Prompt("You compare a supplier's contract changes with a company's contract playbook for its legal team.",
                "Go through the supplier's changes in order, one line each, and quote clause numbers exactly. After each change, give the " +
                "playbook's position on that topic, or write Not covered when the playbook doesn't name the topic. Do not say whether to " +
                "accept a change; flag it for counsel. Put questions only under Questions for counsel at the end, never in the change lines.",
                "Changes against the playbook:\n- (clause number and title): (what changed). Playbook: (the playbook position, or Not covered)\n" +
                "Questions for counsel:\n- (two or three questions)"),
            450, ["Changes", "Questions for counsel"], ["9.3", "11.4", "7.1", "Washington"],
            ["Draft contract terms stay on the lawyer's laptop.", "Works on a plane or in a client's office, with no network."],
            "A legal team's developers can build and test the review on Surface Laptop Ultra, then run a small model for it on counsel's Copilot+ PCs.",
            Footer: "Note: This is a first-pass comparison, not legal advice."),

        new("education", "Education", "\uE7BE", "Rubric feedback draft", "Contoso High School",
            "Teachers, instructional coaches",
            "Drafts feedback against the teacher's rubric, with no grade.",
            "Student work stays on the school's device. The model drafts feedback against the teacher's rubric; the teacher edits it and gives the grade.",
            "Rubric and student work",
            new("Grade 9 ramp lab",
                "Rubric - Grade 9 physics lab report, Contoso High School. Teacher: Mr. David Kim.\n" +
                "1. Hypothesis is testable and clear.\n" +
                "2. Method lists the variables and could be repeated.\n" +
                "3. Data table has units and at least 3 trials.\n" +
                "4. Conclusion uses the data and names a source of error.\n\n" +
                "Student lab report (student S-30412):\n" +
                "Hypothesis: A heavier ball will roll farther down the ramp.\n" +
                "Method: We rolled a tennis ball and a golf ball down a ramp at 30 degrees and measured how far they went on the floor. We kept the ramp the same.\n" +
                "Data: Tennis ball 112, 118, 109. Golf ball 131, 127, 135.\n" +
                "Conclusion: The golf ball went farther so heavier balls roll farther. One error was the floor was bumpy and the ball hit a chair once, which moved it 12 cm."),
            Prompt("You draft rubric-based feedback on student work for a teacher to edit.",
                "Do not give a grade, score or points; the teacher grades. Be specific and encouraging. Judge each rubric line only by what " +
                "the student wrote (a number with no unit written after it has no unit), and quote the student's words as evidence.",
                "Strengths:\n- (two lines, each quoting the student's work)\n" +
                "Rubric:\n" +
                "1. Hypothesis - met, partly met or not yet - (one sentence why, with a short quote)\n" +
                "2. Method - met, partly met or not yet - (one sentence why, with a short quote)\n" +
                "3. Data table - met, partly met or not yet - (one sentence why: say whether units are written after the numbers, and how many trials each ball has)\n" +
                "4. Conclusion - met, partly met or not yet - (one sentence why, with a short quote)\n" +
                "Next step:\n- (one sentence for the student)"),
            450, ["Strengths", "Rubric", "Next step"], ["unit", "golf"],
            ["Student work stays on the school's device.", "Works in classrooms with busy or filtered networks."],
            "A school system's developers can build and test the feedback on Surface Laptop Ultra, then run a small model for it on teachers' Copilot+ PCs."),
    ];

    internal static Workflow? Find(string? id) => All.FirstOrDefault(w => string.Equals(w.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>The answer without Markdown emphasis, headings or code ticks, which models add even when asked not to. Typographic
    /// hyphens and spaces become plain ones (gpt-oss writes "FB‑2207" with a non-breaking hyphen and "20 mg" with a narrow space),
    /// so IDs and doses read, copy and match exactly as in the notes.</summary>
    internal static string Clean(string text)
    {
        string t = text.Replace("**", "", StringComparison.Ordinal).Replace("__", "", StringComparison.Ordinal).Replace("`", "", StringComparison.Ordinal);
        t = UnicodeHyphen().Replace(t, "-");
        t = UnicodeSpace().Replace(t, " ");
        t = Heading().Replace(t, "");
        t = StarBullet().Replace(t, "$1- ");
        return t.Trim();
    }

    /// <summary>Whether the text uses a term: case-insensitive and at the start of a word, so "unit" finds "unit labels" and
    /// "units" but not "opportunity", and "lease" does not match "please".</summary>
    internal static bool Mentions(string text, string term) =>
        Regex.IsMatch(text, @"(?<!\w)" + Regex.Escape(term), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Sections and facts the answer leaves out.</summary>
    internal static string[] Missing(Workflow w, string answer)
    {
        string plain = Clean(answer);
        return w.Sections.Concat(w.Facts).Where(m => !Mentions(plain, m)).ToArray();
    }

    /// <summary>The draft with the workflow's footer as its last line, added once.</summary>
    internal static string WithFooter(Workflow w, string draft) =>
        w.Footer is not { Length: > 0 } footer || draft.Length == 0 || draft.Contains(footer, StringComparison.OrdinalIgnoreCase)
            ? draft
            : draft.TrimEnd() + "\n\n" + footer;

    internal static IEnumerable<(string Where, string Text)> AllText() =>
        All.SelectMany(w => new[]
        {
            ($"industry {w.Id} title", w.Title), ($"industry {w.Id} one-liner", w.OneLiner), ($"industry {w.Id} say", w.Say),
            ($"industry {w.Id} personas", w.Personas), ($"industry {w.Id} builder", w.Builder), ($"industry {w.Id} preset", w.Preset.Text),
            ($"industry {w.Id} system", w.System),
        }.Concat(w.WhyLocal.Select(line => ($"industry {w.Id} why local", line)))
         .Concat(w.Footer is { Length: > 0 } footer ? [($"industry {w.Id} footer", footer)] : Array.Empty<(string, string)>()));

    [GeneratedRegex("[\u2010\u2011\u2012\u2212]")]
    private static partial Regex UnicodeHyphen();

    [GeneratedRegex("[\u00A0\u2007\u2009\u200A\u202F]")]
    private static partial Regex UnicodeSpace();

    [GeneratedRegex(@"(?m)^[ \t]{0,3}#{1,6}[ \t]*")]
    private static partial Regex Heading();

    [GeneratedRegex(@"(?m)^([ \t]*)\*[ \t]+")]
    private static partial Regex StarBullet();
}
