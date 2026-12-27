using System.Diagnostics;

namespace Tabletop.Ai.Thinking;

/// <summary>When thinking stops: its time is up, or what it thinks about has changed.</summary>
readonly struct Deadline(long until, CancellationToken stop)
{
    public static Deadline In(TimeSpan limit, CancellationToken stop = default) => new(Stopwatch.GetTimestamp() + (long)(limit.TotalSeconds * Stopwatch.Frequency), stop);
    public bool Past => stop.IsCancellationRequested || Stopwatch.GetTimestamp() >= until;
}
