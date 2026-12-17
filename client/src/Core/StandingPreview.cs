using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>What a chip of the preview says: an effect the unit would stand in (Gains), one it stands in now and would leave (Leaves), cover tested and
/// short of the count (Short), or none of these (Open).</summary>
public enum StandingKind { Gains, Leaves, Short, Open }

/// <summary>One chip of the preview: its kind, the declaration name (null for Open), the TerrainEffects icon, colour and word, and for cover the models
/// counted inside of the unit's and the count needed.</summary>
public sealed record StandingChip(StandingKind Kind, string? Name, string Icon, Rgba Colour, string Word, int? Inside = null, int? Of = null, int? Needed = null)
{
    /// <summary>The chip's words on the table: "In cover · 3 of 5", "Difficult", "Leaves cover", "Not in cover · 2 of 5, needs 3", "Open ground".</summary>
    public string Text => Kind switch
    {
        StandingKind.Gains when Inside is { } n => $"In {Word.ToLowerInvariant()} · {n} of {Of}",
        StandingKind.Gains => Word,
        StandingKind.Leaves when Name == UnitMarkers.Cover => $"Leaves {Word.ToLowerInvariant()}",
        StandingKind.Leaves => $"Leaves {Word.ToLowerInvariant()} ground",
        StandingKind.Short => $"Not in {Word.ToLowerInvariant()} · {Inside} of {Of}, needs {Needed}",
        _ => Word,
    };
}

/// <summary>The preview over a placement's ghosts and its lines on the card; Anchor is the ghosts' centroid above the tallest of them, Heading the panel's
/// first line: "Ends here" for a move, "Placed here" for a deployment.</summary>
public sealed record StandingView(IReadOnlyList<StandingChip> Chips, Point3 Anchor, string Heading = StandingView.Move)
{
    public const string Move = "Ends here", Deploy = "Placed here";
    public bool Equals(StandingView? other) => other is not null && Anchor == other.Anchor && Heading == other.Heading && Chips.SequenceEqual(other.Chips);
    public override int GetHashCode() => HashCode.Combine(Anchor, Heading, Chips.Count);
}

/// <summary>
/// The placement preview (terrain standing spec): the rules' test the server sent (StandingTerms, on a move Ask or a deploy pick) applied to the unit's
/// models where they would stand, and set against where the unit stands now (ModelFacts.Standing). The client measures with Tabletop.Geometry as the
/// server does and decides no rule: the counts and the volumes are the server's.
/// </summary>
public static class StandingPreview
{
    /// <summary>The words for "no terrain effects", when nothing is gained, left or short.</summary>
    public const string OpenWord = "Open ground";

    /// <summary>
    /// The preview for `models`, every model of the unit in play where it would stand (a ghost where it is drawn, the rest where they stand), and
    /// `ghosts`, the ghosts alone (the anchor). `now` is the unit's standing before the placement (none for a deployment). Gains in TerrainEffects'
    /// order, then what it leaves; Short when cover was tested and some models but too few are inside; Open alone when there is nothing else.
    /// </summary>
    public static StandingView? Of(StandingTerms terms, IReadOnlyList<PlacedModel> models, IReadOnlyList<PlacedModel> ghosts, IReadOnlyList<WorldVolume> volumes,
        IReadOnlyList<string>? now = null, IReadOnlyDictionary<string, string>? words = null)
    {
        if (ghosts.Count == 0) return null;
        List<WorldVolume> Of(IReadOnlyList<Guid> ids) => volumes.Where(v => ids.Contains(v.Id)).ToList();
        var cover = Of(terms.CoverVolumeIds); var difficult = Of(terms.DifficultVolumeIds); var dangerous = Of(terms.DangerousVolumeIds);
        return Read(terms, Standing.Measure(models, cover, terms.CoverWholeBase, difficult, dangerous), models.Count, ghosts, now, words);
    }

    /// <summary>The preview from a measure already taken (Tabletop.Geometry.Standing.Measure): `count` is the unit's models measured.</summary>
    public static StandingView? Read(StandingTerms terms, StandingMeasure measure, int count, IReadOnlyList<PlacedModel> ghosts, IReadOnlyList<string>? now = null,
        IReadOnlyDictionary<string, string>? words = null)
    {
        if (ghosts.Count == 0) return null;
        var inside = measure.CoverInside;
        var reached = new List<string>();
        if (terms.CoverVolumeIds.Count > 0 && inside >= terms.CoverNeeded) reached.Add(UnitMarkers.Cover);
        if (measure.Difficult) reached.Add(Name(TerrainDeclarations.Difficult));
        if (measure.Dangerous) reached.Add(Name(TerrainDeclarations.Dangerous));
        var chips = new List<StandingChip>();
        foreach (var name in reached)
            chips.Add(Chip(StandingKind.Gains, name, words) with { Inside = name == UnitMarkers.Cover ? inside : null, Of = name == UnitMarkers.Cover ? count : null });
        foreach (var name in (now ?? []).Where(n => !reached.Contains(n)))
            chips.Add(Chip(StandingKind.Leaves, name, words));
        if (!reached.Contains(UnitMarkers.Cover) && inside > 0 && !(now ?? []).Contains(UnitMarkers.Cover))
            chips.Add(Chip(StandingKind.Short, UnitMarkers.Cover, words) with { Inside = inside, Of = count, Needed = terms.CoverNeeded });
        if (chips.Count == 0) chips.Add(new StandingChip(StandingKind.Open, null, TerrainEffects.Open.Icon, TerrainEffects.Open.Colour, OpenWord));
        var at = ghosts.Select(g => g.Placement.Position).ToList();
        return new StandingView(chips, new Point3(at.Average(q => q.X), at.Average(q => q.Y), ghosts.Max(g => g.Placement.Position.Z + g.Body.Height)));
    }

    /// <summary>The card's lines, one per chip: its words, then the server's sentence for the declaration (Session.TerrainRules) when it gains it.</summary>
    public static IReadOnlyList<string> Lines(StandingView view, IReadOnlyDictionary<string, string>? rules) =>
        view.Chips.Select(c => c.Kind == StandingKind.Gains && c.Name is { } n && rules?.GetValueOrDefault(n) is { Length: > 0 } rule ? $"{c.Text}: {rule}" : c.Text).ToList();

    static StandingChip Chip(StandingKind kind, string name, IReadOnlyDictionary<string, string>? words)
    {
        var e = TerrainEffects.All.First(x => x.Name == name);
        return new StandingChip(kind, name, e.Icon, kind == StandingKind.Gains ? UnitMarkers.IconColour(name) : TerrainEffects.Open.Colour, TerrainLabel.WordOf(e.Flag, e.Word, words));
    }

    static string Name(TerrainDeclarations flag) => TerrainEffects.Of(flag).Name;
}
