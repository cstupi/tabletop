using System.Runtime.CompilerServices;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// A placement taken inside a move (spec 2026-12-22-teleport-in-one-drag-design.md). Teleport: "Once per activation, before attacking, you may place this
/// model anywhere fully within 3" of its position when using Advance/Charge actions, or fully within 6" of its position when using Rush actions." AoF
/// Ethereal: "… anywhere fully within 6" of its position. If you do, this model moves -6" …". The move Ask offers it with the walk (MoveRegion.Jumps),
/// the answer says where each model takes it (Destinations.Jumps), and one step records walk, jump and walk. Each is the model's own: some models of a unit
/// can jump and some cannot, and one that Ethereal slows does not slow the rest (an exception to SlowestDistance, owner ruling 2026-12-23).
/// </summary>
public static partial class GfMoves
{
    /// <summary>A row a move carries as a jump: a placement of a fixed distance offered before attacking.</summary>
    internal static bool IsJump(Effect row) =>
        row is { Kind: EffectKind.Place, AmountDice: null } && row.Conditions.Any(c => c.Kind == ConditionKind.AtPoint && c.Values.Contains(GfNames.BeforeAttacking));

    /// <summary>The action's move is dragged on the table, so its jumps are taken in it: not an Aircraft's, and not that of a unit inside a Transport or just
    /// out of one, which are offered the placement on its own (GfHooks.ReactionsAt), as a Hold is.</summary>
    internal static bool Drags(GameState state, PropertySet props, Guid unit, FrameView frame) =>
        frame.Frame.Sequence is GfNames.AdvanceSeq or GfNames.RushSeq or GfNames.ChargeSeq && !IsAircraft(state, props, unit)
        && Lookup.ContainerOf(state, unit) is null && !ContainerMovesThisActivation(state, unit).Disembarked;

    /// <summary>The conditions a taken row sets on the models that took it (Ethereal's `ethereal`: "If you do, this model …").</summary>
    static IReadOnlyList<string> SetByUse(Effect row) =>
        [.. row.Children.Where(c => c is { Kind: EffectKind.SetCondition, TargetCondition: not null, OnFail: false }).Select(c => c.TargetCondition!)];

    /// <summary>Every condition a jump of this set's rules leaves on a model. A move's distance is read without them; each model's own loss is Slowed's.</summary>
    static IReadOnlyList<string> JumpConditions(PropertySet props) =>
        ConditionsOfJumps.GetValue(props, p => [.. p.AllEffects().Where(IsJump).SelectMany(SetByUse).Distinct()]);

    static readonly ConditionalWeakTable<PropertySet, List<string>> ConditionsOfJumps = new();

    /// <summary>What a model may jump in a move of this action, one a rule: its length, and the inches off its walk when it is taken.</summary>
    internal static IReadOnlyList<(string Rule, double Within, double Less)> JumpsOf(GameState state, PropertySet props, Guid unit, Guid model, string action)
    {
        var terrain = Battlefield.TerrainUnder(state, unit);
        var live = LiveProperties.Settle(new Interaction(state, props, Party.Of(state, unit, [model], []), null, null, action, null, terrain, GfNames.BeforeAttacking));
        return [.. live.AtPoint(Side.Attacker, GfNames.BeforeAttacking).Where(x => IsJump(x.Effect)).DistinctBy(x => x.Source.Entry.Name)
            .Select(x => (x.Source.Entry.Name, (double)x.Effect.EffectiveAmount(null), Loss(state, props, unit, model, action, SetByUse(x.Effect))))
            .Select(x => (x.Name, x.Item2, Math.Min(x.Item3, x.Item2)))];
    }

