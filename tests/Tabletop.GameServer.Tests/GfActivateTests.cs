using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Dispatch;
using Tabletop.Engine.Scheduler;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;
using Refused = Tabletop.Engine.Dispatch.Refused;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// #133: "Expected order: activate, wave step (move), declare actions, resolve." A unit with a rule at activation-start ("When this unit is activated,
/// you may move all models with this rule in it by up to D3"") is offered Activate; its move comes first, and its action is asked from where it stands.
/// Played through the scheduler. One model a unit on a 1.26" base, so the gap is x2 - x1 - 1.26.
/// </summary>
public class GfActivateTests
{
    static Sim Game(string rules, IReadOnlyList<Unit> mine, IReadOnlyList<Unit> theirs, double x1, double x2, int[]? dice = null, IReadOnlyList<TerrainPlacement>? terrain = null,
        Enforcement enforcement = Enforcement.Strict)
    {
        var (game, props) = rules == RuleSets.Aof36Id ? (GrimdarkFutureRules.Aof36, TestProperties.CoreAof) : rules == RuleSets.Gf360Id ? (GrimdarkFutureRules.V360, TestProperties.Core36) : (GrimdarkFutureRules.V351, TestProperties.Core);
        var sim = new Sim(State(mine, theirs, x1: x1, x2: x2, enforcement: enforcement, terrain: terrain).Under(rules), game, props,
            new ScriptedDice(dice ?? Enumerable.Repeat(4, 200).ToArray()), new AlternatingActivationScheduler(props));
        // On the table: State stands its rows off the table's near edge.
        sim.Append([new ModelsMoved(sim.State.Projection.Models.Values.Where(m => m.Location is OnTable).Select(m =>
            new ModelRelocation(m.Id, m.Location, new OnTable(((OnTable)m.Location).Placement is var p ? p with { Position = p.Position with { Y = p.Position.Y + 40 } } : p))).ToList()),
            new RoundStarted(1, [Samples.Team1, Samples.Team2], []), new PhaseStarted(SchedulerBase.RoundsPhase)]);
        sim.Run();
        return sim;
    }

    static Unit Walker(string? rule, int models = 1) => Unit("A", "4+", "4+", [], models, rule is null ? [] : [P(rule)], Melee("Fist", 1));
    static Unit Enemy(string name = "E") => Unit(name, "4+", "4+", [], 1, [], Melee("Fist", 1));

    static IReadOnlyList<string> Offered(Sim sim, Guid unit) =>
        ((Options)sim.AskFor(Samples.Team1).Legal).Choices.Where(c => c.Pieces.Contains(unit)).Select(c => c.Id[33..]).ToList();
    static void Pick(Sim sim, Guid unit, string action) => sim.Answer(Samples.Team1, new Chosen(ActivationOption.Id(unit, action)));

    static Destinations By(Sim sim, Unit unit, double dx, double dy = 0) => new(unit.Models.Select(m =>
    {
        var at = ((OnTable)sim.Model(m.Id).Location).Placement;
        return new ModelRelocation(m.Id, sim.Model(m.Id).Location, new OnTable(at with { Position = at.Position with { X = at.Position.X + dx, Y = at.Position.Y + dy } }));
    }).ToList());

    static void Step(Sim sim, Unit unit, string rule, double dx)
    {
        Pick(sim, unit.Id, ActivationOption.Activate);
        sim.Answer(Samples.Team1, new Chosen($"{rule}|{unit.Id:N}"));
        sim.Answer(Samples.Team1, By(sim, unit, dx));
    }

