using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Content.Tests;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

/// <summary>The owner, 2026-12-22: "We need to clearly indicate state to the user about what something is (activated, set aside, ambushing,
/// in transport etc)." Spec 2026-12-22-deployment-panel-design.md.</summary>
public class DeploymentViewTests
{
    static readonly Guid T1 = Guid.CreateVersion7(), T2 = Guid.CreateVersion7(), P1 = Guid.CreateVersion7(), P2 = Guid.CreateVersion7();
    static ModelSlot M(int ordinal) => new(Guid.CreateVersion7(), ordinal, $"M{ordinal}", new Dictionary<string, string>(), [], Base.Circle(1), 1.5, null, []);
    static Unit U(string name, int models = 1, UnitReserve? reserve = null) =>
        new(Guid.CreateVersion7(), 1, name, new Dictionary<string, string>(), [], Enumerable.Range(1, models).Select(M).ToList(), reserve);
    static readonly Unit Squad = U("Squad", 2), Truck = U("Battle Truck"), Riders = U("Looters"), Ambushers = U("Death Walkers"), Mob = U("Shooter Mob");
    static readonly Unit Spawned = U("Spawn Copy", 1, new UnitReserve("Spawn", Squad.Id));
    static readonly Unit Orcs = U("Orcs"), Boyz = U("Boyz");
    static readonly GameInfo Game = new(Guid.CreateVersion7(), "Friday", GameStatus.Playing, P1, "grimdark-future", "sha256:abc",
        SchedulerShape.AlternatingActivation, Enforcement.Warn, false, 1, [new Team(T1, 1), new Team(T2, 2)],
        [new Participant(P1, Guid.CreateVersion7(), "Clay", T1, null), new Participant(P2, Guid.CreateVersion7(), "Ann", T2, null)]);
    static ArmyInPlay Of(Guid participant, params Unit[] units) => new(participant, ArmySnapshot.Of(new Army(Guid.CreateVersion7(), "A", "grimdark-future", "x", units), Guid.CreateVersion7()));
    static readonly Board Board = new(TableStateTests.Sample(), [Of(P1, Squad, Truck, Riders, Ambushers, Mob, Spawned), Of(P2, Orcs, Boyz)]);
    static readonly Dictionary<Guid, SetAsideRule> Rules = new() { [Ambushers.Id] = new("Ambush", "May be set aside before deployment.") };

    static ModelRelocation OnTable(ModelSlot m, double x) => new(m.Id, new OnShelf(), new OnTable(new Placement(new Point3(x, 5, 0), new Yaw(0))));
    static EventPayload Start => new PhaseStarted(DeploymentView.Deployment);
    /// <summary>Mob and Boyz placed, Looters inside the Battle Truck on the shelf, Death Walkers set aside.</summary>
    static EventPayload[] Setup => [Start, new ModelsMoved([OnTable(Mob.Models[0], 10), OnTable(Boyz.Models[0], 40),
        new ModelRelocation(Riders.Models[0].Id, new OnShelf(), new Inside(Truck.Models[0].Id))]),
        new ConditionSet(new Subject(SubjectKind.Unit, Ambushers.Id), MenuModel.SetAside, true)];
    static EventApplier Applier(params EventPayload[] history)
    {
        var a = new EventApplier(Board, Game); a.ApplyAll(history.Select((x, i) => new GameEvent(i + 1, P1, x, null))); return a;
    }
    static Ask DeployAsk(Guid team, string question = AskQuestions.Deploy, bool pass = false, params Guid[] eligible) =>
        new(Guid.CreateVersion7(), question, "Deploy one unit", [team], new PieceSelection(eligible, 1, 1), pass, false, null, null);
    static DeploymentModel Of(EventApplier a, IReadOnlyCollection<Guid>? mine = null, bool watching = false) =>
        DeploymentView.Of(a.Projection, Game, a.Log, mine ?? [T1], watching, Rules);
    static DeployTeam Team(DeploymentModel m, Guid id) => m.Teams.Single(t => t.TeamId == id);
    static DeployRow Row(DeployTeam t, Unit u) => t.Rows.Single(r => r.UnitId == u.Id);
    static DeployGroup GroupOf(DeployTeam t, Unit u) => Row(t, u).State;

    [Fact]
    public void It_shows_only_before_round_one_in_deployment_and_scouts()
    {
        Assert.True(DeploymentView.Active(Applier(Start).Projection));
        Assert.True(DeploymentView.Active(Applier(new PhaseStarted(DeploymentView.Scouts)).Projection));
        Assert.False(DeploymentView.Active(Applier().Projection));
        Assert.False(DeploymentView.Active(Applier(Start, new RoundStarted(1, [T1, T2], [])).Projection));
    }

