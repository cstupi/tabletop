using Tabletop.Content;
using Tabletop.Engine.Log;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Drivers;
using Tabletop.Sim.Invariants;
using Tabletop.Sim.Run;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Tests;

public class InvariantTests
{
    static async Task<(CompiledScenario Scenario, RunLoop Loop, RunReport Report, IGameDriver Driver)> Played(ulong seed = 1)
    {
        var scenario = ScenarioCatalog.Get("skirmish").WithSeed(seed);
        var compiled = ScenarioCompiler.Compile(scenario);
        var driver = await InProcessDriver.StartAsync(compiled, CancellationToken.None);
        var loop = new RunLoop(driver, compiled, new ComposedAnswers(scenario.Script, new AnswerPolicy(new Chooser(seed))), HandPlacement.ChooserFor(seed));
        var report = await loop.RunAsync(CancellationToken.None);
        return (compiled, loop, report, driver);
    }

    static GameEvent Next(IReadOnlyList<GameEvent> log, EventPayload payload, Guid? actor = null) =>
        new(log[^1].Seq + 1, actor, payload, null);

    /// <summary>
    /// The played game's log without its last Ask. A strict game now ends on the answer to the round-4 end_round Ask, so appending to
    /// the whole log would put the forged RoundStarted straight after a closed boundary Ask, which is the legal case.
    /// </summary>
    static List<GameEvent> BeforeTheLastAsk(IReadOnlyList<GameEvent> log) =>
        log.Take(log.ToList().FindLastIndex(e => e.Payload is AskOpened)).ToList();

    static List<GameEvent> Forge(IReadOnlyList<GameEvent> log, EventPayload payload, Guid? actor = null)
    {
        var before = BeforeTheLastAsk(log);
        before.Add(Next(before, payload, actor));
        return before;
    }

    [Fact]
    public async Task Every_invariant_holds_over_a_whole_game()
    {
        var (scenario, loop, report, driver) = await Played();
        await using var _ = driver;
        var results = Invariants.Invariants.CheckAll(await driver.ProjectionAsync(CancellationToken.None), loop.Log, scenario);
        Assert.Equal(9, results.Count);
        Assert.All(results, r => Assert.True(r.Held, $"{r.Name}: {r.Detail}"));
        Assert.Empty(report.Failures);
    }

    [Fact]
    public void A_spell_picked_from_another_book_breaks_invariant_eight()
    {
        var scenario = ScenarioCompiler.Compile(ScenarioCatalog.Get("casting"));
        var caster = scenario.Board.Armies[0].Snapshot.Units.SelectMany(u => u.Models).First(m => m.Properties.Any(p => p.Name == "Caster"));
        var foreign = scenario.Properties.SpellsOf("1wj1ysgxpuuz9bc7")[0].Name;                       // an Orc Marauders spell
        var forged = new List<GameEvent> { new(1, null, new StepCompleted(Guid.CreateVersion7(), "pick-spell", new Chosen($"{foreign}|{caster.Id}"), [], []), null) };
        var result = Invariants.Invariants.SpellsComeFromTheCastersBook(forged, scenario);
        Assert.False(result.Held);
        Assert.Contains(foreign, result.Detail);
    }

    static GameEvent StepWith(string step, AskAnswer? answer, params StateChange[] changes) =>
        new(1, null, new StepCompleted(Guid.CreateVersion7(), step, answer, [], changes), null);

    [Fact]
    public void A_pick_naming_no_caster_on_the_board_breaks_invariant_eight()
    {
        var scenario = ScenarioCompiler.Compile(ScenarioCatalog.Get("casting"));
        Assert.False(Invariants.Invariants.SpellsComeFromTheCastersBook([StepWith("pick-spell", new Chosen("Bolt|not-a-guid"))], scenario).Held);
        Assert.False(Invariants.Invariants.SpellsComeFromTheCastersBook([StepWith("pick-spell", new Chosen($"Bolt|{Guid.CreateVersion7()}"))], scenario).Held);
    }

