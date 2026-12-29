using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tabletop.Content;
using Tabletop.Content.Tests;
using Tabletop.Engine.Dice;
using Tabletop.GameServer.Computer;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Tests;

/// <summary>AI opponent spec → In the lobby: who seats the computer, where, and what makes it go.</summary>
public class ComputerLobbyTests
{
    sealed class Opponents : IComputerOpponents
    {
        public ComputerOffer Offer(string gameRules) => gameRules == RuleSets.Aof36Id
            ? new(["easy", "medium", "hard"], RuleSets.Aof36Id, "either", [new("Orcs", "Aggressive", 1000), new("Dwarves", "Slow", 1000)]) { LargePoints = 1500 }
            : new(["easy", "medium", "hard"], RuleSets.Gf360Id, "either", [new("Battle Brothers", "Balanced", 1000), new("Orc Marauders", "Aggressive", 1000)]) { LargePoints = 2000 };
        public Army Army(string gameRules, string name, bool large) => ArmyTests.Sample() with { Id = Guid.CreateVersion7(), Name = large ? $"Large {name}" : name, Edition = ArmyEditions.V36, GameSystem = RuleSets.Of(gameRules).GameSystem };
        public IComputerOpponent Seat(string level, ulong seed) => new Silent();
        sealed class Silent : IComputerOpponent
        {
            public void Receive(SocketMessage message) { }
            public bool Owes => false;
            public ComputerAction? Decide(TimeSpan limit, CancellationToken stop) => null;
            public ComputerAction? Fallback() => null;
        }
    }

    readonly InMemorySeeder db = new();
    static EditMessage Edit(Edit e) => new(Guid.CreateVersion7(), e);
    static SetConfiguration Configure(string hash, SchedulerShape shape = SchedulerShape.AlternatingActivation) => new("Friday", hash, shape, Enforcement.Warn, false, new Dictionary<string, string>());

    sealed record Lobby(GameServerFactory Factory, SeededGame Game, TestClient Creator, string V36) : IAsyncDisposable
    {
        public Guid Mine => Game.TeamIds[0];
        public Guid Free => Game.TeamIds[1];
        public async ValueTask DisposeAsync() { await Creator.DisposeAsync(); Factory.Dispose(); }

        public async Task<GameInfo> InfoAsync(Edit edit) { await Creator.SendAsync(Edit(edit)); return (await Creator.ExpectAsync<GameInfoMessage>()).Game; }
        public async Task<(RefusalReason, string)> RefusedAsync(Edit edit) { await Creator.SendAsync(Edit(edit)); var r = await Creator.ExpectAsync<Refused>(); return (r.Reason, r.Detail); }
    }

    /// <summary>The creator on team 1 of a two-team game (3.6 unless told), team 2 empty.</summary>
    async Task<Lobby> LobbyAsync(bool v36 = true, bool opponents = true, bool seated = true)
    {
        var hash = await db.SeedPropertiesAsync(RuleSets.Gf360Id, "Grimdark Future v3.6.1");
        var factory = new GameServerFactory(db)
        {
            ConfigureTestServices = s => { s.AddSingleton<IDiceSource>(new ScriptedDice(6, 1)); s.RemoveAll<IComputerOpponents>(); if (opponents) s.AddSingleton<IComputerOpponents>(new Opponents()); },
        };
        var seeded = await db.SeedGameAsync(GameStatus.Lobby, teams: 2, participantsPerTeam: 0);
        await db.SeedParticipantAsync(seeded.GameId, seeded.CreatorAccountId, seated ? seeded.TeamIds[0] : null);
        var creator = await TestClient.OpenAsync(factory);
        await creator.ConnectAsync(seeded.CreatorAccountId, seeded.GameId);
        var lobby = new Lobby(factory, seeded, creator, hash);
        if (v36) await lobby.InfoAsync(Configure(hash));
        return lobby;
    }

    static string Drawn(Guid seat) => ComputerSeats.ArmyOf(new Opponents().Offer(RuleSets.Gf360Id), seat)!.Name;
    static Participant? Computer(GameInfo game) => game.Participants.SingleOrDefault(p => p.Computer is not null);

