using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static SalesKit.UI.Ui;

namespace SalesKit.UI;

internal sealed partial class MainWindow
{
    /// <summary>What each Surface Laptop Ultra memory size runs with the NVIDIA app's default split and its maximum, what Intel and
    /// Snapdragon Surfaces run on their NPUs, and how to change the split. Every number is worked out from the device kit's catalog.</summary>
    private FrameworkElement BuildTiersPage()
    {
        var hero = CardBorder(Stack(10,
            Eyebrow("Memory tiers"),
            Id(H1("What each memory size runs"), "tiers-title"),
            Set(Body(MemoryTiers.Intro, Ink), t => t.FontSize = 16)), 28);

        var say = Id(CardBorder(Stack(10, new UIElement[] { Text("Say this", 13, AccentDeep, FontWeights.SemiBold) }
            .Concat(MemoryTiers.Headlines().Select(h => (UIElement)Lead(10, Glyph("\uE8F2", 16), Body(h, Ink)))).ToArray()),
            20, AccentTint, AccentTint), "tiers-say");

        var ultra = new AdaptiveGrid(520, 2).With(MemoryTiers.Ultra.Select(TierCard).ToArray());
        var npu = new AdaptiveGrid(300, 3).With(MemoryTiers.Npu.Select(NpuCard).ToArray());
        var howTo = new AdaptiveGrid(240, 4).With(MemoryTiers.HowTo.Select((s, i) => (FrameworkElement)CardBorder(Stack(8,
            Text($"Step {i + 1}", 12, Accent, FontWeights.SemiBold), H3(s.Title), Body(s.Detail, Ink), Cites(s.Sources)), 18)).ToArray());

        return Page(Stack(28,
            hero,
            ThisSurfaceSplit(),
            say,
            Section("Surface Laptop Ultra by memory size",
                "The default split and the most the NVIDIA app gives the GPU, with the models this kit loads together for code generation, everyday drafting and the industry workflows.",
                Stack(12, ultra, Id(Small(MemoryTiers.Estimates), "tiers-estimates"))),
            Section("Intel and Snapdragon Surfaces",
                "Their NPU runs the everyday model; each card shows where the industry workflows run. Surface Laptop Ultra builds the models; these Surfaces run them.", npu),
            Section("Change the split", "On Surface Laptop Ultra, in the NVIDIA app.", howTo),
            Section("Sources", $"Checked on {Pitch.CheckedOn}. Check them again before a big meeting.", SourceList(MemoryTiers.Sources))));
    }

    private string? SampleId => _sample?.AliasOf ?? _sample?.Id;

    private double ThisGpuGb => _assessment.Hardware.Gpus.Where(g => g.Vendor == "nvidia").Select(g => g.VramGb).DefaultIfEmpty(0).Max();

    /// <summary>The split this Surface (or the simulated one) has: the sample's own profile, or a real Ultra with the same installed memory
    /// and about the same GPU memory.</summary>
    private bool IsThisSurface(UltraTier tier, TierSplit split)
    {
        if (_sample is not null) return string.Equals(SampleId, split.ProfileId, StringComparison.OrdinalIgnoreCase);
        var p = _assessment.Hardware.Profile;
        return p.PcClass == "builder" && p.Memory.Tier == tier.InstalledGb && Math.Abs(ThisGpuGb - split.GpuMemoryGb) <= 1.5;
    }

    private FrameworkElement ThisSurfaceSplit()
    {
        var hw = _assessment.Hardware;
        string text;
        if (hw.Profile.PcClass == "builder")
        {
            UltraTier? tier = null;
            TierSplit? split = null;
            foreach (var t in MemoryTiers.Ultra)
                foreach (var s in t.Splits)
                    if (split is null && IsThisSurface(t, s)) (tier, split) = (t, s);
            string which = split is null ? "a custom split" : split.Maximum ? "the NVIDIA app maximum" : tier!.Maximum is null ? "the default and the maximum" : "the default";
            split ??= MemoryTiers.Split(hw, Profile, false);
            string code = split.Code is null ? "no code model (even the smallest needs more GPU memory)" : $"{MemoryTiers.Where(split.Code)} for code generation";
            string industry = split.Industry is null
                ? "nothing for the industry workflows (no model for them fits next to the others)"
                : $"{MemoryTiers.Where(split.Industry)}{(split.IndustryShared ? " (shared)" : "")} for the industry workflows";
            string media = split.Industry is null ? ""
                : split.Vision is null && split.Speech is null ? " Photo reading and voice notes need more memory than is left."
                : $" Photo reading gets {MemoryTiers.Where(split.Vision)} and voice notes get {MemoryTiers.Where(split.Speech)}.";
            text = $"{hw.MemoryLabel} with {MemoryTiers.Gb(split.GpuMemoryGb)} for the GPU ({which}). The kit plans {code}, " +
                $"{MemoryTiers.Where(split.Draft)} for everyday drafting and {industry}, leaving {MemoryTiers.Gb(split.GpuLeftGb)} of GPU memory free.{media}";
        }
        else if (MemoryTiers.Npu.FirstOrDefault(n => string.Equals(n.ProfileId, SampleId, StringComparison.OrdinalIgnoreCase)) is { } npu)
            text = $"{npu.Chip} with {npu.InstalledGb} GB. {npu.Runs} Its card is under Intel and Snapdragon Surfaces.";
        else
            text = $"{hw.MemoryLabel}. " +
                (_assessment.Industry is { } p ? $"The kit runs the industry workflows with {p.Summary}."
                    : _assessment.Expected.GetValueOrDefault("draft") is { } d
                        ? $"The kit drafts with {d.Summary}. {MemoryTiers.WorkflowsMissing(_assessment.IndustryAlone)}"
                        : "No local model fits; hybrid AI uses the cloud.") +
                " The cards show what each Surface Laptop Ultra memory size and current Intel and Snapdragon Surfaces run.";
        return Id(CardBorder(Stack(6, Text($"On this {hw.DeviceLabel}", 15, Ink, FontWeights.SemiBold), Id(Body(text, Ink), "tiers-this-text")),
            20, AccentTint, AccentTint), "tiers-this-surface");
    }

