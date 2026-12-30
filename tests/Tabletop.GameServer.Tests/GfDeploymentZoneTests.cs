using Tabletop.Content;
using Tabletop.Engine.Dispatch;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Rules.Opr;
using static Tabletop.Rules.Opr.GfNames;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// p.6: a unit deploys "fully within 12” of their table edge" (the team's deployment zone); p.14 Scout: "fully within 12” of their deployment zone".
/// The sample table's zones are frontline: team 1 (A) holds y 36–48, team 2 (B) y 0–12. A wins the roll-off.
/// </summary>
public class GfDeploymentZoneTests
{
    static SchedulerHarness AtDeployment(Enforcement enforcement, Army? a = null, Army? b = null)
    {
        var h = new SchedulerHarness([a ?? TestArmies.Build("A", 2, 2), b ?? TestArmies.Build("B", 1, 2)], enforcement: enforcement, rules: GrimdarkFutureRules.V351);
        h.Dice.Enqueue(6); h.Dice.Enqueue(1);
        h.Run();
        return h;
    }

    /// <summary>Every model of the unit in a row from (x, y), 2" apart.</summary>
    static MoveModels At(SchedulerHarness h, Guid unit, double x, double y) => new(h.P.Units[unit].Definition.Models
        .Select((m, i) => new ModelRelocation(m.Id, h.P.Models[m.Id].Location, new OnTable(new Placement(new Point3(x + i * 2, y, 0), new Yaw(0))))).ToList());

    static Actor TeamOf(SchedulerHarness h, int team) => new(h.State.Info.Participants.First(p => p.TeamId == h.Teams[team]).Id, h.Teams[team]);

    [Fact]
    public void Strict_refuses_a_unit_placed_outside_its_deployment_zone_and_accepts_one_fully_within()
    {
        var h = AtDeployment(Enforcement.Strict);
        var a = h.Units(0);
        h.Answer(0, new SelectedPieces([a[0]]));
        var name = h.P.Units[a[0]].Definition.Models[0].Name;
        var refused = Assert.Throws<InvalidOperationException>(() => h.Dispatch(At(h, a[0], 10, 24), team: 0));         // neither zone
        Assert.Equal($"{RefusalReason.Illegal}: {name} would be placed outside its deployment zone: units deploy fully within it", refused.Message);
        Assert.Throws<InvalidOperationException>(() => h.Dispatch(At(h, a[0], 10, 36.2), team: 0));                       // straddles the zone's edge
        h.Dispatch(At(h, a[0], 10, 40), team: 0);
        Assert.Equal(h.Teams[1], h.Open.Teams.Single());
    }

    [Fact]
    public void Warn_accepts_a_placement_outside_the_zone_with_the_warning()
    {
        var h = AtDeployment(Enforcement.Warn);
        var a = h.Units(0);
        h.Answer(0, new SelectedPieces([a[0]]));
        var seq = h.P.LastSeq;
        h.Dispatch(At(h, a[0], 10, 24), team: 0);
        var moved = h.Log.Single(e => e.Seq == seq + 1);
        Assert.IsType<ModelsMoved>(moved.Payload);
        Assert.Contains("outside its deployment zone", moved.Warning);
    }

    [Fact]
    public void A_game_with_no_zones_deploys_anywhere()
    {
        var h = AtDeployment(Enforcement.Strict);
        var a = h.Units(0);
        h.Answer(0, new SelectedPieces([a[0]]));
        var bare = WithZones(h, h.State.Info, [], h.State.Rules);
        Assert.Null(HandMoves.Judge(bare, At(h, a[0], 10, 24), TeamOf(h, 0)));
        Assert.NotNull(HandMoves.Judge(h.State, At(h, a[0], 10, 24), TeamOf(h, 0)));
    }

    /// <summary>Side Battle's legs by edition: 3.5.1 p.22 runs zone A 30" up the short edge, 3.6.0 p.21 36". A unit at (2, 31) and (4, 31) is inside only under 3.6.</summary>
    [Theory]
    [InlineData(RuleSets.Gf351Id, false)]
    [InlineData(RuleSets.Gf360Id, true)]
    public void Side_battle_zone_follows_the_editions_legs(string gameRules, bool inside)
    {
        var h = AtDeployment(Enforcement.Strict);
        var a = h.Units(0);
        h.Answer(0, new SelectedPieces([a[0]]));
        var zones = h.State.Board.Table.Zones.Select(z => z with { Shape = $"{ZoneStyles.SideBattle}/{z.TeamOrdinal}" }).ToList();
        var state = WithZones(h, h.State.Info with { GameRules = gameRules }, zones, GrimdarkFutureRules.Of(gameRules));
        Assert.Equal(inside, GrimdarkFutureRules.ZoneBreach(state, At(h, a[0], 2, 31).Moves) is null);
    }

