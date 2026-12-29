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

    /// <summary>The activation of Position, decided by the player itself: the option it answers with, and what it tells whoever watches.</summary>
    static (string Answer, Decided? Told) Decide(int round, bool watched = true, Weights? weights = null)
    {
        Decided? told = null;
        var g = new TestGame(markers: [new Marker(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(36, 24, 0), new Yaw(0), 1.5, "1", VisualRef.OfBuiltin("marker"))],
            watch: watched ? d => told = d : null, weights: weights);
        for (var i = 1; i <= 3; i++) g.Stand(g.MyUnits[i], 10 + 12 * i, 12);
        g.Stand(g.TheirUnits[1], 30, 34); g.Stand(g.TheirUnits[4], 44, 34);
        g.Facts();
        g.Play(new RoundStarted(round, [g.MyTeam, g.TheirTeam], []));
        g.Open(AskQuestions.Activate, new Options(TestGame.Offers([.. g.MyUnits.Skip(1).Take(3)])));
        var id = ((Chosen)((AnswerAsk)g.Player.Decide(TimeSpan.FromSeconds(10), default)!.Command).Answer).OptionId;
        return ($"{g.MyUnits.ToList().FindIndex(u => id.StartsWith($"{u.Id:N}"))}{id[32..]}", told);
    }

    [Fact]
    public void Who_watches_is_told_how_it_was_decided()
    {
        var told = Decide(2).Told!;
        Assert.Equal(2, told.Round);
        Assert.True(told.Ranked >= told.Tried);
        Assert.InRange(told.Tried, 2, Weights.Medium.Foresees);
        Assert.InRange(told.Place, 0, told.Ranked - 1);
        Assert.InRange(told.Taken!.Won, 0, 1);
        Assert.True(told.Taken.Plays >= Weights.Medium.Plays && told.Taken.Plays >= told.Best!.Plays);      // the plan taken went as far as any
        Assert.All(new[] { told.Taken, told.Best }, g => Assert.InRange(Math.Abs(g.Mean - g.Won), 0, 0.25));     // the mean is the wins and a little for how clearly
        Assert.True(told.BestScore >= told.Score);
        Assert.True(told.Place != 0 || (told.Taken == told.Best && told.SameMove && told.SameUnit && told.Score == told.BestScore && told.Action == told.BestAction));
        Assert.Equal((3, 3, 2, 2), (told.Mine.Units, told.Mine.ToAct, told.Theirs.Units, told.Theirs.ToAct));
        Assert.True(told.Mine.Points > 0 && told.Theirs.Points > 0);
        Assert.False(told.EachRound);
    }

    [Fact]
    public void Where_it_does_not_look_ahead_it_is_told_the_ranking_stood()
    {
        var told = Decide(1).Told!;
        Assert.Equal((1, 0, 0), (told.Round, told.Place, told.Tried));
        Assert.Null(told.Taken);
        Assert.Null(told.Best);
        Assert.True(told.SameMove && told.SameUnit);
        Assert.Equal((told.BestScore, told.BestAction), (told.Score, told.Action));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Watching_changes_nothing(int round) => Assert.Equal(Decide(round, watched: false).Answer, Decide(round).Answer);

    [Fact] public void Nobody_is_told_unless_they_watch() => Assert.Null(Decide(2, watched: false).Told);

    /// <summary>An instinct turned upside down holds every other plan above the ranking's first, so looking ahead is sure to take another: it is placed in the ranking as
    /// it was weighed, not as looking ahead left it, and it is the plan taken unwatched too.</summary>
    [Fact]
    public void What_looking_ahead_takes_is_placed_in_the_ranking_as_weighed()
    {
        var upsideDown = Weights.Medium with { Instinct = -1000 };
        var (answer, told) = Decide(2, weights: upsideDown);
        Assert.True(told!.Place > 0 && told.Score < told.BestScore);
        Assert.True(told.Taken!.Plays >= told.Best!.Plays && told.Taken != told.Best);
        Assert.Equal(Decide(2, watched: false, weights: upsideDown).Answer, answer);
    }

    /// <summary>A plan the look-ahead put ahead of the ranking's first: the report places it in the ranking and sets the two side by side.</summary>
    [Fact]
    public void A_plan_taken_over_the_rankings_first_is_told_beside_it()
    {
        var p = Position();
        var (first, taken) = (p.Plans[0], p.Plans.Select((plan, at) => (plan, at)).First(x => x.plan.Unit.Id != p.Plans[0].Unit.Id));
        var (ofFirst, ofTaken) = (new Glance(6, 0.41, 0.5), new Glance(12, 0.58, 0.75));
        var told = Decided.By(p.Battle, p.Plans, taken.plan, [(first, ofFirst), (p.Plans[1], new Glance(6, 0.2, 0)), (taken.plan, ofTaken)]);
        Assert.Equal((p.Plans.Count, 3, taken.at), (told.Ranked, told.Tried, told.Place));
        Assert.Equal((taken.plan.Score, taken.plan.Action, first.Score, first.Action), (told.Score, told.Action, told.BestScore, told.BestAction));
        Assert.Equal((ofTaken, ofFirst), (told.Taken, told.Best));
        Assert.False(told.SameUnit || told.SameMove);
        Assert.Null(Decided.By(p.Battle, p.Plans, taken.plan, [(first, ofFirst)]).Taken);      // a plan it did not play out has nothing to show
        Assert.True(Decided.By(p.Battle, p.Plans, first, []) is { Place: 0, Tried: 0, SameUnit: true, SameMove: true, Taken: null, Best: null });
    }
}