    private FrameworkElement TierCard(UltraTier tier)
    {
        var splits = tier.Splits.ToList();
        var grid = new Grid { ColumnSpacing = 14, RowSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        foreach (var _ in splits) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        void Add(FrameworkElement element, int row, int column)
        {
            while (grid.RowDefinitions.Count <= row) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }

        for (int c = 0; c < splits.Count; c++)
        {
            var s = splits[c];
            var head = Stack(4, Text(s.Maximum ? "NVIDIA app maximum" : tier.Maximum is null ? "Default and maximum" : "Default", 12, AccentDeep, FontWeights.SemiBold));
            if (IsThisSurface(tier, s)) head.Children.Add(Id(GlyphPill("\uE73E", "This Surface", GreenTint, GreenInk), "tier-this-" + s.ProfileId));
            Add(head, 0, c + 1);
        }

        var rows = new (string Id, string Label, Func<TierSplit, string> Value, bool Strong)[]
        {
            ("gpu", "GPU memory", s => MemoryTiers.Gb(s.GpuMemoryGb), true),
            ("windows", "Windows sees", s => MemoryTiers.Gb(s.WindowsGb), false),
            ("code", "Code generation", s => MemoryTiers.Where(s.Code), false),
            ("draft", "Everyday drafting", s => MemoryTiers.Where(s.Draft), false),
            ("industry", "Industry workflows", s => MemoryTiers.Where(s.Industry) + (s.IndustryShared ? " (shared)" : ""), true),
            ("vision", "Photo reading", s => s.Industry is null ? "Runs where the workflows do" : MemoryTiers.Where(s.Vision), false),
            ("speech", "Voice notes", s => s.Industry is null ? "Runs where the workflows do" : MemoryTiers.Where(s.Speech), false),
            ("free", "GPU memory still free", s => MemoryTiers.Gb(s.GpuLeftGb), false),
            ("room", "Room for more 14B-class models", s => s.RoomFor14B == 0 ? "None" : $"About {s.RoomFor14B}", false),
            ("alone", "Biggest workflow model on its own", s => MemoryTiers.Where(s.IndustryAlone), false),
        };
        for (int r = 0; r < rows.Length; r++)
        {
            var (id, label, value, strong) = rows[r];
            Add(Small(label), r + 1, 0);
            for (int c = 0; c < splits.Count; c++)
                Add(Id(Text(value(splits[c]), 13, Ink, strong ? FontWeights.SemiBold : FontWeights.Normal), $"tier-{splits[c].ProfileId}-{id}"), r + 1, c + 1);
        }

        var badge = tier.Measured ? GlyphPill("\uE73E", "Measured on a Surface", GreenTint, GreenInk) : GlyphPill("\uE946", "Third-party split", GreyTint, GreyInk);
        badge.VerticalAlignment = VerticalAlignment.Center;
        return Id(CardBorder(Stack(14,
            Row(12, Text($"{tier.InstalledGb} GB", 26, Ink, FontWeights.SemiBold), badge),
            grid,
            Small(tier.Note),
            Cites(MemoryTiers.TierSources)), 20), $"tier-card-{tier.InstalledGb}");
    }

    private FrameworkElement NpuCard(NpuTier n)
    {
        var pills = Row(8, Pill(n.NpuTops is { } tops ? $"NPU up to {tops:0} TOPS" : "NPU", AccentTint, AccentDeep));
        if (string.Equals(SampleId, n.ProfileId, StringComparison.OrdinalIgnoreCase)) pills.Children.Add(GlyphPill("\uE73E", "This Surface", GreenTint, GreenInk));
        return Id(CardBorder(Stack(8,
            H3(n.Surface),
            Small($"{n.Chip} · {n.InstalledGb} GB"),
            pills,
            Body(n.Runs, Ink),
            Id(Small(n.MediaRuns, Ink), "npu-media-" + n.ProfileId),
            Small(n.CopilotLine, n.InstalledGb >= MemoryTiers.CopilotPlusMinGb ? Muted : AmberInk),
            Cites(MemoryTiers.NpuSources.GetValueOrDefault(n.ProfileId) ?? [])), 18), "npu-tier-" + n.ProfileId);
    }

    /// <summary>Sources by id, each with its link and what it supports.</summary>
    private static FrameworkElement SourceList(IEnumerable<string> ids) => CardBorder(Stack(10, ids.Select(Pitch.Find).OfType<Pitch.Source>()
        .Select(s => (UIElement)Lead(12,
            Set(Text(s.Id, 12, Accent, FontWeights.SemiBold), t => t.Width = 30),
            Stack(0,
                new HyperlinkButton { Content = s.Title, NavigateUri = new Uri(s.Url), Padding = new Thickness(0, 2, 0, 2), FontSize = 13 },
                Small(s.Supports)))).ToArray()), 20);
}
