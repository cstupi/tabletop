using Tabletop.Engine.Effects;
using Tabletop.Sim.Scenarios;
using Tabletop.Sim.Timing;
using Xunit.Abstractions;

namespace Tabletop.Sim.Tests;

/// <summary>
/// The server's work per command over the performance review's reference game (the catalog's `reference`, seed 1) and issue #156's Teleport game. It
/// counts work and not time, so a busy machine cannot fail it. Commands got about 7 times slower between October and December with every rule still right (issue
/// #156). A change that is meant to cost more raises the limit here, with the reason. `timing` prints the same counts beside the times.
/// </summary>
public class CommandCostTests(ITestOutputHelper output)
{
    [Fact]
    public async Task A_command_in_the_reference_game_stays_within_its_work()
    {
        var each = await PerAnswer("reference");
        var (gathers, searched) = (each(EngineWork.RuleGathers), each(EngineWork.WeaponSearchModels));
        output.WriteLine($"per answer {gathers:N0} rule gathers, {searched:N0} models searched for weapons");
        // 926 and 5,627 when written, from 2,647 and 397,117. The nearest known way back is 1,091 gathers (SlowestDistance settling its slowest model twice).
        Assert.InRange(gathers, 1, 1_050);
        Assert.InRange(searched, 1, 8_000);
    }

    /// <summary>Every model has Teleport (the catalog's `reference-teleport`), so a search for a charge that no plain walk ends builds a reach with a jump
    /// in it, the dearest work a command has. What one search does inside `Movement` this does not count.</summary>
    [Fact]
    public async Task A_command_in_the_teleport_game_stays_within_its_contact_searches()
    {
        var searches = (await PerAnswer("reference-teleport"))(EngineWork.ContactSearches);
        output.WriteLine($"per answer {searches:0.00} contact searches");
        // 2.34 when written. The ways back: 2.65 (HasChargeTarget not trying the nearest unit first), 3.04 (a search for each enemy model),
        // 6.18 (looking past the first unit in reach).
        Assert.InRange(searches, 1, 2.5);
    }

    /// <summary>A catalog game played to its end, and each count over the Asks it answered.</summary>
    static async Task<Func<string, double>> PerAnswer(string scenario)
    {
        using var work = new WorkCounter();
        var report = (await TimedGame.PlayAsync(ScenarioCatalog.Get(scenario), CancellationToken.None)).Report;
        Assert.True(report.Passed, string.Join("\n", report.Failures));
        Assert.Equal(4, report.Rounds);
        return count => (double)work[count] / report.AsksAnswered;
    }
}
