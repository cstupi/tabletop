namespace Tabletop.Geometry;

/// <summary>What a unit's models reach where they stand: how many are in cover terrain, and whether any is in difficult or dangerous ground.</summary>
public sealed record StandingMeasure(int CoverInside, bool Difficult, bool Dangerous);

/// <summary>
/// The terrain standing test in geometry (terrain standing spec), the one both clients run over a placement's ghosts against the volumes the server
/// names: a model is in cover with its whole base inside a cover volume (`wholeBase`, Containment.VolumesFullyContaining) or its base centre
/// (Containment.VolumesContaining); in difficult ground when its base touches one (Movement.VolumesOnPath along a path of no length, the server's
/// GfMoves.StandsIn); in dangerous ground when its base centre is inside one (the server's GfMoves.StandingInDangerous). The count needed is the server's.
/// </summary>
public static class Standing
{
    public static StandingMeasure Measure(IReadOnlyList<PlacedModel> models, IReadOnlyList<WorldVolume> cover, bool wholeBase, IReadOnlyList<WorldVolume> difficult,
        IReadOnlyList<WorldVolume> dangerous) =>
        new(cover.Count == 0 ? 0 : models.Count(m => (wholeBase ? Containment.VolumesFullyContaining(m, cover) : Containment.VolumesContaining(m, cover)).Count > 0),
            difficult.Count > 0 && models.Any(m => Movement.VolumesOnPath(m, [m.Placement.Position.Horizontal, m.Placement.Position.Horizontal], difficult).Count > 0),
            dangerous.Count > 0 && models.Any(m => Containment.VolumesContaining(m, dangerous).Count > 0));
}