    [Fact]
    public void A_Scout_deploys_fully_within_12_inches_of_its_zone()
    {
        var h = AtDeployment(Enforcement.Strict, TestArmies.Build("A", 2, 1, unitRules: [(2, Scout, null)]), TestArmies.Build("B", 1, 1));
        var a = h.Units(0); var b = h.Units(1);
        h.Dispatch(new SetCondition(TestGames.UnitSubject(a[1]), SetAside, true));
        h.Answer(0, new SelectedPieces([a[0]])); h.Dispatch(At(h, a[0], 10, 44), team: 0);
        h.Answer(1, new SelectedPieces([b[0]])); h.Dispatch(At(h, b[0], 10, 4), team: 1);
        Assert.Equal(AskQuestions.DeployScouts, h.Open.Question);
        h.Answer(0, new SelectedPieces([a[1]]));
        var name = h.P.Units[a[1]].Definition.Models[0].Name;
        var refused = Assert.Throws<InvalidOperationException>(() => h.Dispatch(At(h, a[1], 30, 20), team: 0));        // 16" from the zone
        Assert.Equal($"{RefusalReason.Illegal}: {name} would be placed beyond 12\" of its deployment zone: Scouts deploy fully within 12\" of it", refused.Message);
        h.Dispatch(At(h, a[1], 30, 26), team: 0);                                                                        // outside the zone, within 12" of it
        Assert.Equal(1, h.P.Scheduler.Round);
    }

    [Fact]
    public void An_Ambusher_is_not_held_to_the_zone()
    {
        var h = AtDeployment(Enforcement.Strict, TestArmies.Build("A", 2, 1, unitRules: [(2, Ambush, null)]), TestArmies.Build("B", 1, 1));
        var a = h.Units(0); var b = h.Units(1);
        h.Dispatch(new SetCondition(TestGames.UnitSubject(a[1]), SetAside, true));
        h.Answer(0, new SelectedPieces([a[0]])); h.Dispatch(At(h, a[0], 10, 44), team: 0);
        h.Answer(1, new SelectedPieces([b[0]])); h.Dispatch(At(h, b[0], 10, 4), team: 1);
        Assert.Equal(1, h.P.Scheduler.Round);
        Assert.Null(GrimdarkFutureRules.ZoneBreach(h.State, At(h, a[1], 40, 24).Moves));        // p.13: from round two, "anywhere over 9” away from enemy units"
    }

    /// <summary>Round two's deploy_ambusher Ask, A's Ambusher picked: A's first unit stands at (10, 44), B's at (10, 4).</summary>
    static (SchedulerHarness H, Guid Ambusher) AmbusherPicked(Enforcement enforcement)
    {
        var h = AtDeployment(enforcement, TestArmies.Build("A", 2, 1, unitRules: [(2, Ambush, null)]), TestArmies.Build("B", 1, 1));
        var a = h.Units(0); var b = h.Units(1);
        h.Dispatch(new SetCondition(TestGames.UnitSubject(a[1]), SetAside, true));
        h.Answer(0, new SelectedPieces([a[0]])); h.Dispatch(At(h, a[0], 10, 44), team: 0);
        h.Answer(1, new SelectedPieces([b[0]])); h.Dispatch(At(h, b[0], 10, 4), team: 1);
        h.Dispatch(new SetRound(2), team: 0);
        Assert.Equal(AskQuestions.DeployAmbusher, h.Open.Question);
        h.Answer(h.Teams.ToList().IndexOf(h.Open.Teams.Single()), new SelectedPieces([a[1]]));
        return (h, a[1]);
    }

    [Fact]
    public void Strict_refuses_an_Ambusher_placed_within_9_inches_of_an_enemy_unit()
    {
        var (h, ambusher) = AmbusherPicked(Enforcement.Strict);
        var name = h.P.Units[ambusher].Definition.Models[0].Name;
        var refused = Assert.Throws<InvalidOperationException>(() => h.Dispatch(At(h, ambusher, 10, 12), team: 0));     // 8" between centres of B's model
        Assert.Equal($"{RefusalReason.Illegal}: {name} would be placed within 9\" of an enemy unit: Ambushers deploy over 9\" away from enemy units", refused.Message);
        Assert.Throws<InvalidOperationException>(() => h.Dispatch(At(h, ambusher, 10, 4 + AmbushDistance + 1), team: 0));   // centres 10" apart: the bases close the gap to under 9"
        h.Dispatch(At(h, ambusher, 40, 24), team: 0);
        Assert.DoesNotContain(SetAside, h.P.Units[ambusher].Conditions);
    }

    [Fact]
    public void Warn_accepts_an_Ambusher_within_9_inches_with_the_warning_and_friendly_units_do_not_count()
    {
        var (h, ambusher) = AmbusherPicked(Enforcement.Warn);
        Assert.Null(GrimdarkFutureRules.V351.PlacementBreach(h.State, At(h, ambusher, 10, 40).Moves));             // beside A's own unit
        var seq = h.P.LastSeq;
        h.Dispatch(At(h, ambusher, 10, 12), team: 0);
        Assert.Contains("within 9\" of an enemy unit", h.Log.Single(e => e.Seq == seq + 1).Warning);
    }

