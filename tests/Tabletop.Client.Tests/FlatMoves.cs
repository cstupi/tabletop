using Tabletop.Client.Core;
using Tabletop.Geometry;

namespace Tabletop.Client.Tests;

/// <summary>Moves on a table with no levels, their ends given in plan.</summary>
static class FlatMoves
{
    public static Point3 Flat(this Point2 p) => new(p.X, p.Y, 0);
    public static IReadOnlyDictionary<Guid, Point3> Flat(this IReadOnlyDictionary<Guid, Point2> to) => to.ToDictionary(kv => kv.Key, kv => kv.Value.Flat());

    public static MovePath? Route(this MoveRegions regions, Guid id, Point2 to, bool capped = false) => regions.Route(id, to.Flat(), capped);
    public static RulerReadout Readout(this MoveRegions regions, Guid id, Point2 to, double unit) => regions.Readout(id, to.Flat(), unit);
    public static double Allowance(this MoveRegions regions, IReadOnlyDictionary<Guid, Point2> to) => regions.Allowance(to.Flat());
    public static IReadOnlyList<ModelPath> Proposed(this MovePathCache cache, IReadOnlyDictionary<Guid, Point2> to, bool capped = false, IReadOnlyDictionary<Guid, Yaw>? facings = null) =>
        cache.Proposed(to.Flat(), capped, facings);
}