    [Fact]
    public void A_grant_naming_no_spell_of_any_casters_book_breaks_invariant_eight_and_a_real_one_holds()
    {
        var scenario = ScenarioCompiler.Compile(ScenarioCatalog.Get("casting"));
        var unit = scenario.Board.Armies[0].Snapshot.Units[0].Id;
        GameEvent Grant(string name) => StepWith("hit", null, new GrantAdded(unit, new Grant(Guid.CreateVersion7(), Guid.CreateVersion7(), name, unit, 1)));
        var bad = Invariants.Invariants.SpellsComeFromTheCastersBook([Grant("NotInAnyBook")], scenario);
        Assert.False(bad.Held);
        Assert.Contains("NotInAnyBook", bad.Detail);
        var real = scenario.Properties.SpellsOf("z65fgu0l29i4lnlu")[0].Name;
        Assert.True(Invariants.Invariants.SpellsComeFromTheCastersBook([Grant(real)], scenario).Held);
    }

    [Fact]
    public void A_grant_of_an_army_book_pick_rule_is_not_a_spell_and_holds_invariant_eight()
    {
        var scenario = ScenarioCompiler.Compile(ScenarioCatalog.Get("casting"));
        var unit = scenario.Board.Armies[0].Snapshot.Units[0].Id;
        var picked = StepWith("rule-target", new SelectedPieces([unit]), new GrantAdded(unit, new Grant(Guid.CreateVersion7(), Guid.CreateVersion7(), "Defense Debuff", unit, 1)));
        Assert.True(Invariants.Invariants.SpellsComeFromTheCastersBook([picked], scenario).Held);
    }

    [Fact]
    public async Task The_round_invariant_fails_on_a_round_that_started_with_no_boundary_ask()
    {
        var (scenario, loop, _, driver) = await Played();
        await using var _ = driver;
        // A round that started with no boundary Ask and no actor: the round advanced on its own, which the scheduler forbids.
        var forged = Forge(loop.Log, new RoundStarted(9, scenario.TeamIds, []));
        var result = Invariants.Invariants.TheRoundAdvancedOnlyThroughTheBoundaryAsk(forged);
        Assert.False(result.Held);
        Assert.Contains("round 9", result.Detail);
        // The same event with an actor is the menu's set_round override, which is logged and so allowed.
        var overridden = Forge(loop.Log, new RoundStarted(9, scenario.TeamIds, []), Guid.NewGuid());
        Assert.True(Invariants.Invariants.TheRoundAdvancedOnlyThroughTheBoundaryAsk(overridden).Held);
    }

    [Fact]
    public async Task A_cold_replay_the_incremental_projection_and_the_servers_all_agree()
    {
        var (scenario, loop, _, driver) = await Played();
        await using var _ = driver;
        var mine = await driver.ProjectionAsync(CancellationToken.None);
        var cold = Replay.To(scenario.Board, scenario.Info, loop.Log, loop.Log[^1].Seq);
        Assert.Empty(ProjectionComparer.Differences(cold, mine));
        var server = await ((InProcessDriver)driver).ServerProjectionAsync(CancellationToken.None);
        Assert.Empty(ProjectionComparer.Differences(server, mine));
    }

    [Fact]
    public async Task The_replay_invariant_fails_when_the_projection_is_not_the_logs()
    {
        var (scenario, loop, _, driver) = await Played();
        await using var _ = driver;
        var stale = Replay.To(scenario.Board, scenario.Info, loop.Log, loop.Log[^1].Seq - 1);
        var result = Invariants.Invariants.ReplayReproducesTheProjection(stale, loop.Log, scenario);
        Assert.False(result.Held);
        Assert.Contains("LastSeq", result.Detail);
    }

