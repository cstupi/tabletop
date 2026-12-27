using System.Globalization; using Tabletop.Geometry; using Tabletop.Protocol;
namespace Tabletop.Client.Core;

/// <summary>Markers a unit carries (spec 2026-12-25-scoring-design.md → Carried markers): who has them, in words, and the area a dropped one may be placed in
/// (the Ask's MarkerPlacement). The browser's carriedMarkers.ts is the same.</summary>
public static class CarriedMarkers
{
    /// <summary>The theme icon over a carrying unit and on its card, and the badge behind it: the neutral marker's gold (MarkerNode).</summary>
    public const string Icon = "objective";
    public static readonly Rgba Badge = Rgba.Hex("#F2CC33");

    /// <summary>The markers a unit carries, in the table's order.</summary>
    public static IReadOnlyList<Guid> Of(Projection p, Guid unit) =>
        p.CarriedMarkers.Count == 0 ? [] : [.. p.Board.Table.Markers.Select(m => m.Id).Where(m => p.CarriedMarkers.TryGetValue(m, out var u) && u == unit)];

    /// <summary>"Carries Objective 2, Objective 3"; null for a unit that carries none.</summary>
    public static string? Text(Projection p, Guid unit) => Of(p, unit) is { Count: > 0 } held ? $"Carries {string.Join(", ", held.Select(m => Names.MarkerOf(p, m)))}" : null;

    /// <summary>What stands over a unit on the table: a badge when it carries a marker, and one per unit inside it that does, naming that unit.</summary>
    public static IEnumerable<MarkerIcon> Over(Projection p, UnitInPlay unit)
    {
        if (p.CarriedMarkers.Count == 0) yield break;
        if (Text(p, unit.Id) is { } own) yield return new(Icon, own, Badge);
        foreach (var u in p.CarriedMarkers.Values.Distinct().Where(u => p.Models.Values.Any(m => m.UnitId == u && m.Location is Inside i && p.Models.GetValueOrDefault(i.ContainerId)?.UnitId == unit.Id)))
            yield return new(Icon, $"{p.Units[u].Definition.Name}: {Text(p, u)}", Badge);
    }

    /// <summary>The area a dropped marker's centre may be placed in: within the Ask's distance of the bases it names.</summary>
    public static RangeRing Area(MarkerPlacement legal) =>
        new(legal.Within, $"{legal.Within.ToString("0.#", CultureInfo.InvariantCulture)}\"", RangeOutline.Of(legal.Near, legal.Within), RingKind.Reach);

    /// <summary>A click on the table as the answer; null outside the area, which leaves the question open.</summary>
    public static MarkerPlaced? Placed(MarkerPlacement legal, Point3 at) => legal.Allows(at.Horizontal) ? new MarkerPlaced(at) : null;
}
