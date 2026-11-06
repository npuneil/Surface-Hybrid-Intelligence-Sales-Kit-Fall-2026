using Dk = SurfaceDeviceKit;
using Fl = SurfaceDeviceKit.FoundryLocal;

namespace SalesKit.Ai;

/// <summary>One run of an industry workflow: the draft, how it was measured, and the sections and facts it left out.</summary>
internal sealed record IndustryRun(string WorkflowId, bool Ok, string Text, GenerationResult? Result, string[] Missing, string Note, bool Thinks)
{
    internal JsonObject Describe() => new()
    {
        ["workflow"] = WorkflowId,
        ["ok"] = Ok,
        ["note"] = Note,
        ["thinks"] = Thinks,
        ["missing"] = new JsonArray(Missing.Select(m => (JsonNode)m).ToArray()),
        ["generation"] = Result?.Describe(),
        ["text"] = Text.Length > 2000 ? Text[..2000] + "..." : Text,
    };
}

internal static class IndustryRunner
{
    internal const string Role = "industry";

    /// <summary>Asks a reasoning model to keep its hidden thinking short, so the draft starts sooner.</summary>
    internal const string ReasoningLow = "Reasoning: low\nKeep internal planning brief; do not count words step by step.\n";

    /// <summary>The model thinks (hidden) before it answers, per the device kit's catalog.</summary>
    internal static bool Thinks(LoadedModel model) =>
        Dk.Catalog.Default.Models.TryGetValue(model.Inner.Choice.Alias, out var spec) && spec.Thinks;

    /// <summary>Runs a workflow. With checkContent the draft must use the workflow's sections and copy its facts (the built-in samples).</summary>
    internal static async Task<IndustryRun> RunAsync(
        KitEngine? engine, Workflow workflow, string input, bool checkContent, Action<string>? onText, CancellationToken ct)
    {
        var model = engine?.Role(Role)
            ?? throw new InvalidOperationException(engine?.Problem(Role) ?? "The model for the industry workflows is not loaded yet. Use Get ready on the Your Surface page.");
        bool thinks = Thinks(model);
        bool harmony = Fl.FoundryEngine.UsesHarmony(model.Inner);
        var options = new GenOptions
        {
            // Thinking counts against the token limit, so a reasoning model gets room for it on top of the draft.
            MaxTokens = workflow.MaxTokens + (thinks ? Industries.ThinkingAllowance : 0),
            // gpt-oss is tuned for temperature 1 and can loop near greedy settings, but at 1 it renamed companies and invented tasks
            // in these drafts. 0.6 keeps names and numbers as written while its short reasoning still samples.
            Temperature = harmony ? 0.6f : null,
            // gpt-oss takes its reasoning effort from the chat template, which otherwise sets medium.
            ReasoningEffort = harmony ? "low" : null,
        };
        var result = await Chat.RunAsync(engine!, model, (thinks ? ReasoningLow : "") + workflow.System, input, options, onText, ct);
        string text = result.Cancelled ? Industries.Clean(result.Text) : Industries.WithFooter(workflow, Industries.Clean(result.Text));
        string[] missing = result.Cancelled || !checkContent ? [] : Industries.Missing(workflow, text);
        string note = result.Cancelled ? "Stopped." : missing.Length > 0 ? $"The draft missed: {string.Join(", ", missing)}. Run it again." : "";
        return new IndustryRun(workflow.Id, !result.Cancelled && missing.Length == 0, text, result, missing, note, thinks);
    }
}
