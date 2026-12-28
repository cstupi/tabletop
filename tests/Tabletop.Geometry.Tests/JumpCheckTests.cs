namespace Tabletop.Geometry.Tests;

/// <summary>
/// A move with a stated jump judged (Movement.Check with a MoveJump): the walk to it and the walk on share one allowance and one choice of what to go
/// round, and every way MoveReach draws is one it allows. Spec 2026-12-22-teleport-in-one-drag-design.md → How it is built.
/// </summary>
public class JumpCheckTests
{
    static readonly TableSize Opr = new(72, 48);
    static WorldVolume Piece(double x, double y, double width, double length, TerrainDeclarations d) => Fx.Box(x, y, width, length, 0, 3, VolumeKind.Area, d);

    static MoveCheck Check(PlacedModel m, Point2 from, Point2 to, Point2 end, double walk = 12, WorldVolume[]? walls = null, WorldVolume[]? woods = null, double? cap = 6,
        IReadOnlyList<PlacedModel>? models = null, MoveUnits? units = null, WorldVolume[]? steep = null) =>
        Movement.Check(m, end, walk, walls ?? [], woods ?? [], cap, Opr, models, [], steep: steep, units: units, jump: new MoveJump(from, to));

    [Fact]
    public void Only_the_walk_counts_toward_the_allowance()
    {
        var m = Fx.Model(20, 24);
        var check = Check(m, new(28, 24), new(34, 24), new(38, 24));
        Assert.True(check is { WithinAllowance: true, CrossesImpassable: false, EntersDifficult: false, Jump: 1 });
        Assert.Equal(12, check.Distance, 6);
        Assert.Equal([new(20, 24), new(28, 24), new(34, 24), new(38, 24)], check.Path);
        var over = Check(m, new(28, 24), new(34, 24), new(38.1, 24));
        Assert.True(over is { WithinAllowance: false, CrossesImpassable: false });
        Assert.Equal(12.1, over.Distance, 6);
    }

    [Fact]
    public void What_the_jump_passes_over_is_not_judged_and_what_either_walk_meets_is()
    {
        var m = Fx.Model(20, 24); var wall = Piece(30, 24, 2, 48, TerrainDeclarations.Impassable); var wood = Piece(30, 24, 2, 48, TerrainDeclarations.Difficult);
        Assert.True(Check(m, new(27, 24), new(33, 24), new(34, 24), walls: [wall]) is { WithinAllowance: true, CrossesImpassable: false });
        Assert.True(Check(m, new(27, 24), new(33, 24), new(34, 24), woods: [wood]) is { WithinAllowance: true, EntersDifficult: false, EffectiveAllowance: 12 });
        Assert.True(Check(m, new(21, 24), new(27, 24), new(34, 24), walls: [wall]) is { WithinAllowance: false, CrossesImpassable: true });
        Assert.True(Check(m, new(33, 24), new(34, 24), new(34, 24), walls: [wall]) is { WithinAllowance: false, CrossesImpassable: true });
        Assert.True(Check(m, new(24, 24), new(30, 24), new(32, 24), walls: [wall]) is { WithinAllowance: false, CrossesImpassable: true });      // lands in it
    }

    [Fact]
    public void Landing_in_difficult_ground_enters_it_and_the_cap_holds_both_walks()
    {
        var m = Fx.Model(20, 24); var wood = Piece(30, 24, 4, 48, TerrainDeclarations.Difficult);
        Assert.True(Check(m, new(24, 24), new(30, 24), new(30, 24), woods: [wood]) is { WithinAllowance: true, EntersDifficult: true, EffectiveAllowance: 6 });
        Assert.True(Check(m, new(24, 24), new(30, 24), new(32, 24), woods: [wood]) is { WithinAllowance: true, Distance: < 6.001 });
        Assert.True(Check(m, new(25, 24), new(30, 24), new(32, 24), woods: [wood]) is { WithinAllowance: false, EntersDifficult: true });          // 5" and 2"
    }

    /// <summary>Below zero the cap is overspent (an earlier segment walked more): a jump lands clear of such ground or not at all, and the reach and the check agree.</summary>
    [Fact]
    public void An_overspent_cap_leaves_difficult_ground_only_to_be_passed_over()
    {
        var m = Fx.Model(24, 24); var wood = Piece(30, 24, 4, 48, TerrainDeclarations.Difficult);
        foreach (var walk in new[] { 0.0, 3 })
            foreach (var (cap, into) in new[] { (0.0, true), (-3, false) })
            {
                var reach = MoveReach.Build(m, walk, [], [wood], cap, Opr, jump: new JumpTerms(9));
                Assert.Equal(into, reach.Reaches(new(30, 24)));
                Assert.True(reach.Reaches(new(33, 24)));
                Assert.Equal(into, Check(m, new(24, 24), new(30, 24), new(30, 24), walk, woods: [wood], cap: cap).WithinAllowance);
                Assert.True(Check(m, new(24, 24), new(33, 24), new(33, 24), walk, woods: [wood], cap: cap).WithinAllowance);
            }
    }