    /// <summary>The game as it stands, on a table with these zones: the log replayed onto that board.</summary>
    static GameState WithZones(SchedulerHarness h, GameInfo info, IReadOnlyList<DeploymentZone> zones, Tabletop.Engine.Rules.IGameRules rules)
    {
        var board = h.State.Board with { Table = h.State.Board.Table with { Zones = zones } };
        var applier = new EventApplier(board, info);
        applier.ApplyAll(h.State.Applier.Log);
        return new GameState(info, board, applier, rules);
    }

    static string Zone(SchedulerHarness h, int ordinal) => h.P.Board.Table.Zones.Single(z => z.TeamOrdinal == ordinal).Shape;

    /// <summary>p.6: the winner "first chooses one long table edge to deploy on and then places one unit"; the opponent deploys on "the opposite table edge".</summary>
    [Theory]
    [InlineData(Enforcement.Strict)]
    [InlineData(Enforcement.Warn)]
    public void The_winners_first_unit_in_the_other_zone_takes_that_side(Enforcement enforcement)
    {
        var h = AtDeployment(enforcement);
        var a = h.Units(0); var b = h.Units(1);
        Assert.Equal("Deploy one unit in either deployment zone", h.Open.Prompt);
        h.Answer(0, new SelectedPieces([a[0]]));
        var seq = h.P.LastSeq;
        h.Dispatch(At(h, a[0], 10, 6), team: 0);
        Assert.Null(h.Log.Single(e => e.Seq == seq + 1).Warning);
        var swap = h.Log.Single(e => e.Payload is ZonesSwapped);
        Assert.Null(swap.Actor);                                                                // the engine's: undo takes it with the placement
        Assert.Equal(("frontline/2", "frontline/1"), (Zone(h, 1), Zone(h, 2)));
        Assert.Equal("frontline/1", h.State.Board.Table.Zones.Single(z => z.TeamOrdinal == 1).Shape);   // the setup's board is untouched
        Assert.Equal("Deploy one unit", h.Open.Prompt);

        h.Answer(1, new SelectedPieces([b[0]]));
        Assert.NotNull(GrimdarkFutureRules.ZoneBreach(h.State, At(h, b[0], 30, 4).Moves));      // the side A took
        Assert.Null(GrimdarkFutureRules.ZoneBreach(h.State, At(h, b[0], 30, 40).Moves));
        h.Dispatch(At(h, b[0], 30, 40), team: 1);
        Assert.Single(h.Log, e => e.Payload is ZonesSwapped);

        h.Dispatch(new Undo(seq));
        Assert.Equal(("frontline/1", "frontline/2"), (Zone(h, 1), Zone(h, 2)));
    }

    [Fact]
    public void The_side_is_chosen_once_and_only_by_the_winners_first_placement()
    {
        var h = AtDeployment(Enforcement.Strict);
        var a = h.Units(0); var b = h.Units(1);
        h.Answer(0, new SelectedPieces([a[0]]));
        h.Dispatch(At(h, a[0], 10, 40), team: 0);
        h.Answer(1, new SelectedPieces([b[0]]));
        Assert.NotNull(GrimdarkFutureRules.ZoneBreach(h.State, At(h, b[0], 10, 44).Moves));     // the loser cannot take the winner's side
        h.Dispatch(At(h, b[0], 10, 4), team: 1);
        h.Answer(0, new SelectedPieces([a[1]]));
        Assert.Throws<InvalidOperationException>(() => h.Dispatch(At(h, a[1], 30, 6), team: 0));
        Assert.DoesNotContain(h.Log, e => e.Payload is ZonesSwapped);
    }

    /// <summary>On a table under 24" deep the two 12" zones overlap: a first unit standing in both is in the winner's own, and the sides stay. A swap there would be followed by another, without end.</summary>
    [Theory]
    [InlineData(10, false)]     // y 8-12 is in both zones
    [InlineData(4, true)]       // in the other team's alone
    public void Overlapping_zones_change_sides_only_for_a_unit_outside_its_own(double y, bool swaps)
    {
        var h = AtDeployment(Enforcement.Warn);
        h.Answer(0, new SelectedPieces([h.Units(0)[0]]));
        h.Dispatch(At(h, h.Units(0)[0], 10, 24), team: 0);
        Assert.DoesNotContain(h.Log, e => e.Payload is ZonesSwapped);

        var board = h.State.Board with { Table = h.State.Board.Table with { Size = new TableSize(48, 20) } };
        var applier = new EventApplier(board, h.State.Info);
        applier.ApplyAll(h.State.Applier.Log.Select(e => e.Payload is ModelsMoved m
            ? e with { Payload = m with { Moves = [.. m.Moves.Select(x => x with { To = new OnTable(((OnTable)x.To).Placement with { Position = new Point3(((OnTable)x.To).Placement.Position.X, y, 0) }) })] } } : e));
        var state = new GameState(h.State.Info, board, applier, GrimdarkFutureRules.V351);
        Assert.Equal(swaps, GrimdarkFutureRules.V351.DeploymentSideChange(state) is ZonesSwapped);
    }
}
