namespace Tabletop.Geometry;

/// <summary>
/// Where a base centre can go from its start, measured along the path (MoveReach), as triangles (three points each) the client draws.
/// A prediction for responsiveness; the server's event wins (architecture.md → Geometry).
/// </summary>
public sealed record MovementRegion(Point2 Origin, double Allowance, bool CappedByDifficultTerrain, IReadOnlyList<Point2> Triangles);

/// <summary>
/// One move judged against the same parameters, along the path the base takes (Path, from the start to the destination). Distance is that path's
/// length (the ruler readout). CrossesModels: no path within the allowance goes round the other models and units, but one through them does (Path is
/// that one). Unit: with MoveUnits, the unit such a path first goes through. Jump: for a move with a MoveJump, the index in Path of where it leaves the
/// ground; the next point is where it lands, and Distance is the walk either side of it. Level and Track: over terrain with levels, the height the move ends at and
/// the path with its heights (MovePath).
/// </summary>
public sealed record MoveCheck(double Distance, double EffectiveAllowance, bool WithinAllowance, bool CrossesImpassable, bool EntersDifficult, bool LeavesTable,
    IReadOnlyList<Point2> Path, bool CrossesModels = false, Guid? Unit = null, int? Jump = null, double? Level = null, MoveTrack? Track = null);

/// <summary>A move's one jump (JumpTerms), already chosen: where the base centre leaves the ground and where it lands.</summary>
public readonly record struct MoveJump(Point2 From, Point2 To);

/// <summary>
/// The units of the models a move goes round (p.7: models "may never move through other models or units (friendly or enemy)"; the 1" is held at the
/// landing only, so a path may pass within it): Of[i] is the unit of the i-th model given with it. Each unit other than `Own` and those in `Bases`
/// blocks a path as its perimeter, the convex hull of its models' bases from its lowest base to its tallest top. `Own` and `Bases` (a charge's
/// target) block as their models' bases. A base that starts inside a unit's perimeter is held to its models' bases, so where a model stands never
/// traps it.
/// </summary>
public sealed record MoveUnits(IReadOnlyList<Guid> Of, Guid Own, IReadOnlyList<Guid>? Bases = null);

/// <summary>
/// Renders the server's move parameters — allowance, the volumes that cannot be crossed, the difficult volumes and the cap
/// GameRules computed — as geometry (architecture.md → How the client stays responsive). Footprints are tested in plan, models in plan and height:
/// the server already chose which volumes count. A move is measured along the shortest path its base can take (rulebook p.5 "always measure so that
/// no part of its base moves further than the total distance"; p.9 "charge moves don't have to be in a straight line"), found in the base's
/// configuration space (MoveSpace).
/// </summary>
public static partial class Movement
{
    public const int Rays = 180;
    public const double Step = 0.25;

    /// <summary>The reachable area by path length (MoveReach.Triangles). `least`, a minimum move's straight distance from the start, cuts the middle out.</summary>
    public static MovementRegion Region(PlacedModel start, double allowance, IReadOnlyList<WorldVolume> impassable,
        IReadOnlyList<WorldVolume> difficult, double? difficultCap, TableSize? table, IReadOnlyList<PlacedModel>? models = null,
        IReadOnlyList<WorldVolume>? surfaces = null, Func<Point2, double>? least = null, MoveUnits? units = null, Climb? climb = null)
    {
        var reach = MoveReach.Build(start, allowance, impassable, difficult, difficultCap, table, models, surfaces, units: units, climb: climb);
        return new MovementRegion(reach.Origin, reach.Allowance, reach.CappedByDifficultTerrain, reach.Triangles(least));
    }

