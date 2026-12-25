namespace Tabletop.Geometry.Tests;

/// <summary>
/// A charge's reach with one placement in it (a 3" jump, `jump`): the walk is at most the limit, the jump counts toward neither it nor the difficult
/// cap, and it meets nothing between its ends.
/// </summary>
public class ContactReachJumpTests
{
    static readonly TableSize Opr = new(72, 48);
    // Across the whole table, 1" deep: with a 1.26" base, a jump from edge to edge is 2.26".
    static WorldVolume Band(double x, double depth, TerrainDeclarations d) => Fx.Box(x, 24, depth, 48, 0, 3, VolumeKind.Area, d);

    static bool Reach(double from, double to, double jump, IReadOnlyList<WorldVolume> impassable, IReadOnlyList<WorldVolume> difficult, double limit = 12) =>
        Movement.ContactInReach(Fx.Model(from, 24), Fx.Model(to, 24), limit, impassable, Opr, [.. impassable, .. difficult], 3, difficult, 6, jump: jump > 0 ? new JumpTerms(jump) : null);

    [Fact]
    public void A_jump_in_the_open_adds_its_length_and_no_more()
    {
        Assert.True(Reach(10, 10 + 14.9 + 1.26, 3, [], []));
        Assert.False(Reach(10, 10 + 15.1 + 1.26, 3, [], []));
    }

    [Fact]
    public void A_jump_over_difficult_ground_with_no_way_round_leaves_the_move_uncapped()
    {
        var wood = Band(20, 1, TerrainDeclarations.Difficult);
        Assert.True(Reach(10, 24, 3, [], [wood]));            // 12.74": 8" in the open, over the wood, on
        Assert.False(Reach(10, 24, 0, [], [wood]));
        Assert.False(Reach(10, 24, 2.2, [], [wood]));         // a jump the wood is too deep for: 6" and 2.2" in all
        Assert.True(Reach(10, 24, 2.3, [], [wood]));
        Assert.False(Reach(10, 26.4, 3, [], [wood]));         // 15.14": the walk is still 12"
    }

    [Fact]
    public void A_jump_clears_a_wall_only_from_edge_to_edge()
    {
        var wall = Band(20, 1, TerrainDeclarations.Impassable);
        Assert.True(Reach(10, 24, 3, [wall], []));
        Assert.False(Reach(10, 24, 2.2, [wall], []));
        Assert.False(Reach(10, 24, 3, [Band(20, 2, TerrainDeclarations.Impassable)], []));      // 3.26" from edge to edge
    }

    [Fact]
    public void A_model_standing_in_difficult_ground_jumps_out_first_and_walks_uncapped()
    {
        var wood = Band(20, 4, TerrainDeclarations.Difficult);      // to x 22; clear of it at 22.63
        Assert.True(Reach(20, 35, 3, [], [wood]));
        Assert.False(Reach(18.5, 33.5, 3, [], [wood]));             // 4.13" to clear ground: capped
    }

    [Fact]
    public void A_jump_off_the_straight_line_crosses_a_wood_where_it_is_thin()
    {
        // 6" deep on the straight line, 1" deep 3" to its side, no way round either.
        WorldVolume[] woods = [Fx.Box(20, 12, 6, 25, 0, 3, VolumeKind.Area, TerrainDeclarations.Difficult), Fx.Box(20, 36.2, 1, 23.6, 0, 3, VolumeKind.Area, TerrainDeclarations.Difficult)];
        Assert.True(Reach(13, 27, 3, [], woods));
        Assert.False(Reach(13, 27, 3, [], [woods[0], Fx.Box(20, 36.2, 6, 23.6, 0, 3, VolumeKind.Area, TerrainDeclarations.Difficult)]));
    }

