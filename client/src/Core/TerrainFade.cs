using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Client.Core;

/// <summary>
/// Which terrain pieces draw see-through so the models in them show (issue #129): a piece fades while a model or placement ghost stands in
/// one of its volumes that hides a model, cover or sight-blocking terrain (a forest, a ruin), or beneath one of its raised Solids (Levels.Beneath: a deck, an upper floor). A hill, a swamp or a wall a model stands on or
/// beside hides nothing and keeps its look. In is <see cref="Containment.VolumesContaining"/>: the base centre inside the footprint, the base
/// within the volume's heights. Client only: the rules never read it.
/// </summary>
public static class TerrainFade
{
    /// <summary>A faded piece's mesh: this see-through (0 opaque, 1 gone), per instance.</summary>
    public const float Transparency = 0.85f;

    /// <summary>The volumes a model standing in would be hidden by.</summary>
    public static bool Hides(TerrainDeclarations d) => (d & (TerrainDeclarations.Cover | TerrainDeclarations.BlocksLineOfSight)) != 0;

    /// <summary>The pieces at least one of the models stands in or beneath, by placement id.</summary>
    public static IReadOnlySet<Guid> Occupied(IReadOnlyList<TerrainPlacement> terrain, IReadOnlyList<PlacedModel> models)
    {
        var occupied = new HashSet<Guid>();
        if (models.Count == 0) return occupied;
        foreach (var t in terrain)
        {
            var volumes = t.WorldVolumes();
            var hiding = volumes.Where(v => Hides(v.Volume.Declarations) && v.Volume.Kind != VolumeKind.Solid).ToList();
            if (models.Any(m => volumes.Any(v => Levels.Beneath(m, v)))) { occupied.Add(t.Id); continue; }
            if (hiding.Count > 0 && models.Any(m => Containment.VolumesContaining(m, hiding).Count > 0)) occupied.Add(t.Id);
        }
        return occupied;
    }
}
