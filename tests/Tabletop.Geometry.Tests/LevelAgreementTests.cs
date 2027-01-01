using System.Diagnostics;
using Xunit.Abstractions;

namespace Tabletop.Geometry.Tests;

/// <summary>The one test of a move over levels, asked every way it is asked: a move judged, a reach drawn, dragged and clamped, a charge offered; and a table with nothing raised is
/// what it was.</summary>
public class LevelAgreementTests(ITestOutputHelper output)
{
    static readonly TableSize Table = new(48, 48);
    static readonly Climb Step = new(3);
    static readonly Guid Own = Guid.NewGuid(), Foe = Guid.NewGuid(), Friend = Guid.NewGuid();

    /// <summary>A village: walkways and a platform at 3", a two-deck tower, a ramp, a hut on the platform and one on the ground, a pit, a wood, two units.</summary>
    internal static (List<WorldVolume> Terrain, List<PlacedModel> Models, List<Guid> Units) Village()
    {
        const TerrainDeclarations impassable = TerrainDeclarations.Impassable;
        List<WorldVolume> terrain =
        [
            Fx.Box(20, 20, 7, 7, 2.75, 3), Fx.Box(27.1, 20, 7, 3.5, 2.75, 3), Fx.Box(33, 22, 7, 3.5, 2.75, 3, yaw: 30), Fx.Box(20, 27, 3.5, 7, 2.75, 3),
            Fx.Box(30, 30, 4.5, 6.5, 2.75, 3), Fx.Box(30, 31, 4.5, 4.5, 5.75, 6),
            .. Enumerable.Range(0, 12).Select(i => Fx.Box(10.75 + i * 0.5, 20, 0.5, 3, 0, 0.25 * (i + 1))),
            Fx.Box(21.5, 21.5, 2, 2, 0, 3, d: impassable, z: 3), Fx.Box(14, 27, 4, 3, 0, 3, d: impassable, yaw: 20), Fx.Box(26, 25, 0.4, 5, 2.5, 6, d: impassable),
            Fx.Box(24, 16, 4, 3, 0, 0.5, VolumeKind.Area, TerrainDeclarations.Dangerous), Fx.Cylinder(35, 27, 3, 0, 5, VolumeKind.Area, TerrainDeclarations.Difficult),
        ];
        List<PlacedModel> models =
        [
            Fx.Model(18, 18, 3), Fx.Model(19.5, 18, 3), Fx.Model(21, 18, 3), Fx.Model(17, 15), Fx.Model(18.5, 15),
            Fx.Model(28, 24), Fx.Model(29.5, 24.5), Fx.Model(28, 20, 3), Fx.Model(30, 31, 6),
        ];
        return (terrain, models, [Foe, Foe, Foe, Foe, Foe, Friend, Friend, Friend, Friend]);
    }

    static List<WorldVolume> Of(List<WorldVolume> terrain, TerrainDeclarations d) => [.. terrain.Where(v => v.Volume.Declarations.HasFlag(d))];

    static MoveReach Reach(PlacedModel start, double allowance, List<WorldVolume> terrain, List<PlacedModel> models, List<Guid> units, JumpTerms? jump = null) =>
        MoveReach.Build(start, allowance, Of(terrain, TerrainDeclarations.Impassable), Of(terrain, TerrainDeclarations.Difficult), 6, Table, models, terrain, Of(terrain, TerrainDeclarations.Dangerous),
            units: new MoveUnits(units, Own), jump: jump, climb: Step);

    static MoveCheck Check(PlacedModel start, Point2 to, double? level, double allowance, List<WorldVolume> terrain, List<PlacedModel> models, List<Guid> units, MoveJump? jump = null) =>
        Movement.Check(start, to, allowance, Of(terrain, TerrainDeclarations.Impassable), Of(terrain, TerrainDeclarations.Difficult), 6, Table, models, terrain,
            Of(terrain, TerrainDeclarations.Dangerous), units: new MoveUnits(units, Own), jump: jump, climb: Step with { To = level });