    /// <summary>Issue #167: once one model goes into difficult ground every model of the unit walks at most the cap (p.11; 3.6.1 p.12), also one with no such ground in
    /// its own reach. The way itself is open, the wood off it.</summary>
    [Theory]
    [InlineData(6, 6, 40)]      // Ethereal's terms, the wood out of this model's reach
    [InlineData(6, 6, 22)]      // in it
    [InlineData(6, 0, 40)]      // Teleport's
    [InlineData(6, 0, 22)]
    public void A_held_way_walks_at_most_the_cap_and_jumps_the_rest(double within, double less, double woodY)
    {
        var reach = MoveReach.Build(Fx.Model(15, 11), 12, [], [Piece(20, woodY, 6, 4, TerrainDeclarations.Difficult)], 6, Opr, jump: new JumpTerms(within, less));
        var to = new Point2(25, 11);
        Assert.True(reach.Reaches(to, 6));
        var held = reach.Route(to, shortest: true);
        Assert.NotNull(held.Jump);
        Assert.True(held.Distance <= 6 + 1e-6, $"walks {held.Distance}");
        Assert.True(reach.Route(to) is { Jump: null, Distance: < 10.001 });          // its own move, the unit not held, walks all of it
    }

    /// <summary>The steep ground a move is on or off is read where it starts, not where it lands.</summary>
    [Fact]
    public void A_hill_landed_on_is_difficult_and_the_one_it_starts_on_is_not()
    {
        var hill = Piece(30, 24, 6, 6, TerrainDeclarations.Steep);
        Assert.True(Check(Fx.Model(20, 24), new(24, 24), new(30, 24), new(30, 24), steep: [hill]).EntersDifficult);
        Assert.False(Check(Fx.Model(30, 24), new(30, 24), new(36, 24), new(30, 24), steep: [hill]).EntersDifficult);
    }

    [Fact]
    public void Out_of_a_wood_by_the_jump_enters_none()
    {
        var wood = Piece(20, 24, 3, 3, TerrainDeclarations.Difficult);
        var check = Check(Fx.Model(20, 24), new(20, 24), new(26, 24), new(36, 24), woods: [wood]);
        Assert.True(check is { WithinAllowance: true, EntersDifficult: false, Jump: 0 });
        Assert.Empty(Movement.VolumesOnPath(Fx.Model(20, 24), check, [wood]));
    }

    [Fact]
    public void Only_ground_a_walk_meets_or_the_landing_is_on_is_on_its_way()
    {
        WorldVolume before = Piece(23, 24, 1, 4, TerrainDeclarations.Dangerous), under = Piece(29, 24, 1, 4, TerrainDeclarations.Dangerous), landed = Piece(33, 24, 1, 4, TerrainDeclarations.Dangerous);
        var m = Fx.Model(20, 24);
        var check = Check(m, new(26, 24), new(32.5, 24), new(32.5, 24));
        Assert.Equal([before.Id, landed.Id], Movement.VolumesOnPath(m, check, [before, under, landed]));
    }

    /// <summary>A unit of two 4" apart: its perimeter, not its bases, holds the ground between them.</summary>
    [Fact]
    public void A_jump_ends_among_another_unit_only_where_the_move_does()
    {
        var m = Fx.Model(20, 24); PlacedModel[] two = [Fx.Model(30, 22), Fx.Model(30, 26)];
        Guid own = Guid.NewGuid(), other = Guid.NewGuid(); var units = new MoveUnits([other, other], own);
        Assert.True(Check(m, new(26, 24), new(30, 24), new(30, 24), models: two, units: units) is { WithinAllowance: true, CrossesModels: false });
        var through = Check(m, new(26, 24), new(30, 24), new(34, 24), models: two, units: units);
        Assert.True(through is { WithinAllowance: true, CrossesModels: true });
        Assert.Equal(other, through.Unit);
        Assert.True(Check(m, new(26, 24), new(32, 24), new(34, 24), models: two, units: units) is { WithinAllowance: true, CrossesModels: false });
        Assert.True(Check(m, new(26, 24), new(30, 22), new(30, 22), models: two, units: units).CrossesModels);                      // on a base
    }

    [Fact]
    public void Neither_end_of_a_jump_leaves_the_table()
    {
        var m = Fx.Model(66, 24);
        Assert.True(Check(m, new(68, 24), new(71.9, 24), new(70, 24)).LeavesTable);
        Assert.False(Check(m, new(68, 24), new(71, 24), new(70, 24)).LeavesTable);
    }