    /// <summary>
    /// Checks the effective-log prefix only: EffectiveLog after an Undone(N) is the prefix at or below N by
    /// construction, so no input makes this fail. The engine-level undo and redo check, which re-answers over the
    /// socket after a real Undo, is DriverAgreementTests'. What this test pins is the one way the check
    /// itself can go wrong: a log that already holds an undone range must be measured as its effective log.
    /// </summary>
    [Fact]
    public async Task An_undo_to_any_dice_bearing_sequence_keeps_the_earlier_dice()
    {
        var (scenario, loop, _, driver) = await Played();
        await using var _ = driver;
        Assert.True(Invariants.Invariants.UndoKeepsTheEarlierDice(loop.Log, scenario).Held);

        // Dice, an undo before them, then fresh dice: the first set is undone and must not count as the game's.
        var first = loop.Log.First(e => e.Payload is StepCompleted { Rolls.Count: > 0 });
        var log = loop.Log.TakeWhile(e => e.Seq <= first.Seq).ToList();
        log.Add(Next(log, new Undone(first.Seq - 1)));
        var original = (StepCompleted)first.Payload;
        var other = original.Rolls[0] with { Dice = [new Die(6, 6, true)] };
        log.Add(Next(log, original with { Rolls = [other] }));
        var result = Invariants.Invariants.UndoKeepsTheEarlierDice(log, scenario);
        Assert.True(result.Held, result.Detail);
    }

    [Fact]
    public async Task The_ask_invariant_fails_when_a_team_the_ask_did_not_address_answers()
    {
        var (scenario, loop, _, driver) = await Played();
        await using var _ = driver;
        var ask = loop.Log.Select(e => e.Payload).OfType<AskOpened>().First().Ask;
        var stranger = Guid.NewGuid();
        var forged = loop.Log.Append(Next(loop.Log, new AskAnswered(ask.Id, stranger, null, false))).ToList();
        var result = Invariants.Invariants.EveryAskAnsweredByAnAddressedTeam(forged);
        Assert.False(result.Held);
        Assert.Contains(stranger.ToString("N"), result.Detail);

        var unopened = loop.Log.Append(Next(loop.Log, new AskAnswered(Guid.NewGuid(), scenario.TeamIds[0], null, false))).ToList();
        Assert.False(Invariants.Invariants.EveryAskAnsweredByAnAddressedTeam(unopened).Held);
    }

    [Fact]
    public async Task The_slab_invariant_fails_off_the_slab_and_on_a_move_from_somewhere_the_model_was_not()
    {
        var (scenario, loop, _, driver) = await Played();
        await using var _ = driver;
        var model = scenario.Board.Armies[0].Snapshot.Units[0].Models[0].Id;
        var size = scenario.Board.Table.Size;
        Location At(double x, double y) => new OnTable(new Placement(new Point3(x, y, 0), new Yaw(0)));

        // The model starts on the shelf, so a move that says it left the table lies about where it was.
        var invented = new List<GameEvent> { new(1, null, new ModelsMoved([new ModelRelocation(model, At(1, 1), At(2, 2))]), null) };
        var lied = Invariants.Invariants.NoModelInTwoPlacesOrOffTheSlab(invented, scenario);
        Assert.False(lied.Held);
        Assert.Contains("but it was at", lied.Detail);

        var off = new List<GameEvent> { new(1, null, new ModelsMoved([new ModelRelocation(model, new OnShelf(), At(size.Width + 1, 2))]), null) };
        var result = Invariants.Invariants.NoModelInTwoPlacesOrOffTheSlab(off, scenario);
        Assert.False(result.Held);
        Assert.Contains("off a", result.Detail);

        var unknown = new List<GameEvent> { new(1, null, new ModelsMoved([new ModelRelocation(Guid.NewGuid(), new OnShelf(), At(2, 2))]), null) };
        Assert.False(Invariants.Invariants.NoModelInTwoPlacesOrOffTheSlab(unknown, scenario).Held);
    }