    /// <summary>Over random tables the search never says less than a plain search over a grid of jumps finds, less the grid's own slack, nor more
    /// than the straight line allows.</summary>
    [Fact]
    public void The_search_agrees_with_a_plain_one_over_random_tables()
    {
        var random = new Random(5);
        int tables = 0, found = 0, onlyByJump = 0;
        for (var n = 0; n < 150; n++)
        {
            double In(double a, double b) => a + (b - a) * random.NextDouble();
            var walls = Enumerable.Range(0, 2).Select(_ => Fx.Box(In(14, 20), In(18, 30), In(0.3, 1.5), In(6, 20), 0, 3, VolumeKind.Area, TerrainDeclarations.Impassable)).ToList();
            var woods = Enumerable.Range(0, 2).Select(_ => Fx.Box(In(14, 20), In(18, 30), In(0.5, 4), In(8, 24), 0, 3, VolumeKind.Area, TerrainDeclarations.Difficult)).ToList();
            PlacedModel start = Fx.Model(12, 24), target = Fx.Model(In(20, 26), In(20, 28));
            if (walls.Any(w => Distance.EdgeToEdge(start, w) <= 0 || Distance.EdgeToEdge(target, w) <= 1.4)) continue;
            tables++;
            bool Search(double limit, double jump) => Movement.ContactInReach(start, target, limit, walls, Opr, [.. walls, .. woods], 3, woods, 6, jump: jump > 0 ? new JumpTerms(jump) : null);
            var plain = Plain(start, target, 10, 3, walls, woods);
            var got = Search(10, 3);
            if (plain) Assert.True(got, $"table {n}: the plain search reaches, this one does not");
            if (got) { found++; if (!Search(13, 0)) onlyByJump++; Assert.True(Plain(start, target, 10.6, 3.6, walls, woods), $"table {n}: reached, but by no jump on the grid"); }
        }
        Assert.InRange(found, 10, tables - 10);
        Assert.True(onlyByJump >= 5, $"{onlyByJump} of {found} reached, of {tables} tables, only by a jump");
    }

    /// <summary>Asked of a whole unit at once, the answer is that of its models asked one by one, each with a reach of its own built here.</summary>
    [Fact]
    public void Several_targets_are_in_reach_when_any_one_of_them_is()
    {
        Guid own = Guid.NewGuid(), foe = Guid.NewGuid(), third = Guid.NewGuid();
        var random = new Random(156);
        int tables = 0, found = 0, onlyByJump = 0, notTheFirst = 0;
        for (var n = 0; n < 400; n++)
        {
            double In(double a, double b) => a + (b - a) * random.NextDouble();
            var walls = Enumerable.Range(0, 2).Select(_ => Fx.Box(In(14, 22), In(18, 30), In(0.3, 2), In(6, 20), 0, 3, VolumeKind.Area, TerrainDeclarations.Impassable)).ToList();
            var woods = Enumerable.Range(0, 2).Select(_ => Fx.Box(In(14, 22), In(18, 30), In(0.5, 4), In(8, 24), 0, 3, VolumeKind.Area, TerrainDeclarations.Difficult)).ToList();
            WorldVolume[] all = [.. walls, .. woods];
            var start = Fx.Model(12, 24);
            double x = In(18, 27), y = In(18, 28);
            var targets = Enumerable.Range(0, random.Next(2, 5)).Select(i => Fx.Model(x + In(-0.3, 0.3), y + 2 * i)).ToList();
            // Another unit in the way, gone round as its perimeter; the targets as their bases.
            PlacedModel[] others = [Fx.Model(In(15, 18), 22), Fx.Model(In(15, 18), 25)];
            if (walls.Any(w => Distance.EdgeToEdge(start, w) <= 0 || targets.Any(t => Distance.EdgeToEdge(t, w) <= 0))) continue;
            tables++;
            PlacedModel[] models = [.. targets, .. others];
            var units = new MoveUnits([.. targets.Select(_ => foe), .. others.Select(_ => third)], own, [foe]);
            var jump = n % 3 == 0 ? new JumpTerms(6, Less: 6) : new JumpTerms(3);

            bool Walks(PlacedModel t) => Movement.ContactInReach(start, t, 10, walls, Opr, all, 3, woods, 6, models: models, units: units);
            bool Jumps(PlacedModel t)
            {
                var reach = MoveReach.Build(start, 10, walls, woods, 6, Opr, models, all, units: units, jump: jump);
                return Movement.ContactPoints(start, t, UnitFormation.ContactGap, 16).Any(at => reach.Reaches(at));
            }
            var each = targets.Select(t => Walks(t) || Jumps(t)).ToList();

            Assert.Equal(each, targets.Select(t => Movement.ContactInReach(start, t, 10, walls, Opr, all, 3, woods, 6, models: models, units: units, jump: jump)));
            Assert.Equal(each.Contains(true), Movement.ContactInReach(start, targets, 10, walls, Opr, all, 3, woods, 6, null, models, units, jump));
            Assert.Equal(targets.Any(Walks), Movement.ContactInReach(start, targets, 10, walls, Opr, all, 3, woods, 6, null, models, units, null));
            if (!each.Contains(true)) continue;
            found++;
            if (!targets.Any(Walks)) { onlyByJump++; if (!each[0]) notTheFirst++; }
        }
        Assert.InRange(found, tables / 5, tables - tables / 5);
        Assert.True(onlyByJump >= 20 && found - onlyByJump >= 5 && notTheFirst >= 5, $"{tables} tables, {found} reached, {onlyByJump} only by a jump, {notTheFirst} of those not at the first target");
    }