    [Fact]
    public async Task The_creator_adds_changes_and_removes_it()
    {
        await using var l = await LobbyAsync();
        var seat = Computer(await l.InfoAsync(new AddComputer(l.Free, "medium")))!;
        Assert.Equal((l.Free, "AI · Medium", "medium", null, true, false), (seat.TeamId, seat.Name, seat.Computer, seat.AccountId, seat.HasArmy, seat.Left));
        var easy = Computer(await l.InfoAsync(new SetComputerLevel(seat.Id, "easy")))!;
        Assert.Equal((seat.Id, "AI · Easy", "easy"), (easy.Id, easy.Name, easy.Computer));
        var hard = Computer(await l.InfoAsync(new SetComputerLevel(seat.Id, "hard")))!;
        Assert.Equal((seat.Id, "AI · Hard", "hard"), (hard.Id, hard.Name, hard.Computer));
        Assert.Null(Computer(await l.InfoAsync(new RemoveComputer(seat.Id))));
    }

    [Fact]
    public async Task The_creator_picks_its_armys_size_and_the_army_is_that_size()
    {
        await using var l = await LobbyAsync();
        var seat = Computer(await l.InfoAsync(new AddComputer(l.Free, "hard", Large: true)))!;
        Assert.True(seat.ComputerLarge);
        Assert.False(Computer(await l.InfoAsync(new SetComputerSize(seat.Id, false)))!.ComputerLarge);
        Assert.True(Computer(await l.InfoAsync(new SetComputerSize(seat.Id, true)))!.ComputerLarge);
        Assert.True(Computer(await l.InfoAsync(new SetComputerLevel(seat.Id, "easy")))!.ComputerLarge);   // a level leaves the size
        await PlayAsync(l);
        var board = (await l.Creator.ExpectAsync<BoardMessage>()).Board;
        Assert.Equal($"Large {Drawn(seat.Id)}", board.Armies.Single(a => a.ParticipantId == seat.Id).Snapshot.Name);
    }

    [Fact]
    public async Task Its_size_stands_when_the_lobby_moves_to_the_other_game()
    {
        await using var l = await LobbyAsync();
        var aof = await db.SeedPropertiesAsync(RuleSets.Aof36Id, "Age of Fantasy v3.6.1");
        await l.InfoAsync(new AddComputer(l.Free, "hard", Large: true));
        await l.Creator.SendAsync(Edit(Configure(aof)));
        var offer = (await l.Creator.ExpectAsync<RulesOptionsMessage>()).Computers!;
        var seat = Computer((await l.Creator.ExpectAsync<GameInfoMessage>()).Game)!;
        Assert.Equal(1500, ComputerSeats.ArmyOf(offer, seat)!.Points);
    }

    [Fact]
    public async Task Once_it_has_brought_its_army_the_size_is_settled()
    {
        await using var l = await LobbyAsync();
        await PlayAsync(l, army: false);
        await l.Creator.ExpectAsync<BoardMessage>();
        var seat = Computer(await l.InfoAsync(new AddComputer(l.Free, "easy", Large: true)))!;
        Assert.StartsWith("Large ", Assert.Single((await l.Creator.ExpectAsync<BoardMessage>()).Board.Armies, a => a.ParticipantId == seat.Id).Snapshot.Name);
        Assert.Equal((RefusalReason.WrongStatus, "the AI has brought its army: remove it and add it again"), await l.RefusedAsync(new SetComputerSize(seat.Id, false)));
    }

    [Fact]
    public async Task A_client_is_told_what_is_offered()
    {
        await using var l = await LobbyAsync();
        await using var second = await TestClient.OpenAsync(l.Factory);
        var offer = (await second.ConnectAsync(l.Game.CreatorAccountId, l.Game.GameId)).Computers!;
        Assert.Equal(RuleSets.Gf360Id, offer.GameRules);
        Assert.Equal([new ComputerArmy("Battle Brothers", "Balanced", 1000), new ComputerArmy("Orc Marauders", "Aggressive", 1000)], offer.Armies);
        Assert.Equal(["easy", "medium", "hard"], offer.Levels);
        Assert.Equal(2000, offer.LargePoints);
    }

    [Fact]
    public async Task Only_the_creator_seats_it()
    {
        await using var l = await LobbyAsync();
        var other = await db.SeedAccountAsync("Ann");
        await db.SeedParticipantAsync(l.Game.GameId, other, null);
        await using var ann = await TestClient.OpenAsync(l.Factory);
        await ann.ConnectAsync(other, l.Game.GameId);
        await ann.SendAsync(Edit(new AddComputer(l.Free, "medium")));
        Assert.Equal(RefusalReason.NotPermitted, (await ann.ExpectAsync<Refused>()).Reason);
    }