    /// <summary>
    /// The path a move from the start to the destination is measured along, and the verdicts on it. The path is the shortest that keeps the whole
    /// base on the table, meets no impassable volume (one the base already stands in it may head straight out of first, never move along or deeper
    /// into) and, given `models`, meets no other model in plan and height (one it starts on left out; the base rested on `surfaces`). Of those, the
    /// first that fits, in order: round every difficult and dangerous volume within the allowance; round every difficult one within it; round every
    /// dangerous one within the cap; any within the cap (the cap is the allowance where there is none, and then dangerous ground is avoided first).
    /// A player going round a wood or a pit never chose to enter it, and the cap binds the whole unit (p.11), so keeping out of difficult ground
    /// comes first. `steep` volumes count as difficult for this move when the start's base shares no interior with their footprint (SteepEntering), and as
    /// open ground when the base stands on one. With `units`, each other unit is held to as its perimeter (MoveUnits). When none fits: with models,
    /// the same choice without them (CrossesModels), naming the unit met first (Unit); else the shortest path at any length, for its length, with CrossesImpassable when the
    /// straight line meets an impassable volume or no path gets there at all.
    /// With a `jump` the move is a walk to where it leaves, and one on from where it lands: both take the same one of the choices, their lengths together
    /// within its limit, round what the start says is in the way (a unit it stands among, a hill it is on), so a way MoveReach finds is one this
    /// allows. What the jump passes over is not judged; where it lands is ground the move enters, and a body there blocks it as one on a path does,
    /// but that the move may end among another unit's models (MoveSpace.Lands). Its own length is the caller's to judge.
    /// With `climb`, where terrain with levels is in reach (Levels.Apply): the path starts at the model's own height, takes no step higher than the climb's, passes
    /// beneath or over what its body does not meet in height, and ends on the level nearest the height asked for.
    /// </summary>
    public static MoveCheck Check(PlacedModel start, Point2 destination, double allowance, IReadOnlyList<WorldVolume> impassable,
        IReadOnlyList<WorldVolume> difficult, double? difficultCap, TableSize? table, IReadOnlyList<PlacedModel>? models = null,
        IReadOnlyList<WorldVolume>? surfaces = null, IReadOnlyList<WorldVolume>? dangerous = null, IReadOnlyList<WorldVolume>? steep = null,
        MoveUnits? units = null, MoveJump? jump = null, Climb? climb = null)
    {
        if (steep is { Count: > 0 } && SteepEntering(start, steep) is { Count: > 0 } onto) difficult = [.. difficult, .. onto];
        if (climb is not null && Levels.Apply(start, Math.Max(Math.Max(allowance, 0) + (jump is { } j ? j.From.DistanceTo(j.To) : 0), start.Placement.Position.Horizontal.DistanceTo(destination)), surfaces ?? [], impassable))
            return Check(start, destination, allowance, impassable, difficult, difficultCap, table, models, surfaces ?? [], dangerous ?? [], units, jump, climb);
        if (jump is { } leap) return Check(start, leap, destination, allowance, impassable, difficult, difficultCap, table, models, surfaces, dangerous ?? [], units);
        var origin = start.Placement.Position.Horizontal;
        var straight = origin.DistanceTo(destination);
        // A path no longer than the allowance stays within it of the start, so nothing farther can hold one; the fallback for a move that fits no
        // path, measured only to say how far over it is, looks farther.
        var space = new MoveSpace(start, Math.Max(allowance, 0) + 1e-3, impassable, difficult, dangerous ?? [], table, models, surfaces, units: units);
        var far = Math.Min(2 * Math.Max(Math.Max(allowance, straight), 1), 4 * Table.MaxEdge);
        var capLimit = difficultCap is { } cap ? Math.Min(allowance, cap) : allowance;
        List<Point2> line = [origin, destination];
        MoveSpace Wide() => new(start, far, impassable, difficult, [], table, null, surfaces);
        // p.7: no part of the base off the table at the destination. A base on the table goes no further; one already off it (a hand move) is
        // held to no table on the way, so its path is still found.
        var leaves = Leaves(start.BaseOutline(), origin, destination, table);
        if (leaves && space.HasTable)
        {
            var wide = Wide();
            return new MoveCheck(straight, allowance, straight <= allowance + Tolerance.Distance, !wide.Clear(origin, destination, MoveSpace.Walls, fromStart: true),
                (wide.Present & MoveSpace.Difficult) != 0 && wide.Touched(line, MoveSpace.Difficult).Count > 0, true, line);
        }
        if (Fit(space, destination, allowance, difficultCap, MoveSpace.Held, leaves) is { } fits) return fits;
        if ((space.Present & MoveSpace.Models) != 0 && Fit(space, destination, allowance, difficultCap, MoveSpace.Walls, leaves) is { } through)
            return through with { CrossesModels = true, Unit = UnitOf(space.FirstMet(through.Path, MoveSpace.Bodies)) };
        var outer = Wide();
        bool Through(IReadOnlyList<Point2> path) => (outer.Present & MoveSpace.Difficult) != 0 && outer.Touched(path, MoveSpace.Difficult).Count > 0;
        var crosses = !outer.Clear(origin, destination, MoveSpace.Walls, fromStart: true);
        if (outer.Route(destination, MoveSpace.Walls, far) is { } longer)
        {
            var enters = Through(longer.Path);
            return new MoveCheck(longer.Length, enters && difficultCap is not null ? capLimit : allowance, false, crosses, enters, leaves, longer.Path);
        }
        return new MoveCheck(straight, allowance, false, true, Through(line), leaves, line);
    }