    [Fact]
    public void Each_unit_carries_its_state()
    {
        var mine = Team(Of(Applier(Setup)), T1);
        Assert.Equal(DeployGroup.ToPlace, GroupOf(mine, Squad));
        Assert.Equal(DeployGroup.ToPlace, GroupOf(mine, Truck));
        Assert.Equal(DeployGroup.Placed, GroupOf(mine, Mob));
        Assert.Equal(DeployGroup.InTransport, GroupOf(mine, Riders));
        Assert.Equal(DeployGroup.SetAside, GroupOf(mine, Ambushers));
        Assert.Equal(DeployGroup.Reserve, GroupOf(mine, Spawned));
    }

    /// <summary>The owner, 2026-12-22: "Don't have buttons jump around. CONSISTENCY." A row keeps its place whatever happens to its unit.</summary>
    [Fact]
    public void Rows_keep_one_order_by_name_whatever_their_state()
    {
        string[] order = ["Battle Truck", "Death Walkers", "Looters", "Shooter Mob", "Spawn Copy", "Squad"];
        Assert.Equal(order, Team(Of(Applier(Start)), T1).Rows.Select(r => r.Name));
        Assert.Equal(order, Team(Of(Applier(Setup)), T1).Rows.Select(r => r.Name));
        Assert.Equal(order, Team(Of(Applier([.. Setup, new ModelsMoved([OnTable(Squad.Models[0], 20)])])), T1).Rows.Select(r => r.Name));
    }

    [Fact]
    public void Every_state_is_a_word_on_its_row()
    {
        var mine = Team(Of(Applier(Setup)), T1);
        Assert.Equal([new DeployChip(DeployBadge.ToPlace, "To place")], Row(mine, Squad).Chips);
        Assert.Equal([new DeployChip(DeployBadge.Placed, "Placed")], Row(mine, Mob).Chips);
        Assert.Equal([new DeployChip(DeployBadge.InTransport, "In Battle Truck")], Row(mine, Riders).Chips);
        Assert.Equal([new DeployChip(DeployBadge.SetAside, "Ambush", "May be set aside before deployment.")], Row(mine, Ambushers).Chips);
        Assert.Equal([new DeployChip(DeployBadge.Reserve, "Reserve: Spawn (Squad)")], Row(mine, Spawned).Chips);
    }

    [Fact]
    public void A_transport_names_what_it_carries_wherever_it_stands()
    {
        var truck = Row(Team(Of(Applier(Setup)), T1), Truck);
        Assert.Equal([new DeployChip(DeployBadge.ToPlace, "To place"), new DeployChip(DeployBadge.Carrying, "Carrying Looters")], truck.Chips);
    }

    [Fact]
    public void A_set_aside_unit_without_a_rule_from_the_server_still_reads_set_aside()
    {
        var a = Applier(Setup);
        var m = DeploymentView.Of(a.Projection, Game, a.Log, [T1], false, new Dictionary<Guid, SetAsideRule>());
        Assert.Equal([new DeployChip(DeployBadge.SetAside, "Set aside")], Row(Team(m, T1), Ambushers).Chips);
    }

    [Fact]
    public void Left_counts_the_units_still_to_place()
    {
        var m = Of(Applier(Setup));
        Assert.Equal(2, Team(m, T1).Left);                                                     // Squad, Battle Truck
        Assert.Equal(1, Team(m, T2).Left);                                                     // Orcs
    }

    [Fact]
    public void Mine_come_first_then_the_rest_by_ordinal()
    {
        Assert.Equal([T2, T1], Of(Applier(Setup), mine: [T2]).Teams.Select(t => t.TeamId));
        Assert.Equal([T1, T2], Of(Applier(Setup), watching: true, mine: []).Teams.Select(t => t.TeamId));
        Assert.True(Of(Applier(Setup)).Teams[0].Mine);
    }

    [Fact]
    public void Place_is_offered_only_on_units_my_open_deploy_Ask_names()
    {
        var ask = DeployAsk(T1, eligible: [Squad.Id, Truck.Id]);
        var mine = Team(Of(Applier([.. Setup, new AskOpened(ask)])), T1);
        Assert.True(Row(mine, Squad).CanPlace);
        Assert.True(Row(mine, Truck).CanPlace);
        Assert.False(Row(mine, Mob).CanPlace);
        Assert.False(Row(Team(Of(Applier([.. Setup, new AskOpened(ask)])), T2), Orcs).CanPlace);
        Assert.False(Row(Team(Of(Applier([.. Setup, new AskOpened(ask)]), watching: true), T1), Squad).CanPlace);
        var theirs = DeployAsk(T2, eligible: [Orcs.Id]);
        Assert.False(Row(Team(Of(Applier([.. Setup, new AskOpened(theirs)])), T1), Squad).CanPlace);
    }

