using Tabletop.Client.Core;
using Tabletop.Geometry;

namespace Tabletop.Client.Tests;

/// <summary>
/// The marks a move path is drawn with (owner, 2026-11-22: "little footprints instead of traces of the base and lines… Vehicles should show treads
/// for their path"): one trail per model of alternating left and right boot prints, a stride and size scaled with the base, facing along the route, or two
/// tread tracks at the base's width for a vehicle; a mark on a stretch where the base touches dangerous ground (SweptPath) in the dangerous colour.
/// </summary>
public class PathMarksTests
{
    static readonly Base Infantry = Base.Circle(1.26);
    static readonly Base Hull = Base.Rect(221 / 25.4, 119 / 25.4);
    static readonly Point2 O = new(10, 10);

    static Point2 Side(PathMark m, Point2 from, Point2 dir) { var d = m.At - from; return new(d.Dot(dir), d.Cross(dir) * -1); }

    [Fact]
    public void A_model_leaves_one_trail_of_alternating_prints_a_stride_apart()
    {
        var marks = PathMarks.Of([O, new(16, 10)], Infantry, [], vehicle: false);
        Assert.All(marks, m => Assert.Equal(MarkKind.Foot, m.Kind));
        var stride = PathMarks.StrideOf(Infantry);
        // One pair of feet: every print a stride on from the last, left and right in turn, Gait either side of the centre line.
        Assert.InRange(marks.Count, (int)(6 / stride) - 1, (int)(6 / stride) + 1);
        var along = marks.OrderBy(m => m.Station).ToList();
        for (var i = 1; i < along.Count; i++)
        {
            Assert.Equal(stride, along[i].At.X - along[i - 1].At.X, 6);
            Assert.NotEqual(along[i].Left, along[i - 1].Left);
        }
        var gait = PathMarks.GaitOf(Infantry);
        Assert.All(marks, m => Assert.Equal(m.Left ? gait : -gait, Side(m, O, new(1, 0)).Y, 6));
    }

    [Fact]
    public void A_large_base_leaves_one_trail_of_larger_prints_further_apart()
    {
        var monster = Base.Circle(100 / 25.4);
        var big = PathMarks.Of([O, new(16, 10)], monster, [], vehicle: false);
        var small = PathMarks.Of([O, new(16, 10)], Infantry, [], vehicle: false);
        // Still one line of a pair of feet: two offsets across the path, never a carpet.
        Assert.Equal(2, big.Select(m => Math.Round(m.At.Y, 6)).Distinct().Count());
        Assert.True(big.Count < small.Count, $"{big.Count} prints for the monster, {small.Count} for the infantryman");
        Assert.True(big[0].Size > small[0].Size);
        Assert.True(PathMarks.StrideOf(monster) > PathMarks.StrideOf(Infantry));
        Assert.InRange(big[0].Size, 1.2, 2.5);
        Assert.InRange(small[0].Size, 0.9, 1.1);
        // An oval moving sideways still leaves one trail.
        var oval = Base.Oval(2.362204724409449, 1.3779527559055118);
        Assert.Equal(2, PathMarks.Of([O, new(16, 10)], oval, [], vehicle: false).Select(m => Math.Round(m.At.Y, 6)).Distinct().Count());
    }

    [Fact]
    public void A_print_faces_along_the_leg_it_stands_on()
    {
        var marks = PathMarks.Of([O, new(13, 10), new(13, 14)], Infantry, [], vehicle: false);
        // Yaw 0 faces +Y and turns counter-clockwise: +X is -90, +Y is 0.
        Assert.Contains(marks, m => m.At.Y < 10.7 && Math.Abs(m.Facing.Degrees - -90) < 1e-6);
        Assert.Contains(marks, m => m.At.Y > 11 && Math.Abs(m.Facing.Degrees) < 1e-6);
        // At the corner the feet turn in place: a print between the two legs' facings, standing at the corner.
        Assert.Contains(marks, m => Math.Abs(m.Facing.Degrees - -45) < 1e-6 && m.At.DistanceTo(new Point2(13, 10)) < 0.2);
        Assert.All(marks.Where(m => m.At.DistanceTo(new Point2(13, 10)) > 0.5),
            m => Assert.True(Math.Abs(m.Facing.Degrees - -90) < 1e-6 || Math.Abs(m.Facing.Degrees) < 1e-6));
        // The stride runs on round the corner: left and right keep alternating, in the order walked.
        for (var i = 1; i < marks.Count; i++) Assert.NotEqual(marks[i].Left, marks[i - 1].Left);
        Assert.Equal(marks.OrderBy(m => m.Station).Select(m => m.Station), marks.Select(m => m.Station));
    }

