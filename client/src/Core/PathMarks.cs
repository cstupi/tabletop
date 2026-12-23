using Tabletop.Geometry;

namespace Tabletop.Client.Core;

/// <summary>A boot print (every model but a vehicle), a tread link (a vehicle), or a dash of the line a jump is drawn as.</summary>
public enum MarkKind { Foot, Tread, Dash }

/// <summary>One mark along a move path: where it stands, the way it faces (along the route), whether it is a left print or on the left track, whether
/// the base touches dangerous ground there (a SweptPath stretch), its station, the walked length along the route, and its size, how many times the
/// shape's own size it draws (a print scales with the base; a tread link is 1).</summary>
public sealed record PathMark(MarkKind Kind, Point2 At, Yaw Facing, bool Left, bool Dangerous, double Station, double Size = 1);

/// <summary>
/// The marks a move path is drawn with (owner, 2026-11-22: "little footprints instead of traces of the base and lines. That way it shows movement.
/// Vehicles should show treads for their path"; "it should be based on the number of models. A single model shouldn't have a sea of footprints…
/// but instead a line of a pair of footprints"). A model leaves one trail: prints alternating left and right a stride apart, Gait either side of
/// the route, stride, gait and print size scaled with the base (SizeOf), following the measured route round whatever it bends round and turning
/// in place at each bend and where the model pivots at either end (owner: "if they had to pivot or go around something that has to be reflected
/// in their pathing"); a vehicle (ModelSlot.Vehicle) leaves two tracks of tread links a
/// TreadPitch apart at the base's width. A mark on a stretch where any part of the base touches a dangerous volume (SweptBase.Stretches) is
/// dangerous. A jump in the path (ModelPath.Jump) leaves no print: a dashed line runs from where it left to where it landed. Inches throughout; the shapes are drawn about the mark, +Y along its facing.
/// </summary>
public static class PathMarks
{
    /// <summary>An infantryman's (a 32 mm base, Reference across) prints this far apart along the route, Gait either side of it.</summary>
    public const double Stride = 0.4, Gait = 0.07, Reference = 32 / 25.4;
    /// <summary>A vehicle's tread links this far apart, each TrackWidth across.</summary>
    public const double TreadPitch = 0.22, TrackWidth = 0.32;

    /// <summary>A base's print size against an infantryman's: the square root of its mean width over Reference, held to 0.8–2, so a monster's
    /// prints are larger and further apart and never a carpet.</summary>
    public static double SizeOf(Base b) => Math.Clamp(Math.Sqrt(Math.Sqrt(b.A * b.B) / Reference), 0.8, 2);
    public static double StrideOf(Base b) => Stride * SizeOf(b);
    public static double GaitOf(Base b) => Gait * SizeOf(b);

    /// <summary>A right boot print as two outlines, sole then heel, toe along +Y; a left print is it mirrored in X.</summary>
    public static IReadOnlyList<IReadOnlyList<Point2>> Boot { get; } = [Oval(new(0.004, 0.05), 0.055, 0.1, 12), Oval(new(0, -0.1), 0.045, 0.05, 10)];

    /// <summary>One tread link: a bar across the track with a chevron's point along the facing.</summary>
    public static IReadOnlyList<Point2> TreadLink { get; } =
        [new(-TrackWidth / 2, -0.06), new(0, -0.02), new(TrackWidth / 2, -0.06), new(TrackWidth / 2, 0.02), new(0, 0.06), new(-TrackWidth / 2, 0.02)];

    static IReadOnlyList<Point2> Oval(Point2 c, double rx, double ry, int n) =>
        Enumerable.Range(0, n).Select(i => { var t = Math.Tau * i / n; return new Point2(c.X + rx * Trig.Cos(t), c.Y + ry * Trig.Sin(t)); }).ToList();

    /// <summary>A pivot or bend of feet: a print every TurnStep radians of it at most; a turn under PivotMin radians shows none.</summary>
    public const double TurnStep = Math.PI / 4, PivotMin = Math.PI / 18;

    /// <summary>A jump's dashes: each this long and wide, about DashPitch from one to the next.</summary>
    public const double DashLength = 0.6, DashWidth = 0.1, DashPitch = 0.9;

