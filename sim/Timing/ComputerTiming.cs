using System.Globalization;
using Tabletop.Content;
using Tabletop.Geometry;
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
            var game = await ComputerMatch.PlayAsync(seed, "normal", "normal", ct, Horde);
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

    static Army Horde() => new(Guid.CreateVersion7(), "Horde", RuleSets.Gf360.GameSystem, "", [.. Enumerable.Range(0, 10).Select(u => new Unit(Guid.CreateVersion7(), u, "Conscripts",
        new Dictionary<string, string> { ["Quality"] = "5+", ["Defense"] = "5+" }, [],
        [.. Enumerable.Range(0, 10).Select(m => new ModelSlot(Guid.CreateVersion7(), m, $"Conscripts {m + 1}", new Dictionary<string, string>(), [], Base.Circle(32 / 25.4), 1.2, null,
        [
            new Weapon(Guid.CreateVersion7(), "Rifle", new Dictionary<string, string> { ["Attacks"] = "1", ["Range"] = "24\"" }, []),
            new Weapon(Guid.CreateVersion7(), "Hand Weapon", new Dictionary<string, string> { ["Attacks"] = "1" }, []),
        ]))], Points: 100))]) { Edition = ArmyEditions.V36 };
}
