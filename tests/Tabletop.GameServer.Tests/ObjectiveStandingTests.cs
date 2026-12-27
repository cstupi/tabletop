using Tabletop.Content;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>The objective standing spec: what the round end would decide now (GfObjectives.Standings), the reasons a unit in range does not count,
/// and a move Ask's two outcomes (GfObjectives.IfMoved). The seize itself reads Standings, so ObjectivesTests covers their agreement.</summary>
public class ObjectiveStandingTests
{
    static readonly Tabletop.Content.Unit Red = Unit("Red", "4+", "4+", [], 1, []), Blue = Unit("Blue", "4+", "4+", [], 1, []);
    static readonly Tabletop.Content.Unit Flyer = Unit("Flyer", "4+", "4+", [P(GfNames.Aircraft)], 1, []);

    static GameState Game() => State([Red, Flyer], [Blue]);
    static Guid Objective(GameState s) => s.Board.Table.Markers[0].Id;
    static void Apply(GameState s, params EventPayload[] events) { foreach (var e in events) s.Applier.Apply(new GameEvent(s.Projection.LastSeq + 1, null, e, null)); }
    static void Put(GameState s, Tabletop.Content.Unit unit, double x, double y) => Apply(s, new ModelsMoved(unit.Models.Select(m =>
        new ModelRelocation(m.Id, s.Projection.Models[m.Id].Location, new OnTable(new Placement(new Point3(x, y, 0), new Yaw(0))))).ToList()));
    static ObjectiveStanding Standing(GameState s) => GfObjectives.Standings(s, TestProperties.Core).Single(x => x.MarkerId == Objective(s));

    [Fact]
    public void With_no_unit_in_range_the_marker_is_unreached()
    {
        var s = Game();
        Put(s, Red, 36, 31);
        var standing = Standing(s);
        Assert.Equal((ObjectiveOutcome.Unreached, (Guid?)null), (standing.Outcome, standing.TeamId));
        Assert.Empty(standing.Counting);
    }

    [Fact]
    public void One_team_in_range_takes_it_and_each_counting_unit_carries_its_distance()
    {
        var s = Game();
        Put(s, Red, 36, 27);
        var standing = Standing(s);
        Assert.Equal((ObjectiveOutcome.Taken, (Guid?)Samples.Team1), (standing.Outcome, standing.TeamId));
        var reach = Assert.Single(standing.Counting);
        Assert.Equal(Red.Id, reach.UnitId);
        Assert.InRange(reach.Inches, 0, 3);
    }

    [Fact]
    public void Two_teams_in_range_contest_it()
    {
        var s = Game();
        Put(s, Red, 36, 27); Put(s, Blue, 36, 21);
        var standing = Standing(s);
        Assert.Equal((ObjectiveOutcome.Contested, (Guid?)null), (standing.Outcome, standing.TeamId));
        Assert.Equal(new[] { Red.Id, Blue.Id }.Order(), standing.Counting.Select(c => c.UnitId).Order());
    }

    [Fact]
    public void A_Shaken_unit_and_an_Aircraft_in_range_are_listed_as_not_counting_with_the_reason()
    {
        var s = Game();
        Put(s, Red, 36, 27); Put(s, Flyer, 37, 27); Put(s, Blue, 36, 21);
        Apply(s, new ConditionSet(new Subject(SubjectKind.Unit, Red.Id), GfNames.Shaken, true));
        var standing = Standing(s);
        Assert.Equal((ObjectiveOutcome.Taken, (Guid?)Samples.Team2), (standing.Outcome, standing.TeamId));
        Assert.Equal([new UnitExcluded(Red.Id, "Shaken"), new UnitExcluded(Flyer.Id, "Aircraft")], standing.NotCounting);
    }

    [Fact]
    public void An_Ambusher_that_arrived_this_round_does_not_count()
    {
        var s = Game();
        var ask = new Ask(Guid.CreateVersion7(), AskQuestions.DeployAmbusher, "Deploy an Ambusher or pass", [Samples.Team1],
            new PieceSelection([Red.Id], 1, 1), true, false, null, null);
        Apply(s, new RoundStarted(2, [Samples.Team1, Samples.Team2], []), new AskOpened(ask), new AskClosed(ask.Id, [new TeamAnswer(Samples.Team1, new SelectedPieces([Red.Id]))]));
        Put(s, Red, 36, 27);
        Assert.Equal([new UnitExcluded(Red.Id, "Arrived this round")], Standing(s).NotCounting);
        Assert.Equal(ObjectiveOutcome.Unreached, Standing(s).Outcome);
    }

    [Fact]
    public void A_unit_out_of_range_is_listed_nowhere()
    {
        var s = Game();
        Put(s, Red, 36, 31); Put(s, Flyer, 10, 10);
        var standing = Standing(s);
        Assert.Empty(standing.Counting);
        Assert.Empty(standing.NotCounting);
    }

    [Fact]
    public void A_game_without_markers_has_no_standings()
    {
        var full = State([Red], [Blue]);
        var board = full.Board with { Table = full.Board.Table with { Markers = [] } };
        var s = new GameState(full.Info, board, new EventApplier(board, full.Info), full.Rules);
        Assert.Empty(GfObjectives.Standings(s, TestProperties.Core));
        Assert.Null(GfObjectives.IfMoved(s, TestProperties.Core, Red.Id));
    }

    [Fact]
    public void A_move_carries_both_outcomes_for_the_moving_unit()
    {
        var s = Game();
        Put(s, Red, 36, 31); Put(s, Blue, 36, 21);                      // Blue holds the ground; Red is out of range
        var ifMoved = Assert.Single(GfObjectives.IfMoved(s, TestProperties.Core, Red.Id)!);
        Assert.Equal((ObjectiveOutcome.Contested, (Guid?)null), (ifMoved.ReachedOutcome, ifMoved.ReachedTeamId));     // Red ends in range: contested
        Assert.Equal((ObjectiveOutcome.Taken, (Guid?)Samples.Team2), (ifMoved.MissedOutcome, ifMoved.MissedTeamId));  // Red stays out: Blue takes it
    }

    [Fact]
    public void A_unit_that_may_not_hold_carries_no_outcomes_and_says_why()
    {
        var s = Game();
        Put(s, Red, 36, 31);
        Apply(s, new ConditionSet(new Subject(SubjectKind.Unit, Red.Id), GfNames.Shaken, true));
        Assert.Null(GfObjectives.IfMoved(s, TestProperties.Core, Red.Id));
        Assert.Equal("Shaken", GfObjectives.CannotHold(s, TestProperties.Core, Red.Id));
    }

    [Fact]
    public void The_rules_forward_the_standings_to_the_session()
    {
        var s = Game();
        Put(s, Red, 36, 27);
        Assert.Equal(ObjectiveOutcome.Taken, ((IGameRules)GrimdarkFutureRules.V351).ObjectiveStandings(s, TestProperties.Core).Single().Outcome);
    }
}