    static double ToRoute(Point2 p, IReadOnlyList<Point2> route) => route.Zip(route.Skip(1), (a, b) =>
    {
        var ab = b - a; var t = Math.Clamp((p - a).Dot(ab) / ab.Dot(ab), 0, 1);
        return p.DistanceTo(a + ab * t);
    }).Min();

    [Fact]
    public void A_trail_follows_the_route_bent_round_a_wall()
    {
        var wall = new WorldVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(1, 6), new Point2(0, 0), new Yaw(0), 0, 4, TerrainDeclarations.Impassable, null),
            new TerrainTransform(new Point3(14, 10, 0), new Yaw(0), 1));
        var start = new PlacedModel(new ModelBody(Infantry, 1.5), new Placement(new Point3(10, 10, 0), new Yaw(-90)));
        var route = Movement.Measured(start, new Point2(18, 10), 12, [wall], [], null, new TableSize(72, 48), null, null, [], [], 0).Path;
        Assert.True(route.Count > 2, "the route bends round the wall");
        var marks = PathMarks.Of(route, Infantry, [], vehicle: false);
        // Every print stands beside the bent route, none on the straight line through the wall; the facings turn with it.
        Assert.All(marks, m => Assert.InRange(ToRoute(m.At, route), 0, PathMarks.GaitOf(Infantry) + 1e-6));
        Assert.Contains(marks, m => Math.Abs(m.At.Y - 10) > 2);
        Assert.DoesNotContain(marks, m => Math.Abs(m.At.X - 14) < 0.5 && Math.Abs(m.At.Y - 10) < 3);
        Assert.True(marks.Select(m => Math.Round(m.Facing.Degrees)).Distinct().Count() >= 3);
    }

    [Fact]
    public void A_pivot_at_the_start_or_end_turns_the_feet_in_place()
    {
        // Facing +Y (yaw 0), walking +X (-90), ending facing -Y (180).
        var marks = PathMarks.Of([O, new(16, 10)], Infantry, [], vehicle: false, start: new Yaw(0), end: new Yaw(180));
        var first = marks.TakeWhile(m => m.At.DistanceTo(O) < 0.2).ToList();
        Assert.True(first.Count >= 2, $"{first.Count} prints turning at the start");
        Assert.Equal(0, first[0].Facing.Degrees, 6);
        Assert.Contains(first, m => Math.Abs(m.Facing.Degrees - -45) < 1e-6);
        var last = marks.AsEnumerable().Reverse().TakeWhile(m => m.At.DistanceTo(new Point2(16, 10)) < 0.2).ToList();
        Assert.True(last.Count >= 2, $"{last.Count} prints turning at the end");
        Assert.Equal(180, Math.Abs(last[0].Facing.Degrees), 6);
        Assert.All(first.Concat(last), m => Assert.Equal(first.Contains(m) ? 0 : 6, m.Station, 6));
        for (var i = 1; i < marks.Count; i++) Assert.NotEqual(marks[i].Left, marks[i - 1].Left);
        // Already facing the way it walks, it turns nowhere.
        Assert.DoesNotContain(PathMarks.Of([O, new(16, 10)], Infantry, [], vehicle: false, start: new Yaw(-90), end: new Yaw(-90)),
            m => Math.Abs(m.Facing.Degrees - -90) > 1e-6);
    }

    /// <summary>A mark's distance from the route, the nearest point of any leg.</summary>
    static double FromRoute(Point2 at, IReadOnlyList<Point2> route) => route.Zip(route.Skip(1), (a, b) =>
    {
        var d = b - a; var t = Math.Clamp((at - a).Dot(d) / d.Dot(d), 0, 1);
        return at.DistanceTo(a + d * t);
    }).Min();

    static readonly double Gauge = Hull.B / 2 - PathMarks.TrackWidth / 2;

    /// <summary>The hull's centre path the trail is drawn along when the vehicle faces its route at either end: from the back of the hull where
    /// it stood (the route's start less half the base's length) to the back of the hull where it stops (the route less its last half length).</summary>
    static List<Point2> Trail(IReadOnlyList<Point2> route)
    {
        var half = Hull.A / 2;
        var d0 = (route[1] - route[0]) * (1 / (route[1] - route[0]).Length);
        var trail = new List<Point2> { route[0] - d0 * half };
        trail.AddRange(route);
        var cut = half;
        while (cut > 1e-9)
        {
            var leg = trail[^1] - trail[^2];
            if (leg.Length > cut) { trail[^1] = trail[^2] + leg * ((leg.Length - cut) / leg.Length); break; }
            cut -= leg.Length; trail.RemoveAt(trail.Count - 1);
        }
        return trail;
    }

    /// <summary>Both tracks of a vehicle that turns as a tracked vehicle does, along its trail (Trail): each link within the gauge of it (a turn
    /// cuts inside its corner), the first at the gauge behind where the hull stood and a track's last at the gauge from the trail's end, the
    /// back of where it stops; along each track each link on along the route, a jump only where the inner track stands still or backs round at a pivot;
    /// links along every leg of the trail longer than a hull's width (the outer track's, where a short leg lies between two turns the same way).</summary>
    static void TracksFollow(IReadOnlyList<PathMark> marks, IReadOnlyList<Point2> route)
    {
        var trail = Trail(route);
        Assert.All(marks, m => Assert.True(FromRoute(m.At, trail) <= Gauge + 0.01, $"{m.At} is {FromRoute(m.At, trail)} from the trail"));
        for (var leg = 1; leg < trail.Count; leg++)
        {
            if (trail[leg].DistanceTo(trail[leg - 1]) < Hull.B) continue;
            var on = marks.Count(m => FromRoute(m.At, [trail[leg - 1], trail[leg]]) <= Gauge + 0.01);
            Assert.True(on >= 3, $"{on} links along leg {leg}");
        }
        Assert.Equal(2, marks.Select(m => m.Left).Distinct().Count());
        // At least one track runs into the back of the hull; the other may stop short where the hull pivots on it at the last corner.
        Assert.Contains(marks.GroupBy(m => m.Left), t => t.Last().At.DistanceTo(trail[^1]) <= Gauge + PathMarks.TreadPitch);
        // At least one track starts behind where the hull stood (the other's start may lie under the hull where it stops, on a route that comes back).
        Assert.Contains(marks.GroupBy(m => m.Left), t => t.First().At.DistanceTo(trail[0]) <= Gauge + PathMarks.TreadPitch
            && Math.Abs(FromRoute(t.First().At, [trail[0], trail[1]]) - Gauge) <= 0.01);
        foreach (var track in marks.GroupBy(m => m.Left))
        {
            var links = track.ToList();

            for (var i = 1; i < links.Count; i++)
            {
                Assert.True(links[i].At.DistanceTo(links[i - 1].At) <= 2 * Gauge + PathMarks.TreadPitch, $"a gap at {links[i].At}");
                Assert.True(links[i].Station >= links[i - 1].Station - 1e-9, "a track runs on along the route");
            }
        }
    }

    /// <summary>Whether a point lies under the hull: a base `b` at `at` facing `yaw`.</summary>
    static bool UnderHull(Point2 p, Point2 at, Yaw yaw, Base b)
    {
        var (sin, cos) = Math.SinCos(yaw.Degrees * Math.PI / 180);
        var ahead = new Point2(-sin, cos); var left = new Point2(-cos, -sin);
        var d = p - at;
        return Math.Abs(d.Dot(ahead)) < b.A / 2 - 1e-6 && Math.Abs(d.Dot(left)) < b.B / 2 - 1e-6;
    }

    [Fact]
    public void The_trail_ends_at_the_back_of_the_hull_where_it_stops_whichever_way_it_faces()
    {
        // Driving +Y, ending turned to face +X (yaw -90): the tracks curve round into the back of the hull, nothing under it.
        var end = new Point2(10, 22);
        var marks = PathMarks.Of([O, end], Hull, [], vehicle: true, end: new Yaw(-90));
        Assert.DoesNotContain(marks, m => UnderHull(m.At, end, new Yaw(-90), Hull));
        var back = end - new Point2(Hull.A / 2, 0);
        foreach (var track in marks.GroupBy(m => m.Left))
        {
            var last = track.Last();
            Assert.InRange(last.Facing.Degrees, -95, -85);
            Assert.True(last.At.DistanceTo(back + new Point2(0, track.Key ? Gauge : -Gauge)) <= PathMarks.TreadPitch, $"{(track.Key ? "left" : "right")} track ends at {last.At}");
        }
    }

    [Fact]
    public void A_vehicle_backing_up_leaves_straight_tracks_ending_at_its_front()
    {
        // Facing -Y (yaw 180) and driving +Y: it reverses; the tracks run straight from the front of where it stood to the front of where it stops.
        var end = new Point2(10, 22);
        var marks = PathMarks.Of([O, end], Hull, [], vehicle: true, start: new Yaw(180), end: new Yaw(180));
        Assert.All(marks, m => Assert.Equal(0, m.Facing.Degrees, 6));
        Assert.All(marks, m => Assert.InRange(Math.Abs(m.At.X - 10), Gauge - 1e-6, Gauge + 1e-6));
        Assert.InRange(marks.Min(m => m.At.Y), 10 - Hull.A / 2, 10 - Hull.A / 2 + PathMarks.TreadPitch);
        Assert.InRange(marks.Max(m => m.At.Y), 22 - Hull.A / 2 - PathMarks.TreadPitch, 22 - Hull.A / 2);
    }

    [Fact]
    public void The_trail_starts_at_the_back_of_the_hull_where_it_stood_whichever_way_it_faced()
    {
        // Facing +X (yaw -90) and driving +Y: the tracks leave the back of where it stood and curve round onto the route.
        var marks = PathMarks.Of([O, new(10, 22)], Hull, [], vehicle: true, start: new Yaw(-90));
        var back = O - new Point2(Hull.A / 2, 0);
        // The outer (right) track of the turn onto the route leaves the back along the facing; the inner one draws nothing while the curve is
        // tighter than its gauge.
        var outer = marks.Where(m => !m.Left).ToList();
        Assert.InRange(outer[0].Facing.Degrees, -95, -85);
        Assert.True(outer[0].At.DistanceTo(back - new Point2(0, Gauge)) <= 2 * PathMarks.TreadPitch, $"the right track starts at {outer[0].At}");
        Assert.All(marks.GroupBy(m => m.Left), t => Assert.InRange(t.Last().Facing.Degrees, -5, 5));
    }

    [Theory]
    [InlineData(-6, 0)]    // a right angle
    [InlineData(-6, -8)]   // a sharp turn back
    [InlineData(-4, -8)]   // a hairpin
    [InlineData(3, 4)]     // a gentle bend
    public void At_a_bend_each_track_follows_the_route_round_it(double dx, double dy)
    {
        var route = new List<Point2> { O, new(10, 20), new(10 + dx, 20 + dy) };
        TracksFollow(PathMarks.Of(route, Hull, [], vehicle: true), route);
    }

    [Fact]
    public void A_vehicle_routed_round_a_wall_keeps_both_tracks_on_the_route()
    {
        var route = new List<Point2> { O, new(13, 12), new(13, 15), new(16, 16), new(20, 15) };
        TracksFollow(PathMarks.Of(route, Hull, [], vehicle: true), route);
    }

    [Fact]
    public void At_a_corner_the_outer_track_swings_round_and_the_inner_track_pivots_on_a_point()
    {
        // A left turn with room for it: the hull turns about a point a gauge inside the corner's legs, on its inner (left) track.
        var marks = PathMarks.Of([O, new(10, 20), new(0, 20)], Hull, [], vehicle: true);
        var pivot = new Point2(10 - Gauge, 20 - Gauge);
        var outer = marks.Where(m => !m.Left).ToList();
        var gaps = outer.Zip(outer.Skip(1), (a, b) => a.At.DistanceTo(b.At)).ToList();
        Assert.True(gaps.Max() <= 1.05 * PathMarks.TreadPitch, $"largest gap {gaps.Max()}");
        var swinging = outer.Where(m => m.Facing.Degrees is > 1 and < 89).ToList();
        Assert.NotEmpty(swinging);
        Assert.All(swinging, m => Assert.InRange(m.At.DistanceTo(pivot), 2 * Gauge - 0.01, 2 * Gauge + 0.01));
        // The inner track only runs straight, up to the pivot and on from it.
        var inner = marks.Where(m => m.Left).ToList();
        Assert.All(inner, m => Assert.True(Math.Abs(m.Facing.Degrees) < 1e-6 || Math.Abs(m.Facing.Degrees - 90) < 1e-6, $"facing {m.Facing.Degrees}"));
        Assert.Contains(inner, m => m.At.DistanceTo(pivot) <= PathMarks.TreadPitch);
    }

    [Fact]
    public void A_turn_with_no_room_for_the_pivot_takes_the_tightest_that_fits()
    {
        // A 3" leg between two turns: each turn tighter than the hull's own pivot, still inside the gauge and on along the route.
        var route = new List<Point2> { O, new(10, 20), new(13, 20), new(13, 10) };
        TracksFollow(PathMarks.Of(route, Hull, [], vehicle: true), route);
    }

    [Fact]
    public void A_vehicle_leaves_two_tread_tracks_at_its_width()
    {
        // From the back of where the hull stood to the back of where it stops: the move's length, behind the hull.
        var marks = PathMarks.Of([O, new(10, 16)], Hull, [], vehicle: true);
        Assert.All(marks, m => Assert.Equal(MarkKind.Tread, m.Kind));
        Assert.All(marks, m => Assert.Equal(1, m.Size));
        var offset = Hull.B / 2 - PathMarks.TrackWidth / 2;
        Assert.Equal([10 - offset, 10 + offset], marks.Select(m => Math.Round(m.At.X, 6)).Distinct().Order().ToArray(), new Tol());
        Assert.All(marks, m => Assert.Equal(m.At.X < 10, m.Left));
        foreach (var track in marks.GroupBy(m => m.Left))
        {
            var along = track.OrderBy(m => m.At.Y).ToList();
            Assert.Equal(10 - Hull.A / 2 + PathMarks.TreadPitch / 2, along[0].At.Y, 6);
            for (var i = 1; i < along.Count; i++) Assert.Equal(PathMarks.TreadPitch, along[i].At.Y - along[i - 1].At.Y, 6);
            Assert.InRange(along[^1].At.Y, 16 - Hull.A / 2 - PathMarks.TreadPitch, 16 - Hull.A / 2);
        }
    }

    [Fact]
    public void A_vehicle_keeps_its_track_gauge_on_a_leg_across_its_facing()
    {
        var marks = PathMarks.Of([O, new(16, 16)], Hull, [], vehicle: true);
        var dir = new Point2(1, 1) * (1 / Math.Sqrt(2));
        var offsets = marks.Select(m => Math.Round(Side(m, O, dir).Y, 6)).Distinct().Order().ToArray();
        var offset = Hull.B / 2 - PathMarks.TrackWidth / 2;
        Assert.Equal([-offset, offset], offsets, new Tol());
    }

    [Fact]
    public void A_mark_on_a_stretch_touching_dangerous_ground_is_dangerous()
    {
        var marks = PathMarks.Of([O, new(16, 10)], Infantry, [new PathStretch(2, 3.5)], vehicle: false);
        Assert.Contains(marks, m => m.Dangerous);
        Assert.All(marks, m => Assert.Equal(m.Station >= 2 && m.Station <= 3.5, m.Dangerous));
        Assert.All(marks, m => Assert.Equal(m.At.X - 10, m.Station, 6));
        Assert.Contains(marks, m => !m.Dangerous);
        // A hull crossing dangerous ground from 6" to 8" along the route touches it from when its front reaches 6" to when its back leaves 8":
        // the links on that ground are dangerous.
        var half = Hull.A / 2;
        var treads = PathMarks.Of([O, new(26, 10)], Hull, [new PathStretch(6 - half, 8 + half)], vehicle: true);
        Assert.All(treads, m => Assert.Equal(m.At.X - 10 >= 6 - 1e-6 && m.At.X - 10 <= 8 + 1e-6, m.Dangerous));
        Assert.Contains(treads, m => m.Dangerous);
    }

    [Fact]
    public void A_route_with_no_length_has_no_marks()
    {
        Assert.Empty(PathMarks.Of([O], Infantry, [], vehicle: false));
        Assert.Empty(PathMarks.Of([O, O], Hull, [], vehicle: true));
    }

    [Fact]
    public void The_kept_path_draws_at_about_half_the_live_path_s_opacity_in_either_look()
    {
        // A mark over its rim: the opacity the two make together, live against kept.
        static float Over(Rgba mark, Rgba rim) => 1 - (1 - mark.A) * (1 - rim.A);
        var plain = new PathMark(MarkKind.Foot, O, new Yaw(0), true, false, 0);
        foreach (var ink in new[] { false, true })
        {
            var live = Over(MovePaths.MarkColour(plain, new Rgba(0.2f, 0.4f, 0.9f), ink, kept: false), MovePaths.RimColour(false));
            var kept = Over(MovePaths.MarkColour(plain, new Rgba(0.2f, 0.4f, 0.9f), ink, kept: true), MovePaths.RimColour(true));
            Assert.InRange(kept / live, 0.45f, 0.55f);
        }
    }

    [Fact]
    public void A_dangerous_mark_takes_the_dangerous_colour_and_the_kept_path_is_fainter()
    {
        var team = new Rgba(0.2f, 0.4f, 0.9f);
        var plain = new PathMark(MarkKind.Foot, O, new Yaw(0), true, false, 0);
        var danger = plain with { Dangerous = true };
        foreach (var ink in new[] { false, true })
        {
            Assert.Equal(TerrainEffects.Of(TerrainDeclarations.Dangerous).Colour with { A = MovePaths.DangerousAlpha },
                MovePaths.MarkColour(danger, team, ink, kept: false));
            Assert.True(MovePaths.MarkColour(plain, team, ink, kept: true).A < MovePaths.MarkColour(plain, team, ink, kept: false).A);
            Assert.True(MovePaths.MarkColour(danger, team, ink, kept: true).A < MovePaths.MarkColour(danger, team, ink, kept: false).A);
        }
        // Fantasy stamps in a dark ink of the team colour, Sci-fi traces it lifted toward white.
        var stamp = MovePaths.MarkColour(plain, team, ink: true, kept: false);
        var trace = MovePaths.MarkColour(plain, team, ink: false, kept: false);
        Assert.True(stamp.R + stamp.G + stamp.B < team.R + team.G + team.B);
        Assert.True(trace.R + trace.G + trace.B > team.R + team.G + team.B);
        // A dark rim under each mark, fainter on the kept path, a little larger than the mark.
        Assert.Equal(new Rgba(0, 0, 0, MovePaths.RimAlpha), MovePaths.RimColour(kept: false));
        Assert.True(MovePaths.RimColour(kept: true).A < MovePaths.RimAlpha);
        Assert.InRange(MovePaths.RimScale, 1.1f, 2f);
    }

    [Fact]
    public void The_shapes_are_small_closed_outlines_centred_on_the_mark()
    {
        foreach (var part in PathMarks.Boot.Append(PathMarks.TreadLink))
        {
            Assert.True(part.Count >= 4);
            Assert.All(part, p => Assert.InRange(p.Length, 0, 0.25));
        }
        var all = PathMarks.Boot.SelectMany(p => p).ToList();
        Assert.True(all.Max(p => p.Y) > 0 && all.Min(p => p.Y) < 0);
        Assert.Equal(PathMarks.TrackWidth, PathMarks.TreadLink.Max(p => p.X) - PathMarks.TreadLink.Min(p => p.X), 6);
    }

    sealed class Tol : IEqualityComparer<double>
    {
        public bool Equals(double a, double b) => Math.Abs(a - b) < 1e-6;
        public int GetHashCode(double d) => 0;
    }
}
