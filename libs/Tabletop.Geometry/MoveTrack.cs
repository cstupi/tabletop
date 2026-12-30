namespace Tabletop.Geometry;

/// <summary>A move over terrain with levels: the base centre's way with the height it rests at, a point wherever either changes and two at one place for a step up or
/// down. `Jump`: the index a jump starts at, the next being where it lands; what lies between is not gone through.</summary>
public sealed record MoveTrack(IReadOnlyList<Point3> Points, int? Jump = null)
{
    /// <summary>The way's stretches at one height; a move that goes nowhere is one of no length.</summary>
    internal IEnumerable<(Point2 A, Point2 B, double Height)> Legs()
    {
        for (var i = 0; i + 1 < Points.Count; i++)
        {
            var (a, b) = (Points[i], Points[i + 1]);
            if (i != Jump && Math.Abs(a.Z - b.Z) <= Tolerance.Distance) yield return (a.Horizontal, b.Horizontal, a.Z);
        }
        if (Points.Count > 0) yield return (Points[^1].Horizontal, Points[^1].Horizontal, Points[^1].Z);
    }
}
