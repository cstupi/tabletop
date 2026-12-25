using System.Globalization;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Timing;

/// <summary>Milliseconds over a set of commands. A share's time is the one at that place in the ordered list, not interpolated.</summary>
public sealed record TimeStats(int Count, double Mean, double P50, double P90, double P99, double Max)
{
    /// <summary>At least one time.</summary>
    public static TimeStats Of(IEnumerable<double> times)
    {
        var ordered = times.Order().ToList();
        double At(double share) => ordered[Math.Min(ordered.Count - 1, (int)(share * ordered.Count))];
        return new TimeStats(ordered.Count, ordered.Average(), At(.5), At(.9), At(.99), ordered[^1]);
    }
}

/// <summary>
/// The timing verb (issue #156): one game twice in process. The first warms the code up and counts the engine's work; the second is timed with
/// nothing listening, so the counting costs its times nothing. Exit 0 only when both games passed and logged the same events.
/// </summary>
public static class TimingRun
{
    public static Task<int> RunAsync(TimingArguments arguments, TextWriter output, CancellationToken ct)
    {
        if (!ScenarioCatalog.TryGet(arguments.Scenario, out var scenario))
            throw new UsageException($"no scenario '{arguments.Scenario}'; known: {string.Join(", ", ScenarioCatalog.Names)}");
        return RunAsync(arguments.Seed is { } seed ? scenario.WithSeed(seed) : scenario, output, ct);
    }

    /// <summary>The seam a test uses for a scenario the catalog does not hold.</summary>
    public static async Task<int> RunAsync(Scenario scenario, TextWriter output, CancellationToken ct)
    {
        void Line(FormattableString line) => output.WriteLine(line.ToString(CultureInfo.InvariantCulture));
#if DEBUG
        Line($"WARNING: this is a Debug build, several times slower than what ships; time with dotnet run -c Release");
#endif
        TimedGame counted;
        IReadOnlyDictionary<string, long> work;
        using (var counter = new WorkCounter())
        {
            counted = await TimedGame.PlayAsync(scenario, ct);
            work = counter.Counts;
        }
        var timed = await TimedGame.PlayAsync(scenario, ct);

        var report = timed.Report;
        Line($"{scenario.Name} seed {scenario.Seed}: {report.Outcome.Kind}, round {report.Rounds}, {report.LastSeq} events");

        Line($"ms per submitted command {"n",19} {"mean",7} {"p50",7} {"p90",7} {"p99",7} {"max",7}");
        void Row(string name, IEnumerable<CommandTime> commands)
        {
            var s = TimeStats.Of(commands.Select(c => c.Ms));
            Line($"  {name,-36} {s.Count,5} {s.Mean,7:0.0} {s.P50,7:0.0} {s.P90,7:0.0} {s.P99,7:0.0} {s.Max,7:0.0}");
        }
        if (timed.Commands.Count > 0) Row("all", timed.Commands);
        foreach (var kind in timed.Commands.GroupBy(c => c.Kind).OrderByDescending(k => k.Sum(c => c.Ms))) Row(kind.Key, kind);
        foreach (var slow in timed.Commands.OrderByDescending(c => c.Ms).Take(3)) Line($"  slowest: {slow.Ms:0.0} ms, {slow.Kind} after event {slow.AfterSeq}");

        var answered = counted.Report.AsksAnswered;
        Line($"work per answered Ask ({answered} answered; deployment also submits moves that answer none)");
        foreach (var (name, total) in work.OrderBy(w => w.Key, StringComparer.Ordinal))
        {
            var each = (double)total / Math.Max(1, answered);
            Line($"  {name,-40} {each.ToString(each < 100 ? "N2" : "N0", CultureInfo.InvariantCulture),9}");
        }

        Line($"event log hash {timed.LogHash}");

        var failures = counted.Report.Failures.Concat(report.Failures).Distinct().ToList();
        if (counted.LogHash != timed.LogHash) failures.Add($"the two games logged different events: {counted.LogHash}, then {timed.LogHash}");
        foreach (var failure in failures) Line($"FAILED: {failure}");
        return failures.Count == 0 && counted.Report.Passed && report.Passed ? 0 : 1;
    }
}