    /// <summary>Passes or takes the first legal answer until the team has the activate Ask again, or none is open.</summary>
    static void Finish(Sim sim)
    {
        for (var i = 0; i < 100; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.First(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
            if (open.Ask is { FrameId: null }) return;
            sim.Answer(open.Ask.Teams.First(t => !open.Answers.ContainsKey(t)), open.Ask.AllowPass ? new Passed() : open.Ask.Legal switch
            {
                Options o => new Chosen(o.Choices[^1].Id),
                Allocation al => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                PieceSelection p => new SelectedPieces([p.Eligible[0]]),
                _ => new Passed(),
            });
        }
        Assert.Fail("the activation did not end");
    }

    [Theory]
    [InlineData(RuleSets.Aof36Id, "Wave-Step")]
    [InlineData(RuleSets.Gf360Id, "Rapid Blink")]
    [InlineData(RuleSets.Gf351Id, "Rapid Blink")]
    public void The_unit_moves_first_and_then_declares_a_charge_the_move_brought_into_reach(string rules, string rule)
    {
        var a = Walker(rule); var e = Enemy();
        var sim = Game(rules, [a], [e], x1: 10, x2: 24.5);                                   // 13.24" apart
        Assert.Equal([ActivationOption.Activate], Offered(sim, a.Id));
        Step(sim, a, rule, 2);                                                               // a 4 is D3 2
        var ask = sim.AskFor(Samples.Team1);
        Assert.Equal((AskQuestions.Activate, "Pick an action"), (ask.Question, ask.Prompt));
        Assert.Equal([GfNames.Hold, GfNames.Advance, GfNames.Rush, GfNames.Charge], Offered(sim, a.Id));
        Assert.Empty(sim.Unit(a.Id).Actions);
        Pick(sim, a.Id, GfNames.Charge);
        Assert.Equal([GfNames.Charge], sim.Unit(a.Id).Actions);
        Assert.Equal("charge_target", sim.AskFor(Samples.Team1).Question);                     // no second activation-start window
        sim.Answer(Samples.Team1, new SelectedPieces([e.Id]));
        sim.Answer(Samples.Team1, By(sim, a, 11.24));
        Assert.Contains(sim.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.Melee);
        Finish(sim);
        Assert.Single(sim.Emitted.OfType<TurnEnded>());
        Assert.Equal([Samples.Team2], sim.State.Projection.OpenAsks.Values.Single().Ask.Teams);
    }

    [Fact]
    public void Declining_the_move_goes_on_to_the_action()
    {
        var a = Walker("Wave-Step");
        var sim = Game(RuleSets.Aof36Id, [a], [Enemy()], x1: 10, x2: 24.5);
        Pick(sim, a.Id, ActivationOption.Activate);
        sim.Answer(Samples.Team1, new Passed());
        Assert.DoesNotContain(GfNames.Charge, Offered(sim, a.Id));
        Pick(sim, a.Id, GfNames.Hold);
        Finish(sim);
        Assert.Equal([GfNames.Hold], sim.Unit(a.Id).Actions);
    }

    [Fact]
    public void A_unit_without_such_a_rule_is_offered_its_actions_at_once()
    {
        var a = Walker(null);
        Assert.Equal([GfNames.Hold, GfNames.Advance, GfNames.Rush], Offered(Game(RuleSets.Aof36Id, [a], [Enemy()], x1: 10, x2: 40), a.Id));
        Assert.Equal([GfNames.Hold, GfNames.Advance, GfNames.Rush], Offered(Game(RuleSets.Gf360Id, [a = Walker("Teleport")], [Enemy()], x1: 10, x2: 40), a.Id));
    }

    [Fact]
    public void A_shaken_unit_idles_with_no_move()
    {
        var a = Walker("Wave-Step");
        var sim = Game(RuleSets.Aof36Id, [a], [Enemy()], x1: 10, x2: 40);
        sim.State.Applier.Apply(new GameEvent(sim.State.Projection.LastSeq + 1, null, new ConditionSet(new Subject(SubjectKind.Unit, a.Id), GfNames.Shaken, true), null));
        Assert.Equal([ActivationOption.Idle], GfActivate.Choices(sim.State, TestProperties.CoreAof, sim.Unit(a.Id), [GfNames.Hold]).Actions);
    }

    /// <summary>"usage_count activation" counts from the activation's start, which is now before its action is recorded.</summary>
    [Fact]
    public void The_move_is_offered_every_round_and_once_in_each()
    {
        var a = Walker("Wave-Step"); var e = Enemy();
        var sim = Game(RuleSets.Aof36Id, [a], [e], x1: 10, x2: 40);
        for (var round = 1; round <= 2; round++)
        {
            Assert.Equal(round, sim.State.Projection.Scheduler.Round);
            Assert.Equal([ActivationOption.Activate], Offered(sim, a.Id));
            Step(sim, a, "Wave-Step", 1);
            Assert.Equal("Pick an action", sim.AskFor(Samples.Team1).Prompt);                    // used: not offered twice
            Pick(sim, a.Id, GfNames.Hold);
            Finish(sim);
            sim.Answer(Samples.Team2, new Chosen(ActivationOption.Id(e.Id, GfNames.Hold)));
            Finish(sim);
            sim.Answer(Samples.Team1, new Confirmed());                                          // end the round
        }
        Assert.Equal(2, sim.Emitted.OfType<SequenceStarted>().Count(s => s.Sequence == GfNames.RepositionSeq));
    }

    [Fact]
    public void Undo_after_the_action_returns_to_the_action_keeping_the_move_and_undo_again_returns_the_move()
    {
        var a = Walker("Wave-Step"); var m = a.Models[0].Id;
        var sim = Game(RuleSets.Aof36Id, [a], [Enemy()], x1: 10, x2: 24.5);
        double X() => ((OnTable)sim.Model(m).Location).Placement.Position.X;
        // As the clients undo (UndoPlan): to the event before the last player action.
        void Undo()
        {
            var live = EventApplier.EffectiveLog(sim.State.Applier.Log).ToList();
            var at = live.FindLastIndex(e => e.Actor is not null && e.Payload is not AskClosed);
            Assert.IsNotType<Refused>(sim.Dispatch(new Undo(live[at - 1].Seq), Samples.P1, Samples.Team1));
            sim.Run();
        }
        Step(sim, a, "Wave-Step", 2);
        var step = X();
        Pick(sim, a.Id, GfNames.Charge);
        Undo();
        Assert.Equal("Pick an action", sim.AskFor(Samples.Team1).Prompt);
        Assert.Equal(step, X());
        Assert.Empty(sim.Unit(a.Id).Actions);
        Pick(sim, a.Id, GfNames.Rush);                                                          // another action now
        Undo();
        Undo();
        Assert.Equal(2, Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).Allowance);      // the same roll, the move open again
        Assert.Equal(step - 2, X());
        Undo();
        Assert.Equal(AskQuestions.React, sim.AskFor(Samples.Team1).Question);
        Undo();
        Assert.Equal([ActivationOption.Activate], Offered(sim, a.Id));
        Step(sim, a, "Wave-Step", 2);
        Pick(sim, a.Id, GfNames.Charge);
        Assert.Equal([GfNames.Charge], sim.Unit(a.Id).Actions);
    }