    /// <summary>The inches these conditions take off the model's own distance for the action.</summary>
    static double Loss(GameState state, PropertySet props, Guid unit, Guid model, string action, IReadOnlyList<string> conditions)
    {
        if (conditions.Count == 0) return 0;
        var read = new Interaction(state, props, Party.Of(state, unit, [model], []), null, null, action, null, Battlefield.TerrainUnder(state, unit));
        double With(Interaction ix) => StatReader.ActionDistance(LiveProperties.Settle(ix), Side.Attacker, action);
        return Math.Max(0, With(read with { WaivedConditions = conditions }) - With(read with { AttackerConditions = conditions }));
    }

    /// <summary>Each jump taken this activation: the model, and the rule that placed it.</summary>
    static HashSet<(Guid Model, string Rule)> Jumped(GameState state, Guid unit)
    {
        var log = EventApplier.EffectiveLog(state.Applier.Log).ToList();
        return [.. log.Skip(Math.Max(0, GfHooks.ActivationStart(log, unit))).SelectMany(e => e.Payload is StepCompleted sc ? sc.Changes.Cast<EventPayload>() : [e.Payload])
            .OfType<ModelsMoved>().Where(m => m.Rule is not null).SelectMany(m => m.Moves.Select(r => (r.ModelId, m.Rule!)))];
    }

    /// <summary>The rule has placed a model of the unit in a move this activation.</summary>
    internal static bool Jumped(GameState state, Guid unit, string rule) =>
        Jumped(state, unit) is var jumped && Lookup.AliveModels(state, unit).Any(m => jumped.Contains((m, rule)));

    /// <summary>The move step's Values key prefix for the tenths of an inch one model has walked in this move, which a rule taking inches off that model's
    /// walk is held to; the unit's own `distance_used_tenths` is the most any model walked.</summary>
    const string WalkedPrefix = "walked_";

    static int WalkedTenths(FrameView frame, Guid model) =>
        frame.Values.TryGetValue($"{WalkedPrefix}{model:N}", out var own) ? own : frame.Value("distance_used_tenths");

    /// <summary>
    /// What the move Ask says of jumps: MoveRegion.Jumps, the jumps left to the models on the table, each with what it takes off the walk that is left, and
    /// MoveRegion.Slowed, what earlier ones of this move took. `speed` is the unit's whole distance and `remaining` what this segment has. A rule that
    /// takes inches off the walk cannot be used once the model has walked more than is then left to it (owner ruling: Ethereal's walk and jump together are
    /// the normal move). None for a Shaken unit, or one that may not be moved.
    /// </summary>
    static (IReadOnlyList<JumpOffer>? Offers, IReadOnlyDictionary<Guid, double>? Slowed) JumpsLeft(StepContext ctx, Guid unit, string action, double speed, double remaining,
        bool passesModels)
    {
        var (state, props) = (ctx.State, ctx.Properties);
        var models = Lookup.LivingModels(state, unit);
        // Below zero: the model has walked more already than such a loss leaves it.
        double Left(Guid model, double loss) => Math.Min(remaining, Math.Max(0, speed - loss) - WalkedTenths(ctx.Frame, model) / 10.0);
        double Off(Guid model, double loss) => remaining - Math.Max(0, Left(model, loss));
        var slowed = new Dictionary<Guid, double>();
        foreach (var m in models)
            if (JumpConditions(props).Where(ctx.Projection.Models[m].Conditions.Contains).ToList() is { Count: > 0 } held && Off(m, Loss(state, props, unit, m, action, held)) is > 1e-9 and var off)
                slowed[m] = off;
        List<JumpOffer>? offers = null;
        if (Drags(state, props, unit, ctx.Frame) && !GfHooks.Shaken(state, unit) && !MayNotBeMoved(state, props, unit))
        {
            var may = models.SelectMany(m => JumpsOf(state, props, unit, m, action).Select(j => (Model: m, j.Rule, j.Within, j.Less))).ToList();
            if (may.Count > 0)
            {
                var taken = Jumped(state, unit);
                var crossing = passesModels ? GfRuleHits.CrossingStep.Carriers(ctx, unit).Select(c => c.Model).ToHashSet() : [];
                offers = [.. may.Where(j => !taken.Contains((j.Model, j.Rule)) && Left(j.Model, j.Less) >= -1e-6)
                    .GroupBy(j => (j.Rule, j.Within, Less: Off(j.Model, j.Less), Crosses: crossing.Contains(j.Model)))
                    .Select(g => new JumpOffer(g.Key.Rule, g.Key.Within, g.Key.Less, [.. g.Select(j => j.Model)],
                        g.Key.Crosses ? Crossable(state, unit, [.. g.Select(j => j.Model)], remaining + g.Key.Within) : null))];
            }
        }
        return (offers is { Count: > 0 } ? offers : null, slowed.Count > 0 ? slowed : null);
    }

