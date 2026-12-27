namespace Tabletop.Sim.Computer;

/// <summary>Plays the verb's games side by side on half the cores and prints a line per game and the score. Exit 0 only when every game ended
/// with no refusal and no fallback.</summary>
public static class ComputerRun
{
    public static async Task<int> RunAsync(ComputerArguments arguments, TextWriter output, CancellationToken ct)
    {
        var seeds = Enumerable.Range(0, checked((int)(arguments.ToSeed - arguments.FromSeed + 1))).Select(i => arguments.FromSeed + (ulong)i).ToList();
        var results = new ComputerResult[seeds.Count];
        await Parallel.ForEachAsync(seeds.Index(), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2), CancellationToken = ct }, async (x, stop) =>
        {
            var r = results[x.Index] = await ComputerMatch.PlayAsync(x.Item, arguments.A, arguments.B, stop,
                arguments.Army is { } army ? () => MatchArmies.Of(army) : null, arguments.ArmyA is { } own ? () => MatchArmies.Of(own) : null, arguments.Out, arguments.WeightsA);
            lock (output)
            {
                output.WriteLine($"{(r.Failure is null ? "ended" : "FAIL ")}  seed {r.Seed}  round {r.Rounds}  {r.Winner switch { "a" => $"A ({arguments.A})", "b" => $"B ({arguments.B})", _ => "draw" }}  "
                    + $"{r.Commands} commands  {r.Refusals.Count} refused  {r.Fallbacks.Count} fallbacks  longest activation {r.LongestActivation.TotalSeconds:0.0} s, other {r.LongestAnswer.TotalSeconds:0.00} s");
                foreach (var line in r.Refusals.Select(x => $"refused: {x}").Concat(r.Fallbacks.Select(x => $"fallback: {x}")).Concat(r.Failure is { } f ? [f] : []).Take(5)) output.WriteLine($"          {line}");
            }
        });
        var ended = results.Where(r => r.Failure is null).ToList();
        var points = ended.Sum(r => r.Winner switch { "a" => 1.0, "b" => 0.0, _ => 0.5 });
        output.WriteLine($"{ended.Count} of {results.Length} ended; A ({arguments.A}) scored {points:0.0} of {ended.Count}, {(ended.Count == 0 ? 0 : 100 * points / ended.Count):0}%; "
            + $"{results.Sum(r => r.Refusals.Count)} refused, {results.Sum(r => r.Fallbacks.Count)} fallbacks, longest activation {results.Max(r => r.LongestActivation).TotalSeconds:0.0} s");
        return ended.Count == results.Length && results.All(r => r.Refusals.Count == 0 && r.Fallbacks.Count == 0) ? 0 : 1;
    }
}
