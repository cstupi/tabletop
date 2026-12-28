using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Tabletop.GameServer.Computer;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;

namespace Tabletop.GameServer.Tests;

/// <summary>One computer seat's loop (AI opponent spec → Time, The other questions) against a table and an opponent of the test's own.</summary>
public class ComputerClientTests
{
    static readonly TimeSpan Soon = TimeSpan.FromSeconds(5);
    static readonly ComputerAction First = new(new AnswerAsk(Guid.NewGuid(), new Confirmed()), "why"), Second = new(new AnswerAsk(Guid.NewGuid(), new Passed()), null);
    static EventsMessage Events(long seq) => new([new GameEvent(seq, null, new RoundStarted(1, [], []), null)]);

    /// <summary>A batch as a game sends it: its events, then that nothing more is coming.</summary>
    static async Task AskedAsync(ComputerClient client, long seq) { await client.SendAsync(Events(seq)); await client.SendAsync(new AtRest(seq)); }

    /// <summary>It owes once an event has come, until its table takes something.</summary>
    sealed class Opponent : IComputerOpponent
    {
        public ConcurrentQueue<SocketMessage> Received { get; } = new();
        public Func<TimeSpan, CancellationToken, ComputerAction?> Thinks { get; init; } = (_, _) => First;
        public Func<ComputerAction?> FallsBack { get; init; } = () => Second;
        public volatile bool Owing;
        public int Decisions;
        public bool Owes => Owing;
        public void Receive(SocketMessage m) { Received.Enqueue(m); if (m is EventsMessage { Events.Count: > 0 }) Owing = true; }
        public ComputerAction? Decide(TimeSpan limit, CancellationToken stop) { Interlocked.Increment(ref Decisions); return Thinks(limit, stop); }
        public ComputerAction? Fallback() => FallsBack();
    }

    sealed class Table(Opponent opponent) : IComputerTable
    {
        public Func<ComputerAction, ComputerPlay> Judges { get; init; } = _ => ComputerPlay.Taken;
        public ConcurrentQueue<(ComputerAction Action, long Seq)> Played { get; } = new();
        public int Least, RestedTimes;
        public TaskCompletionSource Rest { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<ComputerPlay> PlayAsync(ComputerClient from, ComputerAction action, long seq)
        {
            Played.Enqueue((action, seq));
            var play = Judges(action);
            if (play == ComputerPlay.Taken) opponent.Owing = false;
            return Task.FromResult(play);
        }
        public Task<ComputerPlay> PlayLeastAsync(ComputerClient from, long seq) { Interlocked.Increment(ref Least); return Task.FromResult(ComputerPlay.Refused); }
        public void Rested(ComputerClient from) { Interlocked.Increment(ref RestedTimes); Rest.TrySetResult(); }
    }

    sealed class Errors : ILogger
    {
        public ConcurrentQueue<string> Lines { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> format) { if (level == LogLevel.Error) Lines.Enqueue(format(state, e)); }
    }

    static ComputerClient Client(IComputerOpponent opponent, Table table, Errors? log = null, ThinkingSlots? slots = null, double limit = 5, double pause = 0) =>
        new(Guid.CreateVersion7(), opponent, table, slots ?? new ThinkingSlots(1), new ComputerPace(TimeSpan.FromSeconds(limit), TimeSpan.FromSeconds(pause)), log ?? new Errors());

    [Fact]
    public async Task It_answers_what_it_owes_and_rests()
    {
        var opponent = new Opponent(); var table = new Table(opponent);
        await using var client = Client(opponent, table);
        await AskedAsync(client, 7);
        await table.Rest.Task.WaitAsync(Soon);
        Assert.Equal([(First, 7L)], table.Played);
        Assert.False(client.Busy);
    }