    static bool Allowed(MoveCheck c) => c is { WithinAllowance: true, CrossesImpassable: false, CrossesModels: false, LeavesTable: false };

    [Theory]
    [InlineData(20, 22, 3)]    // on the floor, inside the ruin
    [InlineData(20, 13, 0)]    // on the ground before it
    public void The_drawn_bands_mark_the_dangerous_ground_a_straight_walk_crosses(double x, double y, double z)
    {
        List<WorldVolume> ruin = [Fx.Box(20, 20, 8, 8, 0, 7, VolumeKind.Area, TerrainDeclarations.Dangerous), Fx.Box(20, 22, 8, 4, 2.75, 3)];
        var reach = Reach(Fx.Model(x, y, z), 12, ruin, [], []);
        var bands = reach.Bands();
        Assert.NotEmpty(bands.Dangerous);
        foreach (var (drawn, band) in new[] { (bands.Clear, MoveBand.Clear), (bands.Dangerous, MoveBand.Dangerous) })
        {
            var parts = drawn.Chunk(3).Select(t => (t[0] + t[1] + t[2]) * (1 / 3.0)).ToList();
            Assert.True(parts.Count(p => reach.BandAt(p) != band) <= parts.Count / 50, $"{band}: {parts.Count(p => reach.BandAt(p) != band)} of {parts.Count}");   // the mesh's edges are approximate
        }
    }

    [Fact]
    public void Region_check_and_contact_agree()
    {
        var (terrain, models, units) = Village();
        var random = new Random(11);
        PlacedModel[] starts = [Fx.Model(20, 13), Fx.Model(24, 20, 3), Fx.Model(20, 20.5), Fx.Model(30, 26.5), Fx.Model(29, 31, 6), Fx.Model(12, 20, 1.25), Fx.Model(24, 29, height: 3.2, diameter: 2.4)];
        var reaches = starts.Select(s => Reach(s, 11, terrain, models, units)).ToArray();
        int allowed = 0, raised = 0;
        for (var n = 0; n < 500; n++)
        {
            var k = n % starts.Length;
            double angle = random.NextDouble() * Math.Tau, far = 12 * Math.Sqrt(random.NextDouble());
            var to = starts[k].Placement.Position.Horizontal + new Point2(Math.Cos(angle), Math.Sin(angle)) * far;
            if (n % 3 == 0 && random.Next(4) is var d) to = new Point2(d == 3 ? 20 : 17.5 + 7 * d, d == 3 ? 27 : 20) + new Point2(random.NextDouble() - 0.5, random.NextDouble() - 0.5) * 4;
            double? level = random.Next(3) switch { 0 => null, 1 => 3, _ => 0 };
            var check = Check(starts[k], to, level, 11, terrain, models, units);
            Assert.True(Allowed(check) == reaches[k].Reaches(to, level: level), $"{n}: {starts[k].Placement} to {to} at {level}: {check}");
            if (!Allowed(check)) continue;
            allowed++;
            var route = reaches[k].Route(to, level: level);
            Assert.Equal(check.Distance, route.Distance, 1e-6);
            Assert.Equal(check.Level, route.Level);
            Assert.Contains(check.Level!.Value, reaches[k].LevelsAt(to));
            if (check.Level > 2) raised++;
        }
        output.WriteLine($"{allowed} allowed, {raised} of them raised");
        Assert.True(allowed > 150 && raised > 50);
        foreach (var (start, k) in starts.Select((s, i) => (s, i)))
            foreach (var target in models)
            {
                var others = models.ToList(); var of = units.ToList();
                var bases = new MoveUnits(of, Own, [units[models.IndexOf(target)]]);
                var offered = Movement.ContactInReach(start, target, 8, Of(terrain, TerrainDeclarations.Impassable), Table, terrain, 3, models: others, units: bases, climb: Step);
                var landed = Movement.ContactPoints(start, target, UnitFormation.ContactGap, 16).Any(at => new[] { 0.0, 3, 6 }.Any(level =>
                    Movement.Check(start, at, 8 + UnitFormation.ContactGap, Of(terrain, TerrainDeclarations.Impassable), [], null, Table, others, terrain, units: bases, climb: Step with { To = level })
                        is var c && Allowed(c) && Math.Abs(c.Level!.Value - target.Placement.Position.Z) <= 3 + 1e-6));
                Assert.True(offered == landed, $"start {k} to {target.Placement}: offered {offered}, landed {landed}");
            }
    }

