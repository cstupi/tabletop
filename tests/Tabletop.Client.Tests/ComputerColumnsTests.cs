using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

/// <summary>AI opponent spec → In the lobby: Add AI on a team no one holds, and the AI's row.</summary>
public class ComputerColumnsTests
{
    static readonly Guid T1 = Guid.CreateVersion7(), T2 = Guid.CreateVersion7();
    static readonly Guid AnnAcct = Guid.CreateVersion7(), BenAcct = Guid.CreateVersion7(), Ann = Guid.CreateVersion7(), Ben = Guid.CreateVersion7(), Ai = Guid.CreateVersion7();
    static readonly ComputerOffer Offer = new([ComputerSeats.Easy, ComputerSeats.Medium], RuleSets.Gf360Id, "Grimdark Future 3.6", [new("Battle Brothers", "Balanced", 1000)]);

    /// <summary>Ann, the creator, on Team 1 with an army; no one on Team 2; Ben watches.</summary>
    static GameInfo Game => new(Guid.CreateVersion7(), "g", GameStatus.Lobby, AnnAcct, RuleSets.Gf360Id, "h", SchedulerShape.AlternatingActivation, Enforcement.Warn, false, 0,
        [new Team(T1, 1), new Team(T2, 2)], [new Participant(Ann, AnnAcct, "Ann", T1, Guid.CreateVersion7(), "Orcs"), new Participant(Ben, BenAcct, "Ben", null, null)]);
    static GameInfo Seated => Game with { Participants = [.. Game.Participants, new Participant(Ai, null, "AI · Medium", T2, null) { Computer = ComputerSeats.Medium }] };

    static TeamColumn Second(GameInfo game, bool creator = true, ComputerOffer? offer = null, Guid? me = null) => TeamColumns.Of(game, me ?? Ann, creator, computers: offer)[1];

    [Fact]
    public void The_creator_may_add_one_beside_join_at_either_level()
    {
        var column = Second(Game, offer: Offer);
        Assert.NotNull(column.Join);
        Assert.Null(column.Computer!.Why);
        Assert.Equal([new ComputerChoice("Easy", new AddComputer(T2, "easy")), new ComputerChoice("Medium", new AddComputer(T2, "medium"))], column.Computer.Levels);
    }

    [Fact]
    public void Only_the_creator_only_a_team_no_one_holds_and_only_where_the_server_has_one()
    {
        Assert.Null(Second(Game, creator: false, offer: Offer, me: Ben).Computer);
        Assert.Null(Second(Game).Computer);
        Assert.Null(TeamColumns.Of(Game, Ann, true, computers: Offer)[0].Computer);
        Assert.Null(TeamColumns.Of(Game, Ann, true, computers: Offer)[2].Computer);     // Watching
        Assert.Null(Second(Seated, offer: Offer).Computer);
    }

    [Fact]
    public void A_game_it_cannot_play_disables_the_button_with_the_reason()
    {
        string? Why(GameInfo g) => Second(g, offer: Offer).Computer!.Why;
        Assert.Equal("Needs Grimdark Future 3.6", Why(Game with { GameRules = RuleSets.Gf351Id }));
        Assert.Equal("Needs alternating activation", Why(Game with { SchedulerShape = SchedulerShape.PlayerTurn }));
        Assert.Equal("Needs two teams", Why(Game with { Teams = [.. Game.Teams, new Team(Guid.CreateVersion7(), 3)] }));
        Assert.Equal("Take the other team first", Why(Game with { Participants = [.. Game.Participants.Select(p => p with { TeamId = null })] }));
    }

    [Fact]
    public void Its_row_has_its_army_its_level_and_remove_and_its_team_is_ready()
    {
        var column = Second(Seated, offer: Offer);
        Assert.Equal(ColumnState.Ready, column.State);
        Assert.Null(column.Join);                                                       // the AI holds the team
        var row = Assert.Single(column.Members);
        Assert.Equal(("AI · Medium", "Battle Brothers · Balanced · 1,000 pts", false), (row.Name, row.Army, row.You));
        Assert.Empty(row.Moves);
        Assert.Equal("medium", row.Computer!.Level);
        Assert.Equal([new ComputerChoice("Easy", new SetComputerLevel(Ai, "easy")), new ComputerChoice("Medium", new SetComputerLevel(Ai, "medium"))], row.Computer.Levels);
        Assert.Equal(new RemoveComputer(Ai), row.Computer.Remove);
        Assert.DoesNotContain(TeamColumns.StillToDo(Seated, true), l => l.Missing);
    }

    [Fact]
    public void Where_the_server_has_large_armies_each_level_comes_at_either_size_and_the_row_may_change_it()
    {
        var offer = Offer with { LargePoints = 2000 };
        Assert.Equal([new ComputerChoice("Easy · 1,000 pts", new AddComputer(T2, "easy")), new ComputerChoice("Medium · 1,000 pts", new AddComputer(T2, "medium")),
            new ComputerChoice("Easy · 2,000 pts", new AddComputer(T2, "easy", true)), new ComputerChoice("Medium · 2,000 pts", new AddComputer(T2, "medium", true))], Second(Game, offer: offer).Computer!.Levels);
        var large = Seated with { Participants = [.. Seated.Participants.Select(p => p.Computer is null ? p : p with { ComputerLarge = true })] };
        var row = Assert.Single(Second(large, offer: offer).Members);
        Assert.Equal(("Battle Brothers · Balanced · 2,000 pts", true), (row.Army, row.Computer!.Large));
        Assert.Equal([new ComputerChoice("1,000 pts", new SetComputerSize(Ai, false)), new ComputerChoice("2,000 pts", new SetComputerSize(Ai, true))], row.Computer.Sizes);
        Assert.Empty(Assert.Single(Second(large with { Status = GameStatus.Playing }, offer: offer).Members).Computer!.Sizes);   // it has brought its army
        Assert.Empty(Assert.Single(Second(Seated, offer: Offer).Members).Computer!.Sizes);
    }

    [Fact]
    public void Another_player_sees_its_row_and_nothing_to_press()
    {
        var row = Assert.Single(Second(Seated, creator: false, offer: Offer, me: Ben).Members);
        Assert.Null(row.Computer);
        Assert.Equal("Battle Brothers · Balanced · 1,000 pts", row.Army);
    }

    [Fact]
    public void No_one_is_moved_onto_its_team() =>
        Assert.DoesNotContain(TeamColumns.Moves(Seated, Ann, true, Ben).Concat(TeamColumns.Moves(Seated, Ann, true, Ann)), m => m.TeamId == T2);

    [Fact]
    public void While_deployment_waits_the_creator_may_add_one()
    {
        var game = Game with { Status = GameStatus.Playing };
        IReadOnlyList<TeamWaiting> waiting = [new TeamWaiting(T2, 2, false)];
        var columns = WaitingView.Columns(game, waiting, Ann, isCreator: true, Offer);
        Assert.Equal(new AddComputer(T2, "easy"), columns[1].Computer!.Levels[0].Edit);
        Assert.False(WaitingView.Changed(columns, WaitingView.Columns(game, waiting, Ann, isCreator: true, Offer)));
        Assert.Null(WaitingView.Columns(game, waiting, Ben, isCreator: false, Offer)[1].Computer);
    }
}