    [Fact]
    public void No_target_is_in_reach_of_none() =>
        Assert.False(Movement.ContactInReach(Fx.Model(12, 24), [], 12, [], Opr, [], 3, null, null, null, null, null, new JumpTerms(3)));

    /// <summary>Every take-off and landing on a 0.5" grid, each walk judged by Movement.Check.</summary>
    static bool Plain(PlacedModel start, PlacedModel target, double limit, double jump, List<WorldVolume> walls, List<WorldVolume> woods)
    {
        const double step = 0.5;
        PlacedModel At(Point2 p) => start with { Placement = start.Placement with { Position = new Point3(p.X, p.Y, 0) } };
        // The walk, and whether it enters a wood; round the woods first, as Check does.
        (double Length, bool Wood)? Walk(PlacedModel from, Point2 to) =>
            Movement.Check(from, to, limit, walls, woods, 6, Opr) is { WithinAllowance: true, CrossesImpassable: false, LeavesTable: false } c ? (c.Distance, c.EntersDifficult) : null;
        var origin = start.Placement.Position.Horizontal;
        var grid = new List<Point2> { origin };
        for (var x = origin.X - 2; x <= 27; x += step) for (var y = 14.0; y <= 34; y += step) grid.Add(new Point2(x, y));
        var contacts = Movement.ContactPoints(start, target, 0.01, 16);
        var goal = target.Placement.Position.Horizontal;
        var outs = grid.Where(p => origin.DistanceTo(p) + Math.Max(0, p.DistanceTo(goal) - 1.3 - jump) <= limit).Select(p => (At: p, Walk: Walk(start, p))).Where(o => o.Walk is not null).ToList();
        var ins = new Dictionary<Point2, (double Length, bool Wood)?>();
        (double, bool)? On(Point2 q)
        {
            if (ins.TryGetValue(q, out var known)) return known;
            // Check lets a base out of a wall it starts in; a jump may not land in one.
            if (walls.Any(w => Distance.EdgeToEdge(At(q), w) <= 0)) return ins[q] = null;
            var best = contacts.Where(c => q.DistanceTo(c) <= limit).Select(c => Walk(At(q), c)).Where(w => w is not null).OrderBy(w => w!.Value.Wood).ThenBy(w => w!.Value.Length).FirstOrDefault();
            return ins[q] = best;
        }
        foreach (var (p, walked) in outs)
            foreach (var q in grid.Concat(contacts))
                if (p.DistanceTo(q) <= jump && walked!.Value.Length + Math.Max(0, q.DistanceTo(goal) - 1.3) <= limit && On(q) is var (length, wood)
                    && walked.Value.Length + length <= (wood || walked.Value.Wood ? Math.Min(limit, 6) : limit)) return true;
        return false;
    }
}