    [Fact]
    public void The_comparer_names_what_differs()
    {
        var scenario = ScenarioCompiler.Compile(ScenarioCatalog.Get("skirmish"));
        var a = Projection.Initial(scenario.Board, scenario.Info);
        var applier = new EventApplier(scenario.Board, scenario.Info);
        var model = scenario.Board.Armies[0].Snapshot.Units[0].Models[0].Id;
        applier.Apply(new GameEvent(1, null, new WoundsSet(model, 2), null));
        var differences = ProjectionComparer.Differences(a, applier.Projection);
        Assert.Contains(differences, d => d.Contains("LastSeq"));
        Assert.Contains(differences, d => d.Contains("Wounds"));
    }

    [Fact]
    public async Task Mid_run_assertion_throws_with_every_failure_named()
    {
        var (scenario, loop, _, driver) = await Played();
        await using var _ = driver;
        MidRun.Assert(await driver.ProjectionAsync(CancellationToken.None), loop.Log, scenario);   // does not throw
        var forged = Forge(loop.Log, new RoundStarted(9, scenario.TeamIds, []));
        var thrown = Assert.Throws<InvariantViolatedException>(() =>
            MidRun.Assert(Replay.To(scenario.Board, scenario.Info, forged, forged[^1].Seq), forged, scenario));
        Assert.Contains("round", thrown.Message);
    }

    [Fact]
    public void The_comparer_sees_a_difference_in_the_end()
    {
        var c = ScenarioCompiler.Compile(ScenarioCatalog.Get("stalemate"));
        var ended = new EventApplier(c.Board, c.Info);
        ended.Apply(new GameEvent(1, null, new GameEnded("over", [c.TeamIds[0]]), null));
        var open = new EventApplier(c.Board, c.Info);
        open.Apply(new GameEvent(1, null, new ScoreSet(c.TeamIds[0], 0), null));
        Assert.Contains(ProjectionComparer.Differences(ended.Projection, open.Projection), d => d.StartsWith("Ended"));
    }

    static GameEvent E(long seq, EventPayload p, Guid? actor = null) => new(seq, actor, p, null);

    [Fact]
    public void Nothing_the_engine_writes_follows_the_end_until_a_round_is_started_by_hand()
    {
        var team = Guid.CreateVersion7(); var player = Guid.CreateVersion7();
        var held = Invariants.Invariants.NothingAdvancesAfterTheEnd([
            E(1, new GameEnded("over", [team])), E(2, new ScoreSet(team, 3), player),
            E(3, new RoundStarted(5, [team], []), player), E(4, new TurnStarted(team))]);
        Assert.True(held.Held, held.Detail);

        var broken = Invariants.Invariants.NothingAdvancesAfterTheEnd([E(1, new GameEnded("over", [team])), E(2, new TurnStarted(team))]);
        Assert.False(broken.Held);
        Assert.Contains("seq 2", broken.Detail);

        var undone = Invariants.Invariants.NothingAdvancesAfterTheEnd([E(1, new ScoreSet(team, 0), player), E(2, new GameEnded("over", [])), E(3, new Undone(1), player), E(4, new TurnStarted(team))]);
        Assert.True(undone.Held, undone.Detail);                                                 // an undone end ends nothing
    }

    [Fact]
    public void The_comparer_sees_a_difference_in_control()
    {
        var c = ScenarioCompiler.Compile(ScenarioCatalog.Get("stalemate"));
        var held = new EventApplier(c.Board, c.Info);
        held.Apply(new GameEvent(1, null, new ObjectiveControlSet(Guid.CreateVersion7(), c.TeamIds[0]), null));
        var none = new EventApplier(c.Board, c.Info);
        none.Apply(new GameEvent(1, null, new ScoreSet(c.TeamIds[0], 0), null));
        Assert.Contains(ProjectionComparer.Differences(held.Projection, none.Projection), d => d.StartsWith("Control"));
    }