    /// <summary>One dash, along +Y.</summary>
    public static IReadOnlyList<Point2> Dash { get; } =
        [new(-DashWidth / 2, -DashLength / 2), new(DashWidth / 2, -DashLength / 2), new(DashWidth / 2, DashLength / 2), new(-DashWidth / 2, DashLength / 2)];

    /// <summary>A path's marks: along its route, turning in place from the start's facing and to the end's. With a jump, along the walk either side of it, and
    /// its dashes between: a model turns where its move ends and not at the jump.</summary>
    public static IReadOnlyList<PathMark> Of(ModelPath path, bool vehicle)
    {
        var (b, facing) = (path.Start.Body.Base, path.Start.Placement.Yaw);
        if (path.JumpAt is not { } at || path.Jump is not { } jump) return Of(path.Route, b, path.Stretches, vehicle, facing, path.End);
        IReadOnlyList<Point2> before = [.. path.Route.Take(at + 1)], after = [.. path.Route.Skip(at + 1)];
        var walked = SweptPath.Length(before);
        return
        [
            .. Of(before, b, [.. path.Stretches.Where(s => s.From < walked)], vehicle, facing),
            .. Dashes(jump.From, jump.To, walked),
            .. Of(after, b, [.. path.Stretches.Where(s => s.To >= walked).Select(s => new PathStretch(s.From - walked, s.To - walked))], vehicle, end: path.End)
                .Select(m => m with { Station = m.Station + walked }),
        ];
    }

    /// <summary>The dashes from one point to another, one at either end and the rest evenly between; all at the walk's `station`, which a jump adds nothing to.</summary>
    static IEnumerable<PathMark> Dashes(Point2 from, Point2 to, double station)
    {
        var length = from.DistanceTo(to);
        if (length <= 1e-9) return [];
        var dir = (to - from) * (1 / length);
        var run = Math.Max(0, length - DashLength);
        var gaps = Math.Max(1, (int)Math.Round(run / DashPitch));
        return Enumerable.Range(0, gaps + 1).Select(k => new PathMark(MarkKind.Dash, from + dir * (DashLength / 2 + run * k / gaps), YawOf(dir), false, false, station));
    }

    /// <summary>A route's marks. Each leg's prints face along it and the feet turn in place at a bend; given the model's `start` and `end`
    /// facings, they pivot in place at either end where they differ from the route's. A vehicle's tracks follow the route (Treads): its facing
    /// at either end is its ghost's, not the treads'.</summary>
    public static IReadOnlyList<PathMark> Of(IReadOnlyList<Point2> route, Base b, IReadOnlyList<PathStretch> stretches, bool vehicle,
        Yaw? start = null, Yaw? end = null)
    {
        if (vehicle) return Treads(route, b, stretches, start, end);
        var marks = new List<PathMark>();
        double walked = 0;
        var step = StrideOf(b);
        var size = SizeOf(b);
        var gait = GaitOf(b);
        // The next print's station and how many have been laid, carried over corners.
        var (station, count) = (step / 2, 0);
        Point2? before = null;
        for (var i = 1; i < route.Count; i++)
        {
            var leg = route[i] - route[i - 1];
            var length = leg.Length;
            if (length <= 1e-9) continue;
            var dir = leg * (1 / length);
            if (before is null && start is { } s) Pivot(route[i - 1], Facing(s), dir, walked, first: true);
            if (before is { } bend) Pivot(route[i - 1], bend, dir, walked, first: false, last: false);
            for (; station <= walked + length + 1e-9; station += step, count++)
                marks.Add(Mark(route[i - 1] + dir * (station - walked), dir, count, station));
            before = dir;
            walked += length;
        }
        if (before is { } lastDir && end is { } e) Pivot(route[^1], lastDir, Facing(e), walked, first: false);
        return marks;

        // Turning in place at `at` from one direction to another, a print every TurnStep: the start's pivot lays its first facing and stops
        // short of the route's, a bend lays only the facings between, the end's pivot runs on to the end's facing.
        void Pivot(Point2 at, Point2 from, Point2 to, double station, bool first, bool last = true)
        {
            var turn = Trig.Atan2(from.Cross(to), from.Dot(to));
            if (Math.Abs(turn) < PivotMin) return;
            var n = (int)Math.Ceiling(Math.Abs(turn) / TurnStep);
            var (lo, hi) = first ? (0, n - 1) : last ? (1, n) : (1, n - 1);
            for (var k = lo; k <= hi; k++) marks.Add(Mark(at, Turned(from, turn * k / n), count++, station));
        }

        PathMark Mark(Point2 on, Point2 dir, int count, double station)
        {
            var isLeft = count % 2 == 0;
            return new PathMark(MarkKind.Foot, on + new Point2(-dir.Y, dir.X) * (isLeft ? gait : -gait), YawOf(dir), isLeft, Dangerous(station, stretches), station, size);
        }
    }

