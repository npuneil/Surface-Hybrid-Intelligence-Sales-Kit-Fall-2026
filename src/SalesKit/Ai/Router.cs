namespace SalesKit.Ai;

internal enum Route { Local, Cloud, Hybrid }

internal sealed record RouteDecision(Route Route, string Headline, IReadOnlyList<string> Reasons, string CloudPayload, int Redactions)
{
    internal string Label => Route switch
    {
        Route.Local => "Stays on this PC",
        Route.Cloud => "Goes to the cloud",
        _ => "Hybrid: local first, then the cloud",
    };
}

/// <summary>
/// A transparent, rule-based router: the kind of policy a customer writes once and IT governs. It decides where a request
/// should run and shows exactly what would leave the PC. The kit never sends anything; the payload is shown, not sent.
/// </summary>
internal static class Router
{
    private static readonly (string Kind, Regex Pattern, string Mask)[] Pii =
    [
        ("email", new Regex(@"\b[\w.+-]+@[\w-]+(\.[\w-]+)+\b", RegexOptions.Compiled), "[EMAIL]"),
        ("SSN", new Regex(@"\b\d{3}-\d{2}-\d{4}\b", RegexOptions.Compiled), "[ID NUMBER]"),
        ("card", new Regex(@"\b(?:\d[ -]?){13,16}\b", RegexOptions.Compiled), "[CARD]"),
        ("phone", new Regex(@"(?<!\d)(\+?1[ .-]?)?\(?\d{3}\)?[ .-]\d{3}[ .-]\d{4}\b", RegexOptions.Compiled), "[PHONE]"),
        ("account", new Regex(@"\b(account|acct|policy|member|patient|MRN)\s*(number|no\.?|#|id)?\s*[:#]?\s*(?=[A-Z0-9-]*\d)[A-Z0-9-]{5,}\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "[ACCOUNT]"),
        ("money", new Regex(@"\$\s?\d[\d,]*(\.\d+)?\s?(k|m|million|billion)?\b", RegexOptions.Compiled | RegexOptions.IgnoreCase), "[AMOUNT]"),
    ];

    private static readonly Regex Sensitive = new(
        @"\b(confidential|internal only|salary|salaries|payroll|patient|diagnos\w*|medical|lab results?|ssn|social security|contract|pricing|discount|legal|lawsuit|hr\b|performance review|customer list|board|merger|acquisition|unreleased|nda)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex Fresh = new(
        @"\b(latest|today|this week|this month|right now|current(ly)?|news|announce\w*|stock price|weather|search the web|on the web|website|trending)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex Big = new(
        @"\b(forecast|across (all|every|\d+)|all of our|entire|company-wide|every (region|file|document|customer)|\d+ years|strategy|deep research|thousands of|full analysis|compare (all|every|\d{2,}))\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex WorkData = new(
        @"\b(sharepoint|onedrive|my (inbox|email|emails|calendar|meetings)|teams (chat|meeting)s?|our (files|documents|intranet)|crm|dynamics)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex Named = new(
        @"\b((?i:patient|client|customer|employee|candidate|mr\.?|mrs\.?|ms\.?|dr\.?))\s+[A-Z][a-z]+(\s+[A-Z][a-z]+)?",
        RegexOptions.Compiled);

    internal static (string Text, int Count) Redact(string text)
    {
        int count = 0;
        text = Named.Replace(text, m =>
        {
            count++;
            return m.Groups[1].Value + " [NAME]";
        });
        foreach (var (_, pattern, mask) in Pii)
        {
            text = pattern.Replace(text, _ =>
            {
                count++;
                return mask;
            });
        }
        return (text, count);
    }

    internal static RouteDecision Decide(string request)
    {
        string text = (request ?? "").Trim();
        var (redacted, redactions) = Redact(text);
        bool sensitive = redactions > 0 || Sensitive.IsMatch(text);
        bool fresh = Fresh.IsMatch(text);
        bool big = Big.IsMatch(text) || text.Length > 900;
        bool work = WorkData.IsMatch(text);
        var reasons = new List<string>();
        if (sensitive) reasons.Add(redactions > 0 ? $"Contains personal or account details ({redactions} found)." : "Mentions sensitive business information.");
        if (fresh) reasons.Add("Needs current information from the web.");
        if (big) reasons.Add("A big job across lots of data: a frontier model in the cloud does it best.");
        if (work) reasons.Add("Needs the company's own files, mail or meetings: Microsoft 365 Copilot is grounded in them.");

        if (!fresh && !big && !work)
        {
            if (!sensitive) reasons.Add("Everyday task: a small model on the PC handles it, with no per-token cost and no network needed.");
            else reasons.Add("Sensitive and everyday: keep it on the PC, where the data already is.");
            return new RouteDecision(Route.Local, "Run it on this PC", reasons, "", redactions);
        }
        if (sensitive)
        {
            reasons.Add("So the PC does the private part first, and only a redacted version would go to the cloud.");
            return new RouteDecision(Route.Hybrid, "Local first, then escalate safely", reasons, redacted, redactions);
        }
        return new RouteDecision(Route.Cloud, "Send it to the cloud", reasons, text, 0);
    }
}
