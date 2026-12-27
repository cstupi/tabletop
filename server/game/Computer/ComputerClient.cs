using System.Net.WebSockets;
using Tabletop.GameServer.Session;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Computer;

/// <summary>Stale: the log had moved on from the position the action was chosen in, so it was not played.</summary>
public enum ComputerPlay { Taken, Refused, Stale }

/// <summary>The game a computer's seat sends to.</summary>
public interface IComputerTable
{
    /// <summary>Plays the action if the log still ends at seq.</summary>
    Task<ComputerPlay> PlayAsync(ComputerClient from, ComputerAction action, long seq);
    /// <summary>The least the seat's open question takes: a pass, or its first option.</summary>
    Task<ComputerPlay> PlayLeastAsync(ComputerClient from, long seq);
    /// <summary>The seat owes nothing and has read everything.</summary>
    void Rested(ComputerClient from);
}

/// <summary>
/// A computer's seat as its game sees it: one more client. The game's mailbox only queues what it sends here; a loop of the seat's own reads the
/// queue, thinks, and plays through the table. Whatever goes wrong, a question gets an answer: a failed, late or refused choice is replaced by the
/// opponent's fallback once, then by the least the question takes.
/// </summary>
public sealed class ComputerClient : ISessionClient, IAsyncDisposable
{
    readonly IComputerOpponent _opponent;
    readonly IComputerTable _table;
    readonly ThinkingSlots _slots;
    readonly ComputerPace _pace;
    readonly ILogger _log;
    readonly CancellationTokenSource _closed = new();
    readonly SemaphoreSlim _news = new(0);
    readonly Task _loop;

    readonly object _gate = new();
    readonly Queue<SocketMessage> _queue = new();
    /// <summary>Cancelled by the next event: what is being thought about is no longer the position.</summary>
    CancellationTokenSource? _thinking;
    bool _resting = true;
    string? _refusal;

    // The loop's own.
    /// <summary>The last event read: the position being thought about.</summary>
    long _seq;
    /// <summary>The game is at rest there: the facts of the position have come as well as its events, so it can be thought about.</summary>
    bool _whole;
    /// <summary>The position in which nothing it could send was taken; it owes nothing until the log moves.</summary>
    long _stuckAt = -1;
    DateTime _lastStep = DateTime.MinValue;

    public ComputerClient(Guid seat, IComputerOpponent opponent, IComputerTable table, ThinkingSlots slots, ComputerPace pace, ILogger log)
    {
        (ParticipantId, _opponent, _table, _slots, _pace, _log) = (seat, opponent, table, slots, pace, log);
        _loop = Task.Run(LoopAsync);
    }

    public Guid ConnectionId { get; } = Guid.CreateVersion7();
    public Guid ParticipantId { get; }

    /// <summary>It has something to read, to answer or to place: its game stays in memory until it has.</summary>
    public bool Busy { get { lock (_gate) return !_resting && !_closed.IsCancellationRequested; } }

    public ValueTask SendAsync(SocketMessage message)
    {
        // In process a message still holds what the wire leaves out: the dice seed goes here.
        SocketMessage? given = message switch
        {
            Welcome w => w with { Game = w.Game with { RngSeed = 0 } },
            GameInfoMessage g => new GameInfoMessage(g.Game with { RngSeed = 0 }),
            RulesOptionsMessage or BoardMessage or EventsMessage or ModelFacts or AtRest => message,
            _ => null,
        };
        lock (_gate)
        {
            if (message is Refused refused) _refusal = $"{refused.Reason} {refused.Detail}";
            if (given is null || _closed.IsCancellationRequested) return ValueTask.CompletedTask;
            _queue.Enqueue(given);
            _resting = false;
            if (given is EventsMessage { Events.Count: > 0 } or BoardMessage) _ = _thinking?.CancelAsync();     // not Cancel: the loop would go on here, on the mailbox
        }
        _news.Release();
        return ValueTask.CompletedTask;
    }

    /// <summary>The game is done with this seat: it stops thinking and sends nothing more.</summary>
    public ValueTask CloseAsync(WebSocketCloseStatus status, string reason) { _ = _closed.CancelAsync(); return ValueTask.CompletedTask; }

