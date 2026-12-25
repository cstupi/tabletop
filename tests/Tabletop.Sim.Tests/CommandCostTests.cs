using Tabletop.Engine.Effects;
using Tabletop.Sim.Scenarios;
using Tabletop.Sim.Timing;
using Xunit.Abstractions;

namespace Tabletop.Sim.Tests;

/// <summary>
/// The server's work per command over the performance review's reference game (the catalog's `reference`, seed 1). It counts work
/// and not time, so a busy machine cannot fail it. Commands got about 7 times slower between October and December with every rule still right (issue
/// #156). A change that is meant to cost more raises the limit here, with the reason. `timing` prints the same counts beside the times.
/// </summary>
public class CommandCostTests(ITestOutputHelper output)
{
    [Fact]
    public async Task A_command_in_the_reference_game_stays_within_its_work()
    {
        using var work = new WorkCounter();
        var report = (await TimedGame.PlayAsync(ScenarioCatalog.Get("reference"), CancellationToken.None)).Report;

        Assert.True(report.Passed, string.Join("\n", report.Failures));
        Assert.Equal(4, report.Rounds);
        var (gathers, searched) = (work[EngineWork.RuleGathers] / report.AsksAnswered, work[EngineWork.WeaponSearchModels] / report.AsksAnswered);
        output.WriteLine($"{report.AsksAnswered} answers; per answer {gathers} rule gathers, {searched} models searched for weapons");
        // 926 and 5,627 when written, from 2,647 and 397,117. The nearest known way back is 1,091 gathers (SlowestDistance settling its slowest model twice).
        Assert.InRange(gathers, 1, 1_050);
        Assert.InRange(searched, 1, 8_000);
    }
}
