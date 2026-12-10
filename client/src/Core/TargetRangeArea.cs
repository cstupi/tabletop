using System.Globalization; using Tabletop.Geometry; using Tabletop.Protocol;
namespace Tabletop.Client.Core;

/// <summary>
/// A spell's or pick rule's range while my team picks its target (the target question's <see cref="PieceSelection.Range"/>): one ring at the range from
/// the measuring model's base edge (RangeOutline, as a weapon's printed range), labelled with the spell or rule and its range. Every number is the server's.
/// </summary>
public static class TargetRangeArea
{
    /// <summary>The range of the open Ask, when it is a target pick that carries one.</summary>
    public static TargetRange? For(Ask? ask) => (ask?.Legal as PieceSelection)?.Range;

    /// <summary>What the ring is built from: the measuring model's unit, its slots and placements. Null when the model is gone.</summary>
    public static RingStamp? Stamp(Projection p, TargetRange range) =>
        p.Models.GetValueOrDefault(range.From) is { } m ? RingStamp.Of(p, m.UnitId, null) : null;

    /// <summary>The ring in two halves, as <see cref="RangeRings.Builder"/>: the model read now, the outline built when the returned function runs. Null
    /// when the model is not on the table (inside a transport: its spells reach nothing to measure, p.15).</summary>
    public static Func<RangeRing?> Builder(Projection p, TargetRange range)
    {
        if (p.Models.GetValueOrDefault(range.From) is not { Location: OnTable on } m || range.Inches <= 0) return () => null;
        var placed = new PlacedModel(new ModelBody(m.Slot.Base, m.Slot.Height), on.Placement);
        var label = Label(range);
        return () => new RangeRing(range.Inches, label, RangeOutline.Of([placed], range.Inches), RingKind.Spell);
    }

    public static RangeRing? Of(Projection p, TargetRange range) => Builder(p, range)();

    /// <summary>"Precision Shooter Buff 12\"": the spell or rule and its printed range.</summary>
    public static string Label(TargetRange range) => $"{range.Name} {range.Inches.ToString("0.#", CultureInfo.InvariantCulture)}\"";
}
