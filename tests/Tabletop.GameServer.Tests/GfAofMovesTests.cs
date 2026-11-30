using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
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
/// The AoF army books' movement reads (army-books spec → G rows 1-3). Traversal: "May move through friendly and enemy units." Ethereal: "Once per
/// activation, before attacking, you may place this model anywhere fully within 6" of its position. If you do, this model moves -6" when using Advance,
/// and -6" when using Rush/Charge until the end of that activation." Grounded Speed: "If most models in this unit are within 1" of terrain when
/// activated, this model may move +2" on Advance, and +4" on Rush/Charge during this activation." Entries built here; no content file is read for them.
/// </summary>
public class GfAofMovesTests
{
    static readonly PropertySetDocument AofDocument = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Aof36Id);

    static PropertySet With(params EntryDocument[] entries) =>
        PropertiesJson.ToSet(AofDocument with { Entries = [.. AofDocument.Entries.Where(e => entries.All(x => x.Name != e.Name)), .. entries] }, Guid.CreateVersion7);

    static ConditionDocument Cond(ConditionKind kind, EffectSubject? subject, Comparison comparison, int? number, params string[] values) => new(kind, subject, comparison, number, values);

    static EffectDocument Row(EffectKind kind, int? amount, IReadOnlyList<ConditionDocument> conditions, IReadOnlyList<EffectDocument>? children = null,
        string? action = null, string? condition = null) =>
        new(EffectSubject.Self, 10, kind, null, null, null, action, null, null, null, amount, false, null, null, null, EffectDuration.Interaction, conditions, children ?? [],
            TargetCondition: condition);

    static IEnumerable<EffectDocument> Speed(int advance, int rushCharge, string condition) =>
        new[] { (GfNames.Advance, advance), (GfNames.Rush, rushCharge), (GfNames.Charge, rushCharge) }
            .Select(x => Row(EffectKind.ModifyStat, x.Item2, [Cond(ConditionKind.ActorState, EffectSubject.Self, Comparison.Eq, null, condition)], action: x.Item1));

    static readonly EntryDocument Traversal = new(GfNames.Traversal, CatalogKind.Model, false, Aggregation.Any, null, null,
        "May move through friendly and enemy units.", null, []);

    static readonly EntryDocument Ethereal = new("Ethereal", CatalogKind.Model, false, Aggregation.None, null, null,
        "Once per activation, before attacking, you may place this model anywhere fully within 6\" of its position. If you do, this model moves -6\" when using Advance, and -6\" when using Rush/Charge until the end of that activation.", null,
        [Row(EffectKind.Place, 6, [Cond(ConditionKind.AtPoint, null, Comparison.Eq, null, GfNames.BeforeAttacking), Cond(ConditionKind.UsageCount, null, Comparison.Lt, 1, "activation")],
            [new EffectDocument(EffectSubject.Self, 0, EffectKind.SetCondition, null, null, null, null, null, null, null, null, false, null, null, null, EffectDuration.Interaction, [], [],
                TargetCondition: GfNames.Ethereal)]),
         .. Speed(-6, -6, GfNames.Ethereal)]);

    static readonly EntryDocument GroundedSpeed = new("Grounded Speed", CatalogKind.Model, false, Aggregation.Any, null, null,
        "If most models in this unit are within 1\" of terrain when activated, this model may move +2\" on Advance, and +4\" on Rush/Charge during this activation.", null,
        [.. Speed(2, 4, GfNames.GroundedWhenActivated)]);

    /// <summary>A rolled move of the models holding it (as Dash's "move all models with this rule in it by up to D3"").</summary>
    static readonly EntryDocument Bound = new("Bound", CatalogKind.Model, false, Aggregation.None, null, null, "Bound.", null,
        [new EffectDocument(EffectSubject.Self, 10, EffectKind.Move, null, null, null, null, null, null, null, 1, false, null, null, null, EffectDuration.Interaction,
            [Cond(ConditionKind.AtPoint, null, Comparison.Eq, null, GfNames.ActivationStart)], [], AmountDice: "d3")]);

    static readonly PropertySet Props = With(Traversal, Ethereal, GroundedSpeed, Bound);

    static Sim Aof(GameState state, params int[] dice) =>
        new(state.Under(RuleSets.Aof36Id), GrimdarkFutureRules.Aof36, Props, new ScriptedDice(dice.Length == 0 ? [4] : dice));

    static ModelRelocation At(Sim sim, Guid m, double x, double y) => new(m, sim.Model(m).Location, new OnTable(new Placement(new Point3(x, y, 0), new Yaw(0))));
    static string? Breach(Sim sim, params ModelRelocation[] moves) => GrimdarkFutureRules.Aof36.AnswerBreach(sim.State, sim.AskFor(Samples.Team1), new Destinations(moves))?.Rule;

    static IReadOnlyList<EventPayload> Act(Sim sim, Guid unit, string sequence, string action)
    {
        sim.Append([new ActionRecorded(unit, action)]);
        return sim.Start(sequence, new SequenceContext(unit, [], [], action));
    }

    static TerrainPlacement Piece(double x, double y, double width, double length, TerrainDeclarations d) =>
        new(Guid.CreateVersion7(), VisualRef.OfBuiltin("piece"), new Point3(x, y, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(width, length), new Point2(0, 0), new Yaw(0), 0, 3, d, null))]);

    /// <summary>A's one model at (2, -10); E, the enemy, with models at (5, -13) and (5, -7): 4.74" between their bases, round them over 6".</summary>
    static Sim Crossing(Tabletop.Content.Unit a, TerrainPlacement[]? terrain = null)
    {
        var e = Unit("E", "4+", "4+", [], 2, []);
        var sim = Aof(State([a], [e], enforcement: Enforcement.Strict, terrain: terrain));
        sim.Append([new ModelsMoved([.. a.Models.Select((m, i) => At(sim, m.Id, 2, -10 - 1.5 * i)), At(sim, e.Models[0].Id, 5, -13), At(sim, e.Models[1].Id, 5, -7)])]);
        Act(sim, a.Id, GfNames.AdvanceSeq, GfNames.Advance);
        Assert.Equal("move", sim.AskFor(Samples.Team1).Question);
        return sim;
    }

    [Fact]
    public void Traversal_moves_through_a_unit()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P(GfNames.Traversal)]);
        var sim = Crossing(a);
        Assert.True(Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).PassesModels);
        Assert.Null(Breach(sim, At(sim, a.Models[0].Id, 7.5, -10)));                         // 5.5" straight between E's models
        sim.Answer(Samples.Team1, new Destinations([At(sim, a.Models[0].Id, 7.5, -10)]));
        Assert.Equal(7.5, ((OnTable)sim.Model(a.Models[0].Id).Location).Placement.Position.X, 6);
        Assert.Contains(sim.Steps("move"), s => s.Applied?.Contains(GfNames.Traversal) == true);
    }

    [Fact]
    public void Traversal_is_not_applied_on_a_path_clear_of_units()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P(GfNames.Traversal)]);
        var sim = Crossing(a);
        sim.Answer(Samples.Team1, new Destinations([At(sim, a.Models[0].Id, -2, -10)]));
        Assert.DoesNotContain(sim.Steps("move"), s => s.Applied?.Contains(GfNames.Traversal) == true);
    }

    [Fact]
    public void Traversal_still_ends_one_inch_clear_and_stops_at_terrain()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P(GfNames.Traversal)]);
        var wall = Piece(4, -18, 0.5, 4, TerrainDeclarations.Impassable);                         // x 3.75..4.25, y -20..-16
        var sim = Crossing(a, [wall]);
        Assert.Equal(GfNames.MoveSeparationRule, Breach(sim, At(sim, a.Models[0].Id, 6.4, -7.5)));   // 0.23" from E's model
        Assert.Equal(GfNames.MoveOverlapRule, Breach(sim, At(sim, a.Models[0].Id, 5, -7.5)));
        sim.Append([new ModelsMoved([At(sim, a.Models[0].Id, 2, -18)])]);
        Assert.Equal(GfNames.MoveImpassableRule, Breach(sim, At(sim, a.Models[0].Id, 6, -18)));      // straight through the wall
    }

    [Fact]
    public void A_unit_with_one_model_lacking_Traversal_does_not_pass()
    {
        var a = Unit("A", "4+", "4+", [], 2, [P(GfNames.Traversal)]);
        a = a with { Models = [a.Models[0], a.Models[1] with { Properties = [] }] };
        var sim = Crossing(a);
        Assert.False(Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).PassesModels);
        Assert.Equal(GfNames.MoveThroughModelsRule, Breach(sim, At(sim, a.Models[0].Id, 7.5, -10)));
    }

    static double Distance(Sim sim, Guid unit, Guid model, string action) =>
        StatReader.ActionDistance(LiveProperties.Settle(new Interaction(sim.State, sim.Engine.Properties, Party.Of(sim.State, unit, [model], []), null, null, action, null,
            Battlefield.TerrainUnder(sim.State, unit))), Side.Attacker, action);

    static double[] Distances(Sim sim, Guid unit, Guid model) => [.. new[] { GfNames.Advance, GfNames.Rush, GfNames.Charge }.Select(x => Distance(sim, unit, model, x))];

    static void EndTurn(Sim sim, Guid unit, string action) =>
        sim.Append([.. GrimdarkFutureRules.Aof36.OnTurnEnded(sim.State, sim.Engine.Properties,
            new Tabletop.Engine.Scheduler.TurnContext(Samples.Team1, new Tabletop.Engine.Scheduler.Activation(unit, action, true, []), 0, 0)).Cast<EventPayload>()]);

    /// <summary>A Hold by a unit of two, only the first holding Ethereal; its before-attacking window offers the placement.</summary>
    static (Sim Sim, Tabletop.Content.Unit Unit) Ethereally()
    {
        var a = Unit("A", "4+", "4+", [], 2, [P("Ethereal")]);
        a = a with { Models = [a.Models[0], a.Models[1] with { Properties = [] }] };
        var sim = Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12));
        Act(sim, a.Id, GfNames.HoldSeq, GfNames.Hold);
        sim.Answer(Samples.Team1, new Chosen(Assert.Single(((Options)sim.AskFor(Samples.Team1).Legal).Choices, c => c.Label.StartsWith("Ethereal", StringComparison.Ordinal)).Id));
        var region = Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal);
        Assert.Equal(6.0, region.Allowance);
        Assert.Equal([a.Models[0].Id], region.ModelIds);
        return (sim, a);
    }

    [Fact]
    public void Ethereal_places_then_slows_the_activation()
    {
        var (sim, a) = Ethereally();
        var at = ((OnTable)sim.Model(a.Models[0].Id).Location).Placement.Position;
        sim.Answer(Samples.Team1, new Destinations([At(sim, a.Models[0].Id, at.X + 5, at.Y)]));
        Assert.Equal(at.X + 5, ((OnTable)sim.Model(a.Models[0].Id).Location).Placement.Position.X, 6);
        Assert.Contains(GfNames.Ethereal, sim.Model(a.Models[0].Id).Conditions);
        Assert.DoesNotContain(GfNames.Ethereal, sim.Model(a.Models[1].Id).Conditions);
        Assert.Equal([0.0, 6, 6], Distances(sim, a.Id, a.Models[0].Id));
        Assert.Equal([6.0, 12, 12], Distances(sim, a.Id, a.Models[1].Id));
        Assert.Null(sim.AskForOrNull(Samples.Team1));                                            // once per activation: the window offers it no more
        EndTurn(sim, a.Id, GfNames.Hold);
        Assert.DoesNotContain(GfNames.Ethereal, sim.Model(a.Models[0].Id).Conditions);
        Assert.Equal([6.0, 12, 12], Distances(sim, a.Id, a.Models[0].Id));
    }

    [Fact]
    public void Ethereal_passed_slows_nothing()
    {
        var (sim, a) = Ethereally();
        sim.Answer(Samples.Team1, new Passed());
        Assert.DoesNotContain(GfNames.Ethereal, sim.Model(a.Models[0].Id).Conditions);
        Assert.Equal([6.0, 12, 12], Distances(sim, a.Id, a.Models[0].Id));
    }

    [Fact]
    public void A_rolled_move_of_the_holders_passes_when_every_mover_holds_Traversal()
    {
        var a = Unit("A", "4+", "4+", [], 2, [P(GfNames.Traversal), P("Bound")]);
        a = a with { Models = [a.Models[0], a.Models[1] with { Properties = [] }] };
        var sim = Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12), 6);
        Act(sim, a.Id, GfNames.HoldSeq, GfNames.Hold);
        sim.Answer(Samples.Team1, new Chosen(Assert.Single(((Options)sim.AskFor(Samples.Team1).Legal).Choices, c => c.Label.StartsWith("Bound", StringComparison.Ordinal)).Id));
        var region = Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal);
        Assert.Equal([a.Models[0].Id], region.ModelIds);
        Assert.True(region.PassesModels);
    }

    [Fact]
    public void A_Grimdark_Future_unit_with_a_Traversal_property_goes_round_models()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P(GfNames.Traversal)]);
        var e = Unit("E", "4+", "4+", [], 2, []);
        var sim = Sim.Gf36(State([a], [e], enforcement: Enforcement.Strict));
        sim.Append([new ModelsMoved([At(sim, a.Models[0].Id, 2, -10), At(sim, e.Models[0].Id, 5, -13), At(sim, e.Models[1].Id, 5, -7)])]);
        Act(sim, a.Id, GfNames.AdvanceSeq, GfNames.Advance);
        Assert.False(Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).PassesModels);
        Assert.Equal(GfNames.MoveThroughModelsRule, GrimdarkFutureRules.V360.AnswerBreach(sim.State, sim.AskFor(Samples.Team1), new Destinations([At(sim, a.Models[0].Id, 7.5, -10)]))?.Rule);
    }

    /// <summary>The activate Ask is built before activation-terrain writes the condition: a unit not yet activated is offered the Charge its
    /// activation would reach. A's model at (20, 24), the wood's near edge 0.87" behind it, E's 14" ahead, edge to edge.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Grounded_Speed_reaches_a_charge_target_from_the_activate_Ask(bool byWood, bool offered)
    {
        var wood = Piece(17.5, 24, 2, 2, TerrainDeclarations.Cover | TerrainDeclarations.Difficult);
        var a = Unit("A", "4+", "4+", [], 1, [P("Grounded Speed")], Melee("Claws", 1));
        var e = Unit("E", "4+", "4+", [], 1, []);
        var sim = Aof(State([a], [e], terrain: byWood ? [wood] : []));
        sim.Append([new ModelsMoved([At(sim, a.Models[0].Id, 20, 24), At(sim, e.Models[0].Id, 20 + 14 + 1.26, 24)])]);
        var rows = sim.Engine.Properties.Actions.Select(x => x.Name).ToList();
        Assert.Equal(offered, GrimdarkFutureRules.ActivationChoices(sim.State, sim.Engine.Properties, sim.Unit(a.Id), rows).Actions.Contains(GfNames.Charge));
        if (!offered) return;
        Act(sim, a.Id, GfNames.ChargeSeq, GfNames.Charge);
        sim.Answer(Samples.Team1, new SelectedPieces([e.Id]));
        Assert.Equal(16.0, Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).Allowance);
    }

    [Fact]
    public void Grimdark_Future_writes_no_ethereal_or_grounded_condition()
    {
        var a = Unit("A", "4+", "4+", [], 1, []);
        var wood = Piece(-9.5, -20, 2, 2, TerrainDeclarations.Cover | TerrainDeclarations.Difficult);
        var sim = Sim.Gf36(State([a], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12, terrain: [wood]));
        Act(sim, a.Id, GfNames.AdvanceSeq, GfNames.Advance);
        Assert.DoesNotContain(sim.Emitted.OfType<StepCompleted>().SelectMany(s => s.Changes).OfType<ConditionSet>(),
            c => c.Condition is GfNames.GroundedWhenActivated or GfNames.Ethereal);
    }

    [Fact]
    public void Grounded_Speed_reads_the_terrain_at_activation()
    {
        // A's model at (-12, -20) by Armies.State; the wood's near edge 0.87" from its base.
        var wood = Piece(-9.5, -20, 2, 2, TerrainDeclarations.Cover | TerrainDeclarations.Difficult);
        foreach (var (sequence, action, allowance) in new[] { (GfNames.AdvanceSeq, GfNames.Advance, 8.0), (GfNames.RushSeq, GfNames.Rush, 16.0) })
        {
            var a = Unit("A", "4+", "4+", [], 1, [P("Grounded Speed")]);
            var sim = Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])], x1: -12, x2: 12, terrain: [wood]));
            Act(sim, a.Id, sequence, action);
            Assert.Contains(GfNames.GroundedWhenActivated, sim.Unit(a.Id).Conditions);
            Assert.Equal(allowance, Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).Allowance);
            EndTurn(sim, a.Id, action);
            Assert.DoesNotContain(GfNames.GroundedWhenActivated, sim.Unit(a.Id).Conditions);
        }

        // Activated in the open, then moved beside the wood: the activation's read stands.
        var b = Unit("B", "4+", "4+", [], 1, [P("Grounded Speed")]);
        var open = Aof(State([b], [Unit("E", "4+", "4+", [], 1, [])], x1: -16, x2: 12, terrain: [wood]));
        Act(open, b.Id, GfNames.AdvanceSeq, GfNames.Advance);
        Assert.DoesNotContain(GfNames.GroundedWhenActivated, open.Unit(b.Id).Conditions);
        Assert.Equal(6.0, Assert.IsType<MoveRegion>(open.AskFor(Samples.Team1).Legal).Allowance);
        open.Answer(Samples.Team1, new Destinations([At(open, b.Models[0].Id, -12, -20)]));
        Assert.Contains("near", Battlefield.TerrainUnder(open.State, b.Id));
        Assert.Equal([6.0, 12, 12], Distances(open, b.Id, b.Models[0].Id));
    }
}