    /// <summary>
    /// A vehicle's two tracks (owner, 2026-12-05: "The treads should follow the vehicle's path"; a tracked vehicle's turn print): the hull's centre
    /// runs the route with each corner turned on a curve of radius the gauge, so the outer track swings round and the inner track all but stops,
    /// the hull pivoting on it (a corner whose legs are too short for that takes the tightest curve that fits, and the inner track draws nothing
    /// while it backs round). The trail runs from the back of the hull where it stood to the back of where it stops (Trail), curving onto the route
    /// and into the end's facing where they differ. Each track a link every TreadPitch along it, facing its way along. No link turns in place at either end: the
    /// ghost shows the facing.
    /// </summary>
    static IReadOnlyList<PathMark> Treads(IReadOnlyList<Point2> route, Base b, IReadOnlyList<PathStretch> stretches, Yaw? start, Yaw? end)
    {
        var marks = new List<PathMark>();
        var lanes = Tracks(b.B);
        var gauge = lanes.Max();
        var path = Trail(route, b.A / 2, start, end, 2 * gauge);
        var routeLength = route.Zip(route.Skip(1), (p, q) => p.DistanceTo(q)).Sum();
        var legs = new List<Leg>();
        double walked = -b.A / 2;   // the route's station: the trail starts half a hull behind it
        for (var i = 1; i < path.Count; i++)
        {
            var leg = path[i].At - path[i - 1].At;
            if (leg.Length <= 1e-9) continue;
            legs.Add(new(path[i - 1].At, path[i].At, leg * (1 / leg.Length), leg.Length, walked, path[i].Smooth, path[i - 1].Smooth));
            walked += leg.Length;
        }
        if (legs.Count == 0) return marks;
        // Under the hull where it stops, at its facing.
        var (stopAt, stopAhead) = (route[^1], end is { } ye ? Facing(ye) : legs[^1].Dir);
        bool Under(Point2 p) => Math.Abs((p - stopAt).Dot(stopAhead)) < b.A / 2 - 1e-6 && Math.Abs((p - stopAt).Cross(stopAhead)) < b.B / 2 - 1e-6;
        // The ground in danger: a stretch is where the hull touched it, from its front reaching it to its back leaving it, so half a hull in
        // from either end (a graze shorter than the hull, its middle).
        var danger = stretches.Select(d => d.To - d.From > b.A ? new PathStretch(d.From + b.A / 2, d.To - b.A / 2)
            : new PathStretch((d.From + d.To) / 2 - TreadPitch / 2, (d.From + d.To) / 2 + TreadPitch / 2)).ToList();
        // Each corner's turn: how far back along each leg it starts, its radius and angle. A leg shared by two corners lends each half of itself.
        var turns = new List<(double Back, double Radius, double Angle)>();
        for (var i = 0; i + 1 < legs.Count; i++)
        {
            var (dir, next) = (legs[i].Dir, legs[i + 1].Dir);
            var angle = Trig.Atan2(dir.Cross(next), dir.Dot(next));
            if (legs[i].SmoothEnd) { turns.Add((0, 0, angle)); continue; }   // a point on a curve: no corner to turn
            var room = Math.Min(legs[i].Length * (i == 0 ? 1 : 0.5), legs[i + 1].Length * (i + 2 == legs.Count ? 1 : 0.5));
            var tan = Trig.Tan(Math.Abs(angle) / 2);
            var radius = tan <= 1e-9 ? gauge : Math.Min(gauge, room / tan);
            turns.Add((radius * tan, radius, angle));
        }
        foreach (var lane in lanes)
        {
            var line = Line(legs, turns, lane);
            for (var (k, along, at) = (1, 0.0, TreadPitch / 2); k < line.Count; along += (line[k].At - line[k - 1].At).Length, k++)
            {
                var (from, to) = (line[k - 1], line[k]);
                var length = (to.At - from.At).Length;
                if (length <= 1e-9) continue;
                if (!to.Drawn) { at = along + length + TreadPitch / 2; continue; }   // the inner track backing round a tight turn: no links
                var dir = (to.At - from.At) * (1 / length);
                for (; at <= along + length + 1e-9; at += TreadPitch)
                {
                    var t = (at - along) / length;
                    var ground = from.Station + (to.Station - from.Station) * t;
                    var on = from.At + dir * (at - along);
                    if (Under(on)) continue;                                             // the ghost stands on it
                    if (to.Curve && Clearance(on, legs) < Math.Abs(lane) - TreadPitch / 2) continue;   // folded back inside the hull's own path on a tight curve
                    marks.Add(new PathMark(MarkKind.Tread, on, YawOf(dir), lane > 0, Dangerous(ground, danger), Math.Clamp(ground, 0, routeLength)));
                }
            }
        }
        return marks;
    }

