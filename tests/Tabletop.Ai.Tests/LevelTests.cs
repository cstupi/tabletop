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
        return Planner.Rank(g.Table(), Weights.Normal, TestGame.Offers([g.MyUnits[1], g.MyUnits[2], g.MyUnits[3]]), Deadline.In(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void Easy_takes_the_best_about_half_the_time_and_never_does_worse_than_holding()
    {
        var plans = Plans();
        var picks = Enumerable.Range(0, 1000).Select(i => Levels.Pick(plans, ComputerLevel.Easy, Weights.Normal, new Random(i))).ToList();
        Assert.InRange(picks.Count(p => p == plans[0]), 450, 550);
        Assert.InRange(picks.Distinct().Count(), 4, 1 + Weights.Normal.SlipChoices);
        Assert.All(picks, p => Assert.True(p.Score >= plans.Where(x => x.Unit == p.Unit && !x.Moves).Max(x => x.Score)));
    }

    [Fact]
    public void Easys_choices_differ_in_unit_action_or_target_not_by_an_inch()
    {
        var plans = Plans();
        var picks = Enumerable.Range(0, 1000).Select(i => Levels.Pick(plans, ComputerLevel.Easy, Weights.Normal, new Random(i))).Distinct().ToList();
        Assert.Equal(picks.Count, picks.Select(p => (p.Unit.Id, p.Action, p.Target?.Id)).Distinct().Count());
    }

    [Fact] public void Normal_takes_the_best() { var plans = Plans(); Assert.All(Enumerable.Range(0, 50), i => Assert.Same(plans[0], Levels.Pick(plans, ComputerLevel.Normal, Weights.Normal, new Random(i)))); }
}
