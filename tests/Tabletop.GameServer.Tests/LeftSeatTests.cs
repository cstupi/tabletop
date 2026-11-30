using System.Net.WebSockets;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// Management's leave from play marks the account's seats in play left without telling the game server. A socket the account keeps open
/// acts for no left seat once the session has read the rows again (a socket closing, a connect); the seat stays listed for the others.
/// </summary>
public class LeftSeatTests
{
    readonly InMemorySeeder db = new();
    static CommandMessage Score(Guid team) => new(Guid.CreateVersion7(), new SetScore(team, 1));

    async Task<SeededGame> PlayingAsync()
    {
        var seeded = await db.SeedGameAsync(GameStatus.Playing, teams: 2);
        db.SeedArmiesInPlay(seeded);
        await db.SeedTableStateAsync(seeded.GameId);
        await db.Log.AppendAsync(seeded.GameId, [new GameEvent(1, null, new PhaseStarted("deployment"), null)], CancellationToken.None);
        return seeded;
    }

    static async Task<TestClient> JoinAsync(GameServerFactory f, Guid account, Guid game)
    {
        var client = await TestClient.OpenAsync(f);
        await client.ConnectAsync(account, game);
        await client.ExpectAsync<AtRest>();
        return client;
    }

    [Fact]
    public async Task A_seat_that_left_play_acts_for_nobody_from_a_socket_still_open_and_stays_listed()
    {
        using var f = GameServerFactory.WithoutScheduler(db);
        var g = await PlayingAsync();
        var leaver = g.Participants[1];
        await using var creator = await JoinAsync(f, g.CreatorAccountId, g.GameId);
        var leaving = await JoinAsync(f, leaver.AccountId, g.GameId);
        await using var second = await JoinAsync(f, leaver.AccountId, g.GameId);

        db.GameRows.LeavePlay(g.GameId, leaver.AccountId);     // the client's Leave: POST /leave, then its socket closes
        await leaving.DisposeAsync();

        var seat = (await creator.ExpectAsync<GameInfoMessage>()).Game.Participants.Single(p => p.Id == leaver.ParticipantId);
        Assert.Equal(("Player 2.0", leaver.TeamId, true), (seat.Name, seat.TeamId, seat.Left));
        Assert.NotNull(seat.ArmyName);

        var command = Score(g.TeamIds[1]);
        await second.SendAsync(command);
        var refused = await second.ExpectAsync<Refused>();
        Assert.Equal((command.CommandId, RefusalReason.Watcher), (refused.MessageId, refused.Reason));
    }

    [Fact]
    public async Task A_reauth_from_a_seat_that_left_play_closes_the_socket()
    {
        using var f = GameServerFactory.WithoutScheduler(db);
        var g = await PlayingAsync();
        await using var client = await JoinAsync(f, g.Participants[1].AccountId, g.GameId);
        db.GameRows.LeavePlay(g.GameId, g.Participants[1].AccountId);
        var id = Guid.NewGuid();
        await client.SendAsync(new Reauth(id, TestKeys.Mint(g.Participants[1].AccountId)));
        Assert.Equal((id, RefusalReason.NotPermitted), (await client.ExpectAsync<Refused>()) is var r ? (r.MessageId, r.Reason) : default);
        Assert.Equal(WebSocketCloseStatus.PolicyViolation, await client.WaitClosedAsync());
    }

    [Fact]
    public async Task One_left_seat_of_a_self_play_account_leaves_its_other_seat_acting()
    {
        using var f = GameServerFactory.WithoutScheduler(db);
        var g = await PlayingAsync();
        var first = g.Participants[0];
        db.GameRows.RemoveParticipant(g.GameId, g.Participants[1].AccountId);
        var other = await db.SeedParticipantAsync(g.GameId, g.CreatorAccountId, g.TeamIds[1]);
        db.GameRows.SetSnapshot(other.ParticipantId, Tabletop.Content.ArmySnapshot.Of(Tabletop.Content.Tests.ArmyTests.Sample(), Guid.CreateVersion7()));
        await using var solo = await JoinAsync(f, g.CreatorAccountId, g.GameId);
        var spectator = await JoinAsync(f, (await db.SeedParticipantAsync(g.GameId, await db.SeedAccountAsync("Spectator"), null)).AccountId, g.GameId);
        await solo.ExpectAsync<GameInfoMessage>();                                   // the spectator's connect read the rows

        db.GameRows.MarkSeatLeft(first.ParticipantId);
        await spectator.DisposeAsync();                                              // a socket closing reads the rows again
        Assert.True((await solo.ExpectAsync<GameInfoMessage>()).Game.Participants.Single(p => p.Id == first.ParticipantId).Left);

        await solo.SendAsync(Score(g.TeamIds[1]));
        Assert.IsType<EventsMessage>(await solo.ReceiveAsync());           // applied, not refused
    }

    [Fact]
    public async Task An_account_that_rejoins_acts_again()
    {
        using var f = GameServerFactory.WithoutScheduler(db);
        var g = await PlayingAsync();
        var leaver = g.Participants[1];
        await using var creator = await JoinAsync(f, g.CreatorAccountId, g.GameId);
        db.GameRows.LeavePlay(g.GameId, leaver.AccountId);
        await (await JoinAsync(f, g.CreatorAccountId, g.GameId)).DisposeAsync();     // the session reads the leave
        Assert.True((await creator.ExpectAsync<GameInfoMessage>()).Game.Participants.Single(p => p.Id == leaver.ParticipantId).Left);

        db.GameRows.Rejoin(g.GameId, leaver.AccountId);
        await using var back = await TestClient.OpenAsync(f);
        var welcome = await back.ConnectAsync(leaver.AccountId, g.GameId);
        Assert.False(welcome.Game.Participants.Single(p => p.Id == leaver.ParticipantId).Left);
        await back.ExpectAsync<AtRest>();
        await back.SendAsync(Score(g.TeamIds[1]));
        Assert.IsType<EventsMessage>(await back.ReceiveAsync());           // applied, not refused
    }

    [Fact]
    public async Task A_setup_edit_from_a_player_who_left_is_refused()
    {
        using var f = new GameServerFactory(db);
        var g = await db.SeedGameAsync(GameStatus.Lobby, teams: 2);
        await using var creator = await JoinAsync(f, g.CreatorAccountId, g.GameId);
        await using var leaver = await JoinAsync(f, g.Participants[1].AccountId, g.GameId);
        await creator.SendAsync(new EditMessage(Guid.CreateVersion7(), new StartSetup()));
        await leaver.ExpectAsync<BoardMessage>();

        db.GameRows.RemoveParticipant(g.GameId, g.Participants[1].AccountId);
        await (await JoinAsync(f, g.CreatorAccountId, g.GameId)).DisposeAsync();     // the session reads the leave
        var edit = new EditMessage(Guid.CreateVersion7(), new SetTexture(Tabletop.Content.VisualRef.OfBuiltin("grass")));
        await leaver.SendAsync(edit);
        var refused = await leaver.ExpectAsync<Refused>();
        Assert.Equal((edit.EditId, RefusalReason.NotPermitted), (refused.MessageId, refused.Reason));
    }
}