    [Fact]
    public void A_clamped_drag_ends_where_the_move_reaches()
    {
        var (terrain, models, units) = Village();
        var random = new Random(5);
        PlacedModel[] starts = [Fx.Model(20, 13), Fx.Model(24, 20, 3), Fx.Model(30, 26.5)];
        foreach (var start in starts)
        {
            var reach = Reach(start, 9, terrain, models, units);
            for (var n = 0; n < 40; n++)
            {
                var target = start.Placement.Position.Horizontal + new Point2(random.NextDouble() * 28 - 14, random.NextDouble() * 28 - 14);
                foreach (var level in new double?[] { null, 0, 3 })
                {
                    var at = reach.Clamp(target, level: level);
                    Assert.True(at == reach.Origin || reach.Reaches(at, level: level), $"{start.Placement} toward {target} at {level}: {at}");
                    if (reach.Reaches(target, level: level)) Assert.Equal(target, at);
                }
            }
        }
    }

    [Fact]
    public void A_jump_found_is_a_jump_allowed()
    {
        var (terrain, models, units) = Village();
        var random = new Random(7);
        PlacedModel[] starts = [Fx.Model(20, 13), Fx.Model(24, 20, 3)];
        var jumped = 0;
        foreach (var start in starts)
        {
            var reach = Reach(start, 6, terrain, models, units, new JumpTerms(6));
            for (var n = 0; n < 60; n++)
            {
                var to = start.Placement.Position.Horizontal + new Point2(random.NextDouble() * 24 - 12, random.NextDouble() * 24 - 12);
                double? level = random.Next(2) == 0 ? null : 3;
                if (!reach.Reaches(to, level: level)) continue;
                var way = reach.Route(to, level: level);
                MoveJump? jump = way.Jump is { } j ? new(way.Points[j], way.Points[j + 1]) : null;
                if (jump is not null) jumped++;
                var check = Check(start, to, way.Level, 6, terrain, models, units, jump);
                Assert.True(Allowed(check), $"{check}\n{start.Placement} to {to} at {level}, by {string.Join(' ', way.Track!.Points.Select(p => $"({p.X:0.###} {p.Y:0.###} {p.Z})"))} jump {way.Track.Jump}");
                if (jump is { } over) Assert.True(over.From.DistanceTo(over.To) <= 6 + 1e-6);
            }
        }
        Assert.True(jumped > 20, $"{jumped}");
    }

    [Fact]
    public void The_area_of_a_floor_is_where_a_move_ends_on_it()
    {
        var (terrain, models, units) = Village();
        var reach = Reach(Fx.Model(20, 13), 9, terrain, models, units);
        Assert.Equal([0.0, 3.0], reach.Floors);
        var random = new Random(3);
        foreach (var height in new[] { 0.0, 3.0 })
        {
            var bands = reach.OnFloor(height)!.Bands();
            var triangles = bands.Clear.Concat(bands.Difficult).Concat(bands.Dangerous).ToList();
            var wrong = 0;
            for (var n = 0; n < 400; n++)
            {
                var p = new Point2(11 + random.NextDouble() * 18, 4 + random.NextDouble() * 18);
                var inside = false;
                for (var t = 0; t + 2 < triangles.Count && !inside; t += 3) inside = In(p, triangles[t], triangles[t + 1], triangles[t + 2]);
                // The ramp is of the table's level at any height.
                if (inside != reach.LevelsAt(p).Any(h => height == 0 ? h == 0 || p.X < 16.5 : h >= 3 && p.X > 16.4)) wrong++;
            }
            Assert.True(wrong <= 12, $"{wrong} of 400 at {height}");                       // the mesh's own grid at its edges
        }
    }

    static bool In(Point2 p, Point2 a, Point2 b, Point2 c)
    {
        double x = (b - a).Cross(p - a), y = (c - b).Cross(p - b), z = (a - c).Cross(p - c);
        return (x >= 0 && y >= 0 && z >= 0) || (x <= 0 && y <= 0 && z <= 0);
    }

    [Fact]
    public void Flat_tables_are_unchanged()
    {
        var random = new Random(23);
        for (var scene = 0; scene < 200; scene++)
        {
            double At() => 12 + random.NextDouble() * 24;
            var terrain = Enumerable.Range(0, 6).Select(_ => (TerrainDeclarations)(1 << random.Next(8)) is var d && random.Next(3) == 0 && d != TerrainDeclarations.Steep
                ? Fx.Cylinder(At(), At(), 1 + random.NextDouble() * 2, 0, 1 + random.NextDouble() * 5, VolumeKind.Area, d)
                : Fx.Box(At(), At(), 1 + random.NextDouble() * 5, 1 + random.NextDouble() * 5, 0, random.NextDouble() * 3, d: d, yaw: random.Next(180))).ToList();
            var models = Enumerable.Range(0, 5).Select(_ => Fx.Model(At(), At())).ToList();
            var start = Fx.Model(At(), At());
            start = start with { Placement = start.Placement with { Position = start.Placement.Position with { Z = Collision.RestHeight(start, terrain) } } };
            var to = new Point2(At(), At());
            MoveCheck Asked(Climb? climb) => Movement.Check(start, to, 9, Of(terrain, TerrainDeclarations.Impassable), Of(terrain, TerrainDeclarations.Difficult), 6, Table, models, terrain,
                Of(terrain, TerrainDeclarations.Dangerous), Of(terrain, TerrainDeclarations.Steep), climb: climb);
            MoveReach Built(Climb? climb) => MoveReach.Build(start, 9, Of(terrain, TerrainDeclarations.Impassable), Of(terrain, TerrainDeclarations.Difficult), 6, Table, models, terrain, climb: climb);
            var (with, without) = (Asked(Step), Asked(null));
            Assert.Equal(without.Path, with.Path);
            Assert.Equal(without with { Path = [] }, with with { Path = [] });
            var (up, flat) = (Built(Step), Built(null));
            Assert.False(up.Climbs);
            Assert.Equal(flat.Clamp(to), up.Clamp(to));
            Assert.Equal(flat.Route(to).Distance, up.Route(to).Distance);
            if (scene % 20 == 0) Assert.Equal(flat.Bands().Clear, up.Bands().Clear);
        }
    }

    /// <summary>What a drag over a village costs, for the log (TABLETOP_BENCH=1).</summary>
    [Fact]
    public void Bench()
    {
        if (Environment.GetEnvironmentVariable("TABLETOP_BENCH") != "1") return;
        var (terrain, models, units) = Village();
        for (var round = 0; round < 3; round++)
            foreach (var (name, start, allowance) in new[] { ("ground", Fx.Model(20, 13), 12.0), ("under", Fx.Model(20, 20.5), 12), ("on top", Fx.Model(24, 20, 3), 12), ("cavalry", Fx.Model(Base.Oval(2.36, 1.38), 20, 11), 16) })
            {
                var t = Stopwatch.StartNew();
                var reach = Reach(start, allowance, terrain, models, units);
                double build = t.Elapsed.TotalMilliseconds; t.Restart();
                foreach (var f in reach.Floors) reach.OnFloor(f)!.Bands();
                double bands = t.Elapsed.TotalMilliseconds; t.Restart();
                var random = new Random(1);
                for (var i = 0; i < 100; i++)
                {
                    var at = reach.Clamp(reach.Origin + new Point2(random.NextDouble() * 30 - 15, random.NextDouble() * 30 - 15));
                    reach.Route(at);
                }
                output.WriteLine($"{name,-8} build {build,6:0.0} ms | bands on {reach.Floors.Count} floors {bands,7:0.0} ms | drag frame {t.Elapsed.TotalMilliseconds / 100,6:0.00} ms");
            }
    }
}
