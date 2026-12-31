using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>A base that is not round, measured to a marker as the server measures it. The Bikers stand on ovals of 60 by 35 mm, the Assault Brothers on round bases.</summary>
public class MarkerDistanceTests
{
    const int Assault = 2, Bikers = 4;
    static Marker Objective(double x, double y) => new(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(x, y, 0), new Yaw(0), 1.5, null, VisualRef.OfBuiltin("objective"));

    /// <summary>As the server measures it: the nearest of the models' real bases, stood at these places.</summary>
    static double Real(Force f, IReadOnlyList<Point2> places, Point2 at) => places.Select((p, i) => Distance.EdgeToEdge(f.Stood(i, p), at)).Min();

    static Force Standing(int unit)
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[unit], 20, 10, step: 2.2);
        g.Facts();
        return g.Table().Force(g.MyUnits[unit].Id);
    }

    [Theory, InlineData(Assault), InlineData(Bikers)]
    public void The_distance_to_a_marker_is_the_servers(int unit)
    {
        var f = Standing(unit);
        for (var k = 0; k < 48; k++)
        {
            var places = f.Shifted(new Point2(30, 24) + new Point2(Math.Cos(k * Math.PI / 24), Math.Sin(k * Math.PI / 24)) * (3 + k % 5));
            Assert.Equal(Real(f, places, new Point2(30, 24)), Math.Max(0, Markers.Edge(f, places, new Point2(30, 24))), 6);
        }
    }

    [Fact]
    public void Only_a_base_that_is_not_round_has_an_outline()
    {
        Assert.All(Standing(Assault).Bodies, b => Assert.Null(b.Outline));
        Assert.All(Standing(Bikers).Bodies, b => Assert.NotNull(b.Outline));
    }

    [Fact]
    public void It_stands_as_far_off_as_it_may_whichever_way_it_comes()
    {
        var lead = Standing(Bikers).Lead;
        for (var k = 0; k < 24; k++)
        {
            var way = new Point2(Math.Cos(k * Math.PI / 12), Math.Sin(k * Math.PI / 12));
            Assert.Equal(2.9, lead.EdgeFrom(way * lead.Stands(way, 2.9), default), 4);
        }
        // Yaw 0 faces along Y with the base's length: 1.38" across and 2.36" along.
        Assert.Equal(2.9 + 1.378 / 2, lead.Stands(new Point2(1, 0), 2.9), 2);
        Assert.Equal(2.9 + 2.362 / 2, lead.Stands(new Point2(0, 1), 2.9), 2);
    }

    /// <summary>One biker beside a marker, its side to it: 2.9" off by the circle of its long side, 3.4" by its base. In the last round only being there counts.</summary>
    static (Plan Plan, Force Unit, Marker Marker) Beside()
    {
        var m = Objective(36, 24);
        var g = new TestGame(markers: [m], mine: a => a with { Units = [.. a.Units.Select((u, i) => i == Bikers ? u with { Models = [u.Models[0]] } : u)] });
        g.Stand(g.MyUnits[Bikers], 36 - 2.9 - 2.362 / 2, 24); g.Stand(g.TheirUnits[1], 4, 46);
        g.Facts();
        g.Play(new RoundStarted(4, [g.MyTeam, g.TheirTeam], []));
        var battle = g.Table();
        return (Planner.Rank(battle, Weights.Hard, TestGame.Offers([g.MyUnits[Bikers]]), Deadline.In(TimeSpan.FromSeconds(10)))[0], battle.Force(g.MyUnits[Bikers].Id), m);
    }

    [Fact]
    public void A_unit_beside_a_marker_goes_the_last_half_inch()
    {
        var (plan, unit, m) = Beside();
        Assert.True(Real(unit, unit.Places, m.Position.Horizontal) > 3.3);
        Assert.True(Real(unit, plan.Places, m.Position.Horizontal) <= 3, $"{plan.Action} ends {Real(unit, plan.Places, m.Position.Horizontal):0.00} off");
    }

    /// <summary>Whichever way it comes from in the last round, the place it picks at a marker is one the server counts.</summary>
    [Theory, InlineData(24, 24), InlineData(48, 24), InlineData(36, 12), InlineData(27, 15), InlineData(45, 33)]
    public void It_ends_at_the_marker_by_the_servers_measure(double x, double y)
    {
        var m = Objective(36, 24);
        var g = new TestGame(markers: [m]);
        g.Stand(g.MyUnits[Bikers], x, y, step: 2.2); g.Stand(g.TheirUnits[1], 4, 46);
        g.Facts();
        g.Play(new RoundStarted(4, [g.MyTeam, g.TheirTeam], []));
        var battle = g.Table();
        var plan = Planner.Rank(battle, Weights.Hard, TestGame.Offers([g.MyUnits[Bikers]]), Deadline.In(TimeSpan.FromSeconds(10)))[0];
        Assert.Equal(Aim.Take, plan.Aim);
        Assert.True(Real(battle.Force(g.MyUnits[Bikers].Id), plan.Places, m.Position.Horizontal) <= 3);
    }
}
