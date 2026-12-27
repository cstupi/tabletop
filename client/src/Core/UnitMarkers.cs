using Tabletop.Geometry; using Tabletop.Protocol;
namespace Tabletop.Client.Core;

/// <summary>Key looks up the theme's icon; Text shows when the theme has none; Tint colours the icon (a terrain effect's, TerrainEffects), null its own.</summary>
public sealed record MarkerIcon(string? Key, string Text, Rgba? Tint = null);
public sealed record UnitMarker(Guid UnitId, Point3 Anchor, IReadOnlyList<MarkerIcon> Icons, bool Focus = false);
public sealed record FloatingResult(Guid UnitId, string Text, Point3? At);

/// <summary>Spec → Markers: over each unit on the table, at its models' centroid above the tallest model: activated (a badge in the theme's success
/// green, the activated band's colour: the check, or the Hold bars when the rule set marks moves inside an activation (movedMark, Session.ActivationMoveCondition)
/// and the unit has no such mark), the terrain it stands in while it is
/// in focus (selected or hovered; ModelFacts.Standing, terrain standing spec: cover, difficult, dangerous, each its TerrainEffects icon and colour), and
/// each condition the roster shows (not Bookkeeping's). A unit in focus shows every such condition; any other only those the theme has an icon for, and
/// no terrain, so the table stays quiet. A condition with a ConditionBadges colour (fatigued) is a badge as the terrain's are, over every unit it is on.
/// A unit carrying an objective marker, or a transport with one aboard, has its badge (CarriedMarkers). Per-model marks are ModelMarks.</summary>
public static class UnitMarkers
{
    public const string Cover = "cover";

    /// <summary>A terrain icon's size on the table before its row is scaled to the name's text (BesideName), in pixels.</summary>
    public const int TerrainIconSize = 18;

    /// <summary>How much of the name label's line height a focused row's icons fill.</summary>
    public const float TextShare = 0.85f;

    /// <summary>The dark edge and glyph of a terrain badge: the badge is filled with the effect's TerrainEffects colour, so it reads over any terrain or zone.</summary>
    public static readonly Rgba BadgeInk = Rgba.Hex("#101418");

    /// <summary>The first line of a unit's shown name label, in the table viewport's pixels: its right edge, its vertical middle and its height.</summary>
    public readonly record struct NameLine(float Right, float Middle, float Height);

    /// <summary>The scale that makes a row of this height as tall as TextShare of a name line of this height.</summary>
    public static float ScaleTo(float lineHeight, float rowHeight) => rowHeight > 0 ? lineHeight * TextShare / rowHeight : 1;

    /// <summary>A focused row beside its unit's shown name: scaled to the name's text, a scaled gap right of its first line and centred on it.</summary>
    public static (float X, float Y, float Scale) BesideName(NameLine name, float rowHeight, float gap)
    {
        var k = ScaleTo(name.Height, rowHeight);
        return (name.Right + gap * k, name.Middle - rowHeight * k / 2, k);
    }

    /// <summary>The conditions drawn as a badge, by name, with the badge's fill. Fatigued (p.9: it hits only on unmodified 6s in melee, until the
    /// round ends) is Paul Tol's grey, a colour-blind-safe neutral no terrain effect uses, behind the theme's hourglass.</summary>
    public static readonly IReadOnlyDictionary<string, Rgba> ConditionBadges = new Dictionary<string, Rgba>(StringComparer.Ordinal)
    {
        ["fatigued"] = Rgba.Hex("#BBBBBB"),
    };

    /// <summary>The activated icon: the theme's check on a badge of the fill, the theme's success green (Palette.ActivatedRing), so it matches the
    /// green band round the unit's bases.</summary>
    public static MarkerIcon Activated(Rgba fill) => new("activated", "Activated", fill);
    /// <summary>An activated unit that didn't move during its activation (3.6 books' Sturdy and Guarded read it): the theme's Hold bars on the
    /// activated badge's fill, in place of the check.</summary>
    public static MarkerIcon Stood(Rgba fill) => new("hold", "Didn't move", fill);

    /// <summary>A condition's icon: its badge colour from ConditionBadges, else the theme's icon as it is.</summary>
    public static MarkerIcon Condition(string condition) => new(condition, RosterView.Words(condition), ConditionBadges.TryGetValue(condition, out var fill) ? fill : null);

    /// <summary>A terrain effect's icon by its declaration name: the TerrainEffects icon and word, filled with its colour; null for a name the
    /// client does not draw.</summary>
    public static MarkerIcon? Terrain(string name, IReadOnlyDictionary<string, string>? words = null) =>
        TerrainEffects.All.FirstOrDefault(e => e.Name == name) is { } e ? new(e.Icon, TerrainLabel.WordOf(e.Flag, e.Word, words), e.Colour) : null;

