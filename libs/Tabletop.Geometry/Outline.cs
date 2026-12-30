using System.Runtime.CompilerServices;

namespace Tabletop.Geometry;

/// <summary>A closed convex outline on the table plane in world coordinates. Every base and every footprint becomes one of these.</summary>
internal abstract record Outline
{
    /// <summary>Boundary inclusive.</summary>
    public abstract bool Contains(Point2 p);
    /// <summary>Distance from p to the boundary, whether p is inside or outside.</summary>
    public abstract double BoundaryDistance(Point2 p);
    /// <summary>Nearest point of the outline to p; p itself when inside.</summary>
    public abstract Point2 ClosestPointTo(Point2 p);
    public double DistanceTo(Point2 p) => Contains(p) ? 0 : ClosestPointTo(p).DistanceTo(p);
    /// <summary>Does the segment a–b touch the outline anywhere.</summary>
    public abstract bool IntersectsSegment(Point2 a, Point2 b);
    /// <summary>Points on the boundary, for sampling sight lines.</summary>
    public abstract IReadOnlyList<Point2> BoundaryPoints(int count);
    /// <summary>Translates the whole outline by delta; vertex order (and so winding) is preserved.</summary>
    internal abstract Outline Shift(Point2 delta);

    /// <summary>A circle guaranteed to contain the whole outline, for cheap rejection before an exact test.</summary>
    internal (Point2 Centre, double Radius) BoundingCircle() => this switch
    {
        CircleOutline c => (c.Centre, c.Radius),
        PolygonOutline p => PolygonBoundingCircle(p),
        _ => throw new ArgumentOutOfRangeException(),
    };

    static (Point2 Centre, double Radius) PolygonBoundingCircle(PolygonOutline p)
    {
        var centre = new Point2(p.Vertices.Average(v => v.X), p.Vertices.Average(v => v.Y));
        var radius = p.Vertices.Max(v => v.DistanceTo(centre));
        return (centre, radius);
    }

    /// <summary>The whole of inner lies inside this outline. Both convex.</summary>
    public bool ContainsOutline(Outline inner) => inner switch
    {
        CircleOutline c => Contains(c.Centre) && BoundaryDistance(c.Centre) >= c.Radius - Tolerance.Distance,
        PolygonOutline p => p.Vertices.All(Contains),
        _ => throw new ArgumentOutOfRangeException(nameof(inner)),
    };

    /// <summary>Shortest gap between two outlines and the points it is measured between. 0 when they touch or overlap.</summary>
    public static (double Distance, Point2 OnA, Point2 OnB) Separation(Outline a, Outline b)
    {
        switch (a, b)
        {
            case (CircleOutline ca, CircleOutline cb):
            {
                var d = cb.Centre - ca.Centre;
                var len = d.Length;
                var u = len < Tolerance.Distance ? new Point2(1, 0) : d * (1 / len);
                return (Math.Max(0, len - ca.Radius - cb.Radius), ca.Centre + u * ca.Radius, cb.Centre - u * cb.Radius);
            }
            case (CircleOutline c, PolygonOutline p):
            {
                var (dist, onP, onC) = CircleToPolygon(c, p);
                return (dist, onC, onP);
            }
            case (PolygonOutline p, CircleOutline c):
            {
                var (dist, onP, onC) = CircleToPolygon(c, p);
                return (dist, onP, onC);
            }
            case (PolygonOutline pa, PolygonOutline pb):
                return PolygonToPolygon(pa, pb);
            default:
                throw new ArgumentOutOfRangeException(nameof(a));
        }
    }

    static (double, Point2 OnPolygon, Point2 OnCircle) CircleToPolygon(CircleOutline c, PolygonOutline p)
    {
        if (p.Contains(c.Centre)) return (0, c.Centre, c.Centre);
        var q = p.ClosestBoundaryPoint(c.Centre);
        var d = q - c.Centre;
        var len = d.Length;
        return (Math.Max(0, len - c.Radius), q, c.Centre + d * (c.Radius / len));
    }

    static (double, Point2, Point2) PolygonToPolygon(PolygonOutline a, PolygonOutline b)
    {
        var best = (Distance: double.PositiveInfinity, OnA: a.Vertices[0], OnB: b.Vertices[0]);
        foreach (var v in a.Vertices)
        {
            var q = b.ClosestBoundaryPoint(v);
            var d = v.DistanceTo(q);
            if (d < best.Distance) best = (d, v, q);
        }
        foreach (var v in b.Vertices)
        {
            var q = a.ClosestBoundaryPoint(v);
            var d = v.DistanceTo(q);
            if (d < best.Distance) best = (d, q, v);
        }
        return InteriorsIntersect(a, b) ? (0, best.OnA, best.OnB) : best;
    }

