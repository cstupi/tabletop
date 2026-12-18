using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Engine;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// OprCore.MarksActivationMoves (AoF 3.6.1 rules diff → ruling 4; GF 3.6 books' Sturdy and Guarded, "activated but didn't move"): "haven't activated and moved during their activation this round" is false once a
/// model of the unit was relocated by a move applied inside the unit's own activation. A Hold, a move outside the activation (a charged unit's close-in,
/// a consolidation) and a move answered in place do not count; the condition clears as a round starts. Grimdark Future 3.6 writes it too; 3.5.1 writes none.
/// </summary>
public class GfAofActivatedAndMovedTests
{
    static readonly PropertySetDocument AofDocument = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Aof36Id);
    static readonly PropertySet AofCore = PropertiesJson.ToSet(AofDocument, Guid.CreateVersion7);

    static Sim Aof(GameState state, PropertySet? props = null, params int[] dice) =>
        new(state.Under(RuleSets.Aof36Id), GrimdarkFutureRules.Aof36, props ?? AofCore, new ScriptedDice(dice.Length == 0 ? [4] : dice));

    static Sim Game(string rules, GameState state, params int[] dice) => rules == RuleSets.Aof36Id ? Aof(state, null, dice) : Sim.Gf(rules, state, dice);

    static IReadOnlyList<EventPayload> Act(Sim sim, Guid unit, string sequence, string action)
    {
        sim.Append([new ActionRecorded(unit, action)]);
        return sim.Start(sequence, new SequenceContext(unit, [], [], action));
    }

    static Destinations By(Sim sim, IEnumerable<Guid> models, double dx) =>
        new(models.Select(id => { var at = ((OnTable)sim.Model(id).Location).Placement; return new ModelRelocation(id, sim.Model(id).Location, new OnTable(at with { Position = at.Position with { X = at.Position.X + dx } })); }).ToList());

    static bool Marked(Sim sim, Guid unit) => sim.Unit(unit).Conditions.Contains(GfNames.ActivatedAndMoved);
    /// <summary>The state changes of the events, a step's own included.</summary>
    static IEnumerable<StateChange> Changes(IEnumerable<EventPayload> log) =>
        log.SelectMany(e => e is StepCompleted s ? s.Changes : e is StateChange c ? [c] : []);
    static bool Written(IEnumerable<EventPayload> log) => Changes(log).OfType<ConditionSet>().Any(c => c.Condition == GfNames.ActivatedAndMoved);

    /// <summary>Answer the open Asks until `until` holds, or until none is open when it is not given.</summary>
    static void Drain(Sim sim, Func<Sim, bool>? until = null)
    {
        for (var i = 0; i < 80 && until?.Invoke(sim) != true; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
            if (open is null) break;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            sim.Answer(team, open.Ask switch
            {
                { Question: "strike_back" } => new Chosen("strike"),
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                { AllowPass: true } => new Passed(),
                { Legal: Options o } => new Chosen(o.Choices.Any(c => c.Id == "pass") ? "pass" : o.Choices[0].Id),
                _ => new Passed(),
            });
        }
        if (until is not null) Assert.True(until(sim));
        else Assert.DoesNotContain(sim.State.Projection.OpenAsks.Values, a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
    }

    [Theory]
    [InlineData(RuleSets.Aof36Id, true)]
    [InlineData(RuleSets.Gf360Id, true)]
    [InlineData(RuleSets.Gf351Id, false)]
    public void An_Advance_in_its_activation_marks_the_unit(string rules, bool marked)
    {
        var a = Unit("A", "4+", "4+", [], 2, []);
        var sim = Game(rules, State([a], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12));
        Act(sim, a.Id, GfNames.AdvanceSeq, GfNames.Advance);
        Assert.Equal("move", sim.AskFor(Samples.Team1).Question);
        sim.Answer(Samples.Team1, By(sim, a.Models.Select(m => m.Id), 4));
        Assert.Equal(marked, Marked(sim, a.Id));
        Assert.Contains(GfNames.MovedThisRound, sim.Unit(a.Id).Conditions);
        Assert.Equal(marked, Written(sim.State.Applier.Log.Select(e => e.Payload)));     // a 3.5.1 log holds no ConditionSet naming it
    }

    [Fact]
    public void A_Hold_does_not_mark()
    {
        var a = Unit("A", "4+", "4+", [], 1, [], Gun("Rifle", "24\"", 1));
        var e = Unit("E", "4+", "4+", [], 1, []);
        var sim = Aof(State([a], [e], x1: -6, x2: 6), null, 1);                                       // every die a 1: the shot misses
        Act(sim, a.Id, GfNames.HoldSeq, GfNames.Hold);
        sim.Answer(Samples.Team1, new Chosen("shoot"));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { [Assert.Single(((Assignment)sim.AskFor(Samples.Team1).Legal).Items).Id] = e.Id }));
        Drain(sim);
        Assert.Contains(sim.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.Shooting);
        Assert.Empty(sim.State.Projection.Stack);
        Assert.False(Marked(sim, a.Id));
    }

    /// <summary>A one-model charger into the first of three defenders: the other two close in 3" (p.9), outside their own activation.</summary>
    static (Sim Sim, Tabletop.Content.Unit Charger, Tabletop.Content.Unit Defender) Charged(Tabletop.Content.Unit charger, int[] dice)
    {
        var defender = Unit("D", "4+", "4+", [], 3, [], Melee("Hammer", 1));
        var sim = Aof(State([charger], [defender], x1: -6, x2: 0), null, dice);
        Act(sim, charger.Id, GfNames.ChargeSeq, GfNames.Charge);
        sim.Answer(Samples.Team1, new SelectedPieces([defender.Id]));
        var at = ((OnTable)sim.Model(defender.Models[0].Id).Location).Placement.Position;
        sim.Answer(Samples.Team1, new Destinations([new ModelRelocation(charger.Models[0].Id, sim.Model(charger.Models[0].Id).Location, new OnTable(new Placement(at with { X = at.X - 1.3 }, new Yaw(0))))]));
        Assert.True(Marked(sim, charger.Id));
        var close = sim.AskFor(Samples.Team2);
        Assert.Equal(GfNames.ChargeCloseIn, Assert.IsType<MoveRegion>(close.Legal).Allowance);
        sim.Answer(Samples.Team2, By(sim, defender.Models.Skip(1).Select(m => m.Id), -1));
        Assert.Contains(Changes(sim.Emitted).OfType<ModelsMoved>(), m => m.Moves.Any(r => r.ModelId == defender.Models[1].Id));
        return (sim, charger, defender);
    }

    [Fact]
    public void A_charged_units_close_in_does_not_mark_it()
    {
        var (sim, charger, defender) = Charged(Unit("C", "4+", "4+", [], 1, [], Melee("CCW", 1)), [1]);
        Assert.False(Marked(sim, defender.Id));
        Assert.True(Marked(sim, charger.Id));
    }

    [Fact]
    public void A_consolidation_of_the_charger_keeps_its_mark_and_gives_the_defender_none()
    {
        // Every die a 1: nobody hits, nobody falls, the charger falls back 1".
        var (sim, charger, defender) = Charged(Unit("C", "4+", "4+", [], 1, [], Melee("CCW", 1)), [1]);
        Drain(sim, until: s => s.AskForOrNull(Samples.Team1) is { Question: "move" });
        sim.Answer(Samples.Team1, By(sim, [charger.Models[0].Id], -1));
        Drain(sim);
        Assert.True(Marked(sim, charger.Id));
        Assert.False(Marked(sim, defender.Id));

        // The charger destroyed: the defender consolidates 3" inside the charger's activation.
        // The charger's die misses (1), the strike back hits (6, 6, 6) and the charger's blocks fail (1, 1, 1).
        var (lost, weak, held) = Charged(Unit("C", "4+", "4+", [], 1, [], Melee("CCW", 1)), [1, 6, 6, 6, 1, 1, 1, 1]);
        Drain(lost, until: s => s.AskForOrNull(Samples.Team2) is { Question: "move" });
        Assert.Equal(0, lost.Alive(weak.Id));
        lost.Answer(Samples.Team2, By(lost, held.Models.Select(m => m.Id), -2));
        Drain(lost);
        Assert.False(Marked(lost, held.Id));
    }

    static readonly EntryDocument Hop = new("Hop", CatalogKind.Model, false, Aggregation.All, null, null, "Hop.", null,
        [new EffectDocument(EffectSubject.Self, 10, EffectKind.Move, null, null, null, null, null, null, null, 3, false, null, null, null, EffectDuration.Interaction,
            [new ConditionDocument(ConditionKind.AtPoint, null, Comparison.Eq, null, [GfNames.ActivationStart])], [])]);
    static readonly PropertySet AofHop = PropertiesJson.ToSet(AofDocument with { Entries = [.. AofDocument.Entries, Hop] }, Guid.CreateVersion7);

    /// <summary>A Hold whose activation-start offers Hop; the move Ask open.</summary>
    static (Sim Sim, Tabletop.Content.Unit Unit) Hopping()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Hop")]);
        var sim = Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12), AofHop);
        Act(sim, a.Id, GfNames.HoldSeq, GfNames.Hold);
        var use = Assert.Single(((Options)sim.AskFor(Samples.Team1).Legal).Choices, c => c.Label.StartsWith("Hop", StringComparison.Ordinal));
        sim.Answer(Samples.Team1, new Chosen(use.Id));
        Assert.Equal(3.0, Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).Allowance);
        return (sim, a);
    }

    [Fact]
    public void A_rule_move_inside_its_activation_marks()
    {
        var (sim, a) = Hopping();
        sim.Answer(Samples.Team1, By(sim, [a.Models[0].Id], 2));
        Drain(sim);
        Assert.True(Marked(sim, a.Id));
    }

    [Fact]
    public void A_rule_move_answered_in_place_does_not_mark()
    {
        var (sim, a) = Hopping();
        sim.Answer(Samples.Team1, By(sim, [a.Models[0].Id], 0));
        Drain(sim);
        Assert.Contains(Changes(sim.Emitted).OfType<ModelsMoved>(), m => m.Moves.Any(r => r.ModelId == a.Models[0].Id));
        Assert.False(Marked(sim, a.Id));
    }

    /// <summary>A rule's move of another unit inside A's activation (as a spell's move): B's reposition frame opens over A's Hold frame, started and not yet run.</summary>
    [Fact]
    public void A_rule_move_of_another_unit_inside_an_activation_does_not_mark_it()
    {
        var a = Unit("A", "4+", "4+", [], 1, []);
        var b = Unit("B", "4+", "4+", [], 1, [P("Hop")]);
        var sim = Aof(State([a], [b], x1: -6, x2: 6), AofHop);
        sim.Append([new ActionRecorded(a.Id, GfNames.Hold), .. sim.Engine.Interpreter.Start(sim.State, GfNames.HoldSeq, new SequenceContext(a.Id, [], [], GfNames.Hold))]);
        sim.Start(GfNames.RepositionSeq, new SequenceContext(b.Id, [], [], "Hop"));
        Assert.Equal([GfNames.HoldSeq, GfNames.RepositionSeq], sim.State.Projection.Stack.Select(f => f.Sequence));
        sim.Answer(Samples.Team2, By(sim, [b.Models[0].Id], 2));
        Assert.Contains(Changes(sim.Emitted).OfType<ModelsMoved>(), m => m.Moves.Any(r => r.ModelId == b.Models[0].Id));
        Assert.Contains(GfNames.MovedThisRound, sim.Unit(b.Id).Conditions);
        Assert.False(Marked(sim, b.Id));
    }

    [Fact]
    public void A_rule_move_turning_in_place_does_not_mark()
    {
        var (sim, a) = Hopping();
        var at = ((OnTable)sim.Model(a.Models[0].Id).Location).Placement;
        sim.Answer(Samples.Team1, new Destinations([new ModelRelocation(a.Models[0].Id, sim.Model(a.Models[0].Id).Location, new OnTable(at with { Yaw = new Yaw(at.Yaw.Degrees + 90) }))]));
        Drain(sim);
        Assert.Contains(Changes(sim.Emitted).OfType<ModelsMoved>(), m => m.Moves.Any(r => r.ModelId == a.Models[0].Id
            && r.To is OnTable { Placement: var p } && Math.Abs(p.Yaw.Degrees - (at.Yaw.Degrees + 90)) < 1e-6 && Math.Abs(p.Position.X - at.Position.X) < 1e-6));
        Assert.Equal(at.Yaw.Degrees + 90, ((OnTable)sim.Model(a.Models[0].Id).Location).Placement.Yaw.Degrees, 6);
        Assert.False(Marked(sim, a.Id));
    }

    static EntryDocument AtPoint(string name, EffectKind kind, string point) => new(name, CatalogKind.Model, false, Aggregation.All, null, null, name + ".", null,
        [new EffectDocument(EffectSubject.Self, 10, kind, null, null, null, null, null, null, null, 3, false, null, null, null, EffectDuration.Interaction,
            [new ConditionDocument(ConditionKind.AtPoint, null, Comparison.Eq, null, [point])], [])]);

    /// <summary>A place row at activation-start (as Teleport's "place this model anywhere fully within"), then the Advance's own move answered in place.</summary>
    [Fact]
    public void A_place_row_inside_its_activation_marks()
    {
        var props = PropertiesJson.ToSet(AofDocument with { Entries = [.. AofDocument.Entries, AtPoint("Blink", EffectKind.Place, GfNames.ActivationStart)] }, Guid.CreateVersion7);
        var a = Unit("A", "4+", "4+", [], 1, [P("Blink")]);
        var sim = Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12), props);
        Act(sim, a.Id, GfNames.AdvanceSeq, GfNames.Advance);
        sim.Answer(Samples.Team1, new Chosen(Assert.Single(((Options)sim.AskFor(Samples.Team1).Legal).Choices, c => c.Label.StartsWith("Blink", StringComparison.Ordinal)).Id));
        Assert.StartsWith("Blink: place", sim.AskFor(Samples.Team1).Prompt);
        sim.Answer(Samples.Team1, By(sim, [a.Models[0].Id], 2));
        Assert.True(Marked(sim, a.Id));
        Drain(sim, until: s => s.AskForOrNull(Samples.Team1) is { Question: "move", Legal: MoveRegion { Allowance: > 3 } });   // the window passed; the Advance's move
        sim.Answer(Samples.Team1, By(sim, [a.Models[0].Id], 0));
        Drain(sim);
        Assert.True(Marked(sim, a.Id));
    }

    /// <summary>Ruling 1: the activation-end window ("at the end of this unit's activation") is inside the activation; its frame's actor is the activating unit.</summary>
    [Fact]
    public void A_rule_move_in_the_activation_end_window_marks()
    {
        var props = PropertiesJson.ToSet(AofDocument with { Entries = [.. AofDocument.Entries, AtPoint("Hop Away", EffectKind.Move, GfNames.ActivationEnd)] }, Guid.CreateVersion7);
        var a = Unit("A", "4+", "4+", [], 1, [P("Hop Away")]);
        var sim = Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12), props);
        Act(sim, a.Id, GfNames.HoldSeq, GfNames.Hold);
        Assert.Empty(sim.State.Projection.Stack);
        Assert.False(Marked(sim, a.Id));
        var end = Assert.Single(GrimdarkFutureRules.Aof36.EndOfTurnSequences(sim.State, props,
            new Tabletop.Engine.Scheduler.TurnContext(Samples.Team1, new Tabletop.Engine.Scheduler.Activation(a.Id, GfNames.Hold, true, []), 0, 0)), x => x.Sequence == GfNames.ActivationEndSeq);
        Assert.Equal(a.Id, end.Context.ActorUnitId);
        sim.Start(end.Sequence, end.Context);
        sim.Answer(Samples.Team1, new Chosen(Assert.Single(((Options)sim.AskFor(Samples.Team1).Legal).Choices, c => c.Label.StartsWith("Hop Away", StringComparison.Ordinal)).Id));
        sim.Answer(Samples.Team1, By(sim, [a.Models[0].Id], 2));
        Drain(sim);
        Assert.True(Marked(sim, a.Id));
    }

    /// <summary>A unit inside a Transport leaves it by its own Advance (p.15): its models go from Inside to the table.</summary>
    [Fact]
    public void A_disembark_by_its_own_action_marks()
    {
        var bus = Unit("Bus", "4+", "4+", [], 1, [P("Transport", 11)]);
        var riders = Unit("Riders", "4+", "4+", [], 2, []);
        var sim = Aof(State([bus, riders], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12));
        sim.Append([new ModelsMoved([new ModelRelocation(bus.Models[0].Id, sim.Model(bus.Models[0].Id).Location, new OnTable(new Placement(new Point3(36, 28, 0), new Yaw(0)))),   // on the table, not off its corner
            .. riders.Models.Select(m => new ModelRelocation(m.Id, sim.Model(m.Id).Location, new Inside(bus.Models[0].Id)))])]);
        var seat = ((OnTable)sim.Model(bus.Models[0].Id).Location).Placement.Position;
        Act(sim, riders.Id, GfNames.AdvanceSeq, GfNames.Advance);
        sim.Answer(Samples.Team1, new Destinations([.. riders.Models.Select((m, i) =>
            new ModelRelocation(m.Id, new Inside(bus.Models[0].Id), new OnTable(new Placement(seat with { X = seat.X + 3, Y = seat.Y + i * 1.5 }, new Yaw(0)))))]));
        Drain(sim);
        Assert.All(riders.Models, m => Assert.IsType<OnTable>(sim.Model(m.Id).Location));
        Assert.True(Marked(sim, riders.Id));
    }

    [Fact]
    public void The_mark_clears_at_the_round_start()
    {
        var a = Unit("A", "4+", "4+", [], 1, []);
        var sim = Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])]));
        Assert.DoesNotContain(GrimdarkFutureRules.Aof36.OnRoundStarted(sim.State, AofCore, 2), c => c is ConditionSet { Condition: GfNames.ActivatedAndMoved });
        sim.Append([new ConditionSet(new Subject(SubjectKind.Unit, a.Id), GfNames.ActivatedAndMoved, true)]);
        Assert.Contains(GrimdarkFutureRules.Aof36.OnRoundStarted(sim.State, AofCore, 2),
            c => c is ConditionSet { Condition: GfNames.ActivatedAndMoved, Present: false } s && s.Subject.Id == a.Id);
    }

    [Fact]
    public void A_log_without_the_condition_plays_on()
    {
        var a = Unit("A", "4+", "4+", [], 1, []);
        var first = Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12));
        first.Append([new RoundStarted(1, [Samples.Team1, Samples.Team2], [])]);
        Act(first, a.Id, GfNames.AdvanceSeq, GfNames.Advance);
        first.Answer(Samples.Team1, By(first, [a.Models[0].Id], 4));
        Drain(first);
        Assert.True(Marked(first, a.Id));

        // A log written before the condition existed: round one's Advance without it.
        var applier = new EventApplier(first.State.Board, first.State.Info);
        foreach (var e in first.State.Applier.Log)
            applier.Apply(e.Payload is StepCompleted s ? e with { Payload = s with { Changes = s.Changes.Where(c => c is not ConditionSet { Condition: GfNames.ActivatedAndMoved }).ToList() } } : e);
        Assert.False(Written(applier.Log.Select(e => e.Payload)));
        var hydrated = new Sim(new GameState(first.State.Info, first.State.Board, applier, GrimdarkFutureRules.Aof36), GrimdarkFutureRules.Aof36, AofCore, new ScriptedDice([4]));
        Assert.False(Marked(hydrated, a.Id));
        Assert.Empty(hydrated.Run());

        hydrated.Append([.. GrimdarkFutureRules.Aof36.OnRoundStarted(hydrated.State, AofCore, 2), new RoundStarted(2, [Samples.Team1, Samples.Team2], [])]);
        Act(hydrated, a.Id, GfNames.AdvanceSeq, GfNames.Advance);
        hydrated.Answer(Samples.Team1, By(hydrated, [a.Models[0].Id], 4));
        Drain(hydrated);
        Assert.Empty(hydrated.State.Projection.Stack);
        Assert.True(Marked(hydrated, a.Id));
    }
}