    /// <summary>Check of a move with a jump; the steep volumes are among the difficult ones already. The walks join corners as JumpField joins them (Route's
    /// `taut` false), so a way it draws through the narrowest of gaps is found here too.</summary>
    static MoveCheck Check(PlacedModel start, MoveJump jump, Point2 destination, double allowance, IReadOnlyList<WorldVolume> impassable,
        IReadOnlyList<WorldVolume> difficult, double? difficultCap, TableSize? table, IReadOnlyList<PlacedModel>? models,
        IReadOnlyList<WorldVolume>? surfaces, IReadOnlyList<WorldVolume> dangerous, MoveUnits? units)
    {
        var origin = start.Placement.Position.Horizontal;
        var over = jump.From.DistanceTo(jump.To);
        bool walks = origin.DistanceTo(jump.From) > Tolerance.Distance, goesOn = jump.To.DistanceTo(destination) > Tolerance.Distance;
        var space = new MoveSpace(start, Math.Max(allowance, 0) + over + 1e-3, impassable, difficult, dangerous, table, models, surfaces, units: units);
        var outline = start.BaseOutline();
        var leaves = Leaves(outline, origin, jump.From, table) || Leaves(outline, origin, jump.To, table) || Leaves(outline, origin, destination, table);
        // Each walk's own points: one alone when there is no such walk.
        MoveCheck Of(IReadOnlyList<Point2> before, IReadOnlyList<Point2> after, double length, double effective, bool within, bool crosses, bool enters) =>
            new(length, effective, within, crosses, enters, leaves, [.. before, .. after], Jump: before.Count - 1);
        (List<Point2> Path, double Length)? Before(MoveSpace on, int mask, double limit) => walks ? on.Route(jump.From, mask, limit, taut: false) : ([origin], 0);
        (List<Point2> Path, double Length)? After(MoveSpace on, int mask, double limit) => goesOn ? on.Route(destination, mask, limit, jump.To, taut: false) : ([jump.To], 0);
        bool Enters(MoveSpace on, IReadOnlyList<Point2> before, IReadOnlyList<Point2> after) =>
            (on.Present & MoveSpace.Difficult) != 0 && ((walks && on.Touched(before, MoveSpace.Difficult).Count > 0) || on.Touched(after, MoveSpace.Difficult).Count > 0);
        MoveCheck? Fits(int walls)
        {
            foreach (var (avoid, limit) in Choices(space.Present, allowance, difficultCap))
            {
                var mask = walls | avoid;
                if (goesOn ? space.Blocked(jump.To, mask) : !space.Lands(jump.To, mask)) continue;
                if (Before(space, mask, limit) is not var (before, first) || After(space, mask, limit - first) is not var (after, second)) continue;
                var enters = (avoid & MoveSpace.Difficult) == 0 && Enters(space, before, after);
                var effective = enters && difficultCap is { } cap ? Math.Min(allowance, cap) : allowance;
                if (first + second <= effective + Tolerance.Distance) return Of(before, after, first + second, effective, true, false, enters);
            }
            return null;
        }
        if (!(leaves && space.HasTable))
        {
            if (Fits(MoveSpace.Held) is { } fits) return fits;
            if ((space.Present & MoveSpace.Models) != 0 && Fits(MoveSpace.Walls) is { } through)
            {
                var landing = through.Jump!.Value + 1;
                return through with
                {
                    CrossesModels = true,
                    Unit = UnitOf(space.FirstMet([.. through.Path.Take(landing)], MoveSpace.Bodies) ?? space.Holder(jump.To, MoveSpace.Bodies)
                        ?? space.FirstMet([.. through.Path.Skip(landing)], MoveSpace.Bodies)),
                };
            }
        }
        // No way fits: the shortest at any length, for its length.
        var straight = origin.DistanceTo(jump.From) + jump.To.DistanceTo(destination);
        var far = Math.Min(2 * Math.Max(Math.Max(allowance, straight), 1), 4 * Table.MaxEdge);
        var outer = new MoveSpace(start, far + over, impassable, difficult, [], table, null, surfaces);
        var crosses = (walks && !outer.Clear(origin, jump.From, MoveSpace.Walls, fromStart: true)) || outer.Blocked(jump.To, MoveSpace.Walls)
            || (goesOn && !outer.Clear(jump.To, destination, MoveSpace.Walls));
        List<Point2> to = walks ? [origin, jump.From] : [origin], on = goesOn ? [jump.To, destination] : [jump.To];
        if (leaves && space.HasTable) return Of(to, on, straight, allowance, straight <= allowance + Tolerance.Distance, crosses, Enters(outer, to, on));
        if (Before(outer, MoveSpace.Walls, far) is var (early, one) && After(outer, MoveSpace.Walls, far) is var (late, two))
        {
            var enters = Enters(outer, early, late);
            return Of(early, late, one + two, enters && difficultCap is { } cap ? Math.Min(allowance, cap) : allowance, false, crosses, enters);
        }
        return Of(to, on, straight, allowance, false, true, Enters(outer, to, on));
    }