    /// <summary>One leg of the hull's centre path: its ends, direction, length, the route's station at its start, and whether its end is a point
    /// on a curve (Trail's blends), which the tracks run alongside rather than turning round as a corner, and whether its start is.</summary>
    readonly record struct Leg(Point2 From, Point2 To, Point2 Dir, double Length, double Station, bool SmoothEnd, bool SmoothStart);

    /// <summary>The hull's centre path its tracks are drawn along, so the trail runs from the back of the hull where it stood to the back of the
    /// hull where it stops (owner, 2026-12-05: "The treads should always end at the back of the vehicle"): from half a hull (`half`) behind the
    /// start along its facing, along the route, into the end's facing, less the last half a hull. Where a facing differs from the route at that
    /// end, a curve blends one into the other over a hull's length of the route (one curve from the start's back to the end's where the route is
    /// shorter than that), the blend into the end finishing on a straight `approach` long along the facing; its points are Smooth. A facing not
    /// given is the route's own at that end. A vehicle backing up (its route against its facing at both ends) is drawn as reversing: the trail
    /// runs from the front of where it stood to the front of where it stops.</summary>
    static List<(Point2 At, bool Smooth)> Trail(IReadOnlyList<Point2> route, double half, Yaw? start, Yaw? end, double approach)
    {
        var points = new List<Point2>();
        foreach (var p in route) if (points.Count == 0 || p.DistanceTo(points[^1]) > 1e-9) points.Add(p);
        var path = new List<(Point2 At, bool Smooth)>();
        if (points.Count < 2) return path;
        var stations = new List<double> { 0 };
        for (var i = 1; i < points.Count; i++) stations.Add(stations[^1] + points[i].DistanceTo(points[i - 1]));
        var total = stations[^1];
        var first = (points[1] - points[0]) * (1 / (points[1] - points[0]).Length);
        var last = (points[^1] - points[^2]) * (1 / (points[^1] - points[^2]).Length);
        var from = start is { } s ? Facing(s) : first;
        var into = end is { } e ? Facing(e) : last;
        // Backing up (the route runs against the facing at both ends, by more than 120°): the vehicle reverses, its tracks run straight along the
        // route, and the trail ends at the hull's front, the end it backs away from.
        if (from.Dot(first) < -0.5 && into.Dot(last) < -0.5) (from, into) = (from * -1, into * -1);
        static bool Differs(Point2 a, Point2 b) => Math.Abs(Trig.Atan2(a.Cross(b), a.Dot(b))) > Math.PI / 90;
        var (blendIn, blendOut) = (Differs(from, first), Differs(last, into));
        var back = points[0] - from * half;
        var stop = points[^1] - into * half;
        var lineUp = stop - into * approach;   // a blend into the end comes in straight along the facing from here
        // A blend runs over a hull's length of the route, and twice as far again as the back stands off the route's line, so it has room to swing
        // round to it.
        var joinIn = blendIn ? Math.Min(2 * half + 2 * Math.Abs((back - points[0]).Cross(first)), total) : 0;
        var joinOut = blendOut ? Math.Max(total - 2 * half - approach - 2 * Math.Abs((stop - points[^1]).Cross(last)), 0) : total;
        if (blendIn && (blendOut && joinIn >= joinOut || joinIn > total - half - approach))
        {
            // Too short a route for a blend and a straight end: one curve from the back where it stood into the facing where it stops.
            Curve(path, back, from, lineUp, into);
            path.Add((stop, false));
            return path;
        }
        if (blendIn) { var (at, dir) = On(joinIn); Curve(path, back, from, at, dir); }
        else path.Add((back, false));
        for (var i = 0; i < points.Count - 1; i++)
            if (stations[i] > joinIn + 1e-9 && stations[i] < joinOut - 1e-9 || !blendIn && i == 0) path.Add((points[i], false));
        if (blendOut)
        {
            var (at, dir) = On(joinOut);
            if (path.Count == 0 || path[^1].At.DistanceTo(at) > 1e-9) path.Add((at, true));
            Curve(path, at, dir, lineUp, into, skipFirst: true);
            path.Add((stop, false));
            return path;
        }
        path.Add((points[^1], false));
        // The last half a hull is under it where it stops.
        for (var cut = half; cut > 1e-9 && path.Count >= 2;)
        {
            var leg = path[^1].At - path[^2].At;
            if (leg.Length > cut) { path[^1] = (path[^2].At + leg * ((leg.Length - cut) / leg.Length), false); break; }
            cut -= leg.Length; path.RemoveAt(path.Count - 1);
        }
        return path;

        // The route's point and direction at a station along it.
        (Point2 At, Point2 Dir) On(double station)
        {
            var i = 1;
            while (i < points.Count - 1 && stations[i] < station) i++;
            var dir = (points[i] - points[i - 1]) * (1 / (points[i] - points[i - 1]).Length);
            return (points[i - 1] + dir * (station - stations[i - 1]), dir);
        }
    }