    [Fact]
    public async Task It_thinks_once_the_position_is_whole()
    {
        ModelFacts facts = new(new Dictionary<Guid, int>()); var known = false;
        Opponent? opponent = null;
        opponent = new Opponent { Thinks = (_, _) => { known = opponent!.Received.Contains(facts); return First; } }; var table = new Table(opponent);
        await using var client = Client(opponent, table);
        await client.SendAsync(Events(7));
        await Task.Delay(200);
        Assert.Equal(0, opponent.Decisions);        // the facts of this position are still to come
        await client.SendAsync(facts);
        await client.SendAsync(new AtRest(7));
        while (table.Played.IsEmpty) await Task.Delay(10).WaitAsync(Soon);
        Assert.True(known);
        Assert.Equal((1, 7L), (opponent.Decisions, table.Played.Single().Seq));
    }

    [Fact]
    public async Task It_is_busy_from_the_message_that_asks_it_to_its_answer()
    {
        var hold = new ManualResetEventSlim();
        var opponent = new Opponent { Thinks = (_, _) => { hold.Wait(Soon); return First; } }; var table = new Table(opponent);
        await using var client = Client(opponent, table);
        await AskedAsync(client, 1);
        Assert.True(client.Busy);
        hold.Set();
        await table.Rest.Task.WaitAsync(Soon);
        Assert.False(client.Busy);
    }

    [Fact]
    public async Task A_new_event_stops_its_thinking_and_it_thinks_again()
    {
        var thinking = new SemaphoreSlim(0);
        var thoughts = 0;
        var opponent = new Opponent { Thinks = (_, stop) =>
        {
            if (Interlocked.Increment(ref thoughts) > 1) return Second;
            thinking.Release();
            stop.WaitHandle.WaitOne(Soon);
            return First;
        } };
        var table = new Table(opponent);
        await using var client = Client(opponent, table);
        await AskedAsync(client, 1);
        Assert.True(await thinking.WaitAsync(Soon));
        await AskedAsync(client, 2);
        await table.Rest.Task.WaitAsync(Soon);
        Assert.Equal([(Second, 2L)], table.Played);
        Assert.Equal(2, opponent.Decisions);
    }

    [Fact]
    public async Task Thinking_it_was_told_to_stop_is_over_before_it_thinks_again()
    {
        var started = new SemaphoreSlim(0); int now = 0, most = 0;
        var opponent = new Opponent { Thinks = (_, stop) =>
        {
            most = Math.Max(most, Interlocked.Increment(ref now));
            started.Release();
            if (stop.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(300))) Thread.Sleep(150);
            Interlocked.Decrement(ref now);
            return First;
        } };
        var table = new Table(opponent);
        await using var client = Client(opponent, table, slots: new ThinkingSlots(4));
        await AskedAsync(client, 1);
        Assert.True(await started.WaitAsync(Soon));
        await AskedAsync(client, 2);
        await table.Rest.Task.WaitAsync(Soon);
        Assert.Equal((2, 1), (opponent.Decisions, most));
    }

    [Fact]
    public async Task Thinking_given_up_on_is_told_to_stop()
    {
        var told = new TaskCompletionSource<bool>();
        var opponent = new Opponent { Thinks = (_, stop) => { told.TrySetResult(stop.WaitHandle.WaitOne(TimeSpan.FromSeconds(3))); return First; } };
        var table = new Table(opponent);
        await using var client = Client(opponent, table, limit: 0.3);
        await AskedAsync(client, 1);
        Assert.True(await told.Task.WaitAsync(Soon));
    }