    /// <summary>The enemy units a move this long could cross (JumpOffer.WalkOver): Crossing Attack and Strafing act on "when this model moves through enemy
    /// units", which a placement over them is not. Null when there are none.</summary>
    static IReadOnlyList<Guid>? Crossable(GameState state, Guid unit, IReadOnlyList<Guid> models, double reach)
    {
        var team = Teams.Of(state, unit);
        var near = state.Projection.Units.Keys.Where(u => Teams.Of(state, u) != team
            && Lookup.LivingModels(state, u).Any(e => models.Any(m => Battlefield.Distance(state, m, e) <= reach))).ToList();
        return near.Count > 0 ? near : null;
    }

    /// <summary>A model's jump as the move takes it: where it leaves from and where it is set down, each resting on its surface. It turns only where its move ends.</summary>
    internal sealed record Leap(JumpOffer Offer, Placement From, Placement To)
    {
        public MoveJump Over => new(From.Position.Horizontal, To.Position.Horizontal);
    }

    /// <summary>The jump in a read answer (GfAnswers.Reading) of the model this relocation moves; null when it walks all the way. An end where the model
    /// stands, or where its move ends, is that very placement, so no walk of nothing is left either side.</summary>
    internal static Leap? LeapOf(GameState state, MoveRegion region, Destinations read, ModelRelocation move)
    {
        if (read.Jumps?.FirstOrDefault(j => j.ModelId == move.ModelId) is not { } jump || Offer(region, jump) is not { } offer) return null;
        if (move.To is not OnTable end || state.Projection.Models[move.ModelId].Location is not OnTable start) return null;
        Placement At(Placement p) => Same(p, start.Placement) ? start.Placement : Same(p, end.Placement) ? Battlefield.Settle(state, move.ModelId, end.Placement)
            : Battlefield.Settle(state, move.ModelId, p with { Yaw = start.Placement.Yaw });
        return new Leap(offer, At(jump.From), At(jump.To));
    }

    /// <summary>The region's jumps as a search for a landing reads them (FormationTerms.Jumps): a model offered several, the one that carries it farthest.</summary>
    static IReadOnlyDictionary<Guid, JumpTerms>? JumpTermsOf(MoveRegion region) =>
        region.Jumps?.SelectMany(o => o.ModelIds.Select(m => (Model: m, Offer: o))).GroupBy(x => x.Model)
            .ToDictionary(g => g.Key, g => g.Select(x => new JumpTerms(x.Offer.Within, x.Offer.Less)).MaxBy(t => t.Within - t.Less)!);

    internal static JumpOffer? Offer(MoveRegion region, ModelJump jump) => region.Jumps?.FirstOrDefault(o => o.Rule == jump.Rule && o.ModelIds.Contains(jump.ModelId));

    /// <summary>The same spot, but for a leg too short to be one.</summary>
    static bool Same(Placement a, Placement b) => a.Position.Horizontal.DistanceTo(b.Position.Horizontal) <= 1e-6;

    /// <summary>What this model may walk of the region's allowance: less what a jump earlier in the move took off it, and what the one it takes now does.</summary>
    internal static double Walks(MoveRegion region, Guid model, Leap? leap) =>
        Math.Max(0, region.Allowance - (region.Slowed?.GetValueOrDefault(model) ?? 0) - (leap?.Offer.Less ?? 0));
}