    static Guid? UnitOf(Guid? id) => id is { } g && g != Guid.Empty ? g : null;

    static bool Leaves(Outline start, Point2 origin, Point2 destination, TableSize? table) =>
        table is { } slab && !Table.Outline(slab).ContainsOutline(start.Shift(destination - origin));

    /// <summary>Check's four (three without a cap) choices in order: the groups a path avoids, of those in reach, and how long it may be. A group with
    /// nothing in reach adds nothing to avoid.</summary>
    static IReadOnlyList<(int Avoid, double Limit)> Choices(int present, double allowance, double? difficultCap)
    {
        var capLimit = difficultCap is { } cap ? Math.Min(allowance, cap) : allowance;
        (int Avoid, double Limit)[] order = difficultCap is null
            ? [(MoveSpace.Difficult | MoveSpace.Dangerous, allowance), (MoveSpace.Dangerous, allowance), (0, allowance)]
            : [(MoveSpace.Difficult | MoveSpace.Dangerous, allowance), (MoveSpace.Difficult, allowance), (MoveSpace.Dangerous, capLimit), (0, capLimit)];
        return [.. order.Select(o => (o.Avoid & present, o.Limit)).Distinct()];
    }

    /// <summary>Check's path within the allowance meeting none of `walls`: the first of its choices that fits; null when none does.</summary>
    static MoveCheck? Fit(MoveSpace space, Point2 destination, double allowance, double? difficultCap, int walls, bool leaves)
    {
        var capLimit = difficultCap is { } cap ? Math.Min(allowance, cap) : allowance;
        foreach (var (present, limit) in Choices(space.Present, allowance, difficultCap))
        {
            if (space.Route(destination, walls | present, limit) is not { } route) continue;
            var enters = (present & MoveSpace.Difficult) == 0 && (space.Present & MoveSpace.Difficult) != 0 && space.Touched(route.Path, MoveSpace.Difficult).Count > 0;
            var effective = enters && difficultCap is not null ? capLimit : allowance;
            if (route.Length > effective + Tolerance.Distance) continue;
            return new MoveCheck(route.Length, effective, true, false, enters, leaves, route.Path);
        }
        return null;
    }

    /// <summary>
    /// Many destinations of one model's move judged as Check judges each, against one MoveSpace built once (its corners on first use): whether Check
    /// would find the move within the allowance, clear of impassable ground and the models, and on the table; or, with a `jump`, a way with it does.
    /// UnitFormation's landings.
    /// </summary>
    internal sealed class Fitting
    {
        readonly PlacedModel _start;
        readonly Outline _base;
        readonly double _allowance;
        readonly double? _cap;
        readonly TableSize? _table;
        readonly MoveSpace _space;
        readonly Lazy<MoveReach>? _jumping;

        public Fitting(PlacedModel start, double allowance, IReadOnlyList<WorldVolume> impassable, IReadOnlyList<WorldVolume> difficult, double? difficultCap,
            TableSize? table, IReadOnlyList<PlacedModel>? models, IReadOnlyList<WorldVolume>? surfaces, IReadOnlyList<WorldVolume>? steep, MoveUnits? units = null, JumpTerms? jump = null)
        {
            if (steep is { Count: > 0 } && SteepEntering(start, steep) is { Count: > 0 } onto) difficult = [.. difficult, .. onto];
            if (jump is not null) _jumping = new(() => MoveReach.Build(start, allowance, impassable, difficult, difficultCap, table, models, surfaces, units: units, jump: jump));
            (_start, _base, _allowance, _cap, _table) = (start, start.BaseOutline(), allowance, difficultCap, table);
            _space = new MoveSpace(start, Math.Max(allowance, 0) + 1e-3, impassable, difficult, [], table, models, surfaces, units: units);
        }