    public async ValueTask DisposeAsync() { await _closed.CancelAsync(); await _loop; }

    async Task LoopAsync()
    {
        try
        {
            while (true)
            {
                await _news.WaitAsync(_closed.Token);
                while (_news.Wait(0)) { }     // one reading takes every message queued
                Read();
                while (_whole && _opponent.Owes && _stuckAt != _seq) { await StepAsync(); Read(); }
                lock (_gate) { if (_queue.Count > 0) continue; _resting = true; }
                _table.Rested(this);
            }
        }
        catch (Exception) when (_closed.IsCancellationRequested) { }
        catch (SessionDrainedException) { }
        catch (Exception e)
        {
            _log.LogError(e, "The computer's seat {Seat} stopped", ParticipantId);
            lock (_gate) _resting = true;
            _closed.Cancel();
        }
    }

    void Read()
    {
        while (true)
        {
            SocketMessage message;
            lock (_gate) if (!_queue.TryDequeue(out message!)) return;
            if (message is BoardMessage) (_seq, _whole) = (0, false);
            if (message is EventsMessage { Events: { Count: > 0 } events }) (_seq, _whole) = (events[^1].Seq, false);
            if (message is AtRest rest) { (_seq, _whole) = (rest.Seq, true); continue; }
            try { _opponent.Receive(message); }
            catch (Exception e) { _log.LogError(e, "The computer's seat {Seat} could not follow {Message} at {Seq}", ParticipantId, message.GetType().Name, _seq); }
        }
    }

    /// <summary>One answer or placement, played; or nothing, when the position changed under it.</summary>
    async Task StepAsync()
    {
        using var thinking = CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
        lock (_gate) { if (_queue.Count > 0) return; _thinking = thinking; }
        try
        {
            var action = await DecideAsync(thinking.Token);
            if (_lastStep + _pace.Pause - DateTime.UtcNow is { Ticks: > 0 } pause) await Task.Delay(pause, thinking.Token);
            await PlayAsync(action);
        }
        catch (OperationCanceledException) when (!_closed.IsCancellationRequested) { }
        finally { lock (_gate) _thinking = null; }
    }

    async Task<ComputerAction?> DecideAsync(CancellationToken stop)
    {
        try
        {
            var action = await _slots.RunAsync(_pace.Limit, (left, over) => _opponent.Decide(left, over), stop);
            stop.ThrowIfCancellationRequested();
            if (action is null) _log.LogError("The computer's seat {Seat} found no answer at {Seq}", ParticipantId, _seq);
            return action;
        }
        catch (Exception e) when (!stop.IsCancellationRequested)
        {
            _log.LogError(e, "The computer's seat {Seat} failed to decide at {Seq}: {Why}", ParticipantId, _seq, e.Message);
            return null;
        }
        catch (Exception) { throw new OperationCanceledException(stop); }
    }

    /// <summary>The action, else the fallback, else the least; the first that is taken, or none once the position has moved.</summary>
    async Task PlayAsync(ComputerAction? action)
    {
        if (action is not null && await SendAsync(action)) return;
        if (Fallback() is { } fallback && await SendAsync(fallback)) return;
        if (Settled(await _table.PlayLeastAsync(this, _seq))) return;
        _log.LogError("The computer's seat {Seat} has no answer the game takes at {Seq}: {Refusal}", ParticipantId, _seq, _refusal);
        _stuckAt = _seq;
    }

    ComputerAction? Fallback()
    {
        try { return _opponent.Fallback(); }
        catch (Exception e) { _log.LogError(e, "The computer's seat {Seat} failed to fall back at {Seq}", ParticipantId, _seq); return null; }
    }

    async Task<bool> SendAsync(ComputerAction action)
    {
        var play = await _table.PlayAsync(this, action, _seq);
        if (play == ComputerPlay.Refused) _log.LogError("The computer's {Command} was refused at {Seq}: {Refusal}", action.Command, _seq, _refusal);
        return Settled(play);
    }

    bool Settled(ComputerPlay play)
    {
        if (play == ComputerPlay.Taken) _lastStep = DateTime.UtcNow;
        return play != ComputerPlay.Refused;
    }
}
