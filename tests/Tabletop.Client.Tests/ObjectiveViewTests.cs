using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

/// <summary>The objective standing spec's look and words (ObjectiveView) and the mover's preview (ObjectiveReach). The standings are the server's;
/// the client only draws them. The sample objective stands at (36, 24); every TableUx base is 1" across.</summary>
public class ObjectiveViewTests
{
    static readonly Guid Objective = TableUx.Board.Table.Markers.Single(m => m.Kind == MarkerKind.Objective).Id;
    static readonly Guid Squad = TableUx.Squad.Id, Orcs = TableUx.Orcs.Id;

    static ObjectiveStanding Standing(ObjectiveOutcome outcome, Guid? team, params UnitReach[] counting) => new(Objective, outcome, team, counting, []);
    static ObjectiveLook LookOf(Projection p, ObjectiveStanding s) => ObjectiveView.Looks(p, TableUx.Game, [s])[Objective];
    static Projection HeldBy(Guid team) => TableUx.After(TableUx.Deploy, new ObjectiveControlSet(Objective, team));
    static Projection Neutral => TableUx.After(TableUx.Deploy);

    [Fact]
    public void A_marker_another_team_will_take_rings_in_that_teams_colour_and_carries_a_chip_saying_so()
    {
        var look = LookOf(HeldBy(TableUx.T1), Standing(ObjectiveOutcome.Taken, TableUx.T2, new UnitReach(Orcs, 1.2)));
        Assert.Equal(new ObjectiveLook(ObjectiveRing.Team, [2], [2], "Team 2 takes it at round end"), look);
    }

    [Fact]
    public void A_marker_its_holder_keeps_rings_in_its_colour_with_no_chip()
    {
        var look = LookOf(HeldBy(TableUx.T1), Standing(ObjectiveOutcome.Taken, TableUx.T1, new UnitReach(Squad, 2)));
        Assert.Equal(new ObjectiveLook(ObjectiveRing.Team, [1], [], null), look);
        Assert.False(look.HasChip);
    }

    [Fact]
    public void A_contested_held_marker_rings_dashed_in_both_colours_and_its_chip_says_it_goes_neutral()
    {
        var look = LookOf(HeldBy(TableUx.T2), Standing(ObjectiveOutcome.Contested, null, new UnitReach(Orcs, 1), new UnitReach(Squad, 2)));
        Assert.Equal(new ObjectiveLook(ObjectiveRing.Contested, [1, 2], [1, 2], "Contested: goes neutral at round end"), look);
    }

    [Fact]
    public void A_contested_neutral_marker_stays_neutral_so_it_shows_no_chip()
    {
        var look = LookOf(Neutral, Standing(ObjectiveOutcome.Contested, null, new UnitReach(Orcs, 1), new UnitReach(Squad, 2)));
        Assert.Equal(ObjectiveRing.Contested, look.Ring);
        Assert.False(look.HasChip);
    }

    [Fact]
    public void An_unreached_marker_and_one_the_server_sent_nothing_for_are_plain()
    {
        Assert.Equal(ObjectiveLook.Plain, LookOf(HeldBy(TableUx.T1), Standing(ObjectiveOutcome.Unreached, null)));
        Assert.Equal(ObjectiveLook.Plain, ObjectiveView.Looks(Neutral, TableUx.Game, [])[Objective]);
    }

    [Fact]
    public void A_preview_wins_over_the_servers_standing()
    {
        var preview = new Dictionary<Guid, ObjectiveForecast> { [Objective] = new(ObjectiveOutcome.Taken, TableUx.T1, []) };
        var look = ObjectiveView.Looks(Neutral, TableUx.Game, [Standing(ObjectiveOutcome.Unreached, null)], preview)[Objective];
        Assert.Equal(new ObjectiveLook(ObjectiveRing.Team, [1], [1], "Team 1 takes it at round end"), look);
    }

    [Fact]
    public void The_hover_names_the_holder_the_forecast_and_each_unit_in_range_with_its_distance_or_its_reason()
    {
        var standing = new ObjectiveStanding(Objective, ObjectiveOutcome.Taken, TableUx.T2, [new UnitReach(Orcs, 1.24)], [new UnitExcluded(Squad, "Shaken")]);
        var hover = ObjectiveView.HoverOf(HeldBy(TableUx.T1), TableUx.Game, Objective, standing)!;
        Assert.Equal(("Objective 1 · Team 1", 1), (hover.Title, hover.TitleOrdinal));
        Assert.Equal("Team 2 takes it at round end", hover.Forecast);
        Assert.Equal(ObjectiveView.Caveat, hover.Note);
        Assert.Equal([new ObjectiveHoverLine("Orcs · 1.2\"", 2)], hover.Counting);
        Assert.Equal([new ObjectiveHoverLine("Squad · Shaken: can't seize or contest", 1)], hover.NotCounting);
        Assert.Null(ObjectiveView.HoverOf(Neutral, TableUx.Game, Objective, null));
    }