    /// <summary>How far, against the chord, a blend's curve holds its facing at either end: lower turns sooner and bulges less.</summary>
    const double Tangent = 0.6;

    /// <summary>A curve leaving `a` along `da` and arriving at `b` along `db` (a cubic Hermite, each tangent Tangent of the chord), a point every
    /// quarter inch; its inner points are Smooth, its ends not.</summary>
    static void Curve(List<(Point2 At, bool Smooth)> path, Point2 a, Point2 da, Point2 b, Point2 db, bool skipFirst = false)
    {
        var chord = (b - a).Length;
        var reach = chord * Tangent;
        var n = Math.Max(4, (int)Math.Ceiling(chord / 0.25));
        for (var k = skipFirst ? 1 : 0; k <= n; k++)
        {
            var t = (double)k / n; var (t2, t3) = (t * t, t * t * t);
            var at = a * (2 * t3 - 3 * t2 + 1) + da * (reach * (t3 - 2 * t2 + t)) + b * (-2 * t3 + 3 * t2) + db * (reach * (t3 - t2));
            path.Add((at, k > 0 && k < n));
        }
    }

    /// <summary>One track's line under the hull's centre path, with the route's station at each point and whether the stretch up to it is drawn:
    /// each leg's straight at `lane` (+ to the left) from it, and round each corner's turn a point every eighth of a TreadPitch of the hull's turn
    /// (none for the track the hull pivots on, the inner track of a turn at the gauge or tighter, which stands still or backs round).</summary>
    static List<(Point2 At, double Station, bool Drawn, bool Curve)> Line(List<Leg> legs, List<(double Back, double Radius, double Angle)> turns, double lane)
    {
        static Point2 Left(Point2 d) => new(-d.Y, d.X);
        var line = new List<(Point2 At, double Station, bool Drawn, bool Curve)> { (legs[0].From + Left(legs[0].Dir) * lane, legs[0].Station, true, false) };
        for (var i = 0; i < legs.Count; i++)
        {
            var (_, to, dir, length, station, smooth, _) = legs[i];
            if (i == legs.Count - 1) { line.Add((to + Left(dir) * lane, station + length, true, legs[i].SmoothStart)); break; }
            var (back, radius, angle) = turns[i];
            var corner = station + length;
            if (smooth)
            {
                // A point on a curve: the track runs alongside it, offset along the bisector of the two legs; on the inside of a bend tighter
                // than its gauge it backs round, and draws nothing.
                var bisector = Left(dir + legs[i + 1].Dir);
                var bend = Math.Abs(angle) <= 1e-9 ? double.PositiveInfinity : (length + legs[i + 1].Length) / 2 / Math.Abs(angle);
                var inside = lane * angle > 0 && bend < Math.Abs(lane);
                var beside = to + bisector * (lane / Math.Max(bisector.Length, 1e-9) / Math.Max(Trig.Cos(angle / 2), 0.5));
                var backwards = (beside - line[^1].At).Dot(dir) < 0;   // where the hull turns tighter than this track's offset, it runs backwards
                line.Add((beside, corner, !inside && !backwards, true));
                continue;
            }
            if (Math.Abs(angle) < 1e-9) continue;
            var start = to - dir * back;
            line.Add((start + Left(dir) * lane, corner - back, true, legs[i].SmoothStart));
            var side = Math.Sign(angle);
            var centre = start + Left(dir) * (radius * side);             // the hull turns about this point
            var own = radius - lane * side;                                // this track's radius round it: less than nothing backs round
            if (own <= TrackWidth / 2)
            {
                // The track the hull pivots on stands still (or backs round a tighter turn): nothing drawn until the next leg.
                line.Add((centre - Left(legs[i + 1].Dir) * (radius * side) + Left(legs[i + 1].Dir) * lane, corner + back, false, false));
                continue;
            }
            var n = Math.Max(1, (int)Math.Ceiling(Math.Abs(angle) * Math.Max(own, radius) / (TreadPitch / 8)));
            for (var k = 1; k <= n; k++)
            {
                var heading = Turned(dir, angle * k / n);
                line.Add((centre - Left(heading) * (radius * side) + Left(heading) * lane, corner - back + 2 * back * k / n, true, false));
            }
        }
        return line;
    }