    /// <summary>The first move may end within 1" of another unit; the activation may not. 2" apart, then 0.8".</summary>
    [Theory]
    [InlineData(RuleSets.Aof36Id, "Wave-Step")]
    [InlineData(RuleSets.Gf360Id, "Rapid Blink")]
    [InlineData(RuleSets.Gf351Id, "Rapid Blink")]
    public void The_move_may_end_within_one_inch_but_the_activation_may_not(string rules, string rule)
    {
        var a = Walker(rule); var e = Enemy();
        var sim = Game(rules, [a], [e], x1: 10, x2: 13.26);
        Step(sim, a, rule, 1.2);
        Assert.Contains(GfNames.CloseByStart, sim.Unit(a.Id).Conditions);
        Assert.Equal([GfNames.Advance, GfNames.Rush, GfNames.Charge], Offered(sim, a.Id));         // no Hold
        Pick(sim, a.Id, GfNames.Advance);
        var ask = sim.AskFor(Samples.Team1);
        Assert.False(ask.AllowPass);
        foreach (var dx in new[] { 0, -0.1 })
            Assert.IsType<Refused>(sim.Dispatch(new AnswerAsk(ask.Id, By(sim, a, dx)), Samples.P1, Samples.Team1));
        sim.Answer(Samples.Team1, By(sim, a, -0.3));
        Assert.DoesNotContain(GfNames.CloseByStart, sim.Unit(a.Id).Conditions);
        Finish(sim);
        Assert.Single(sim.Emitted.OfType<TurnEnded>());
    }