    [Fact]
    public void The_forecast_reads_the_same_whoever_holds_the_marker()
    {
        var names = new Names(TableUx.Game, Neutral);
        Assert.Equal("Team 1 keeps it at round end", ObjectiveView.Sentence(names, TableUx.T1, ObjectiveOutcome.Taken, TableUx.T1));
        Assert.Equal("Contested: stays neutral at round end", ObjectiveView.Sentence(names, null, ObjectiveOutcome.Contested, null));
        Assert.Equal("Nobody in range: it stays with Team 2", ObjectiveView.Sentence(names, TableUx.T2, ObjectiveOutcome.Unreached, null));
        Assert.Equal("Nobody in range: it stays neutral", ObjectiveView.Sentence(names, null, ObjectiveOutcome.Unreached, null));
    }

    [Fact]
    public void The_header_tip_names_the_holder_and_the_forecast()
    {
        Assert.Equal("Objective 1 · Team 1 · at round end: contested → neutral",
            ObjectiveView.HeaderTip(HeldBy(TableUx.T1), TableUx.Game, Objective, Standing(ObjectiveOutcome.Contested, null)));
        Assert.Equal("Objective 1", ObjectiveView.HeaderTip(Neutral, TableUx.Game, Objective, null));
    }

    // ObjectiveReach: the server names both outcomes; the client measures its ghosts.

    static MoveRegion Move(ObjectiveIfMoved? o = null, string? cannotHold = null) =>
        new(TableUx.Squad.Models.Select(m => m.Id).ToList(), 6, [], [], null, Objectives: o is null ? null : [o], CannotHoldReason: cannotHold);

    static readonly ObjectiveIfMoved TakeOrLeave = new(Objective, ObjectiveOutcome.Taken, TableUx.T1, ObjectiveOutcome.Unreached, null);

    /// <summary>The Squad's three models with the lead's centre at (x, 24) and the others 2" and 4" further east.</summary>
    static IReadOnlyList<PlacedModel> SquadAt(double x) => TableUx.Squad.Models.Select((m, i) =>
        new PlacedModel(new ModelBody(m.Base, m.Height), new Placement(new Point3(x + 2 * i, 24, 0), new Yaw(0)))).ToList();

    [Theory]
    [InlineData(39.5, true)]     // centre 3.5" away: the base edge exactly 3"
    [InlineData(39.51, false)]   // a hundredth beyond
    public void A_ghost_reaching_the_ring_picks_the_reached_outcome_and_one_short_of_it_the_missed(double x, bool reached)
    {
        var preview = Assert.Single(ObjectiveReach.Of(Neutral, TableUx.Game, Move(TakeOrLeave), SquadAt(x), 3, []));
        Assert.Equal(reached, preview.Reached);
        Assert.Equal(reached ? ObjectiveOutcome.Taken : ObjectiveOutcome.Unreached, preview.Forecast.Outcome);
    }

    [Fact]
    public void A_contest_the_move_makes_counts_the_movers_team_beside_the_others()
    {
        var contest = new ObjectiveIfMoved(Objective, ObjectiveOutcome.Contested, null, ObjectiveOutcome.Taken, TableUx.T2);
        var standing = Standing(ObjectiveOutcome.Taken, TableUx.T2, new UnitReach(Orcs, 1));
        var preview = Assert.Single(ObjectiveReach.Of(Neutral, TableUx.Game, Move(contest), SquadAt(37), 3, [standing]));
        Assert.Equal(new[] { TableUx.T2, TableUx.T1 }.Order(), preview.Forecast.Contesting.Order());
    }

    [Fact]
    public void The_decision_box_says_only_what_the_move_changes()
    {
        var p = Neutral;
        var reached = ObjectiveReach.Of(p, TableUx.Game, Move(TakeOrLeave), SquadAt(37), 3, [Standing(ObjectiveOutcome.Unreached, null)]);
        Assert.Equal(["Objective 1: Team 1 takes it at round end, if nothing else changes"],
            ObjectiveReach.Lines(p, TableUx.Game, Move(TakeOrLeave), reached, [Standing(ObjectiveOutcome.Unreached, null)], SquadAt(37), 3));
        var missed = ObjectiveReach.Of(p, TableUx.Game, Move(TakeOrLeave), SquadAt(50), 3, [Standing(ObjectiveOutcome.Unreached, null)]);
        Assert.Empty(ObjectiveReach.Lines(p, TableUx.Game, Move(TakeOrLeave), missed, [Standing(ObjectiveOutcome.Unreached, null)], SquadAt(50), 3));
    }

    [Fact]
    public void A_unit_that_may_not_hold_says_why_once_it_reaches_a_marker()
    {
        var shaken = Move(cannotHold: "Shaken");
        Assert.Empty(ObjectiveReach.Of(Neutral, TableUx.Game, shaken, SquadAt(37), 3, []));
        Assert.Equal(["Squad can't seize or contest objectives this round: Shaken"], ObjectiveReach.Lines(Neutral, TableUx.Game, shaken, [], [], SquadAt(37), 3));
        Assert.Empty(ObjectiveReach.Lines(Neutral, TableUx.Game, shaken, [], [], SquadAt(50), 3));
    }
}