        /// <summary>Check(...) is { WithinAllowance: true, CrossesImpassable: false, LeavesTable: false, CrossesModels: false }.</summary>
        public bool Fits(Point2 destination) =>
            !Leaves(_base, _start.Placement.Position.Horizontal, destination, _table)
            && (Fit(_space, destination, _allowance, _cap, MoveSpace.Held, false) is not null || _jumping?.Value.Reaches(destination) == true);

        /// <summary>Whether the way this model takes there enters difficult ground, and whether it gets there held to `cap` (p.11's cap on the whole
        /// unit); null for a model without a jump, whose path is Check's.</summary>
        public (bool Enters, bool Within)? Jumping(Point2 destination, double cap) =>
            _jumping?.Value is { } reach ? (reach.Route(destination).EntersDifficult, reach.Reaches(destination, cap)) : null;
    }

    /// <summary>
    /// The path a move is measured along when some volumes are dangerous only to a long path: Check round the `dangerous` volumes; when that path is
    /// longer than `unstableOver` and enters a dangerous or `unstable` volume, Check again round both, so such a path goes round unstable ground when
    /// that fits (MoveReach.Route draws the same path). With no unstable volume it is Check.
    /// </summary>
    public static MoveCheck Measured(PlacedModel start, Point2 destination, double allowance, IReadOnlyList<WorldVolume> impassable,
        IReadOnlyList<WorldVolume> difficult, double? difficultCap, TableSize? table, IReadOnlyList<PlacedModel>? models, IReadOnlyList<WorldVolume>? surfaces,
        IReadOnlyList<WorldVolume> dangerous, IReadOnlyList<WorldVolume> unstable, double unstableOver, IReadOnlyList<WorldVolume>? steep = null,
        MoveUnits? units = null, MoveJump? jump = null, Climb? climb = null)
    {
        MoveCheck Path(IReadOnlyList<WorldVolume> avoid) => Check(start, destination, allowance, impassable, difficult, difficultCap, table, models, surfaces, avoid, steep, units, jump, climb);
        var path = Path(dangerous);
        if (unstable.Count > 0 && path.Distance > unstableOver + Tolerance.Distance && VolumesOnPath(start, path, [.. dangerous, .. unstable]).Count > 0)
            path = Path([.. dangerous, .. unstable]);
        return path;
    }

    /// <summary>The steep volumes a move from this start goes onto: those the start's base does not stand on, sharing no interior with their footprint
    /// in plan (a base on the footprint rests on the top, Collision.Surfaces; one only touching its edge stands beside it). A move from one the base
    /// stands on is moving off it or along its top, open ground for the whole move (3.6.0 p.12 Steep "units moving off it count it as open terrain";
    /// 3.5.1 p.12 Hills "Difficult when moving up"). Steep pieces that touch, or stand within Levels.Joint, are one hill: the base stands on each it can get to
    /// from its own without going up. A slope (a steep Area, Levels.IsSlope) is stood on from its top up, or by a base deeper in it than one beside its piece's Solid can be.</summary>
    public static IReadOnlyList<WorldVolume> SteepEntering(PlacedModel start, IReadOnlyList<WorldVolume> steep)
    {
        if (steep.Count == 0) return [];
        var footing = start.BaseOutline();
        var onto = new List<WorldVolume>();
        var stood = new Queue<WorldVolume>();
        foreach (var v in steep)
            if (Outline.InteriorsIntersect(footing, v.WorldOutline()) && (!v.IsSlope() || start.Bottom() >= v.WorldTop() - Tolerance.Distance || Outline.Depth(footing, v.WorldOutline()) > Levels.SlopeMargin)) stood.Enqueue(v); else onto.Add(v);
        while (onto.Count > 0 && stood.TryDequeue(out var on))
        {
            var outline = on.WorldOutline();
            for (var i = onto.Count - 1; i >= 0; i--)
                if (onto[i].WorldTop() <= on.WorldTop() + Tolerance.Distance
                    && (Outline.InteriorsIntersect(outline, onto[i].WorldOutline()) || Outline.Separation(outline, onto[i].WorldOutline()).Distance <= Levels.Joint + Tolerance.Distance))
                {
                    stood.Enqueue(onto[i]);
                    onto.RemoveAt(i);
                }
        }
        return onto;
    }

