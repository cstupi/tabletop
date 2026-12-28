using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>Looking ahead: an order of the plans it is given, the same each time, and none but theirs.</summary>
public class ForesightTests
{
    static (Battle Battle, IReadOnlyList<Plan> Plans) Position(bool enemy = true, int units = 3, int round = 2)
    {
        var g = new TestGame(markers: [new Marker(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(36, 24, 0), new Yaw(0), 1.5, "1", VisualRef.OfBuiltin("marker"))]);
        for (var i = 1; i <= units; i++) g.Stand(g.MyUnits[i], 10 + 12 * i, 12);
        if (enemy) { g.Stand(g.TheirUnits[1], 30, 34); g.Stand(g.TheirUnits[4], 44, 34); }
        g.Facts();
        g.Play(new RoundStarted(round, [g.MyTeam, g.TheirTeam], []));
        var battle = g.Table();
        return (battle, Planner.Rank(battle, Weights.Medium, TestGame.Offers([.. g.MyUnits.Skip(1).Take(units)]), Deadline.In(TimeSpan.FromSeconds(10))));
    }

    static IReadOnlyList<Plan> Ahead((Battle Battle, IReadOnlyList<Plan> Plans) p, int seed = 1, double seconds = 10) =>
        Foresight.Rank(p.Battle, Weights.Medium, p.Plans, seed, Deadline.In(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void It_orders_the_plans_it_is_given_and_loses_none()
    {
        var p = Position();
        Assert.Equal(p.Plans.Count, Ahead(p).Distinct().Count());
        Assert.Empty(Ahead(p).Except(p.Plans));
    }

    [Fact] public void One_seed_gives_one_order() { var p = Position(); Assert.Equal(Ahead(p, 7), Ahead(p, 7)); }

    [Fact] public void With_no_time_left_the_order_stands() { var p = Position(); Assert.Same(p.Plans, Ahead(p, seconds: 0)); }

    /// <summary>In the first round what it foresees tells next to nothing of who wins: the plans stand as weighed.</summary>
    [Fact] public void In_the_first_round_the_order_stands() { var p = Position(round: 1); Assert.Same(p.Plans, Ahead(p)); }

    [Fact] public void One_unit_and_no_enemy_is_no_trouble() { var p = Position(enemy: false, units: 1); Assert.Equal(p.Plans.Count, Ahead(p).Count); }

    [Fact]
    public void The_better_end_is_the_one_with_the_marker()
    {
        var p = Position(enemy: false, units: 1);
        var skirmish = new Skirmish(p.Battle, Weights.Medium, new Terrain(p.Battle, Deadline.In(TimeSpan.FromSeconds(10))), Deadline.In(TimeSpan.FromSeconds(10)));
        Assert.All(p.Plans, plan => Assert.InRange(skirmish.Play(plan, new Random(1)), 1.0, 1.3));      // no one is there to stop it
    }
}
