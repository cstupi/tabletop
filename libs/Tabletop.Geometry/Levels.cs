namespace Tabletop.Geometry;

/// <summary>What a move may climb: the most a step between two surfaces rises or drops, and, `To`, the height asked for where the move ends (the
/// level nearest it there); null takes whichever level the shortest path gets to.</summary>
public sealed record Climb(double Step, double? To = null);

/// <summary>
/// Terrain a model stands on, under and inside. A raised Solid (its own bottom above its piece's base: a deck, an upper floor) is climbed over its
/// edge, passed beneath, and holds a model only where the whole base is on it; a Solid from its piece's base (a hill, a ramp) holds any base that
/// touches it.
/// </summary>
public static class Levels
{
    /// <summary>Raised tops at one height count as one floor across a gap no wider than this.</summary>
    public const double Joint = 0.25;
    /// <summary>What a base may stand off a floor by rounding.</summary>
    const double Slack = 1e-3;

    /// <summary>A Solid whose bottom is above its piece's base.</summary>
    public static bool IsRaised(this WorldVolume v) => v.Volume.Kind == VolumeKind.Solid && v.Volume.Bottom > Tolerance.Distance;

    internal static bool Impassable(this WorldVolume v) => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable);

    /// <summary>A raised Solid a model may stand on.</summary>
    internal static bool IsFloor(this WorldVolume v) => v.IsRaised() && !v.Impassable();

    /// <summary>
    /// Whether the model, resting at its own height, may end its move there: on the table, on any Solid from its piece's base that it touches, or with its
    /// whole base on raised tops at that height, those within Joint of each other counting as one.
    /// </summary>
    public static bool Supported(PlacedModel at, IReadOnlyList<WorldVolume> volumes)
    {
        var height = at.Bottom();
        if (height <= Tolerance.Distance) return true;
        List<WorldVolume>? floors = null;
        foreach (var v in volumes)
            if (v.Volume.Kind == VolumeKind.Solid && !v.Impassable() && Math.Abs(v.WorldTop() - height) <= Tolerance.Distance && v.IsRaised()) (floors ??= []).Add(v);
        if (floors is null) return true;
        var footing = at.BaseOutline();
        foreach (var v in volumes)
            if (v.Volume.Kind == VolumeKind.Solid && !v.IsRaised() && !v.Impassable() && Math.Abs(v.WorldTop() - height) <= Tolerance.Distance
                && Outline.InteriorsIntersect(footing, v.WorldOutline())) return true;
        return Holds([.. floors.Select(v => v.WorldOutline())], footing);
    }

    /// <summary>
    /// The base lies wholly on these floors, gaps up to Joint between them closed: the base and every floor grown by half of Joint, nothing of the base is left
    /// outside the floors.
    /// </summary>
    internal static bool Holds(IReadOnlyList<Outline> floors, Outline footing)
    {
        var (centre, radius) = footing.BoundingCircle();
        var near = floors.Where(f => f.DistanceTo(centre) <= radius + Joint).ToList();
        if (near.Any(f => f.ContainsOutline(footing))) return true;
        if (near.Count == 0) return false;
        const double half = Joint / 2;
        List<List<Point2>> left = [Grown(footing)];
        foreach (var f in near)
        {
            var walls = f switch
            {
                PolygonOutline p => Sides(p.Vertices, half + Slack),
                CircleOutline c => Sides([.. Around(c.Centre, c.Radius, 48)], half + Slack),
                _ => throw new ArgumentOutOfRangeException(nameof(floors)),
            };
            left = [.. left.SelectMany(piece => Outside(piece, walls))];
            if (left.Count == 0) return true;
        }
        return false;
    }

    /// <summary>The outline grown by half of Joint, as a polygon.</summary>
    static List<Point2> Grown(Outline o) => o switch
    {
        CircleOutline c => [.. Around(c.Centre, c.Radius + Joint / 2, 48)],
        PolygonOutline p => [.. MoveShape.MinkowskiSum(p.Vertices, [.. Around(new Point2(0, 0), Joint / 2, 16)])],
        _ => throw new ArgumentOutOfRangeException(nameof(o)),
    };

    static IEnumerable<Point2> Around(Point2 centre, double radius, int sides) =>
        Enumerable.Range(0, sides).Select(i => centre + new Point2(Trig.Cos(2 * Math.PI * i / sides), Trig.Sin(2 * Math.PI * i / sides)) * radius);

    /// <summary>A counter-clockwise polygon's edges as lines pushed out by `by`: inside is N·p ≤ D.</summary>
    static List<(Point2 N, double D)> Sides(IReadOnlyList<Point2> polygon, double by)
    {
        var sides = new List<(Point2, double)>(polygon.Count);
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var e = polygon[i] - polygon[j];
            if (e.Length < Tolerance.Distance) continue;
            var n = new Point2(e.Y, -e.X) * (1 / e.Length);
            sides.Add((n, n.Dot(polygon[i]) + by));
        }
        return sides;
    }

    /// <summary>A convex piece less a convex region, as convex pieces: what lies past each side in turn.</summary>
    static IEnumerable<List<Point2>> Outside(List<Point2> piece, List<(Point2 N, double D)> sides)
    {
        foreach (var (n, d) in sides)
        {
            var past = Cut(piece, n * -1, -d);
            if (Area(past) > 1e-7) yield return past;
            piece = Cut(piece, n, d);
            if (Area(piece) <= 1e-7) yield break;
        }
    }

    /// <summary>The part of a convex polygon where N·p ≤ D.</summary>
    static List<Point2> Cut(List<Point2> polygon, Point2 n, double d)
    {
        var kept = new List<Point2>(polygon.Count + 1);
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            double a = n.Dot(polygon[j]) - d, b = n.Dot(polygon[i]) - d;
            if (a * b < 0) kept.Add(polygon[j] + (polygon[i] - polygon[j]) * (a / (a - b)));
            if (b <= 0) kept.Add(polygon[i]);
        }
        return kept;
    }

    static double Area(List<Point2> polygon)
    {
        double twice = 0;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++) twice += polygon[j].Cross(polygon[i]);
        return twice / 2;
    }

    /// <summary>Whether a move this long meets terrain that has levels: a raised Solid, or an impassable volume off its piece's base. Where none is in reach a
    /// move is the plan search (MoveSpace).</summary>
    public static bool Apply(PlacedModel start, double reach, IReadOnlyList<WorldVolume> surfaces, IReadOnlyList<WorldVolume> impassable)
    {
        foreach (var v in surfaces) if (v.IsRaised() && Distance.EdgeToEdge(start, v) <= reach + Tolerance.Distance) return true;
        foreach (var v in impassable) if (v.Volume.Bottom > Tolerance.Distance && Distance.EdgeToEdge(start, v) <= reach + Tolerance.Distance) return true;
        return false;
    }
}