    [Fact]
    public void Control_names_only_a_marker_the_game_holds_and_a_team_it_has()
    {
        var c = ScenarioCompiler.Compile(ScenarioCatalog.Get("objectives"));
        var setup = c.Board.Table.Markers[0].Id;
        Assert.True(Invariants.Invariants.ControlFollowsTheMarkers([
            E(1, new RoundEnded(1, [new ObjectiveControlSet(setup, c.TeamIds[0])])),
            E(2, new MarkerMoved(setup, new Tabletop.Geometry.Point3(5, 5, 0), new Tabletop.Geometry.Yaw(0))), E(3, new ObjectiveControlSet(setup, null), Guid.CreateVersion7())], c).Held);

        var unknown = Invariants.Invariants.ControlFollowsTheMarkers([E(1, new ScoreSet(c.TeamIds[0], 0)),
            E(2, new RoundEnded(1, [new ObjectiveControlSet(Guid.CreateVersion7(), c.TeamIds[0])]))], c);
        Assert.False(unknown.Held);
        Assert.Contains("seq 2", unknown.Detail);

        Assert.False(Invariants.Invariants.ControlFollowsTheMarkers([E(1, new ObjectiveControlSet(setup, Guid.CreateVersion7()))], c).Held);
    }

    [Fact]
    public void A_jump_keeps_to_what_its_ask_offered()
    {
        var (model, team) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        static ModelRelocation Go(Guid m, double from, double to) => new(m, At(from), At(to));
        static OnTable At(double x) => new(new Tabletop.Geometry.Placement(new Tabletop.Geometry.Point3(x, 5, 0), new Tabletop.Geometry.Yaw(0)));
        InvariantResult Of(MoveRegion legal, params IReadOnlyList<ModelsMoved>[] segments)
        {
            var frame = Guid.CreateVersion7();
            var log = segments.SelectMany(changes => new EventPayload[]
            {
                new AskOpened(new Ask(Guid.CreateVersion7(), "move", "Move", [team], legal, false, false, null, null) with { FrameId = frame }),
                new StepCompleted(frame, "move", new Destinations([Go(model, 0, 1)]), [], changes),
            }).Select((p, i) => E(i + 1, p)).ToList();
            return Invariants.Invariants.JumpsKeepToTheirOffer(log);
        }
        var ethereal = new MoveRegion([model], 12, [], [], null, Jumps: [new JumpOffer("Ethereal", 6, 6, [model])]);
        var held = Of(ethereal, [new ModelsMoved([Go(model, 0, 4)]), new ModelsMoved([Go(model, 4, 10)], "Ethereal"), new ModelsMoved([Go(model, 10, 12)])]);
        Assert.True(held.Held, held.Detail);
        Assert.True(Of(ethereal, [new ModelsMoved([Go(model, 0, 12)])]).Held);                                       // not taken: the whole walk

        Assert.Contains("jumped 7.000", Of(ethereal, [new ModelsMoved([Go(model, 0, 7)], "Ethereal")]).Detail);
        Assert.Contains("walked 7.000", Of(ethereal, [new ModelsMoved([Go(model, 0, 7)]), new ModelsMoved([Go(model, 7, 9)], "Ethereal")]).Detail);
        Assert.Contains("did not offer", Of(ethereal, [new ModelsMoved([Go(model, 0, 2)], "Teleport")]).Detail);
        Assert.Contains("twice", Of(ethereal, [new ModelsMoved([Go(model, 0, 2)], "Ethereal")], [new ModelsMoved([Go(model, 2, 4)], "Ethereal")]).Detail);
        Assert.Contains("walked 7.000", Of(new MoveRegion([model], 12, [], [], null, Slowed: new Dictionary<Guid, double> { [model] = 6 }), [new ModelsMoved([Go(model, 0, 7)])]).Detail);
    }
}
