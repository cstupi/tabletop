using Tabletop.Content;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Drivers;
using Tabletop.Sim.Run;
using Tabletop.Protocol;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Tests;

public class ScenarioTests
{
    [Fact]
    public void The_builder_produces_two_teams_one_participant_each_and_a_snapshot_per_team()
    {
        var s = new ScenarioBuilder("two-by-two", seed: 5)
            .Table(72, 48)
            .Army("A", units: 2, modelsPerUnit: 3)
            .Army("B", units: 2, modelsPerUnit: 3)
            .Build();
        var c = ScenarioCompiler.Compile(s);

        Assert.Equal(GameStatus.Playing, c.Info.Status);
        Assert.Equal(2, c.TeamIds.Count);
        Assert.Equal(2, c.ParticipantIds.Count);
        Assert.Equal(3, c.Info.Participants.Count);                                     // two players and the recorder
        Assert.Null(c.Info.Participants.Single(p => p.Id == c.RecorderParticipantId).TeamId);
        Assert.Equal([1, 2], c.Info.Teams.Select(t => t.Ordinal));
        Assert.Equal(2, c.Board.Armies.Count);
        Assert.All(c.Board.Armies, a => Assert.Equal(2, a.Snapshot.Units.Count));
        Assert.Equal(c.ParticipantFor(c.TeamIds[0]), c.Info.Participants[0].Id);
        Assert.Equal(new Tabletop.Geometry.TableSize(72, 48), c.Board.Table.Size);
    }

    /// <summary>Rulebook p.50 Team Games: several players a side, each with their own army; one zone a team.</summary>
    [Fact]
    public void A_team_game_seats_two_armies_on_each_team()
    {
        var c = ScenarioCompiler.Compile(new ScenarioBuilder("two-a-side", seed: 5)
            .Army("A", 1, 1, team: 1).Army("B", 1, 1, team: 2).Army("C", 1, 1, team: 1).Army("D", 1, 1, team: 2).Build());
        Assert.Equal(2, c.TeamIds.Count);
        Assert.Equal(4, c.ParticipantIds.Count);
        Assert.Equal([c.TeamIds[0], c.TeamIds[1], c.TeamIds[0], c.TeamIds[1]], c.ParticipantIds.Select(p => c.TeamOfParticipant[p]));
        Assert.Equal(c.ParticipantIds, c.Board.Armies.Select(a => a.ParticipantId));
        Assert.Equal(2, c.Board.Table.Zones.Count);
        Assert.Equal(["A", "B", "C", "D"], c.Info.Participants.Where(p => p.TeamId is not null).Select(p => p.ArmyName));
        Assert.Throws<InvalidOperationException>(() => new ScenarioBuilder("one-side", 1).Army("A", 1, 1, team: 1).Army("C", 1, 1, team: 1).Build());
    }

    [Fact]
    public void Compiling_twice_repeats_the_seed_and_not_the_ids()
    {
        var s = ScenarioCatalog.Get("skirmish");
        var a = ScenarioCompiler.Compile(s);
        var b = ScenarioCompiler.Compile(s);
        Assert.Equal(unchecked((long)s.Seed), a.Info.RngSeed);           // the seed is the scenario's, stored
        Assert.Equal(a.Info.RngSeed, b.Info.RngSeed);
        Assert.NotEqual(a.Info.Id, b.Info.Id);                           // ids are ordinary v7 GUIDs
        Assert.NotEqual(a.Board.Armies[0].Snapshot.Units[0].Models[0].Id,
                        b.Board.Armies[0].Snapshot.Units[0].Models[0].Id);
        Assert.NotEqual(a.Info.RngSeed, ScenarioCompiler.Compile(s.WithSeed(s.Seed + 1)).Info.RngSeed);
    }

    [Fact]
    public void The_properties_hash_is_the_embedded_3_6_core_set_and_the_rules_are_grimdark_future_3_6()
    {
        var c = ScenarioCompiler.Compile(ScenarioCatalog.Get("skirmish"));
        var set = ScenarioCompiler.CorePropertiesOf(RuleSets.Gf360.Id);
        Assert.Equal(set.ContentHash, c.Info.PropertiesHash);
        Assert.Equal(RuleSets.Gf360.Id, c.Info.GameRules);
        Assert.Contains("Hold", set.Actions.Select(a => a.Name));
    }