    [Fact]
    public void A_unit_within_one_inch_after_its_move_may_charge()
    {
        var a = Walker("Wave-Step"); var e = Enemy();
        var sim = Game(RuleSets.Aof36Id, [a], [e], x1: 10, x2: 13.26);
        Step(sim, a, "Wave-Step", 1.2);
        Pick(sim, a.Id, GfNames.Charge);
        sim.Answer(Samples.Team1, new SelectedPieces([e.Id]));
        sim.Answer(Samples.Team1, By(sim, a, 0.8));
        Assert.Contains(sim.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.Melee);
        Finish(sim);
        Assert.DoesNotContain(GfNames.CloseByStart, sim.Unit(a.Id).Conditions);
    }

    [Fact]
    public void A_model_left_behind_within_one_inch_is_refused_too()
    {
        var a = Walker("Wave-Step", models: 2); var e = Unit("E", "4+", "4+", [], 2, [], Melee("Fist", 1));   // two rows facing, 2" apart
        var sim = Game(RuleSets.Aof36Id, [a], [e], x1: 10, x2: 13.26);
        Step(sim, a, "Wave-Step", 1.2);
        Pick(sim, a.Id, GfNames.Advance);
        var ask = sim.AskFor(Samples.Team1);
        var alone = By(sim, a, -0.5) is var both ? both with { Moves = [both.Moves[0]] } : null;   // only one model moves away
        var refused = Assert.IsType<Refused>(sim.Dispatch(new AnswerAsk(ask.Id, alone!), Samples.P1, Samples.Team1));
        Assert.Contains("must leave it", refused.Detail);
    }

