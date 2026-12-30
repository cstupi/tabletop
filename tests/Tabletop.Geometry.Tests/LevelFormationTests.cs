using System.Diagnostics;
using Xunit.Abstractions;

namespace Tabletop.Geometry.Tests;

/// <summary>Formations, contacts, exits, crossings and swept paths over terrain with levels.</summary>
public class LevelFormationTests(ITestOutputHelper output)
{
    static readonly TableSize Table = new(48, 48);
    static readonly WorldVolume Deck = Fx.Box(20, 20, 7, 7, 2.75, 3);

    static FormationTerms Terms(double allowance, IReadOnlyList<WorldVolume> terrain, IReadOnlyList<PlacedModel>? standing = null, MoveUnits? units = null)
    {
        List<WorldVolume> walls = [.. terrain.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable))];
        return new FormationTerms(allowance, walls, [], null, walls, terrain, Table, standing ?? [], false, 1, 3, 9, ContactVertical: 3, Units: units, Climb: new Climb(3));
    }

    static List<(Guid Id, PlacedModel Start)> Unit(double x, double y, int models) => [.. Enumerable.Range(0, models).Select(i => (Guid.NewGuid(), Fx.Model(x + i % 5 * 1.5, y - i / 5 * 1.5)))];

    static void Holds(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyDictionary<Guid, Point3> formed, FormationTerms t)
    {
        var landed = unit.Select(u => u.Start with { Placement = u.Start.Placement with { Position = formed[u.Id] } }).ToList();
        Assert.True(Coherency.Check(landed, t.Chain, t.Elevated, t.Spread).Coherent);
        for (var i = 0; i < unit.Count; i++)
        {
            Assert.True(Levels.Supported(landed[i], t.Volumes), $"{landed[i].Placement}");
            Assert.False(Levels.LandsIn(landed[i], t.Landing, t.Volumes));
            for (var j = 0; j < i; j++) Assert.False(Overlap.Bases(landed[i], landed[j]));
            var check = Movement.Check(unit[i].Start, formed[unit[i].Id].Horizontal, t.Allowance, t.Impassable, [], null, Table, t.Standing, t.Volumes, units: t.Units, climb: t.Climb! with { To = formed[unit[i].Id].Z });
            Assert.True(check is { WithinAllowance: true, CrossesImpassable: false, CrossesModels: false }, $"{landed[i].Placement}: {check}");
            Assert.Equal(formed[unit[i].Id].Z, check.Level!.Value, 6);
        }
    }

    [Fact]
    public void A_unit_forms_up_against_a_target_on_a_deck()
    {
        var unit = Unit(15, 13, 5);
        var target = Fx.Model(20, 21, 3);
        var t = Terms(12, [Deck], [target], new MoveUnits([Guid.NewGuid()], Guid.NewGuid()));
        t = t with { Units = t.Units! with { Bases = [t.Units.Of[0]] } };
        var formed = UnitFormation.InContact(unit, [], [target], t)!;
        Holds(unit, formed, t);
        Assert.Contains(formed.Values, p => p.Z == 3 && p.Horizontal.DistanceTo(new Point2(20, 21)) < 1.36);
        Holds(unit, UnitFormation.Engaged(unit, [], [target], t)!, t);
    }

    [Fact]
    public void A_model_joins_its_unit_on_the_deck_from_below()
    {
        List<(Guid Id, PlacedModel Start)> unit = [(Guid.NewGuid(), Fx.Model(18, 20, 3)), (Guid.NewGuid(), Fx.Model(19.5, 20, 3)), (Guid.NewGuid(), Fx.Model(13, 20))];
        var t = Terms(6, [Deck]);
        var back = UnitFormation.Regroup(unit, [], t)!;
        var z = UnitFormation.RestOf(unit[2].Start, back[unit[2].Id], t, 3);
        Holds(unit, unit.ToDictionary(u => u.Id, u => u.Id == unit[2].Id ? new Point3(back[u.Id].X, back[u.Id].Y, z) : u.Start.Placement.Position), t);
    }

    [Fact]
    public void A_landing_is_marked_for_the_level_it_is_on()
    {
        Guid own = Guid.NewGuid(), foe = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid();
        var body = new ModelBody(Base.Circle(1.26), 1.25);
        var hut = Fx.Box(20, 20, 3, 3, 0, 3, d: TerrainDeclarations.Impassable, z: 3);
        List<ContactBody> models = [new(a, own, body, new Placement(new Point3(15, 20, 0), new Yaw(0))), new(b, foe, body, new Placement(new Point3(17.6, 22, 3), new Yaw(0)))];
        ContactKind? At(double x, double y, double z) => Contacts.Of(models, new Dictionary<Guid, Placement> { [a] = new(new Point3(x, y, z), new Yaw(0)) }, [Deck, hut],
            new ContactTerms(1, false, true, new ContactMove(12, [hut.Id], [], null, Climb: 3), Table)).GetValueOrDefault(a)?.Kind;
        Assert.Null(At(20, 20, 0));                                                    // beneath the hut's deck
        Assert.Null(At(17.6, 22, 0));                                                  // beneath a model on it
        Assert.Equal(ContactKind.OnBase, At(17.6, 22, 3));
        Assert.Equal(ContactKind.TooClose, At(17.6, 20.2, 3));
        Assert.Equal(ContactKind.InImpassable, At(20, 20, 6));
        Assert.Equal(ContactKind.OffFloor, At(16.6, 18, 3));
        Assert.Null(At(17.6, 17.6, 3));
    }

    [Fact]
    public void An_exit_is_judged_on_the_level_asked_for()
    {
        var truck = Fx.Model(20, 20, 3);
        var body = new ModelBody(Base.Circle(1.26), 1.25);
        Yaw? Exit(double x, double level) => Containment.ExitYaw(body, truck, 6, new Point2(x, 20), [], Table, [Deck], level);
        Assert.NotNull(Exit(22, 3));
        Assert.Null(Exit(23.4, 3));
        Assert.NotNull(Exit(23.4, 0));
    }

    [Fact]
    public void A_walk_beneath_a_deck_does_not_cross_the_models_on_it()
    {
        var guard = Fx.Model(20, 20, 3);
        Assert.False(Collision.Crosses(Fx.Model(14, 20), new Point2(26, 20), [guard], [Deck], end: 0));
        Assert.True(Collision.Crosses(Fx.Model(17.2, 20, 3), new Point2(22.8, 20), [guard], [Deck], end: 3));
    }

    [Fact]
    public void The_swept_base_marks_the_pit_only_at_its_own_height()
    {
        var pit = Fx.Box(20, 20, 2, 7, 0, 0.5, VolumeKind.Area, TerrainDeclarations.Dangerous);
        foreach (var z in new[] { 0.0, 3 })
        {
            var start = Fx.Model(17.2, 20, z);
            var move = Movement.Check(start, new Point2(22.8, 20), 6, [], [], null, Table, null, [Deck], climb: new Climb(3, z));
            var swept = SweptPath.Of(start, move.Track, move.Path, move.Jump, [pit]);
            Assert.Equal(z == 0 ? [pit.Id] : [], swept.Dangerous);
            Assert.All(swept.Footprints, f => Assert.Equal(z, f.Height));
            Assert.Equal(z == 0, swept.Footprints.Any(f => f.Dangerous));
            if (z > 0) continue;
            var stretch = Assert.Single(swept.Stretches);
            Assert.Equal(19 - 0.63 - 17.2, stretch.From, 0.001);
            Assert.Equal(21 + 0.63 - 17.2, stretch.To, 0.001);
        }
    }

    /// <summary>What a ten-model charge search over a village costs (TABLETOP_BENCH=1).</summary>
    [Fact]
    public void Bench()
    {
        if (Environment.GetEnvironmentVariable("TABLETOP_BENCH") != "1") return;
        var (terrain, models, units) = LevelAgreementTests.Village();
        for (var round = 0; round < 3; round++)
        {
            var unit = Unit(18, 11, 10);
            var foe = units[0];
            var t = Terms(12, terrain, models, new MoveUnits(units, Guid.NewGuid(), [foe]));
            List<PlacedModel> targets = [.. models.Where((_, i) => units[i] == foe)];
            var w = Stopwatch.StartNew();
            var formed = UnitFormation.InContact(unit, [], targets, t);
            double contact = w.Elapsed.TotalMilliseconds; w.Restart();
            var reached = Movement.ContactInReach(unit[0].Start, targets, 12, t.Impassable, Table, terrain, 3, [], null, null, models, t.Units, null, new Climb(3));
            output.WriteLine($"formation {(formed is null ? "none" : "found")} {contact:0.0} ms | offer {reached} {w.Elapsed.TotalMilliseconds:0.0} ms");
        }
    }
}
