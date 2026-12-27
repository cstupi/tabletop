using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Tabletop.Engine.Effects;

namespace Tabletop.Sim.Timing;

/// <summary>
/// Counts EngineWork for the games started in the async flow that made it, and for no other game in the process: a session's loop carries the flow
/// it was started in. The constructor sets that flow's value, so make the counter in the method that starts the game; a value set inside
/// an awaited async method does not reach its caller.
/// </summary>
public sealed class WorkCounter : IDisposable
{
    private static readonly AsyncLocal<WorkCounter?> Current = new();
    private readonly ConcurrentDictionary<string, long> _counts = [];
    private readonly MeterListener _listener = new();

    public WorkCounter()
    {
        Current.Value = this;
        _listener.InstrumentPublished = (instrument, listener) => { if (instrument.Meter.Name == EngineWork.MeterName) listener.EnableMeasurementEvents(instrument); };
        _listener.SetMeasurementEventCallback<long>((instrument, n, _, _) =>
        {
            if (Current.Value == this) _counts.AddOrUpdate(instrument.Name, static (_, add) => add, static (_, sum, add) => sum + add, n);
        });
        _listener.Start();
    }

    /// <summary>The total of one of EngineWork's counters, by its name.</summary>
    public long this[string instrument] => _counts.GetValueOrDefault(instrument);

    /// <summary>Every counter that counted anything.</summary>
    public IReadOnlyDictionary<string, long> Counts => _counts;

    public void Dispose()
    {
        _listener.Dispose();
        Current.Value = null;
    }
}
