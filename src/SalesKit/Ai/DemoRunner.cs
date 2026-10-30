namespace SalesKit.Ai;

/// <summary>One run of a demo: the answer, how it was measured, the router's decision, and whether the checks passed.</summary>
internal sealed record DemoRun(DemoId Id, bool Ok, string Text, GenerationResult? Result, RouteDecision? Route, string[] Missing, string Note)
{
    internal JsonObject Describe() => new()
    {
        ["demo"] = Id.ToString(),
        ["ok"] = Ok,
        ["note"] = Note,
        ["missing"] = new JsonArray(Missing.Select(m => (JsonNode)m).ToArray()),
        ["route"] = Route is null ? null : new JsonObject
        {
            ["route"] = Route.Route.ToString(), ["headline"] = Route.Headline, ["redactions"] = Route.Redactions, ["payload"] = Route.CloudPayload,
        },
        ["generation"] = Result?.Describe(),
        ["text"] = Text.Length > 1500 ? Text[..1500] + "..." : Text,
    };
}

internal static class DemoRunner
{
    /// <summary>The model role a demo uses. The router needs no model to decide; it uses the everyday model to answer local requests.</summary>
    internal static string RoleFor(DemoId id) => id switch
    {
        DemoId.Npu => "npu",
        DemoId.Code => "code",
        _ => "draft",
    };

    /// <summary>Runs a demo. With checkContent the answer must contain the demo's expected facts (used for the built-in presets).</summary>
    internal static async Task<DemoRun> RunAsync(
        KitEngine? engine, DemoSpec spec, string input, bool checkContent, Action<string>? onText, CancellationToken ct)
    {
        RouteDecision? route = null;
        string role = RoleFor(spec.Id);
        if (spec.Id == DemoId.Router)
        {
            route = Router.Decide(input);
            if (route.Route != Route.Local)
                return new DemoRun(spec.Id, true, "", null, route, [], "Nothing was sent. This shows what would leave the PC.");
            if (engine?.Role(role) is null)
                return new DemoRun(spec.Id, true, "", null, route, [], "This would run on the PC. Load the everyday model to answer it here.");
        }
        var model = engine?.Role(role)
            ?? throw new InvalidOperationException(engine?.Problem(role) ?? "The model for this demo is not loaded yet. Use Get ready on the Your Surface page.");
        var result = await Chat.RunAsync(engine!, model, spec.System, input, new GenOptions { MaxTokens = spec.MaxTokens }, onText, ct);
        string[] missing = result.Cancelled || !checkContent
            ? []
            : spec.MustContain.Where(m => !result.Text.Contains(m, StringComparison.OrdinalIgnoreCase)).ToArray();
        string note = result.Cancelled ? "Stopped." : missing.Length > 0 ? $"The answer missed: {string.Join(", ", missing)}. Run it again." : "";
        return new DemoRun(spec.Id, !result.Cancelled && missing.Length == 0, result.Text, result, route, missing, note);
    }
}