    /// <summary>
    /// The farthest the base centre can go from its start in a straight line with the whole base still on the table: the corner of the
    /// slab inset by the base's bounding radius that lies farthest from the start, and its distance. A minimum move the table has no room
    /// for is held to this. The start itself, at distance zero, when the base is wider than the slab.
    /// </summary>
    public static (double Distance, Point2 To) FarthestOnTable(PlacedModel start, TableSize table)
    {
        var origin = start.Placement.Position.Horizontal;
        var (centre, bound) = start.BaseOutline().BoundingCircle();
        var radius = bound + centre.DistanceTo(origin);
        if (2 * radius > table.Width || 2 * radius > table.Length) return (0, origin);
        Point2[] corners = [new(radius, radius), new(table.Width - radius, radius), new(radius, table.Length - radius), new(table.Width - radius, table.Length - radius)];
        var far = corners.MaxBy(c => origin.DistanceTo(c));
        return (origin.DistanceTo(far), far);
    }

    /// <summary>
    /// How far the base centre can go from its start in a straight line towards `toward` with the whole base still on the table (the slab
    /// inset as FarthestOnTable insets it). Zero when `toward` is the start or the base is wider than the slab.
    /// </summary>
    public static double RoomAlong(PlacedModel start, Point2 toward, TableSize table)
    {
        var origin = start.Placement.Position.Horizontal;
        var (centre, bound) = start.BaseOutline().BoundingCircle();
        var radius = bound + centre.DistanceTo(origin);
        var delta = toward - origin;
        if (delta.Length <= Tolerance.Distance || 2 * radius > table.Width || 2 * radius > table.Length) return 0;
        double dx = delta.X / delta.Length, dy = delta.Y / delta.Length, room = double.PositiveInfinity;
        if (dx > 1e-12) room = Math.Min(room, (table.Width - radius - origin.X) / dx);
        if (dx < -1e-12) room = Math.Min(room, (radius - origin.X) / dx);
        if (dy > 1e-12) room = Math.Min(room, (table.Length - radius - origin.Y) / dy);
        if (dy < -1e-12) room = Math.Min(room, (radius - origin.Y) / dy);
        return Math.Max(0, room);
    }

    /// <summary>
    /// Volumes whose footprint the base touches at any point of the straight path from start to destination, in input
    /// order. Rulebook p.11's "moves in or through" — a dangerous terrain test is owed for a piece crossed and left behind.
    /// </summary>
    public static IReadOnlyList<Guid> VolumesCrossed(PlacedModel start, Point2 destination, IReadOnlyList<WorldVolume> volumes) =>
        VolumesOnPath(start, [start.Placement.Position.Horizontal, destination], volumes);

    /// <summary>The same along a judged move: with a jump, along the walk to it and from where it lands on, that spot with it. One taken where the base
    /// stands goes out over the ground there as over any.</summary>
    public static IReadOnlyList<Guid> VolumesOnPath(PlacedModel start, MoveCheck move, IReadOnlyList<WorldVolume> volumes)
    {
        if (move.Track is { } way) return VolumesOnPath(start, way, volumes);
        if (move.Jump is not { } jump) return VolumesOnPath(start, move.Path, volumes);
        var after = VolumesOnPath(start, [.. move.Path.Skip(jump + 1)], volumes);
        if (jump == 0) return after;
        var before = VolumesOnPath(start, [.. move.Path.Take(jump + 1)], volumes);
        return volumes.Select(v => v.Id).Where(id => before.Contains(id) || after.Contains(id)).Distinct().ToList();
    }

    /// <summary>The same along a path (MoveCheck.Path, from the start): the volumes the base touches on any leg, in input order.</summary>
    public static IReadOnlyList<Guid> VolumesOnPath(PlacedModel start, IReadOnlyList<Point2> path, IReadOnlyList<WorldVolume> volumes)
    {
        if (volumes.Count == 0) return [];
        var reach = path.Max(p => p.DistanceTo(start.Placement.Position.Horizontal));
        var space = new MoveSpace(start, reach + 1, [], volumes, [], null, null, null);
        var touched = space.Touched(path, MoveSpace.Difficult);
        return volumes.Where(v => touched.Contains(v.Id)).Select(v => v.Id).Distinct().ToList();
    }
}
