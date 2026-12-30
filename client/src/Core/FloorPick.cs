using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>The raised floor under the pointer (a deck, an upper storey): what a click that places a unit means when it is on one.</summary>
public static class FloorPick
{
    /// <summary>The point on the highest floor the pointer's ray meets from above; null where it meets none. <paramref name="onPlane"/> is the ray against the
    /// horizontal plane at a height.</summary>
    public static Point3? At(IEnumerable<TerrainPlacement> terrain, Func<double, Point3?> onPlane)
    {
        foreach (var level in terrain.SelectMany(t => t.WorldVolumes()).Where(v => v.IsRaised()).GroupBy(v => v.WorldTop()).OrderByDescending(g => g.Key))
            if (onPlane(level.Key) is { } at && level.Any(v => v.IsFloorAt(at.Horizontal))) return at with { Z = level.Key };
        return null;
    }
}
