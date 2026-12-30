using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tabletop.Ai;
using Tabletop.Content;
using Tabletop.GameServer.Computer;
using Tabletop.GameServer.Configuration;
using Tabletop.GameServer.Session;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Tests;

/// <summary>The shipped AI in live games over the socket, against a person whose hands are the AI's own fallback answers.</summary>
public class ComputerSeatTests
{
    static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);
    readonly InMemorySeeder db = new();

    /// <summary>The shipped opponents, each seat's player watched and, when asked, held before it decides.</summary>
    sealed class Watched(Func<int, string?>? reasons = null) : IComputerOpponents
    {
        readonly ShippedComputers _shipped = new();
        public System.Collections.Concurrent.ConcurrentQueue<SocketMessage> Received { get; } = new();
        public ManualResetEventSlim Gate { get; } = new(true);
        /// <summary>Holds it for good once it has picked a unit to deploy, before it places it.</summary>
        public bool StopsAtPlacing { get; init; }
        public TaskCompletionSource Placing { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile bool Held;
        public int Seats, Decisions, Fallbacks;
        public ComputerOffer Offer(string gameRules) => _shipped.Offer(gameRules);
        public Army Army(string gameRules, string name, bool large) => _shipped.Army(gameRules, name, large);
        public IComputerOpponent Seat(string level, ulong seed) { Seats++; return new Player(this, _shipped.Seat(level, seed)); }

        sealed class Player(Watched w, IComputerOpponent inner) : IComputerOpponent
        {
            ComputerAction? _last;
            public void Receive(SocketMessage m) { w.Received.Enqueue(m); inner.Receive(m); }
            public bool Owes => inner.Owes;
            public ComputerAction? Decide(TimeSpan limit, CancellationToken stop)
            {
                var n = Interlocked.Increment(ref w.Decisions);
                if (w.StopsAtPlacing && _last?.Command is AnswerAsk { Answer: SelectedPieces }) { w.Placing.TrySetResult(); stop.WaitHandle.WaitOne(); return null; }
                if (!w.Gate.IsSet) { w.Held = true; try { w.Gate.Wait(stop); } finally { w.Held = false; } }
                var action = _last = inner.Decide(limit, stop);
                return action is null || w.Reasons is null ? action : action with { Reason = w.Reasons(n) };
            }
            public ComputerAction? Fallback() { Interlocked.Increment(ref w.Fallbacks); return inner.Fallback(); }
        }
        Func<int, string?>? Reasons { get; } = reasons;
    }

    GameServerFactory Factory(Watched opponents) => new(db)
    {
        ConfigureTestServices = s =>
        {
            s.RemoveAll<IComputerOpponents>(); s.AddSingleton<IComputerOpponents>(opponents);
            var options = (GameServerOptions)s.Last(d => d.ServiceType == typeof(GameServerOptions)).ImplementationInstance!;
            s.AddSingleton(new GameServerOptions
            {
                DbConnection = "", StytchProjectId = options.StytchProjectId, StytchJwksUrl = options.StytchJwksUrl, PresenceRelayHz = 50, AcceptsSetDice = true,
                ActionRate = GameServerOptions.MachineSpeed, Computer = new ComputerPace(TimeSpan.FromSeconds(10), TimeSpan.Zero),
            });
        },
    };

    /// <summary>A person at a socket. Hands is a player that is only ever asked for its fallback.</summary>
    sealed class Person(TestClient client, Guid account, Guid game) : IAsyncDisposable
    {
        readonly ComputerPlayer _hands = new(ComputerLevel.Medium, 1);
        public TestClient Client => client;
        Task<SocketMessage>? _reading;
        /// <summary>Where the log ended when I last played.</summary>
        public long PlayedAt { get; private set; }
        /// <summary>I owe something and have read everything.</summary>
        public bool MayPlay => _hands.Owes && Log.Count > 0 && Rest >= Log[^1].Seq;
        public List<GameEvent> Log { get; } = [];
        public long Rest { get; private set; }
        public GameInfo Info { get; private set; } = null!;
        public bool Over => Log.Any(e => e.Payload is GameEnded);

        public async Task ConnectAsync()
        {
            await client.SendAsync(new Connect(TestKeys.Mint(account), game, ProtocolVersion.Current));
            while (Log.Count == 0 || Rest < Log[^1].Seq) await ReadAsync();
        }

        public async Task ReadAsync()
        {
            if (!await TryReadAsync(Soon)) throw new TimeoutException($"nothing came after event {Rest}");
        }
        /// <summary>The next message, if one comes in time. A socket's own read cannot be given up on without closing it, so one read stands over calls.</summary>
        public async Task<bool> TryReadAsync(TimeSpan within)
        {
            _reading ??= client.ReceiveAsync(TimeSpan.FromMinutes(5));
            if (await Task.WhenAny(_reading, Task.Delay(within)) != _reading) return false;
            var m = await _reading;
            _reading = null;
            _hands.Receive(m);
            if (m is EventsMessage e) Log.AddRange(e.Events);
            if (m is GameInfoMessage g) Info = g.Game;
            if (m is Welcome w) Info = w.Game;
            if (m is AtRest r) Rest = r.Seq;
            if (m is Refused refused) throw new InvalidOperationException($"refused: {refused.Reason} {refused.Detail}");
            return true;
        }
        public async Task EditAsync(Edit edit) => await client.SendAsync(new EditMessage(Guid.CreateVersion7(), edit));

        /// <summary>One answer or placement of mine, sent.</summary>
        public async Task PlayAsync()
        {
            PlayedAt = Rest;
            await client.SendAsync(new CommandMessage(Guid.CreateVersion7(), (_hands.Fallback() ?? throw new InvalidOperationException("no answer")).Command));
            while (Rest <= PlayedAt) await ReadAsync();
        }
        /// <summary>Reads, and plays what I owe, until the condition holds.</summary>
        public async Task PlayUntilAsync(Func<Person, bool> done)
        {
            while (!done(this)) if (MayPlay) await PlayAsync(); else await ReadAsync();
        }
        public ValueTask DisposeAsync() => client.DisposeAsync();
    }

    /// <summary>A 3.6 game with the AI on team 2 and the same army on the person's, setup ended, on a bare table.</summary>
    async Task<(Person Person, SeededGame Game, Guid Ai)> StartAsync(GameServerFactory factory, string level = "medium")
    {
        db.Properties.Add(TestProperties.Core36);
        var hash = TestProperties.Core36.ContentHash;
        var seeded = await db.SeedGameAsync(GameStatus.Lobby, teams: 2, participantsPerTeam: 0);
        await db.SeedParticipantAsync(seeded.GameId, seeded.CreatorAccountId, seeded.TeamIds[0]);
        var army = await db.SeedArmyAsync(seeded.CreatorAccountId, new ShippedComputers().Army(RuleSets.Gf360Id, "Battle Brothers", false));
        var person = new Person(await TestClient.OpenAsync(factory), seeded.CreatorAccountId, seeded.GameId);
        await person.Client.SendAsync(new Connect(TestKeys.Mint(seeded.CreatorAccountId), seeded.GameId, ProtocolVersion.Current));
        await person.EditAsync(new SetConfiguration("Friday", hash, SchedulerShape.AlternatingActivation, Enforcement.Strict, false, new Dictionary<string, string>()));
        await person.EditAsync(new AddComputer(seeded.TeamIds[1], level));
        await person.EditAsync(new PickArmy(army.Id));
        await person.EditAsync(new StartSetup());
        await person.EditAsync(new EndSetup());
        while (person.Info is not { Status: GameStatus.Playing }) await person.ReadAsync();
        return (person, seeded, person.Info.Participants.Single(p => p.Computer is not null).Id);
    }

    [Fact]
    public async Task It_plays_a_whole_game()
    {
        var watched = new Watched();
        using var factory = Factory(watched);
        var (person, game, ai) = await StartAsync(factory);
        await using var _ = person;
        await person.PlayUntilAsync(p => p.Over);

        Assert.Equal((1, 0), (watched.Seats, watched.Fallbacks));
        var answers = person.Log.Where(e => e.Actor == ai).Select(e => e.Payload).OfType<AskAnswered>().ToList();
        Assert.NotEmpty(answers.Where(a => a.Reason is not null));
        Assert.All(answers, a => Assert.False(a.OutsideLegalSet));
        Assert.All(person.Log.Where(e => e.Actor != ai).Select(e => e.Payload).OfType<AskAnswered>(), a => Assert.Null(a.Reason));
        // It is one client among the others: its own team's, and with no seed.
        var session = Registry(factory).Live.Single();
        Assert.Equal([game.TeamIds[1]], session.TeamsOf(session.Clients.Single(c => c.ParticipantId == ai)));
        Assert.All(watched.Received, m => Assert.Equal(0, m switch { Welcome w => w.Game.RngSeed, GameInfoMessage g => g.Game.RngSeed, _ => 0 }));
    }

    [Fact]
    public async Task An_undo_while_it_thinks_takes_its_question_away_and_the_game_goes_on()
    {
        var watched = new Watched();
        using var factory = Factory(watched);
        var (person, _, ai) = await StartAsync(factory);
        await using var _ = person;
        await person.PlayUntilAsync(p => p.Log.Count(e => e.Actor == ai && e.Payload is ModelsMoved) >= 2);
        await HeldAsync(person, watched);
        await person.Client.SendAsync(new CommandMessage(Guid.CreateVersion7(), new Undo(person.PlayedAt)));
        while (!person.Log.Any(e => e.Payload is Undone)) await person.ReadAsync();
        watched.Gate.Set();
        await person.PlayUntilAsync(p => p.Log.Any(e => e.Payload is RoundStarted { Round: >= 1 }));
        var undone = person.Log.FindIndex(e => e.Payload is Undone);
        Assert.NotEqual(ai, person.Log[undone + 1].Actor);     // nothing it had thought of was played into the new position
        Assert.Equal(0, watched.Fallbacks);
    }

    [Fact]
    public async Task A_server_restarted_between_its_pick_and_its_placing_goes_on()
    {
        var stopping = new Watched { StopsAtPlacing = true };
        SeededGame game; Guid ai;
        using (var first = Factory(stopping))
        {
            (var person, game, ai) = await StartAsync(first);
            var playing = person.PlayUntilAsync(p => p.Over);
            await stopping.Placing.Task.WaitAsync(Soon);
            await Registry(first).DrainAllAsync("server shutting down");
            await Assert.ThrowsAnyAsync<Exception>(() => playing);
            await person.DisposeAsync();
        }
        var stood = db.EventCount(game.GameId);
        using var second = Factory(new Watched());
        await using var back = new Person(await TestClient.OpenAsync(second), game.CreatorAccountId, game.GameId);
        await back.ConnectAsync();
        await back.PlayUntilAsync(p => p.Log.Any(e => e.Payload is RoundStarted { Round: >= 1 }));
        Assert.Equal(ai, back.Log.First(e => e.Seq > stood && e.Payload is ModelsMoved).Actor);
    }

    [Fact]
    public async Task A_person_gone_on_its_turn_leaves_it_to_finish_and_the_game_then_leaves_memory()
    {
        var watched = new Watched();
        using var factory = Factory(watched);
        var (person, game, ai) = await StartAsync(factory);
        await HeldAsync(person, watched);
        await person.DisposeAsync();
        await Task.Delay(300);
        Assert.Single(Registry(factory).Live);
        var stood = db.EventCount(game.GameId);
        watched.Gate.Set();
        await UntilAsync(() => Registry(factory).Live.Count == 0, "the game stayed in memory");
        Assert.True(db.EventCount(game.GameId) > stood);
        await using var back = new Person(await TestClient.OpenAsync(factory), game.CreatorAccountId, game.GameId);
        await back.ConnectAsync();
        await back.PlayUntilAsync(p => p.Log.Any(e => e.Payload is RoundStarted { Round: >= 1 }));
        Assert.Contains(back.Log, e => e.Actor == ai);
    }

    [Fact]
    public async Task A_game_its_last_person_left_waits_for_no_computer()
    {
        var watched = new Watched();
        using var factory = Factory(watched);
        var (person, game, _) = await StartAsync(factory);
        await HeldAsync(person, watched);
        await db.MarkLeftAsync(game.GameId, game.CreatorAccountId);      // as management's leave writes them
        await db.Rows.EndGameAsync(game.GameId, CancellationToken.None);
        await person.DisposeAsync();
        await UntilAsync(() => Registry(factory).Live.Count == 0, "the game stayed in memory");
        var stood = db.EventCount(game.GameId);
        watched.Gate.Set();
        await Task.Delay(300);
        Assert.Equal(stood, db.EventCount(game.GameId));
    }

    [Fact]
    public async Task A_long_reason_is_cut()
    {
        var watched = new Watched(_ => new string('x', 500));
        using var factory = Factory(watched);
        var (person, _, ai) = await StartAsync(factory);
        await using var _ = person;
        AskAnswered? Its(Person p) => p.Log.Where(e => e.Actor == ai).Select(e => e.Payload).OfType<AskAnswered>().FirstOrDefault();
        await person.PlayUntilAsync(p => Its(p) is not null);
        Assert.Equal(new string('x', 160), Its(person)!.Reason);
    }

    /// <summary>Plays into the deployment until the AI is held thinking.</summary>
    static async Task HeldAsync(Person person, Watched watched)
    {
        await person.PlayUntilAsync(p => p.MayPlay);
        watched.Gate.Reset();
        while (!watched.Held) if (person.MayPlay) await person.PlayAsync(); else await person.TryReadAsync(TimeSpan.FromMilliseconds(50));
    }

    static SessionRegistry Registry(GameServerFactory f) => f.Services.GetRequiredService<SessionRegistry>();
    static async Task UntilAsync(Func<bool> done, string what)
    {
        var until = DateTime.UtcNow + Soon;
        while (!done()) { Assert.True(DateTime.UtcNow < until, what); await Task.Delay(10); }
    }
}
