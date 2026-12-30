using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Client.Core;

/// <summary>The box a placed piece's built-in mesh is fitted to (MeshLoader), so what is drawn covers what blocks. A built-in's mesh fills its catalog
/// entry's <see cref="BuiltinTerrain.Size"/>; the player may have edited the volumes since, or swapped the mesh and kept them.</summary>
public static class TerrainFit
{
    /// <summary>Null when the piece has no volume, and the mesh keeps its unit box.</summary>
    public static TerrainSize? Of(TerrainPlacement piece, IReadOnlyDictionary<string, BuiltinTerrain> catalog)
    {
        if (piece.Volumes.Count == 0) return null;
        var entry = piece.Mesh.Builtin is { } name ? catalog.GetValueOrDefault(name) : null;
        if (piece.Volumes.Count > 1) return entry is { Volumes.Count: > 1 } ? entry.Size : TerrainSize.Around(piece.Volumes.Select(v => v.Volume).ToList());
        var volume = piece.Volumes[0].Volume;
        return entry is { Volumes: [var own] } && entry.Size != TerrainSize.Of(own) ? Stretched(entry.Size, own, volume) : TerrainSize.Of(volume);
    }

    /// <summary>A mesh larger than its one volume, as a deck's with its posts, stretched as the player's edit stretches that volume.</summary>
    static TerrainSize Stretched(TerrainSize size, Volume own, Volume edited)
    {
        var (full, was, now) = (Extent(size.Footprint), Extent(own.Footprint), Extent(edited.Footprint));
        return new TerrainSize(Footprint.Rect(full.X * now.X / was.X, full.Y * now.Y / was.Y), size.Top * edited.Top / own.Top, size.Bottom);
    }

    static Point2 Extent(Footprint f) => f.Kind == FootprintKind.Circle ? new Point2(2 * f.A, 2 * f.A) : new Point2(f.A, f.B);
}