    [Fact]
    public async Task It_is_refused_where_it_cannot_play()
    {
        await using var l = await LobbyAsync();
        Assert.Equal((RefusalReason.NotPermitted, "someone holds that team"), await l.RefusedAsync(new AddComputer(l.Mine, "medium")));
        Assert.Equal((RefusalReason.Unknown, "no level brutal"), await l.RefusedAsync(new AddComputer(l.Free, "brutal")));
        var nowhere = Guid.CreateVersion7();
        Assert.Equal((RefusalReason.Unknown, $"no team {nowhere}"), await l.RefusedAsync(new AddComputer(nowhere, "medium")));
        await l.InfoAsync(Configure(l.V36, SchedulerShape.PlayerTurn));
        Assert.Equal((RefusalReason.NotPermitted, "Needs alternating activation"), await l.RefusedAsync(new AddComputer(l.Free, "medium")));
        await l.InfoAsync(Configure(l.V36));
        var three = await l.InfoAsync(new CreateTeam());
        Assert.Equal((RefusalReason.NotPermitted, "Needs two teams"), await l.RefusedAsync(new AddComputer(three.Teams[2].Id, "medium")));
    }

    [Fact]
    public async Task It_plays_no_other_rule_set_and_never_alone()
    {
        await using (var old = await LobbyAsync(v36: false))
            Assert.Equal((RefusalReason.NotPermitted, "Needs either"), await old.RefusedAsync(new AddComputer(old.Free, "medium")));
        await using var alone = await LobbyAsync(seated: false);
        Assert.Equal((RefusalReason.NotPermitted, "Take the other team first"), await alone.RefusedAsync(new AddComputer(alone.Free, "medium")));
    }

    [Fact]
    public async Task Moved_to_another_rule_set_it_plays_it_stays_with_an_army_of_that_game()
    {
        await using var l = await LobbyAsync();
        var aof = await db.SeedPropertiesAsync(RuleSets.Aof36Id, "Age of Fantasy v3.6.1");
        var seat = Computer(await l.InfoAsync(new AddComputer(l.Free, "hard")))!;
        await l.Creator.SendAsync(Edit(Configure(aof)));
        var options = await l.Creator.ExpectAsync<RulesOptionsMessage>();
        Assert.Equal((RuleSets.Aof36Id, "Orcs"), (options.Computers!.GameRules, options.Computers.Armies[0].Name));
        var game = (await l.Creator.ExpectAsync<GameInfoMessage>()).Game;
        Assert.Equal((seat.Id, "hard"), (Computer(game)!.Id, Computer(game)!.Computer));
        Assert.Null(ComputerSeats.Problem(game, options.Computers));
    }

    [Fact]
    public async Task A_server_with_none_registered_seats_none()
    {
        await using var l = await LobbyAsync(opponents: false);
        Assert.Equal((RefusalReason.Unknown, "this server has no computer opponent"), await l.RefusedAsync(new AddComputer(l.Free, "medium")));
    }

    [Fact]
    public async Task A_change_it_cannot_play_under_removes_it()
    {
        await using var l = await LobbyAsync();
        var old = l.Game.PropertiesHash;
        Edit[] changes = [Configure(l.V36, SchedulerShape.PlayerTurn), Configure(old), new CreateTeam()];
        foreach (var change in changes)
        {
            Assert.NotNull(Computer(await l.InfoAsync(new AddComputer(l.Free, "medium"))));
            Assert.Null(Computer(await l.InfoAsync(change)));
            if (change is SetConfiguration) await l.InfoAsync(Configure(l.V36));
        }
    }

    [Fact]
    public async Task No_person_is_put_on_its_team_and_it_is_moved_to_no_other()
    {
        await using var l = await LobbyAsync();
        var seat = Computer(await l.InfoAsync(new AddComputer(l.Free, "medium")))!;
        Assert.Equal((RefusalReason.NotPermitted, "the AI holds that team"), await l.RefusedAsync(new PickTeam(l.Free)));
        Assert.Equal((RefusalReason.NotPermitted, "the AI keeps its team"), await l.RefusedAsync(new PickTeam(null, seat.Id)));
        var person = db.GameRows.ParticipantsOf(l.Game.GameId).Single(p => p.Computer is null).Id;
        Assert.Equal((RefusalReason.Unknown, "no computer seat " + person), await l.RefusedAsync(new RemoveComputer(person)));
    }

