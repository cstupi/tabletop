namespace Tabletop.Geometry;

public static partial class SweptPath
{
    /// <summary>Of a move over terrain with levels (MoveCheck.Track, MovePath.Track): the footprints with the heights they rest at, and only the dangerous volumes the base meets in
    /// height too. Of its points and its jump when there is no track.</summary>
    public static SweptBase Of(PlacedModel start, MoveTrack? track, IReadOnlyList<Point2> path, int? jump, IReadOnlyList<WorldVolume> dangerous)
    {
        if (track is null) return Of(start, path, jump, dangerous);
        var origin = start.Placement.Position.Horizontal;
        var footing = start.BaseOutline();
        // The walk as its legs at one height, each from where along the walked length it starts.
        var legs = new List<(Point2 A, Point2 B, double Height, double From, double Length)>();
        double total = 0;
        foreach (var (a, b, height) in track.Legs()) { var length = a.DistanceTo(b); legs.Add((a, b, height, total, length)); total += length; }
        var met = new List<(WorldVolume Volume, MoveShape Shape, PathStretch Stretch)>();
        foreach (var v in dangerous.DistinctBy(v => v.Id))
        {
            var shape = MoveShape.Of(v.WorldOutline(), footing, origin);
            double from = double.PositiveInfinity, to = 0;
            foreach (var l in legs)
            {
                if (!Meets(v, l.Height)) continue;
                if (l.Length > Tolerance.Distance && shape.Interval(l.A, l.B) is var (t0, t1)) { from = Math.Min(from, l.From + Math.Max(0, t0) * l.Length); to = Math.Max(to, l.From + Math.Min(1, t1) * l.Length); }
                else if (shape.Holds(l.A)) { from = Math.Min(from, l.From); to = Math.Max(to, l.From); }
            }
            if (from <= to) met.Add((v, shape, new PathStretch(from, to)));
        }
        var spacing = Math.Max(start.Body.Base.A, 0.25);
        var stations = new List<double>();
        for (var s = 0.0; s < total - Tolerance.Distance; s += spacing) stations.Add(s);
        stations.Add(total);
        foreach (var m in met) stations.Add((m.Stretch.From + m.Stretch.To) / 2);
        stations.Sort();
        return new SweptBase([.. stations.Select(Footprint)], [.. met.Select(m => m.Volume.Id)], [.. met.Select(m => m.Stretch)]);

        bool Meets(WorldVolume v, double height) => height <= v.WorldTop() + Tolerance.Distance && height + start.Body.Height >= v.WorldBottom() - Tolerance.Distance;
        PathFootprint Footprint(double s)
        {
            var l = legs.FirstOrDefault(l => s <= l.From + l.Length, legs[^1]);
            var at = l.Length <= 0 ? l.A : l.A + (l.B - l.A) * ((s - l.From) / l.Length);
            return new PathFootprint(at, met.Any(m => Meets(m.Volume, l.Height) && m.Shape.Holds(at)), l.Height);
        }
    }
}
