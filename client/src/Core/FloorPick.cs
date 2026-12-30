using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>The raised floor under the pointer (a deck, an upper storey): what a click that places a unit, or a drag that carries one, means when it is on one.</summary>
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

    /// <summary>Where the pointer carries held models: onto the floor it is on, else over the plane they were picked up at, or over the table when that was a
    /// floor it has left. The ground seen beneath a deck is the ground.</summary>
    public static Point3? Carry(IReadOnlyList<TerrainPlacement> terrain, Func<double, Point3?> onPlane, double pickedUpAt) =>
        At(terrain, onPlane) ?? onPlane(Off(terrain, pickedUpAt));

    /// <summary>The height a held model keeps to with the pointer on no floor: the one it was picked up at, or the table when that is a floor's.</summary>
    public static double Off(IReadOnlyList<TerrainPlacement> terrain, double pickedUpAt) =>
        terrain.SelectMany(t => t.WorldVolumes()).Any(v => v.IsRaised() && Math.Abs(v.WorldTop() - pickedUpAt) < 1e-6) ? 0 : pickedUpAt;
}
