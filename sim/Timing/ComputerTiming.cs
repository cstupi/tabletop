using System.Globalization;
using Tabletop.Sim.Computer;

namespace Tabletop.Sim.Timing;

/// <summary>`timing computer`: how long the AI thinks over an activation at its worst, one game after another on one core: its army against 1,000 points
/// of cheap infantry, ten units of ten, on the predefined table with the most terrain. Exit 0 only under the limit.</summary>
public static class ComputerTiming
{
    /// <summary>Seeds that play on the wasteland, the table with the most pieces, from either side.</summary>
    static readonly ulong[] Seeds = [3, 7];
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    public static async Task<int> RunAsync(TextWriter output, CancellationToken ct)
    {
        var times = new Dictionary<string, List<double>> { ["A"] = [], ["B"] = [] };
        await ComputerMatch.PlayAsync(1, "normal", "normal", ct);      // so no time below holds the runtime's own compiling
        foreach (var seed in Seeds)
        {
            var game = await ComputerMatch.PlayAsync(seed, "normal", "normal", ct, () => MatchArmies.Of("horde"));
            if (game.Failure is { } failure) { output.WriteLine($"seed {seed}: {failure}"); return 1; }
            foreach (var (side, all) in game.Activations) times[side].AddRange(all.Select(x => x.TotalSeconds));
        }
        foreach (var (side, name) in new[] { ("A", "the AI's army against the horde"), ("B", "the horde against the AI's army") })
        {
            var all = times[side].Order().ToList();
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name,-34} {all.Count,3} activations  median {all[all.Count / 2]:0.00} s  worst {all[^1]:0.00} s"));
        }
        return times.Values.SelectMany(x => x).Max() < Limit.TotalSeconds ? 0 : 1;
    }
}