    [Fact]
    public void The_unit_being_placed_reads_so_on_either_side()
    {
        var ask = DeployAsk(T1, eligible: [Squad.Id]);
        var a = Applier([.. Setup, new AskOpened(ask), new AskClosed(ask.Id, [new TeamAnswer(T1, new SelectedPieces([Squad.Id]))])]);
        var squad = Row(Team(Of(a), T1), Squad);
        Assert.True(squad.InHand);
        Assert.Equal([new DeployChip(DeployBadge.BeingPlaced, "Being placed")], squad.Chips);
        Assert.Equal(DeployGroup.ToPlace, GroupOf(Team(Of(a), T1), Squad));
        Assert.True(Row(Team(Of(a, mine: [T2]), T1), Squad).InHand);                           // the other team sees it too
    }

    [Fact]
    public void The_headline_says_whose_turn_it_is_and_the_line_under_it_what_each_side_has_left()
    {
        const string Left = "Team 2: 1 left · You: 2 left";
        var mineAsk = DeployAsk(T1, eligible: [Squad.Id]);
        var mine = Of(Applier([.. Setup, new AskOpened(mineAsk)]));
        Assert.Equal(("Your turn to place", Left, true, 1), (mine.Turn, mine.Banner, mine.BannerMine, mine.BannerOrdinal));
        var theirAsk = DeployAsk(T2, eligible: [Orcs.Id]);
        var theirs = Of(Applier([.. Setup, new TurnStarted(T2), new AskOpened(theirAsk)]));
        Assert.Equal(("Team 2's turn to place", Left, false, 2), (theirs.Turn, theirs.Banner, theirs.BannerMine, theirs.BannerOrdinal));
        Assert.Equal("Your turn to place", Of(Applier([.. Setup, new TurnStarted(T1)])).Turn);   // before its Ask opens
        var line = DeploymentView.Line(theirs);
        Assert.Equal(("Team 2's turn to place", Left), (line.Headline, line.Text));
    }

    [Fact]
    public void The_headline_stands_while_a_unit_is_placed_and_the_line_under_it_names_the_unit()
    {
        var ask = DeployAsk(T1, eligible: [Squad.Id]);
        var picked = Applier([.. Setup, new TurnStarted(T1), new AskOpened(ask), new AskClosed(ask.Id, [new TeamAnswer(T1, new SelectedPieces([Squad.Id]))])]);
        Assert.Equal(("Your turn to place", "Placing Squad · Team 2: 1 left · You: 2 left"), (Of(picked).Turn, Of(picked).Banner));
        Assert.Equal(("Team 1's turn to place", "Placing Squad · Team 1: 2 left · You: 1 left"), (Of(picked, mine: [T2]).Turn, Of(picked, mine: [T2]).Banner));
    }

    [Fact]
    public void A_watcher_and_an_account_on_both_teams_read_the_team_by_name()
    {
        var both = Of(Applier([.. Setup, new AskOpened(DeployAsk(T1, eligible: [Squad.Id]))]), mine: [T1, T2]);
        Assert.Equal(("Team 1's turn to place", "Team 1: 2 left · Team 2: 1 left", true), (both.Turn, both.Banner, both.BannerMine));
        var watcher = Of(Applier(Setup), mine: [], watching: true);
        Assert.Null(watcher.Turn);                                                             // no turn yet
        Assert.Equal("Team 1: 2 left · Team 2: 1 left", watcher.Banner);
    }

    [Fact]
    public void The_scouts_phase_asks_for_a_scout()
    {
        var ask = DeployAsk(T1, AskQuestions.DeployScouts, true, Squad.Id);
        Assert.Equal("Your turn to place a Scout", Of(Applier([.. Setup, new PhaseStarted(DeploymentView.Scouts), new AskOpened(ask)])).Turn);
    }

    [Fact]
    public void The_model_compares_by_what_it_shows()
    {
        Assert.Equal(Of(Applier(Setup)).Key, Of(Applier(Setup)).Key);
        Assert.NotEqual(Of(Applier(Setup)).Key, Of(Applier([.. Setup, new ModelsMoved([OnTable(Squad.Models[0], 20)])])).Key);
    }
}