    /// <summary>The two overlap with positive area. Touching edges do not count.</summary>
    public static bool InteriorsIntersect(Outline a, Outline b) => (a, b) switch
    {
        (CircleOutline ca, CircleOutline cb) => ca.Centre.DistanceTo(cb.Centre) < ca.Radius + cb.Radius - Tolerance.Distance,
        (CircleOutline c, PolygonOutline p) => p.DistanceTo(c.Centre) < c.Radius - Tolerance.Distance,
        (PolygonOutline p, CircleOutline c) => p.DistanceTo(c.Centre) < c.Radius - Tolerance.Distance,
        (PolygonOutline pa, PolygonOutline pb) => PolygonOutline.SeparatingAxisTest(pa, pb),
        _ => throw new ArgumentOutOfRangeException(nameof(a)),
    };

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    /// <summary>How deep two outlines whose interiors meet are in each other: the shortest shift that parts them.</summary>
    internal static double Depth(Outline a, Outline b) => (a, b) switch
    {
        (CircleOutline c, CircleOutline d) => c.Radius + d.Radius - c.Centre.DistanceTo(d.Centre),
        (CircleOutline c, PolygonOutline p) => c.Radius + (p.Contains(c.Centre) ? 1 : -1) * p.BoundaryDistance(c.Centre),
        (PolygonOutline p, CircleOutline c) => Depth(c, p),
        (PolygonOutline p, PolygonOutline q) => PolygonOutline.Depth(p, q),
        _ => throw new ArgumentOutOfRangeException(nameof(a)),
    };

    internal static Point2 ClosestOnSegment(Point2 a, Point2 b, Point2 p)
    {
        var ab = b - a;
        var l2 = ab.Dot(ab);
        if (l2 < Tolerance.Distance * Tolerance.Distance) return a;
        return a + ab * Math.Clamp((p - a).Dot(ab) / l2, 0, 1);
    }

    internal static bool SegmentsIntersect(Point2 p1, Point2 p2, Point2 q1, Point2 q2)
    {
        var d1 = (q2 - q1).Cross(p1 - q1);
        var d2 = (q2 - q1).Cross(p2 - q1);
        var d3 = (p2 - p1).Cross(q1 - p1);
        var d4 = (p2 - p1).Cross(q2 - p1);
        if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0))) return true;
        return Polygon.OnSegment(q1, q2, p1) || Polygon.OnSegment(q1, q2, p2) || Polygon.OnSegment(p1, p2, q1) || Polygon.OnSegment(p1, p2, q2);
    }
}

internal sealed record CircleOutline(Point2 Centre, double Radius) : Outline
{
    public override bool Contains(Point2 p) => Centre.DistanceTo(p) <= Radius + Tolerance.Distance;
    public override double BoundaryDistance(Point2 p) => Math.Abs(Centre.DistanceTo(p) - Radius);
    public override Point2 ClosestPointTo(Point2 p)
    {
        var d = p - Centre;
        var len = d.Length;
        return len <= Radius + Tolerance.Distance ? p : Centre + d * (Radius / len);
    }
    public override bool IntersectsSegment(Point2 a, Point2 b) => Centre.DistanceTo(ClosestOnSegment(a, b, Centre)) <= Radius + Tolerance.Distance;
    public override IReadOnlyList<Point2> BoundaryPoints(int count) => Enumerable.Range(0, count)
        .Select(i => { var t = 2 * Math.PI * i / count; return Centre + new Point2(Trig.Cos(t), Trig.Sin(t)) * Radius; })
        .ToList();
    internal override Outline Shift(Point2 delta) => new CircleOutline(Centre + delta, Radius);
}

/// <summary>A convex polygon. The constructor orders the vertices counter-clockwise.</summary>
internal sealed record PolygonOutline : Outline
{
    public IReadOnlyList<Point2> Vertices { get; }

    public PolygonOutline(IReadOnlyList<Point2> vertices)
    {
        if (vertices.Count < 3) throw new ArgumentException("A polygon outline needs at least three vertices.", nameof(vertices));
        var twiceArea = TwiceArea(vertices);
        if (Math.Abs(twiceArea) < Tolerance.Distance) throw new ArgumentException("A polygon outline needs positive area.", nameof(vertices));
        Vertices = twiceArea < 0 ? vertices.Reverse().ToList() : vertices.ToList();
    }

    /// <summary>The constructor's own test, asked without constructing: three vertices or more, and twice the area at least Tolerance.Distance, or at least a caller's larger minimum.</summary>
    internal static bool Builds(IReadOnlyList<Point2> vertices, double minTwiceArea = Tolerance.Distance) => vertices.Count >= 3 && Math.Abs(TwiceArea(vertices)) >= minTwiceArea;

    static double TwiceArea(IReadOnlyList<Point2> vertices)
    {
        double twiceArea = 0;
        for (int i = 0, j = vertices.Count - 1; i < vertices.Count; j = i++) twiceArea += vertices[j].Cross(vertices[i]);
        return twiceArea;
    }

    public override bool Contains(Point2 p)
    {
        for (int i = 0, j = Vertices.Count - 1; i < Vertices.Count; j = i++)
            if ((Vertices[i] - Vertices[j]).Cross(p - Vertices[j]) < -Tolerance.Distance) return false;
        return true;
    }

