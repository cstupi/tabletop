namespace Tabletop.Geometry;

/// <summary>Movement.Check over terrain with levels (Climb, Levels.Apply): the same choices and verdicts, each path found by LevelSpace.</summary>
public static partial class Movement
{
    static MoveCheck Check(PlacedModel start, Point2 destination, double allowance, IReadOnlyList<WorldVolume> impassable, IReadOnlyList<WorldVolume> difficult,
        double? difficultCap, TableSize? table, IReadOnlyList<PlacedModel>? models, IReadOnlyList<WorldVolume> surfaces, IReadOnlyList<WorldVolume> dangerous, MoveUnits? units,
        MoveJump? jump, Climb climb)
    {
        var origin = start.Placement.Position.Horizontal;
        var over = jump is { } j ? j.From.DistanceTo(j.To) : 0;
        var straight = jump is { } leap ? origin.DistanceTo(leap.From) + leap.To.DistanceTo(destination) : origin.DistanceTo(destination);
        var space = new LevelSpace(start, Math.Max(allowance, 0) + over + 1e-3, impassable, difficult, dangerous, table, models, surfaces, climb.Step, units: units);
        var outline = start.BaseOutline();
        var leaves = Leaves(outline, origin, destination, table) || (jump is { } l && (Leaves(outline, origin, l.From, table) || Leaves(outline, origin, l.To, table)));
        if (!(leaves && space.HasTable))
        {
            if (Fit(space, MoveSpace.Held) is { } fits) return fits;
            if ((space.Present & MoveSpace.Models) != 0 && Fit(space, MoveSpace.Walls) is { } through)
                return through with { CrossesModels = true, Unit = UnitOf(space.FirstMet(through.Track!)) };
        }
        // No way fits: the shortest at any length, for its length.
        var far = Math.Min(2 * Math.Max(Math.Max(allowance, straight), 1), 4 * Table.MaxEdge);
        var outer = new LevelSpace(start, far + over, impassable, difficult, [], table, null, surfaces, climb.Step);
        var ends = outer.Ends(destination, MoveSpace.Walls, climb.To);
        var line = Line(outer, ends);
        bool Enters(MoveTrack way) => outer.Touched(way, MoveSpace.Difficult).Count > 0;
        var crosses = jump is { } hop
            ? outer.Walk(origin, outer.Starts, hop.From, MoveSpace.Walls, fromStart: true) == 0 || (outer.Walk(hop.To, outer.Open(hop.To, MoveSpace.Walls), destination, MoveSpace.Walls) & ends) == 0
            : (outer.Walk(origin, outer.Starts, destination, MoveSpace.Walls, fromStart: true) & ends) == 0;
        if (leaves && space.HasTable) return line with { WithinAllowance = straight <= allowance + Tolerance.Distance, CrossesImpassable = crosses, EntersDifficult = Enters(line.Track!) };
        if (Way(outer, ends, MoveSpace.Walls, far) is { } longer)
        {
            var enters = Enters(longer.Track!);
            return Judged(longer, enters && difficultCap is { } c ? Math.Min(allowance, c) : allowance, enters) with { WithinAllowance = false, CrossesImpassable = crosses };
        }
        return line with { CrossesImpassable = true, EntersDifficult = Enters(line.Track!) };

        MoveCheck? Fit(LevelSpace on, int walls)
        {
            var to = on.Ends(destination, walls, climb.To, lands: jump is { } hop && hop.To.DistanceTo(destination) < 1e-9);
            if (to == 0) return null;
            foreach (var (avoid, limit) in Choices(on.Present, allowance, difficultCap))
            {
                if (Way(on, to, walls | avoid, limit) is not { } way) continue;
                var enters = (avoid & MoveSpace.Difficult) == 0 && on.Touched(way.Track!, MoveSpace.Difficult).Count > 0;
                var effective = enters && difficultCap is { } cap ? Math.Min(allowance, cap) : allowance;
                if (way.Distance <= effective + Tolerance.Distance) return Judged(way, effective, enters);
            }
            return null;
        }
        MovePath? Way(LevelSpace on, ulong to, int mask, double limit)
        {
            if (jump is not { } hop)
                return on.Route(destination, to, mask, limit) is { } way ? new MovePath(way.Points, way.Length, false) { Level = way.Height, Track = way.Way } : null;
            if (on.Route(hop.From, on.Open(hop.From, mask), mask, limit) is not { } before) return null;
            return (hop.To.DistanceTo(destination) < 1e-9 ? on.Landing(destination, to & on.Lands(destination, mask))
                : on.Route(destination, to, mask, limit - before.Length, (hop.To, on.Open(hop.To, mask)))) is { } after ? LevelJump.Joined(before, after) : null;
        }
        MoveCheck Judged(MovePath way, double effective, bool enters) =>
            new(way.Distance, effective, true, false, enters, leaves, way.Points, Jump: way.Jump) { Level = way.Level, Track = way.Track };
        MoveCheck Line(LevelSpace on, ulong to)
        {
            var from = on.HeightAt(origin, on.Start);
            var at = to == 0 ? from : on.HeightAt(destination, System.Numerics.BitOperations.TrailingZeroCount(to));
            List<Point2> path = jump is { } hop ? [origin, hop.From, hop.To, destination] : [origin, destination];
            return new MoveCheck(straight, allowance, false, true, false, leaves, path, Jump: jump is null ? null : 1)
            {
                Level = at, Track = new MoveTrack([.. path.Select((p, i) => new Point3(p.X, p.Y, i == 0 ? from : at))], jump is null ? null : 1),
            };
        }
    }

    /// <summary>The volumes the base touches where it stands: VolumesOnPath of a path of no length, in height too where a raised Solid is under the base.</summary>
    public static IReadOnlyList<Guid> VolumesAt(PlacedModel at, IReadOnlyList<WorldVolume> volumes, IReadOnlyList<WorldVolume> surfaces) =>
        volumes.Count == 0 ? [] : Levels.Apply(at, 0, surfaces, []) ? VolumesOnPath(at, new MoveTrack([at.Placement.Position]), volumes)
            : VolumesOnPath(at, [at.Placement.Position.Horizontal, at.Placement.Position.Horizontal], volumes);

    /// <summary>The volumes the base touches along a way over levels, in plan and in height, ends included, in input order.</summary>
    static IReadOnlyList<Guid> VolumesOnPath(PlacedModel start, MoveTrack way, IReadOnlyList<WorldVolume> volumes)
    {
        if (volumes.Count == 0) return [];
        var origin = start.Placement.Position.Horizontal;
        var footing = start.BaseOutline();
        var legs = way.Legs().ToList();
        return volumes.Where(v =>
        {
            double bottom = v.WorldBottom() - Tolerance.Distance, top = v.WorldTop() + Tolerance.Distance;
            if (!legs.Any(l => l.Height <= top && l.Height + start.Body.Height >= bottom)) return false;
            var shape = MoveShape.Of(v.WorldOutline(), footing, origin);
            return legs.Any(l => l.Height <= top && l.Height + start.Body.Height >= bottom && (shape.Holds(l.A) || shape.Blocks(l.A, l.B)));
        }).Select(v => v.Id).Distinct().ToList();
    }
}