    [Fact]
    public async Task Ending_setup_brings_its_army_and_starts_the_roll_off()
    {
        await using var l = await LobbyAsync();
        var seat = Computer(await l.InfoAsync(new AddComputer(l.Free, "medium")))!;
        await PlayAsync(l);
        var board = (await l.Creator.ExpectAsync<BoardMessage>()).Board;
        Assert.Equal(Drawn(seat.Id), board.Armies.Single(a => a.ParticipantId == seat.Id).Snapshot.Name);
        Assert.Empty((await l.Creator.ExpectAsync<EventsMessage>()).Events);
        Assert.NotEmpty((await l.Creator.ExpectAsync<EventsMessage>()).Events);
        Assert.Equal((RefusalReason.WrongStatus, "the game is Playing"), await l.RefusedAsync(new RemoveComputer(seat.Id)));
        Assert.Equal((RefusalReason.WrongStatus, "the game is Playing"), await l.RefusedAsync(new SetComputerLevel(seat.Id, "easy")));
    }

    [Fact]
    public async Task Seated_while_deployment_waits_it_starts_the_roll_off()
    {
        await using var l = await LobbyAsync();
        await PlayAsync(l);
        await l.Creator.ExpectAsync<BoardMessage>();
        Assert.Empty((await l.Creator.ExpectAsync<EventsMessage>()).Events);
        var seat = Computer(await l.InfoAsync(new AddComputer(l.Free, "easy")))!;
        Assert.Contains((await l.Creator.ExpectAsync<BoardMessage>()).Board.Armies, a => a.ParticipantId == seat.Id);
        Assert.Empty((await l.Creator.ExpectAsync<EventsMessage>()).Events);
        Assert.NotEmpty((await l.Creator.ExpectAsync<EventsMessage>()).Events);
    }

    [Fact]
    public async Task While_deployment_waits_for_my_army_it_can_still_change_and_go()
    {
        await using var l = await LobbyAsync();
        await PlayAsync(l, army: false);
        await l.Creator.ExpectAsync<BoardMessage>();
        var seat = Computer(await l.InfoAsync(new AddComputer(l.Free, "easy")))!;
        var brought = Assert.Single((await l.Creator.ExpectAsync<BoardMessage>()).Board.Armies, a => a.ParticipantId == seat.Id).Snapshot.Name;
        var hard = Computer(await l.InfoAsync(new SetComputerLevel(seat.Id, "hard")))!;
        Assert.Equal(("hard", brought), (hard.Computer, Drawn(hard.Id)));
        Assert.Null(Computer(await l.InfoAsync(new RemoveComputer(seat.Id))));
        Assert.Empty((await l.Creator.ExpectAsync<BoardMessage>()).Board.Armies);
        Assert.Equal(0, db.EventCount(l.Game.GameId));
    }

    [Fact]
    public async Task A_persons_reason_is_dropped()
    {
        await using var l = await LobbyAsync();
        await l.InfoAsync(new AddComputer(l.Free, "medium"));
        await PlayAsync(l);
        Ask? open = null;
        while (open is null) open = (await l.Creator.ExpectAsync<EventsMessage>()).Events.Select(e => e.Payload).OfType<AskOpened>().LastOrDefault()?.Ask;
        Assert.Contains(l.Mine, open.Teams);
        var answer = open.Legal is PieceSelection p ? new SelectedPieces([p.Eligible[0]]) : (AskAnswer)new Chosen(((Options)open.Legal).Choices[0].Id);
        await l.Creator.SendAsync(new CommandMessage(Guid.CreateVersion7(), new AnswerAsk(open.Id, answer, l.Mine) { Reason = "Read me" }));
        AskAnswered? given = null;
        while (given is null) given = (await l.Creator.ExpectAsync<EventsMessage>()).Events.Select(e => e.Payload).OfType<AskAnswered>().LastOrDefault();
        Assert.Null(given.Reason);
    }

    /// <summary>An army for the creator (unless told not to), setup started and ended; the next frame is the board play opens on.</summary>
    async Task PlayAsync(Lobby l, bool army = true)
    {
        if (army) await l.InfoAsync(new PickArmy((await db.SeedArmyAsync(l.Game.CreatorAccountId, ArmyTests.Sample() with { Id = Guid.CreateVersion7(), Edition = ArmyEditions.V36 })).Id));
        await l.Creator.SendAsync(Edit(new StartSetup())); await l.Creator.ExpectAsync<BoardMessage>();
        Assert.Equal(GameStatus.Playing, (await l.InfoAsync(new EndSetup())).Status);
    }
}
