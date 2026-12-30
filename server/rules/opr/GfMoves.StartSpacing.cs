using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// The 1" from other units (p.7) round a move made as the unit activates, before its action is picked (GfActivate: Wave-Step, Rapid Blink). Such a move
/// may end within 1" of another unit, as a path may pass within 1", so long as the unit does not end its activation there: it is then marked CloseByStart,
/// is not offered Hold, and its Advance or Rush must leave every model over 1" away. A Charge keeps no 1" (p.7).
/// </summary>
public static partial class GfMoves
{
    /// <summary>A start move whose unit can always get clear again: nothing of it is within 1" of another unit now, it may Advance, and an Advance is at
    /// least as long as the move, so it can go back the way it came. Otherwise the move keeps the 1" itself.</summary>
    static bool MayEndClose(StepContext ctx, Guid unit, double distance) =>
        ctx.Frame.Parent?.Frame.Sequence == GfNames.ActivateSeq && !IsAircraft(ctx, unit) && !StandsClose(ctx.State, unit)
        && GrimdarkFutureRules.ActivationChoices(ctx.State, ctx.Properties, ctx.Projection.Units[unit], ctx.Properties.Actions.Select(a => a.Name).ToList()).Actions.Contains(GfNames.Advance)
        && SlowestDistance(ctx.State, unit, GfNames.Advance, p => new Interaction(ctx.State, ctx.Properties, p, null, null, GfNames.Advance, null, Battlefield.TerrainUnder(ctx.State, unit))) >= distance - 1e-6;

    /// <summary>A model of the unit is within 1" of another unit's, with these relocations made.</summary>
    static bool StandsClose(GameState state, Guid unit, IReadOnlyList<ModelRelocation>? moves = null) => CloseModel(state, unit, moves ?? []) is not null;

    static Guid? CloseModel(GameState state, Guid unit, IReadOnlyList<ModelRelocation> moves)
    {
        var to = moves.DistinctBy(m => m.ModelId).ToDictionary(m => m.ModelId, m => m.To);
        PlacedModel? At(Guid id) => !to.TryGetValue(id, out var landing) ? Battlefield.Placed(state, id)
            : landing is OnTable t ? Battlefield.At(state, id, Battlefield.Settle(state, id, t.Placement)) : null;
        var others = state.Projection.Models.Values.Where(m => m.UnitId != unit && m.Location is OnTable).Select(m => Battlefield.Placed(state, m.Id)).OfType<PlacedModel>().ToList();
        foreach (var m in Lookup.AliveModels(state, unit))
            if (At(m) is { } at && others.Any(o => Distance.BodyToBody(at, o) < GfNames.Separation - 1e-6)) return m;
        return null;
    }

    /// <summary>The unit's start move left it within 1" of another unit, and it still is.</summary>
    public static bool MustGetClear(GameState state, Guid unit) =>
        state.Projection.Units[unit].Conditions.Contains(GfNames.CloseByStart) && StandsClose(state, unit);

    /// <summary>The mark a start move writes when it ends within 1".</summary>
    static IEnumerable<StateChange> MarkClose(GameState state, Guid unit, MoveRegion? region, IReadOnlyList<StateChange> changes) =>
        region is { Separation: null } && state.Projection.Stack is [.., { Sequence: GfNames.ActivateSeq }, _]
        && StandsClose(state, unit, [.. changes.OfType<ModelsMoved>().SelectMany(m => m.Moves)])
            ? [new ConditionSet(new Subject(SubjectKind.Unit, unit), GfNames.CloseByStart, true)] : [];

    /// <summary>
    /// The 1" where a start move is concerned. The start move itself, when it ends within 1": every model so placed can walk back to where it stood (a
    /// placement over a wall cannot), so the unit is never left where it may not stay. Then the Advance or Rush of a unit it left close, a pass or a stop
    /// included: every model of the unit, moved or not, ends over 1" from other units.
    /// </summary>
    public static AnswerBreachFound? StartSpacingBreach(GameState state, Ask ask, MoveRegion region, Destinations answer)
    {
        var p = state.Projection;
        var at = p.Stack.ToList().FindIndex(f => f.Id == ask.FrameId);
        if (at < 0 || p.Stack[at].Context.ActorUnitId is not { } unit || !p.Units.ContainsKey(unit)) return null;
        var moves = GfAnswers.Moves(state, region, answer);
        if (region.Separation is not null)
            return p.Stack[at].Sequence is GfNames.AdvanceSeq or GfNames.RushSeq && MustGetClear(state, unit) && CloseModel(state, unit, moves) is { } left
                ? new(GfNames.MoveSeparationRule, $"{p.Models[left].Slot.Name} would end within {GfNames.Separation:0.#}\" of another unit's model: the move before this action ended there, so this one must leave it")
                : null;
        if (at == 0 || p.Stack[at - 1].Sequence != GfNames.ActivateSeq || p.Stack[at].Sequence != GfNames.RepositionSeq) return null;
        if (!StandsClose(state, unit, moves) || state.Rules is not GrimdarkFutureRules || region.IgnoresTerrain) return null;
        if (region.ImpassableVolumeIds.Count > 0 || !region.PassesModels) return null;                 // a walked move: the way back is the way it came
        var walls = Declared(Battlefield.Terrain(state), TerrainDeclarations.Impassable);
        var others = Others.Except(state, p.Models.Values.Where(m => m.UnitId == unit).Select(m => m.Id).ToHashSet());
        foreach (var m in moves)
            if (m.To is OnTable to && Battlefield.Placed(state, m.ModelId) is { } home
                && Movement.Check(Battlefield.At(state, m.ModelId, Battlefield.Settle(state, m.ModelId, to.Placement)), home.Placement.Position.Horizontal, region.Allowance, walls, [], null, null,
                    others.Models, Battlefield.Terrain(state), units: others.For(unit, null), climb: new Climb(GfNames.ClimbStep, home.Placement.Position.Z)) is not { WithinAllowance: true, CrossesImpassable: false, CrossesModels: false })
                return new(GfNames.MoveSeparationRule, $"{p.Models[m.ModelId].Slot.Name} would end within {GfNames.Separation:0.#}\" of another unit's model with no way back out: a unit may not end its activation there");
        return null;
    }
}
