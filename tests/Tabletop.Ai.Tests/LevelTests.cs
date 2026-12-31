using System.Text.Json;
using Tabletop.Ai.Armies;
using Tabletop.Ai.Thinking;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

public class LevelTests
{
    static IReadOnlyList<Plan> Plans()
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[1], 30, 14); g.Stand(g.MyUnits[2], 40, 14); g.Stand(g.MyUnits[3], 20, 8); g.Stand(g.TheirUnits[1], 30, 30);
        g.Facts();
        g.Play(new RoundStarted(1, [g.MyTeam, g.TheirTeam], []));
        return Planner.Rank(g.Table(), Weights.Medium, TestGame.Offers([g.MyUnits[1], g.MyUnits[2], g.MyUnits[3]]), Deadline.In(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void Easy_takes_the_best_about_half_the_time_and_never_does_worse_than_holding()
    {
        var plans = Plans();
        var picks = Enumerable.Range(0, 1000).Select(i => Levels.Pick(plans, ComputerLevel.Easy, Weights.Medium, new Random(i))).ToList();
        Assert.InRange(picks.Count(p => p == plans[0]), 450, 550);
        Assert.InRange(picks.Distinct().Count(), 4, 1 + Weights.Medium.SlipChoices);
        Assert.All(picks, p => Assert.True(p.Score >= plans.Where(x => x.Unit == p.Unit && !x.Moves).Max(x => x.Score)));
    }

    [Fact]
    public void Easys_choices_differ_in_unit_action_or_target_not_by_an_inch()
    {
        var plans = Plans();
        var picks = Enumerable.Range(0, 1000).Select(i => Levels.Pick(plans, ComputerLevel.Easy, Weights.Medium, new Random(i))).Distinct().ToList();
        Assert.Equal(picks.Count, picks.Select(p => (p.Unit.Id, p.Action, p.Target?.Id)).Distinct().Count());
    }

    [Fact] public void Medium_takes_the_best() { var plans = Plans(); Assert.All(Enumerable.Range(0, 50), i => Assert.Same(plans[0], Levels.Pick(plans, ComputerLevel.Medium, Weights.Medium, new Random(i)))); }

    [Fact]
    public void Each_level_looks_farther_than_the_one_below()
    {
        Assert.Equal(0, Weights.Of(ComputerLevel.Easy).Plays);
        Assert.InRange(Weights.Of(ComputerLevel.Medium).Plays, 1, Weights.Of(ComputerLevel.Hard).Plays - 1);
        Assert.True(Weights.Of(ComputerLevel.Medium).Foresees < Weights.Of(ComputerLevel.Hard).Foresees);
    }

    [Fact]
    public void A_style_shifts_what_a_level_cares_about()
    {
        var m = Weights.Medium;
        Assert.Same(m, m.For(ComputerStyle.Balanced));
        Assert.True(m.For(ComputerStyle.Aggressive).Taken < m.Taken);
        Assert.True(m.For(ComputerStyle.Fast).Crowded < m.Crowded);
        Assert.True(m.For(ComputerStyle.Ambush).HoldBack > m.HoldBack);
        Assert.True(m.For(ComputerStyle.Slow).Together > 0);
    }

    [Fact]
    public void A_Fast_army_heads_for_markers_more_only_where_its_level_leaves_room()
    {
        Assert.True(Weights.First.For(ComputerStyle.Fast).Approach > Weights.First.Approach);
        Assert.Equal(Weights.Medium.Approach, Weights.Medium.For(ComputerStyle.Fast).Approach);
    }

    [Fact]
    public void Medium_and_Hard_care_about_the_same_but_differ_in_how_far_they_look_and_where_they_set_down()
    {
        static string Written(Weights w) => JsonSerializer.Serialize(w);
        Assert.Equal(Written(Weights.Hard), Written(Weights.Medium with { Foresees = Weights.Hard.Foresees, Plays = Weights.Hard.Plays, Reaches = true }));
        Assert.False(Weights.Medium.Reaches || Weights.First.Reaches);
        Assert.True(Weights.Medium.Marker.Zip(Weights.First.Marker).All(m => m.First < m.Second));
        Assert.True(Weights.Medium.Approach > Weights.First.Approach && Weights.Medium.BadGround < Weights.First.BadGround);
    }
}