    [Fact]
    public async Task The_games_mailbox_never_runs_its_loop()
    {
        var started = new SemaphoreSlim(0); var sender = -1; var readOnSender = false;
        var opponent = new Opponent { Thinks = (_, stop) => { started.Release(); stop.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(300)); return First; } };
        var table = new Table(opponent);
        await using var client = Client(new Watching(opponent, () => { if (Environment.CurrentManagedThreadId == Volatile.Read(ref sender)) readOnSender = true; }), table);
        await AskedAsync(client, 1);
        Assert.True(await started.WaitAsync(Soon));
        var mailbox = new Thread(() => { Volatile.Write(ref sender, Environment.CurrentManagedThreadId); AskedAsync(client, 2).Wait(); });
        mailbox.Start(); mailbox.Join();
        await table.Rest.Task.WaitAsync(Soon);
        Assert.False(readOnSender);
    }

    sealed class Watching(Opponent inner, Action onReceive) : IComputerOpponent
    {
        public void Receive(SocketMessage m) { onReceive(); inner.Receive(m); }
        public bool Owes => inner.Owes;
        public ComputerAction? Decide(TimeSpan limit, CancellationToken stop) => inner.Decide(limit, stop);
        public ComputerAction? Fallback() => inner.Fallback();
    }

    [Fact]
    public async Task An_answer_the_game_has_moved_past_is_thought_of_again()
    {
        var plays = 0;
        var opponent = new Opponent(); ComputerClient? client = null;
        var table = new Table(opponent) { Judges = _ => { if (++plays > 1) return ComputerPlay.Taken; AskedAsync(client!, 3).Wait(); return ComputerPlay.Stale; } };
        client = Client(opponent, table);
        await using var _ = client;
        await AskedAsync(client, 1);
        await table.Rest.Task.WaitAsync(Soon);
        Assert.Equal([1L, 3L], table.Played.Select(p => p.Seq));
        Assert.Equal(First, table.Played.Last().Action);
    }

    [Fact]
    public async Task A_refused_answer_is_replaced_once_and_then_by_the_least()
    {
        var log = new Errors();
        var opponent = new Opponent(); var table = new Table(opponent) { Judges = _ => ComputerPlay.Refused };
        await using var client = Client(opponent, table, log);
        await AskedAsync(client, 1);
        await table.Rest.Task.WaitAsync(Soon);
        Assert.Equal([First, Second], table.Played.Select(p => p.Action));
        Assert.Equal(1, table.Least);
        Assert.False(client.Busy);          // nothing it could send was taken: it does not hold the game in memory
        Assert.NotEmpty(log.Lines);
        Assert.Equal(1, opponent.Decisions);
    }

    [Fact]
    public async Task An_exception_gives_the_fallback_and_an_error_in_the_log()
    {
        var log = new Errors();
        var opponent = new Opponent { Thinks = (_, _) => throw new InvalidOperationException("lost my head") }; var table = new Table(opponent);
        await using var client = Client(opponent, table, log);
        await AskedAsync(client, 1);
        await table.Rest.Task.WaitAsync(Soon);
        Assert.Equal([Second], table.Played.Select(p => p.Action));
        Assert.Contains("lost my head", Assert.Single(log.Lines));
    }

    [Fact]
    public async Task Thinking_past_the_limit_gives_the_fallback()
    {
        var log = new Errors(); var release = new ManualResetEventSlim();
        var opponent = new Opponent { Thinks = (_, _) => { release.Wait(Soon); return First; } }; var table = new Table(opponent);
        await using var client = Client(opponent, table, log, limit: 0.3);
        await AskedAsync(client, 1);
        await table.Rest.Task.WaitAsync(TimeSpan.FromSeconds(2));
        release.Set();
        Assert.Equal([Second], table.Played.Select(p => p.Action));
        Assert.Single(log.Lines);
    }

    [Fact]
    public async Task A_message_it_cannot_follow_is_logged_and_the_next_answer_still_comes()
    {
        var log = new Errors();
        var opponent = new Opponent(); var table = new Table(opponent);
        await using var client = Client(new Throwing(opponent), table, log);
        await client.SendAsync(new GameInfoMessage(Samples.Game));
        await AskedAsync(client, 1);
        await table.Rest.Task.WaitAsync(Soon);
        Assert.NotEmpty(log.Lines);
        Assert.Equal(First, table.Played.Single().Action);
    }

    sealed class Throwing(Opponent inner) : IComputerOpponent
    {
        public void Receive(SocketMessage m) { if (m is GameInfoMessage) throw new InvalidOperationException("what is this"); inner.Receive(m); }
        public bool Owes => inner.Owes;
        public ComputerAction? Decide(TimeSpan limit, CancellationToken stop) => inner.Decide(limit, stop);
        public ComputerAction? Fallback() => inner.Fallback();
    }

    [Fact]
    public async Task It_never_sees_the_dice_seed()
    {
        var opponent = new Opponent(); var table = new Table(opponent);
        await using var client = Client(opponent, table);
        await client.SendAsync(new Welcome(Guid.CreateVersion7(), Samples.Game));
        await client.SendAsync(new GameInfoMessage(Samples.Game));
        await AskedAsync(client, 1);
        await table.Rest.Task.WaitAsync(Soon);
        Assert.NotEqual(0, Samples.Game.RngSeed);
        Assert.Equal([0L, 0L], opponent.Received.Select(m => m switch { Welcome w => w.Game.RngSeed, GameInfoMessage g => g.Game.RngSeed, _ => (long?)null }).OfType<long>());
    }

    [Fact]
    public async Task Its_steps_come_a_pause_apart()
    {
        var left = 3;
        var opponent = new Opponent(); var at = new ConcurrentQueue<DateTime>(); ComputerClient? client = null;
        // Each one taken, and then asked again.
        var table = new Table(opponent) { Judges = _ => { at.Enqueue(DateTime.UtcNow); if (--left > 0) AskedAsync(client!, 10 - left).Wait(); return ComputerPlay.Taken; } };
        client = Client(opponent, table, pause: 0.2);
        await using var _ = client;
        await AskedAsync(client, 1);
        while (at.Count < 3) await Task.Delay(10).WaitAsync(Soon);
        var times = at.ToArray();
        Assert.All(times.Zip(times.Skip(1)), p => Assert.True(p.Second - p.First > TimeSpan.FromMilliseconds(180), $"{(p.Second - p.First).TotalMilliseconds} ms"));
    }

    [Fact]
    public async Task Two_games_on_one_slot_take_turns()
    {
        var slots = new ThinkingSlots(1); var now = 0; var most = 0;
        ComputerAction? Think() { most = Math.Max(most, Interlocked.Increment(ref now)); Thread.Sleep(100); Interlocked.Decrement(ref now); return First; }
        var opponents = new[] { new Opponent { Thinks = (_, _) => Think() }, new Opponent { Thinks = (_, _) => Think() } };
        var tables = opponents.Select(o => new Table(o)).ToArray();
        var clients = opponents.Zip(tables, (o, t) => Client(o, t, slots: slots)).ToArray();
        foreach (var c in clients) await AskedAsync(c, 1);
        await Task.WhenAll(tables.Select(t => t.Rest.Task)).WaitAsync(Soon);
        Assert.Equal(1, most);
        Assert.All(tables, t => Assert.Equal(First, t.Played.Single().Action));
        foreach (var c in clients) await c.DisposeAsync();
    }

    [Fact]
    public async Task A_closed_seat_stops_thinking_and_sends_nothing_more()
    {
        var started = new SemaphoreSlim(0); var stopped = new SemaphoreSlim(0);
        var opponent = new Opponent { Thinks = (_, stop) => { started.Release(); stop.WaitHandle.WaitOne(Soon); stopped.Release(); return First; } }; var table = new Table(opponent);
        var client = Client(opponent, table);
        await AskedAsync(client, 1);
        Assert.True(await started.WaitAsync(Soon));
        await client.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.EndpointUnavailable, "released");
        Assert.True(await stopped.WaitAsync(Soon));
        await client.DisposeAsync();
        Assert.Empty(table.Played);
        Assert.False(client.Busy);
    }
}