    /// <summary>How far a point is from the hull's centre path: the nearest point of any leg.</summary>
    static double Clearance(Point2 at, List<Leg> legs) => legs.Min(l =>
    {
        var d = l.To - l.From;
        return at.DistanceTo(l.From + d * Math.Clamp((at - l.From).Dot(d) / d.Dot(d), 0, 1));
    });

    /// <summary>A direction's yaw: +Y is 0, counter-clockwise.</summary>
    static Yaw YawOf(Point2 dir) => new(Trig.Atan2(-dir.X, dir.Y) * 180 / Math.PI);

    /// <summary>The direction a facing points: yaw 0 along +Y, counter-clockwise.</summary>
    static Point2 Facing(Yaw yaw)
    {
        var (s, c) = (Trig.Sin(yaw.Degrees * Math.PI / 180), Trig.Cos(yaw.Degrees * Math.PI / 180));
        return new(-s, c);
    }

    /// <summary>A vehicle's two tracks' offsets across the path (+ to the left), their links inside its width.</summary>
    static IReadOnlyList<double> Tracks(double width)
    {
        var track = width / 2 - TrackWidth / 2;
        return track > TrackWidth / 2 ? [-track, track] : [-width / 4, width / 4];
    }

    /// <summary>A direction turned counter-clockwise by `radians`.</summary>
    static Point2 Turned(Point2 d, double radians)
    {
        var (s, c) = (Trig.Sin(radians), Trig.Cos(radians));
        return new(d.X * c - d.Y * s, d.X * s + d.Y * c);
    }

    static bool Dangerous(double station, IReadOnlyList<PathStretch> stretches) =>
        stretches.Any(s => station >= s.From - 1e-9 && station <= s.To + 1e-9);
}