    public static IReadOnlyList<UnitMarker> Of(Projection p, Func<string, bool> hasIcon, IReadOnlyCollection<Guid>? focus = null,
        IReadOnlyDictionary<Guid, IReadOnlyList<string>>? standing = null, IReadOnlyDictionary<string, string>? words = null, Rgba? activated = null, string? movedMark = null)
    {
        var list = new List<UnitMarker>();
        foreach (var u in p.Units.Values)
        {
            var on = p.Models.Values.Where(m => m.UnitId == u.Id && m.Location is OnTable).ToList();
            var focused = focus?.Contains(u.Id) == true;
            var icons = new List<MarkerIcon>();
            var green = activated ?? UiThemes.SciFi.Success;
            if (u.Actions.Count > 0) icons.Add(movedMark is not null && !u.Conditions.Contains(movedMark) ? Stood(green) : Activated(green));
            if (focused && standing?.GetValueOrDefault(u.Id) is { } effects) icons.AddRange(effects.Select(n => Terrain(n, words)).OfType<MarkerIcon>());
            icons.AddRange(u.Conditions.Concat(on.SelectMany(m => m.Conditions)).Where(Bookkeeping.Shown).Where(c => focused || hasIcon(c)).Distinct()
                .Order(StringComparer.Ordinal).Select(Condition));
            icons.AddRange(CarriedMarkers.Over(p, u));
            if (on.Count == 0 || icons.Count == 0) continue;
            var at = on.Select(m => ((OnTable)m.Location).Placement.Position).ToList();
            list.Add(new(u.Id, new Point3(at.Average(q => q.X), at.Average(q => q.Y), on.Max(m => ((OnTable)m.Location).Placement.Position.Z + m.Slot.Height)), icons, focused));
        }
        return list;
    }
}

/// <summary>A marker row where the camera puts it: its screen rectangle, its distance from the camera, and whether its unit is in focus.</summary>
public readonly record struct PlacedMarker(Guid UnitId, HudRect Rect, float Depth, bool Focus);

/// <summary>Which marker rows draw this frame: the focused first, then nearest the camera first; a row that would overlap one already drawn is
/// left out, so rows never stack over each other.</summary>
public static class MarkerDeclutter
{
    public static IReadOnlySet<Guid> Shown(IEnumerable<PlacedMarker> rows)
    {
        var kept = new List<HudRect>(); var shown = new HashSet<Guid>();
        foreach (var r in rows.OrderByDescending(r => r.Focus).ThenBy(r => r.Depth))
        {
            if (!r.Focus && kept.Any(k => k.Overlaps(r.Rect))) continue;
            kept.Add(r.Rect); shown.Add(r.UnitId);
        }
        return shown;
    }
}

/// <summary>Spec → Floating results: a StepCompleted that removes models or sets a condition (not Bookkeeping's) floats a line per unit; a
/// model's wounds float as WoundNumbers over its head. A batch while Session is catching up (a join or a resync) or with an undo floats nothing.</summary>
public sealed class FloatingResults
{
    public const double Seconds = 1.2;

    /// <summary>Results by event seq, shown when the Animator plays that event.</summary>
    public IReadOnlyDictionary<long, IReadOnlyList<FloatingResult>> OnBatch(IReadOnlyList<GameEvent> batch, Projection p, bool catchingUp)
    {
        var shown = new Dictionary<long, IReadOnlyList<FloatingResult>>();
        if (catchingUp || batch.Any(e => e.Payload is Undone)) return shown;
        foreach (var e in batch) if (Of(e.Payload, p) is { Count: > 0 } r) shown[e.Seq] = r;
        return shown;
    }

    IReadOnlyList<FloatingResult> Of(EventPayload payload, Projection p)
    {
        if (payload is not StepCompleted step) return [];
        var changes = step.Changes;
        Guid UnitOf(Guid model) => p.Models[model].UnitId;
        var gone = changes.OfType<ModelsMoved>().SelectMany(m => m.Moves).Where(r => r.From is not OnShelf && r.To is OnShelf).ToList();
        var removed = gone.Select(r => r.ModelId).ToHashSet();
        // A unit wiped out has no centroid left: it floats where its first removed model stood.
        Point3? At(Guid unit) => CameraFocus.Centroid(p, unit) ?? gone.Where(r => UnitOf(r.ModelId) == unit).Select(r => r.From).OfType<OnTable>().Select(o => (Point3?)o.Placement.Position).FirstOrDefault();
        FloatingResult Line(Guid unit, string text) => new(unit, text, At(unit));
        return removed.GroupBy(UnitOf).Select(g => Line(g.Key, $"-{g.Count()} model{(g.Count() == 1 ? "" : "s")}"))
            .Concat(changes.OfType<ConditionSet>().Where(c => c.Present && Bookkeeping.Shown(c.Condition)).Select(c => Line(c.Subject.Kind == SubjectKind.Unit ? c.Subject.Id : UnitOf(c.Subject.Id), RosterView.Words(c.Condition))))
            .ToList();
    }
}
