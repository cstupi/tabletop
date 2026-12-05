using Tabletop.Geometry;

namespace Tabletop.Client.Core;

/// <summary>A boot print (every model but a vehicle) or a tread link (a vehicle).</summary>
public enum MarkKind { Foot, Tread }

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
/// dangerous. Inches throughout; the shapes are drawn about the mark, +Y along its facing.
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
        Enumerable.Range(0, n).Select(i => { var t = Math.Tau * i / n; return new Point2(c.X + rx * Math.Cos(t), c.Y + ry * Math.Sin(t)); }).ToList();

    /// <summary>A pivot or bend of feet: a print every TurnStep radians of it at most; a turn under PivotMin radians shows none.</summary>
    public const double TurnStep = Math.PI / 4, PivotMin = Math.PI / 18;

    /// <summary>A path's marks: along its route, turning in place from the start's facing and to the end's.</summary>
    public static IReadOnlyList<PathMark> Of(ModelPath path, bool vehicle) =>
        Of(path.Route, path.Start.Body.Base, path.Stretches, vehicle, path.Start.Placement.Yaw, path.End);

    /// <summary>A route's marks. Each leg's prints face along it and the feet turn in place at a bend; given the model's `start` and `end`
    /// facings, they pivot in place at either end where they differ from the route's. A vehicle's tracks follow the route (Treads): its facing
    /// at either end is its ghost's, not the treads'.</summary>
    public static IReadOnlyList<PathMark> Of(IReadOnlyList<Point2> route, Base b, IReadOnlyList<PathStretch> stretches, bool vehicle,
        Yaw? start = null, Yaw? end = null)
    {
        if (vehicle) return Treads(route, b, stretches);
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
            var turn = Math.Atan2(from.Cross(to), from.Dot(to));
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
    /// A vehicle's two tracks (owner, 2026-12-05: "The treads should follow the vehicle's path"; both treads on every leg): each runs the length
    /// of every leg at its gauge, a link every TreadPitch along it. On the outside of a bend a track swings round the corner; on the inside it is
    /// cut where its two legs meet, and on a turn sharper than SharpTurn, or one whose legs are too short to meet on, both legs run whole to the
    /// corner, crossing as a vehicle's own tracks do. No link turns in place at either end: the ghost shows the facing.
    /// </summary>
    static IReadOnlyList<PathMark> Treads(IReadOnlyList<Point2> route, Base b, IReadOnlyList<PathStretch> stretches)
    {
        var legs = new List<(Point2 From, Point2 To, Point2 Dir, double Station)>();
        double walked = 0;
        for (var i = 1; i < route.Count; i++)
        {
            var leg = route[i] - route[i - 1];
            if (leg.Length <= 1e-9) continue;
            legs.Add((route[i - 1], route[i], leg * (1 / leg.Length), walked));
            walked += leg.Length;
        }
        var marks = new List<PathMark>();
        if (legs.Count == 0) return marks;
        foreach (var lane in Tracks(b.B))
        {
            var line = Offset(legs, lane);
            for (var (k, along, at) = (1, 0.0, TreadPitch / 2); k < line.Count; along += (line[k].At - line[k - 1].At).Length, k++)
            {
                var (from, to) = (line[k - 1], line[k]);
                var length = (to.At - from.At).Length;
                if (length <= 1e-9) continue;
                if (!to.Drawn) { at = along + length + TreadPitch / 2; continue; }   // across the inside of a sharp turn: no links
                var dir = (to.At - from.At) * (1 / length);
                for (; at <= along + length + 1e-9; at += TreadPitch)
                {
                    var t = (at - along) / length;
                    var station = from.Station + (to.Station - from.Station) * t;
                    marks.Add(new PathMark(MarkKind.Tread, from.At + dir * (at - along), YawOf(dir), lane > 0, Dangerous(station, stretches), station));
                }
            }
        }
        return marks;
    }

    /// <summary>The route offset by `lane` (+ to the left) as a polyline with the route's station at each point and whether the stretch up to it is
    /// drawn: each leg's offset, an arc round a corner (a point every eighth of a TreadPitch of it) on the outside of its turn, and on the inside the
    /// two legs' meeting point when it lies on both and the turn is not sharper than SharpTurn, else both legs whole with nothing drawn between
    /// them.</summary>
    /// <summary>A turn sharper than this (120°) keeps both legs of the inner track whole: cut where they meet, they would leave a stub.</summary>
    const double SharpTurn = 2 * Math.PI / 3;

    static List<(Point2 At, double Station, bool Drawn)> Offset(List<(Point2 From, Point2 To, Point2 Dir, double Station)> legs, double lane)
    {
        static Point2 Left(Point2 d) => new(-d.Y, d.X);
        var line = new List<(Point2 At, double Station, bool Drawn)> { (legs[0].From + Left(legs[0].Dir) * lane, legs[0].Station, true) };
        var trimmed = 0.0;   // how much of this leg's start the corner before it took
        for (var i = 0; i < legs.Count; i++)
        {
            var (from, to, dir, station) = legs[i];
            var length = (to - from).Length;
            var end = (At: to + Left(dir) * lane, Station: station + length, Drawn: true);
            if (i == legs.Count - 1) { line.Add(end); break; }
            var next = legs[i + 1];
            var turn = Math.Atan2(dir.Cross(next.Dir), dir.Dot(next.Dir));
            var before = trimmed;
            trimmed = 0;
            if (Math.Abs(turn) < 1e-9) continue;
            line.Add(end);
            var onto = to + Left(next.Dir) * lane;
            if (lane * turn < 0)
            {
                var n = Math.Max(1, (int)Math.Ceiling(Math.Abs(turn * lane) / (TreadPitch / 8)));
                for (var k = 1; k < n; k++) line.Add((to + Left(Turned(dir, turn * k / n)) * lane, end.Station, true));
                line.Add((onto, end.Station, true));
                continue;
            }
            // The inside of the turn: both legs' offsets meet this far back from the corner.
            var back = Math.Abs(lane) * Math.Tan(Math.Abs(turn) / 2);
            if (Math.Abs(turn) <= SharpTurn && back <= length - before && back <= (next.To - next.From).Length)
            {
                line[^1] = (end.At - dir * back, end.Station - back, true);
                line.Add((onto + next.Dir * back, end.Station + back, false));
                trimmed = back;
            }
            else line.Add((onto, end.Station, false));
        }
        return line;
    }

    /// <summary>A direction's yaw: +Y is 0, counter-clockwise.</summary>
    static Yaw YawOf(Point2 dir) => new(Math.Atan2(-dir.X, dir.Y) * 180 / Math.PI);

    /// <summary>The direction a facing points: yaw 0 along +Y, counter-clockwise.</summary>
    static Point2 Facing(Yaw yaw)
    {
        var (s, c) = Math.SinCos(yaw.Degrees * Math.PI / 180);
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
        var (s, c) = Math.SinCos(radians);
        return new(d.X * c - d.Y * s, d.X * s + d.Y * c);
    }

    static bool Dangerous(double station, IReadOnlyList<PathStretch> stretches) =>
        stretches.Any(s => station >= s.From - 1e-9 && station <= s.To + 1e-9);
}
