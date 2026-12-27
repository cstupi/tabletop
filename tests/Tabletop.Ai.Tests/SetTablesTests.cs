using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>Tables set with one right idea each. Units: 0 Battle Brothers with the hero, 1 Battle Brothers, 2 Assault Brothers, 3 Support Brothers (30"), 4 Bikers.</summary>
public class SetTablesTests
{
    static Marker Objective(double x, double y) => new(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(x, y, 0), new Yaw(0), 1.5, null, VisualRef.OfBuiltin("objective"));
    static TerrainPlacement Wall(double x, double y, double width, double length) => new(Guid.CreateVersion7(), VisualRef.OfBuiltin("wall"), new Point3(x, y, 0), new Yaw(0), 1,
        [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(width, length), new Point2(0, 0), new Yaw(0), 0, 6, TerrainDeclarations.Impassable | TerrainDeclarations.BlocksLineOfSight, null))]);

    /// <summary>The best plan for my units named, all offered every action, in a round.</summary>
    static Plan Best(TestGame g, int round, params Unit[] offered)
    {
        g.Facts();
        g.Play(new RoundStarted(round, [g.MyTeam, g.TheirTeam], []));
        return Planner.Rank(g.Table(), Weights.Normal, TestGame.Offers(offered), Deadline.In(TimeSpan.FromSeconds(10)))[0];
    }

    static double Edge(TestGame g, Plan plan, Unit enemy)
    {
        var them = g.Table().Force(enemy.Id);
        return plan.Places.Select((p, i) => them.EdgeFrom(p, plan.Unit.Bodies[i].Radius)).Min();
    }

    static double ToMarker(Plan plan, Marker m) => plan.Places.Select((p, i) => p.DistanceTo(m.Position.Horizontal) - plan.Unit.Bodies[i].Radius).Min();

    static Army Only(Army army, int unit, Func<Unit, Unit>? change = null) => army with { Units = [.. army.Units.Select((u, i) => i == unit && change is not null ? change(u) : u)] };
    static Unit Without(Unit u, Func<Weapon, bool> drop) => u with { Models = [.. u.Models.Select(m => m with { Weapons = [.. m.Weapons.Where(w => !drop(w))] })] };
    static Unit Of(Unit u, int points, string defense) => u with { Points = points, Stats = new Dictionary<string, string>(u.Stats) { ["Defense"] = defense } };

    [Fact]
    public void Shoots_from_outside_the_enemys_reach()
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[3], 36, 14); g.Stand(g.TheirUnits[2], 34, 28);          // Assault Brothers reach 15": a 6" move and 9" pistols
        var plan = Best(g, 1, g.MyUnits[3]);
        Assert.Equal(("Advance", g.TheirUnits[2].Id), (plan.Action, plan.Target!.Id));
        Assert.True(Edge(g, plan, g.TheirUnits[2]) > 15);
    }

    [Fact]
    public void Stops_outside_charge_range()
    {
        var g = new TestGame(theirs: a => Only(a, 1, u => Without(u, w => w.Stats.ContainsKey("Range"))));
        g.Stand(g.MyUnits[1], 34, 8); g.Stand(g.TheirUnits[1], 34, 31);
        var plan = Best(g, 1, g.MyUnits[1]);
        Assert.Equal(g.TheirUnits[1].Id, plan.Target!.Id);
        Assert.InRange(Edge(g, plan, g.TheirUnits[1]), 12.001, 18);
    }

    [Fact]
    public void Takes_a_free_marker()
    {
        var m = Objective(36, 24);
        var g = new TestGame(markers: [m]);
        g.Stand(g.MyUnits[2], 34, 11); g.Stand(g.TheirUnits[3], 4, 46);
        var plan = Best(g, 2, g.MyUnits[2]);
        Assert.Equal("Rush", plan.Action);
        Assert.True(ToMarker(plan, m) <= 3);
    }

    [Fact]
    public void Moves_a_friendly_unit_out_of_the_way_first()
    {
        var m = Objective(36, 26);
        // A wall across the table with a gap at its middle, the Assault Brothers in the gap and the Bikers behind them.
        var g = new TestGame(markers: [m], terrain: [Wall(15.5, 14, 31, 2), Wall(56.5, 14, 31, 2)]);
        g.Stand(g.MyUnits[4], 33.5, 8, step: 2.5); g.Stand(g.MyUnits[3], 34, 14); g.Stand(g.TheirUnits[1], 35, 43);
        var plan = Best(g, 4, g.MyUnits[3], g.MyUnits[4]);
        Assert.Equal(g.MyUnits[3].Id, plan.Unit.Id);
        Assert.NotEqual("Hold", plan.Action);
    }

    [Fact]
    public void Kills_the_unit_in_the_way_first()
    {
        var m = Objective(36, 26);
        var g = new TestGame(markers: [m], terrain: [Wall(15.5, 14, 31, 2), Wall(56.5, 14, 31, 2)]);
        g.Stand(g.MyUnits[4], 33.5, 5, step: 2.5); g.Stand(g.MyUnits[3], 60, 5); g.Stand(g.TheirUnits[3], 34, 14);
        g.Stand(g.TheirUnits[1], 58, 30);
        var plan = Best(g, 4, g.MyUnits[4]);
        Assert.Equal(g.TheirUnits[3].Id, plan.Target?.Id);
    }

    [Theory]
    [InlineData(4, "2+")]
    [InlineData(0, "5+")]
    public void AP_goes_at_the_high_Defense_unit(int ap, string defense)
    {
        var g = new TestGame(theirs: a => a with { Units = [Of(a.Units[1], 200, "2+"), Of(a.Units[2], 100, "5+")] });
        var mine = g.MyUnits[1];
        g.Stand(mine, 34, 12); g.Stand(g.TheirUnits[0], 24, 25); g.Stand(g.TheirUnits[1], 42, 25);
        g.Facts();
        var t = g.Table();
        var arms = new[] { t.Force(mine.Id).Bodies[0].Arms[0] with { Ap = ap } };
        var best = t.Theirs.MaxBy(e => e.WorthOf(arms.Sum(a => Wounds.Expect(a, e.AsTarget(false))), Weights.Normal))!;
        Assert.Equal(defense, best.View.Definition.Stats["Defense"]);
    }

    [Fact]
    public void Blast_goes_at_the_big_unit()
    {
        var g = new TestGame(theirs: a => a with { Units = [Of(a.Units[1], 135, "3+"), Of(a.Units[2], 54, "3+") with { Models = [a.Units[2].Models[0], a.Units[2].Models[1]] }] });
        g.Stand(g.MyUnits[3], 34, 8); g.Stand(g.TheirUnits[0], 26, 30); g.Stand(g.TheirUnits[1], 42, 30);
        Assert.Equal(g.TheirUnits[0].Id, Best(g, 1, g.MyUnits[3]).Target!.Id);
    }

    [Theory, InlineData(0), InlineData(1)]
    public void Prefers_an_enemy_not_yet_activated(int acted)
    {
        var g = new TestGame(theirs: a => a with { Units = [a.Units[1], a.Units[2] with { Models = [.. a.Units[1].Models.Select(m => m with { Id = Guid.CreateVersion7() })], Points = 135 }] });
        g.Stand(g.MyUnits[3], 35, 5); g.Stand(g.TheirUnits[0], 25, 33); g.Stand(g.TheirUnits[1], 42, 33);
        g.Facts();
        g.Play(new RoundStarted(1, [g.MyTeam, g.TheirTeam], []), new ActionRecorded(g.TheirUnits[acted].Id, "Hold"));
        var plan = Planner.Rank(g.Table(), Weights.Normal, TestGame.Offers([g.MyUnits[3]]), Deadline.In(TimeSpan.FromSeconds(10)))[0];
        Assert.Equal(g.TheirUnits[1 - acted].Id, plan.Target!.Id);
    }

    [Fact]
    public void Holds_the_marker_it_would_lose_by_leaving()
    {
        var m = Objective(36, 24);
        var g = new TestGame(markers: [m]);
        g.Stand(g.MyUnits[2], 33, 24); g.Stand(g.TheirUnits[2], 33, 38); g.Stand(g.TheirUnits[1], 60, 44);
        var plan = Best(g, 4, g.MyUnits[2]);
        Assert.True(ToMarker(plan, m) <= 3);
    }

    static double Nearest(TestGame g, Plan plan) => g.TheirUnits.Where(u => g.Table().Find(u.Id) is not null).Min(u => Edge(g, plan, u));
    static Unit Unarmed(Unit u) => Without(u, w => w.Stats.ContainsKey("Range"));

    [Theory, InlineData(24), InlineData(28), InlineData(32)]
    public void A_melee_unit_closes_in_on_shooters_it_cannot_charge_yet(double apart)
    {
        var g = new TestGame(mine: a => Only(a, 2, Unarmed));
        g.Stand(g.MyUnits[2], 34, 6); g.Stand(g.TheirUnits[1], 34, 6 + apart); g.Stand(g.TheirUnits[3], 42, 6 + apart);
        var plan = Best(g, 2, g.MyUnits[2]);
        Assert.True(Nearest(g, plan) < apart - 4, $"{plan.Action}: {Nearest(g, plan):0.0} from {apart}");
    }

    [Fact]
    public void A_unit_with_nothing_to_gain_does_not_leave_the_fight()
    {
        var g = new TestGame(mine: a => Only(a, 2, Unarmed));
        g.Stand(g.MyUnits[2], 34, 20); g.Stand(g.TheirUnits[1], 34, 37); g.Stand(g.TheirUnits[3], 42, 37); g.Stand(g.TheirUnits[0], 24, 37);
        var from = g.Table().Force(g.MyUnits[2].Id);
        var plan = Best(g, 3, g.MyUnits[2]);
        Assert.True(Nearest(g, plan) <= g.Table().Theirs.Min(e => from.Bodies.Min(b => e.EdgeFrom(b.At, b.Radius))) + 0.1);
    }

    [Fact]
    public void It_does_not_run_for_safety_in_the_last_round()
    {
        var g = new TestGame(mine: a => Only(a, 2, Unarmed));
        g.Stand(g.MyUnits[2], 34, 20); g.Stand(g.TheirUnits[1], 34, 37); g.Stand(g.TheirUnits[3], 42, 37); g.Stand(g.TheirUnits[0], 24, 37);
        Assert.False(Best(g, 4, g.MyUnits[2]).Moves);
    }
}