    public Point2 ClosestBoundaryPoint(Point2 p)
    {
        var best = Vertices[0];
        var bestD = double.PositiveInfinity;
        for (int i = 0, j = Vertices.Count - 1; i < Vertices.Count; j = i++)
        {
            var q = ClosestOnSegment(Vertices[j], Vertices[i], p);
            var d = q.DistanceTo(p);
            if (d < bestD) { bestD = d; best = q; }
        }
        return best;
    }

    public override double BoundaryDistance(Point2 p) => ClosestBoundaryPoint(p).DistanceTo(p);
    public override Point2 ClosestPointTo(Point2 p) => Contains(p) ? p : ClosestBoundaryPoint(p);

    public override bool IntersectsSegment(Point2 a, Point2 b)
    {
        if (Contains(a) || Contains(b)) return true;
        for (int i = 0, j = Vertices.Count - 1; i < Vertices.Count; j = i++)
            if (SegmentsIntersect(a, b, Vertices[j], Vertices[i])) return true;
        return false;
    }

    /// <summary>Every vertex and every edge midpoint; count is ignored (the polygon decides).</summary>
    public override IReadOnlyList<Point2> BoundaryPoints(int count)
    {
        var pts = new List<Point2>(Vertices.Count * 2);
        for (int i = 0, j = Vertices.Count - 1; i < Vertices.Count; j = i++)
        {
            pts.Add(Vertices[i]);
            pts.Add((Vertices[i] + Vertices[j]) * 0.5);
        }
        return pts;
    }

    internal override Outline Shift(Point2 delta) => new PolygonOutline(Vertices.Select(v => v + delta).ToList());

    internal static bool SeparatingAxisTest(PolygonOutline a, PolygonOutline b)
    {
        foreach (var axis in Axes(a).Concat(Axes(b)))
        {
            var (minA, maxA) = Project(a, axis);
            var (minB, maxB) = Project(b, axis);
            if (maxA <= minB + Tolerance.Distance || maxB <= minA + Tolerance.Distance) return false;
        }
        return true;
    }

    /// <summary>The least any edge's axis would have to move one of two overlapping polygons to part them.</summary>
    internal static double Depth(PolygonOutline a, PolygonOutline b)
    {
        var least = double.PositiveInfinity;
        foreach (var axis in Axes(a).Concat(Axes(b)))
        {
            var (minA, maxA) = Project(a, axis);
            var (minB, maxB) = Project(b, axis);
            least = Math.Min(least, Math.Min(maxA - minB, maxB - minA));
        }
        return least;
    }

    /// <summary>SeparatingAxisTest's answer, the same in any axis order (an axis separates or none does), with each polygon's edges facing the
    /// other (along `toward`, from a to b, and back) tried first, where a separating axis most likely is.</summary>
    internal static bool SeparatingAxisTest(PolygonOutline a, PolygonOutline b, Point2 toward) =>
        !Separates(a, a, b, toward) && !Separates(b, a, b, new Point2(-toward.X, -toward.Y));

    /// <summary>An axis of one of `edges`' edges separates a and b; the edges in order from the one whose outward normal points most along
    /// `toward`, then alternately either side of it.</summary>
    static bool Separates(PolygonOutline edges, PolygonOutline a, PolygonOutline b, Point2 toward)
    {
        var v = edges.Vertices;
        var n = v.Count;
        var first = 0;
        var most = double.NegativeInfinity;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            var e = v[i] - v[j];
            var facing = e.Y * toward.X - e.X * toward.Y;                   // a counter-clockwise edge's outward normal, along toward
            if (facing > most) { most = facing; first = i; }
        }
        for (var k = 0; k < n; k++)
        {
            var i = (first + (k + 1) / 2 * (k % 2 == 0 ? -1 : 1) + n) % n;
            var e = v[i] - v[(i + n - 1) % n];
            if (e.Length < Tolerance.Distance) continue;
            var axis = new Point2(-e.Y, e.X) * (1 / e.Length);
            var (minA, maxA) = Project(a, axis);
            var (minB, maxB) = Project(b, axis);
            if (maxA <= minB + Tolerance.Distance || maxB <= minA + Tolerance.Distance) return true;
        }
        return false;
    }

    static IEnumerable<Point2> Axes(PolygonOutline p)
    {
        for (int i = 0, j = p.Vertices.Count - 1; i < p.Vertices.Count; j = i++)
        {
            var e = p.Vertices[i] - p.Vertices[j];
            if (e.Length < Tolerance.Distance) continue;
            yield return new Point2(-e.Y, e.X) * (1 / e.Length);
        }
    }

    static (double Min, double Max) Project(PolygonOutline p, Point2 axis)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (var v in p.Vertices) { var d = v.Dot(axis); min = Math.Min(min, d); max = Math.Max(max, d); }
        return (min, max);
    }
}
