using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static SalesKit.UI.Ui;

namespace SalesKit.UI;

internal sealed partial class MainWindow
{
    /// <summary>The condensed talk track: the story, which Surface for which customer, Ultra-to-fleet, objections and sources.</summary>
    private FrameworkElement BuildTalkPage()
    {
        var hero = CardBorder(Stack(10,
            Eyebrow(Pitch.Tagline),
            Id(H1("Run each AI job in the right place."), "talk-title"),
            Set(Body(Pitch.OneLiner, Ink), t => t.FontSize = 16)), 28);

        var beats = new AdaptiveGrid(300, 3).With(Pitch.Beats.Select((b, i) => (FrameworkElement)CardBorder(Stack(8,
            Text($"{i + 1}", 28, Accent, FontWeights.SemiBold), H3(b.Title), Body(b.Say, Ink), Cites(b.Sources)), 20)).ToArray());

        var tiers = new AdaptiveGrid(300, 3).With(Pitch.TierRows.Select(t =>
        {
            var tier = _assessment.Tiers.First(x => x.Name == t.Tier);
            var stack = Stack(8,
                Row(8, H3(t.Tier), tier.Available ? GlyphPill("\uE73E", "This Surface", GreenTint, GreenInk) : new Border()),
                Small(t.Surface),
                Labeled("Who buys it", t.WhoBuysIt),
                Labeled("Show", t.Show),
                Body(t.Say, Ink),
                Cites(t.Sources));
            return (FrameworkElement)CardBorder(stack, 20);
        }).ToArray());

        var fleet = new AdaptiveGrid(240, 4).With(Pitch.FleetSteps.Select((s, i) => (FrameworkElement)CardBorder(Stack(8,
            Text($"Step {i + 1}", 12, Accent, FontWeights.SemiBold), H3(s.Title), Body(s.Detail, Ink), Cites(s.Sources)), 18)).ToArray());

        var flow = CardBorder(Stack(10, Pitch.DemoFlow.Select((d, i) => (UIElement)Lead(12,
            Set(Text($"{i + 1}", 16, Accent, FontWeights.SemiBold), t => t.Width = 18), Body(d, Ink))).ToArray()), 22);

        var objections = new AdaptiveGrid(440, 2).With(Pitch.Objections.Select(o => (FrameworkElement)CardBorder(Stack(8,
            Text(o.Question, 15, Ink, FontWeights.SemiBold), Body(o.Answer, Ink), Cites(o.Sources)), 20)).ToArray());

        var dos = new AdaptiveGrid(440, 2).With(
            CardBorder(Stack(8, new UIElement[] { GlyphPill("\uE73E", "Do", GreenTint, GreenInk) }.Concat(Pitch.Dos.Select(d => (UIElement)Bullet(d, Ink))).ToArray()), 20),
            CardBorder(Stack(8, new UIElement[] { GlyphPill("\uE711", "Don't", RedTint, RedInk) }.Concat(Pitch.Donts.Select(d => (UIElement)Bullet(d, Ink))).ToArray()), 20));

        var glossary = new AdaptiveGrid(260, 4).With(Pitch.Glossary.Select(g => (FrameworkElement)CardBorder(Stack(4,
            Text(g.Word, 14, Ink, FontWeights.SemiBold), Small(g.Plain, Ink), Cites(g.Sources)), 16)).ToArray());

        var sources = CardBorder(Stack(10, Pitch.Sources.Select(s => (UIElement)Lead(12,
            Set(Text(s.Id, 12, Accent, FontWeights.SemiBold), t => t.Width = 30),
            Stack(0,
                new HyperlinkButton { Content = s.Title, NavigateUri = new Uri(s.Url), Padding = new Thickness(0, 2, 0, 2), FontSize = 13 },
                Small(s.Supports)))).ToArray()), 20);

        return Page(Stack(28,
            hero,
            OnThisSurface(),
            Section("The story in three beats", "Say these in order. Each beat has a demo behind it.", beats),
            Section("Which Surface for which customer", "Every Surface does hybrid AI. Copilot+ PCs add an NPU. Surface Laptop Ultra builds the models.", tiers),
            Section("From the Laptop Ultra to the fleet", "How a customer builds local AI once and runs it on every Copilot+ PC.", fleet),
            Section("The five-minute demo", "Use the Live demos, Industries and Memory tiers pages. Skip any demo that is greyed out on this Surface.", flow),
            Section("Questions you'll get", "Short, fair answers. Every one has a source.", objections),
            Section("Do and don't", "Keep every claim to what a source says or what the kit measures live.", dos),
            Section("Plain-English glossary", "The words customers will use, in one line each.", glossary),
            Section("Sources", $"Checked on {Pitch.CheckedOn}. Check them again before a big meeting.", sources)));
    }

    private FrameworkElement OnThisSurface()
    {
        var hw = _assessment.Hardware;
        var rows = Stack(8);
        foreach (var d in _assessment.Demos)
        {
            var spec = Demos.Get(d.Id);
            rows.Children.Add(d.Available
                ? Lead(10, Glyph("\uE73E", 14, GreenInk), Body($"Show: {spec.Title}", Ink))
                : Lead(10, Glyph("\uE72E", 14, GreyInk), Body($"{spec.Title}: {ShortReason(d)} Describe it with the talk track instead.")));
        }
        return Id(CardBorder(Stack(10,
            Text($"On this {hw.DeviceLabel} ({_assessment.Class})", 15, Ink, FontWeights.SemiBold), rows), 20, AccentTint, AccentTint), "talk-on-this");
    }

    private static TextBlock Labeled(string label, string value)
    {
        var block = Text("", 13, Ink);
        block.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = label + ": ", FontWeight = FontWeights.SemiBold });
        block.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = value });
        return block;
    }

    private static UIElement Cites(string[] ids) =>
        ids.Length == 0 ? new Border() : Small("Sources: " + string.Join(", ", ids));
}
