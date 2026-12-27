namespace Tabletop.GameServer.Computer;

/// <summary>How long a computer has from a question to its answer, and the time between two of its steps, so a player can follow them.</summary>
public sealed record ComputerPace(TimeSpan Limit, TimeSpan Pause);

/// <summary>How many games may think at once across the server. The others wait their turn inside their own time.</summary>
public sealed class ThinkingSlots(int count)
{
    readonly SemaphoreSlim _free = new(count);
    int _waiting;

    /// <summary>Half the machine's cores.</summary>
    public static ThinkingSlots ForThisMachine() => new(Math.Max(1, Environment.ProcessorCount / 2));

    /// <summary>Runs think on the pool once a slot is free, with the time that is left, shared with whoever waits behind it. The slot is held until think
    /// returns, however late. Throws TimeoutException when the limit passes first. Stopped or given up on, think is told to stop, and a stopped one has
    /// the rest of the limit to do so before this returns, so that the next does not run beside it.</summary>
    public async Task<T> RunAsync<T>(TimeSpan limit, Func<TimeSpan, CancellationToken, T> think, CancellationToken stop)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        TimeSpan Left() => limit - clock.Elapsed is { Ticks: > 0 } left ? left : TimeSpan.Zero;
        Interlocked.Increment(ref _waiting);
        try { if (!await _free.WaitAsync(limit, stop)) throw new TimeoutException($"no turn to think came within {limit.TotalSeconds:0.#} s"); }
        finally { Interlocked.Decrement(ref _waiting); }
        // The last tenth is kept back: think stops itself before it is given up on.
        var time = Left() * 0.9 / (1 + Volatile.Read(ref _waiting));
        var over = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var thinking = Task.Run(() => { try { return think(time, over.Token); } finally { _free.Release(); } }, CancellationToken.None);
        _ = thinking.ContinueWith(t => { _ = t.Exception; over.Dispose(); }, TaskScheduler.Default);
        try { return await thinking.WaitAsync(Left(), stop); }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            await Task.WhenAny(thinking, Task.Delay(Left()));
            throw;
        }
        catch (TimeoutException) when (!thinking.IsCompleted)
        {
            try { _ = over.CancelAsync(); } catch (ObjectDisposedException) { }     // it returned just now
            throw new TimeoutException($"still thinking after {limit.TotalSeconds:0.#} s");
        }
    }
}