    /// <summary>A unit that could not get clear afterwards keeps the 1" on the move itself: one held to Hold.</summary>
    [Fact]
    public void A_unit_that_may_only_hold_keeps_one_inch_on_the_move_itself()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Rapid Blink"), P("Artillery")], Melee("Fist", 1));
        var sim = Game(RuleSets.Gf351Id, [a], [Enemy()], x1: 10, x2: 13.26);
        Pick(sim, a.Id, ActivationOption.Activate);
        sim.Answer(Samples.Team1, new Chosen($"Rapid Blink|{a.Id:N}"));
        var ask = sim.AskFor(Samples.Team1);
        Assert.Equal(1, Assert.IsType<MoveRegion>(ask.Legal).Separation);
        Assert.IsType<Refused>(sim.Dispatch(new AnswerAsk(ask.Id, By(sim, a, 1.2)), Samples.P1, Samples.Team1));
    }

    /// <summary>3.5.1 Rapid Blink places: over a wall it cannot walk back across, the 1" holds.</summary>
    [Fact]
    public void A_placement_with_no_way_back_keeps_one_inch()
    {
        var a = Walker("Rapid Blink");
        var wall = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("wood"), new Point3(10.8, 21.5, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(0.1, 40), new Point2(0, 0), new Yaw(0), 0, 3, TerrainDeclarations.Impassable, null))]);
        var sim = Game(RuleSets.Gf351Id, [a], [Enemy()], x1: 10, x2: 13.5, terrain: [wall]);
        Pick(sim, a.Id, ActivationOption.Activate);
        sim.Answer(Samples.Team1, new Chosen($"Rapid Blink|{a.Id:N}"));
        var ask = sim.AskFor(Samples.Team1);
        var refused = Assert.IsType<Refused>(sim.Dispatch(new AnswerAsk(ask.Id, By(sim, a, 1.6)), Samples.P1, Samples.Team1));   // 0.64" from the enemy
        Assert.Contains("no way back", refused.Detail);
    }

    [Theory]
    [InlineData(RuleSets.Aof36Id, "Wave-Step")]
    [InlineData(RuleSets.Gf360Id, "Rapid Blink")]
    [InlineData(RuleSets.Gf351Id, "Rapid Blink")]
    public void The_move_keeps_the_unit_in_coherency(string rules, string rule)
    {
        var a = Walker(rule, models: 2);                                                       // bases 0.24" apart
        var sim = Game(rules, [a], [Enemy()], x1: 10, x2: 40);
        Pick(sim, a.Id, ActivationOption.Activate);
        sim.Answer(Samples.Team1, new Chosen($"{rule}|{a.Id:N}"));
        var ask = sim.AskFor(Samples.Team1);
        var apart = By(sim, a, 0, 2) is var both ? both with { Moves = [both.Moves[1]] } : null;    // one model alone, 2.24" off
        Assert.IsType<Refused>(sim.Dispatch(new AnswerAsk(ask.Id, apart!), Samples.P1, Samples.Team1));
    }

    [Fact]
    public void Coordinate_opens_the_other_units_activation_the_same_way()
    {
        var first = Unit("C", "4+", "4+", [], 1, [P("Coordinate")], Melee("Fist", 1));
        var a = Walker("Rapid Blink");
        var sim = Game(RuleSets.Gf360Id, [first, a], [Enemy()], x1: 10, x2: 40);
        Pick(sim, first.Id, GfNames.Hold);
        Assert.Equal("coordinate", sim.AskFor(Samples.Team1).Question);
        Assert.Equal([ActivationOption.Activate], Offered(sim, a.Id));
        Step(sim, a, "Rapid Blink", 2);
        Pick(sim, a.Id, GfNames.Hold);
        Finish(sim);
        Assert.Equal([GfNames.Hold], sim.Unit(a.Id).Actions);
        Assert.Single(sim.Emitted.OfType<TurnEnded>());
    }

    [Fact]
    public void An_activation_abandoned_before_its_action_counts_as_taken()
    {
        var a = Walker("Wave-Step"); var e = Enemy();
        var sim = Game(RuleSets.Aof36Id, [a], [e], x1: 10, x2: 40, enforcement: Enforcement.Silent);
        Pick(sim, a.Id, ActivationOption.Activate);
        Assert.IsNotType<Refused>(sim.Dispatch(new AbandonSequence(sim.State.Projection.Stack[^1].Id), Samples.P1, Samples.Team1));
        sim.Run();
        Assert.Equal([ActivationOption.Idle], sim.Unit(a.Id).Actions);
        Assert.Equal([Samples.Team2], sim.State.Projection.OpenAsks.Values.Single().Ask.Teams);
    }

    [Fact]
    public void An_instinctive_unit_must_attack_what_it_can_reach_after_its_move()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Rapid Blink"), P("Instinctive")], Melee("Fist", 1)); var e = Enemy();
        var sim = Game(RuleSets.Gf360Id, [a], [e], x1: 10, x2: 24.5);
        Step(sim, a, "Rapid Blink", 2);
        Assert.Equal([GfNames.Charge], Offered(sim, a.Id));
        Assert.DoesNotContain(GfNames.InstinctiveCondition, sim.Unit(a.Id).Conditions);
        Pick(sim, a.Id, GfNames.Charge);
        Assert.Contains(GfNames.InstinctiveCondition, sim.Unit(a.Id).Conditions);
    }

    /// <summary>One dangerous terrain test as the unit activates, none again as its action starts.</summary>
    [Theory]
    [InlineData(RuleSets.Gf351Id)]
    [InlineData(RuleSets.Gf360Id)]
    public void Activating_in_dangerous_terrain_tests_once(string rules)
    {
        var a = Walker("Rapid Blink"); var at = 40 + 1.5 - 20;
        var swamp = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("wood"), new Point3(10, at, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(6, 6), new Point2(0, 0), new Yaw(0), 0, 3, TerrainDeclarations.Dangerous, null))]);
        var sim = Game(rules, [a], [Enemy()], x1: 10, x2: 40, terrain: [swamp]);
        Pick(sim, a.Id, ActivationOption.Activate);
        sim.Answer(Samples.Team1, new Passed());
        Pick(sim, a.Id, GfNames.Rush);
        Assert.Equal("move", sim.AskFor(Samples.Team1).Question);
        Assert.Single(sim.Emitted.OfType<SequenceStarted>(), s => s.Sequence is GfNames.DangerousTerrain or GfNames.DangerousTerrain36);
    }
}
