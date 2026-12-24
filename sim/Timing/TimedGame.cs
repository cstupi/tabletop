using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Drivers;
using Tabletop.Sim.Run;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Timing;

/// <summary>One whole game in process with each command timed. No invariants are checked and no frames recorded.</summary>
/// <param name="LogHash">The same for two games that logged the same events, whatever ids their compiles minted.</param>
public sealed partial record TimedGame(RunReport Report, IReadOnlyList<CommandTime> Commands, string LogHash)
{
    public static async Task<TimedGame> PlayAsync(Scenario scenario, CancellationToken ct)
    {
        var compiled = ScenarioCompiler.Compile(scenario);
        await using var driver = new TimedDriver(await InProcessDriver.StartAsync(compiled, ct));
        var loop = new RunLoop(driver, compiled, new ComposedAnswers(scenario.Script, scenario.Policy()), HandPlacement.ChooserFor(scenario.Seed),
            new RunSettings(CheckInvariants: false, Record: false));
        var report = await loop.RunAsync(ct);
        return new TimedGame(report, driver.Times, HashOf(loop.Log));
    }

    /// <summary>Each event's sequence number and wire JSON, every id replaced by the order it first appears in.</summary>
    private static string HashOf(IReadOnlyList<GameEvent> log)
    {
        var ids = new Dictionary<string, int>();
        var text = new StringBuilder();
        foreach (var e in log)
        {
            var json = Id().Replace(WireJson.Serialize(e.Payload), match =>
            {
                var id = match.Value.Replace("-", "");
                if (!ids.TryGetValue(id, out var order)) ids[id] = order = ids.Count;
                return $"#{order}";
            });
            text.Append(e.Seq).Append(json).Append('\n');
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }

    [GeneratedRegex("[0-9a-f]{8}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{12}")]
    private static partial Regex Id();
}
