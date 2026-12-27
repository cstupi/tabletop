using Tabletop.Engine.Effects;
using Tabletop.Sim.Scenarios;
using Tabletop.Sim.Timing;

namespace Tabletop.Sim.Tests;

/// <summary>The timing verb. No hash is pinned here: a content or rules change moves it, and the verb exists to show that it moved.</summary>
public class TimingTests
{
    static CancellationToken Ct => CancellationToken.None;

    [Fact]
    public void The_arguments_are_a_scenario_and_an_optional_seed()
    {
        Assert.Equal(new TimingArguments("reference", null), TimingArguments.Parse(["reference"]));
        Assert.Equal(new TimingArguments("reference", 2), TimingArguments.Parse(["reference", "--seed", "2"]));
        Assert.Throws<UsageException>(() => TimingArguments.Parse([]));
        Assert.Throws<UsageException>(() => TimingArguments.Parse(["reference", "skirmish"]));
        Assert.Throws<UsageException>(() => TimingArguments.Parse(["reference", "--seed"]));
        Assert.Throws<UsageException>(() => TimingArguments.Parse(["reference", "--seed", "x"]));
        Assert.Throws<UsageException>(() => TimingArguments.Parse(["reference", "--nonsense"]));
    }

    [Fact]
    public void The_statistics_are_the_mean_and_the_ordered_times_at_each_share()
    {
        Assert.Equal(new TimeStats(100, 50.5, 51, 91, 100, 100), TimeStats.Of(Enumerable.Range(1, 100).Reverse().Select(n => (double)n)));
        Assert.Equal(new TimeStats(1, 7, 7, 7, 7, 7), TimeStats.Of([7]));
    }

    [Fact]
    public async Task The_same_seed_compiled_twice_hashes_the_same_and_another_seed_does_not()
    {
        var scenario = ScenarioCatalog.Get("stalemate");
        var first = await TimedGame.PlayAsync(scenario, Ct);
        var again = await TimedGame.PlayAsync(scenario, Ct);
        var other = await TimedGame.PlayAsync(scenario.WithSeed(scenario.Seed + 1), Ct);
        Assert.Equal(first.LogHash, again.LogHash);          // the two compiles minted different ids
        Assert.NotEqual(first.LogHash, other.LogHash);
    }

    [Fact]
    public async Task Two_counters_running_at_once_count_their_own_games()
    {
        static async Task<(long, long)> Count(string name)
        {
            using var work = new WorkCounter();
            await TimedGame.PlayAsync(ScenarioCatalog.Get(name), Ct);
            return (work[EngineWork.RuleGathers], work[EngineWork.WeaponSearchModels]);
        }
        var (small, large) = (await Count("stalemate"), await Count("skirmish"));
        Assert.True(small.Item1 > 0);
        Assert.NotEqual(small, large);
        Assert.Equal([small, large], await Task.WhenAll(Task.Run(() => Count("stalemate")), Task.Run(() => Count("skirmish"))));
    }

    [Fact]
    public async Task The_command_prints_the_times_the_counts_and_the_hash()
    {
        var output = new StringWriter();
        Assert.Equal(0, await TimingRun.RunAsync(TimingArguments.Parse(["stalemate", "--seed", "3"]), output, Ct));
        var text = output.ToString();
        Assert.Contains("stalemate seed 3: round_limit", text);
        Assert.Contains("ms per submitted command", text);
        Assert.Contains("activate", text);
        Assert.Contains("slowest", text);
        Assert.Contains("work per answered Ask", text);
        Assert.Contains(EngineWork.RuleGathers, text);
        Assert.Matches("event log hash [0-9A-F]{16}", text);
#if DEBUG
        Assert.Contains("Debug build", text);
#else
        Assert.DoesNotContain("Debug build", text);
#endif
    }

    [Fact]
    public async Task A_failed_game_exits_1_and_an_unknown_scenario_is_a_usage_error()
    {
        var output = new StringWriter();
        var failing = ScenarioCatalog.Get("stalemate") with { Expectations = [new Expectation.ReachedRound(99)] };
        Assert.Equal(1, await TimingRun.RunAsync(failing, output, Ct));
        Assert.Contains("99", output.ToString());
        await Assert.ThrowsAsync<UsageException>(() => TimingRun.RunAsync(new TimingArguments("no-such-scenario", null), output, Ct));
    }
}