    /// <summary>
    /// Over random tables, bases, hills, pits, and units it may start among: the jump of every way MoveReach draws, whether the unit is held to the cap or
    /// not, is one the check allows, for no more walking, and entering difficult ground only where the way says so. So no drag is refused by the server.
    /// </summary>
    [Fact]
    public void Every_way_the_reach_draws_is_allowed()
    {
        var random = new Random(23);
        Base[] bases = [Base.Circle(0.984), Base.Circle(1.575), Base.Circle(2.362), Base.Oval(2.362, 1.378), Base.Oval(4.724, 3.622)];
        int jumped = 0, enters = 0, capped = 0, among = 0;
        for (var n = 0; n < 250; n++)
        {
            double Pick(double a, double b) => a + (b - a) * random.NextDouble();
            WorldVolume[] Pieces(int count, TerrainDeclarations d, double deep) => [.. Enumerable.Range(0, count).Select(_ => Piece(Pick(20, 34), Pick(14, 34), Pick(0.3, deep), Pick(3, 16), d))];
            var m = Fx.Model(bases[n % bases.Length], 20, 24, yaw: Pick(0, 180));
            WorldVolume[] walls = [.. Pieces(2, TerrainDeclarations.Impassable, 2).Where(w => Distance.EdgeToEdge(m, w) > 0.01)];
            WorldVolume[] woods = Pieces(2, TerrainDeclarations.Difficult, 4), pits = Pieces(1, TerrainDeclarations.Dangerous, 3), hills = Pieces(1, TerrainDeclarations.Steep, 6);
            // On every fifth table the difficult ground is out of reach, as for a model whose unit another one takes into a wood.
            if (n % 5 == 4) (woods, hills) = ([Piece(60, 24, 4, 8, TerrainDeclarations.Difficult)], []);
            Guid own = Guid.NewGuid(); var models = new List<PlacedModel>(); var of = new List<Guid>();
            for (var u = 0; u < 3; u++)
            {
                var id = Guid.NewGuid(); double x = u == 0 && n % 4 == 0 ? 20 : Pick(24, 34), y = u == 0 && n % 4 == 0 ? Pick(21.8, 23.5) : Pick(16, 32);
                foreach (var (dx, dy) in new[] { (-2.5, 0.0), (2.5, 0.0), (0.0, 2.5) })
                    if (Fx.Model(x + dx, y + dy) is var other && !Overlap.Bases(m, other)) { models.Add(other); of.Add(id); }
            }
            var units = new MoveUnits(of, own);
            if (n % 4 == 0 && new MoveSpace(m, 3, [], [], [], Opr, models, [], units: units).Obstacles.Count(o => o.Id == of[0]) > 1) among++;
            IReadOnlyList<WorldVolume> slow = [.. woods, .. Movement.SteepEntering(m, hills)];
            var terms = (n % 3) switch { 0 => new JumpTerms(6, Less: 6), 1 => new JumpTerms(6), _ => new JumpTerms(3) };
            var reach = MoveReach.Build(m, 12, walls, slow, 6, Opr, models, [.. walls, .. woods, .. pits, .. hills], pits, units: units, jump: terms);
            for (var k = 0; k < 30; k++)
            {
                double angle = Pick(0, 2 * Math.PI), r = 18 * Math.Sqrt(random.NextDouble());
                var to = new Point2(20 + r * Math.Cos(angle), 24 + r * Math.Sin(angle));
                foreach (var held in new[] { false, true })
                {
                    if (!(held ? reach.Reaches(to, 6) : reach.Reaches(to)) || reach.Route(to, held) is not { } path) continue;
                    if (held) Assert.True(path.Distance <= 6 + 1e-6, $"table {n} to {to}: held to 6\", the way walks {path.Distance}");
                    if (path.Jump is not { } j) continue;
                    jumped++; if (held) capped++; else if (path.EntersDifficult) enters++;
                    var walk = held ? Math.Min(6, 12 - terms.Less) : 12 - terms.Less;
                    var check = Movement.Check(m, to, walk, walls, held ? [] : woods, held ? null : 6, Opr, models, [.. walls, .. woods, .. pits, .. hills], pits,
                        held ? null : hills, units, new MoveJump(path.Points[j], path.Points[j + 1]));
                    Assert.True(check is { WithinAllowance: true, CrossesImpassable: false, CrossesModels: false, LeavesTable: false }, $"table {n} to {to}, held {held}: {check}");
                    Assert.True(check.Distance <= path.Distance + 1e-6 || check.EntersDifficult != path.EntersDifficult, $"table {n} to {to}: walks {check.Distance}, drawn {path.Distance}");
                    Assert.True(path.EntersDifficult || !check.EntersDifficult, $"table {n} to {to}: enters difficult ground the way does not");
                }
            }
        }
        Assert.True(jumped > 1500 && enters > 100 && capped > 400 && among > 25, $"{jumped} jumped, {enters} entering, {capped} capped, {among} among a unit");
    }
}