    [Fact]
    public void Every_catalog_scenario_compiles()
    {
        Assert.NotEmpty(ScenarioCatalog.Names);
        foreach (var name in ScenarioCatalog.Names) Assert.NotNull(ScenarioCompiler.Compile(ScenarioCatalog.Get(name)).Board);
        Assert.Throws<KeyNotFoundException>(() => ScenarioCatalog.Get("no-such-scenario"));
    }

    [Fact]
    public void A_scenario_defaults_to_strict_so_an_out_of_set_answer_is_refused() =>
        Assert.Equal(Enforcement.Strict, new ScenarioBuilder("d", 1).Army("A", 1, 1).Army("B", 1, 1).Build().Enforcement);

    [Theory]
    [InlineData("final-round")]
    [InlineData("final-round-warn")]
    [InlineData("final-round-silent")]
    [InlineData("objectives")]
    public async Task The_end_of_game_scenarios_meet_their_expectations(string name) =>
        AssertPasses(await RunAsync(ScenarioCatalog.Get(name)));

    /// <summary>The console's own composition: the scenario's script, then its policy (its goal included), placement from its seed.</summary>
    static async Task<RunReport> RunAsync(Scenario scenario)
    {
        var compiled = ScenarioCompiler.Compile(scenario);
        await using var driver = await InProcessDriver.StartAsync(compiled, CancellationToken.None);
        var loop = new RunLoop(driver, compiled, new ComposedAnswers(scenario.Script, scenario.Policy()), HandPlacement.ChooserFor(scenario.Seed));
        return await loop.RunAsync(CancellationToken.None);
    }

    static void AssertPasses(RunReport report) => Assert.True(report.Passed, string.Join("\n", report.Failures));

    [Fact]
    public void Only_the_objectives_and_teleport_reference_scenarios_seek_a_goal()
    {
        Assert.Equal(["objectives", "reference-teleport"], ScenarioCatalog.Names.Where(n => ScenarioCatalog.Get(n).Goal is not null));
        Assert.Equal(ObjectiveGoal.Nearest, ScenarioCatalog.Get("objectives").Goal);
        Assert.Equal(ClosingGoal.NearestEnemy, ScenarioCatalog.Get("reference-teleport").Goal);
        Assert.Contains(new Expectation.EventOfKind("round_ended"), ScenarioCatalog.Get("objectives").Expectations);
        Assert.Null((ScenarioCatalog.Get("skirmish") with { ScriptOnly = true }).Policy());
    }

    // A catalog scenario's expectations are what the rules guarantee for any seed, not what its own seed happened to do: the console
    // sweeps it over seed ranges (`--seeds 1..20` is the check of record). These are the catalog seed and the next nine.
    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    [InlineData(5UL)]
    [InlineData(6UL)]
    [InlineData(7UL)]
    [InlineData(8UL)]
    [InlineData(9UL)]
    [InlineData(10UL)]
    public async Task The_objectives_scenario_meets_its_expectations_on_seeds_1_to_10(ulong seed) =>
        AssertPasses(await RunAsync(ScenarioCatalog.Get("objectives").WithSeed(seed)));

    // A scored win end to end on one known game: the uniform policy's seed 3, pinned for the answers, the placement and the game's dice
    // alike. Blue's unit ends a round within 3" of a marker, round_ended records it, and the 1–0 is a win. A seed-specific fact, so it
    // lives here and not in the catalog's expectations.
    [Fact]
    public async Task Objectives_seed_5_seizes_a_marker_and_scores_a_win()
    {
        var scenario = ScenarioCatalog.Get("objectives").WithSeed(5) with
        {
            Goal = null,
            Expectations = [new Expectation.EventOfKind("round_ended"), new Expectation.Won(2), new Expectation.MostMarkersWin()],
        };
        AssertPasses(await RunAsync(scenario));
    }

    [Fact]
    public void The_army_rules_scenario_fields_every_hook_rule()
    {
        var c = ScenarioCompiler.Compile(ScenarioCatalog.Get("army-rules"));
        var rules = c.Board.Armies.SelectMany(a => a.Snapshot.Units).SelectMany(u => u.Models).SelectMany(m => m.Properties).Select(p => p.Name).ToHashSet();
        Assert.Superset(new HashSet<string>(["Hit & Run Fighter", "Hit & Run Shooter", "Teleport", "Rapid Blink", "Quick Shot", "Unpredictable Fighter", "Primal", "Grounded Defense"]), rules);
    }
}
