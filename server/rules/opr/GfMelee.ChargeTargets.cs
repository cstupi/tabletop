using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

public static partial class GfMelee
{
    /// <summary>
    /// The enemy units this unit could charge: p.7 "Units may only take a Charge action if at least one model is within charge distance of the
    /// target unit (including any additional movement from special rules)". Read by ActionsFor to offer Charge at all, and by charge-target.
    /// p.13: Aircraft "can't be charged", so an Aircraft unit is never a target. A charging model reaches a target model only at a landing in base
    /// contact within p.9's vertical strike reach of it (Movement.ContactInReach, OprCore.MeleeVertical; owner ruling: "The fight cant happen if no
    /// one can strike so the charge should be rejected if nothing would reach the 3" threshold."), the landing resting where a move sent at the
    /// target's level settles it. The path goes round the other models as the charge's move is judged (p.7 "may never move through other models or
    /// units ... even if they are using a Charge action"): every unit but the charger and the target as its perimeter, those two as their bases;
    /// none for a Flying charger.
    /// </summary>
    /// <summary>The charge distance at a target: the charger's own, and what the target's rules take from it ("Enemies get -3\" movement to a min. of 6\" when trying
    /// to charge units where all models have this rule").
    /// The conditions the unit's activation would write as it starts (GfMoves.ActivationConditions: AoF Grounded Speed) count as held for a unit not yet activated.</summary>
    public static double ChargeDistance(GameState state, PropertySet props, Guid unit, Guid target) =>
        ChargeDistance(state, props, unit, target, GfMoves.ActivationConditions(state, props, unit));

    /// <summary>ChargeDistance with the assumed activation conditions given, read once per unit by ChargeTargets.</summary>
    static double ChargeDistance(GameState state, PropertySet props, Guid unit, Guid target, IReadOnlyList<string> assumed)
    {
        return GfMoves.SlowestDistance(state, unit, GfNames.Charge, p => new Interaction(state, props, p, Party.Whole(state, target), AttackKind.Melee, GfNames.Charge, null, [],
            AttackerConditions: assumed.Count == 0 ? null : assumed));
    }

    /// <remarks>`difficult` false leaves the difficult cap out (3.5.1 p.11, 3.6.0 p.12: "If any model in a unit moves in or through Difficult terrain at any
    /// point of its move, then all models in the unit may not move more than 6” for that movement"), which ActivationChoices reads to say why no unit is
    /// offered. With it, a charger that does not ignore difficult terrain (GfMoves.ReachTerrain: Strider, Flying, the Banner of Eternal Flame) reaches
    /// a target past 6" only on a path round the difficult and steep ground, and a unit that counts as in difficult terrain, or has a model standing in it (GfMoves.StandsIn), reaches no farther than 6",
    /// as the charge move holds it.</remarks>
    public static IReadOnlyList<Guid> ChargeTargets(GameState state, PropertySet props, Guid unit, bool difficult = true)
    {
        var live = LiveProperties.Settle(new Interaction(state, props, Party.Whole(state, unit), null, AttackKind.Melee, GfNames.Charge, null, []));
        // p.13 Flying "may move through units and terrain": a Flying charger's reach is not blocked by impassable terrain.
        var impassable = live.Has(Side.Attacker, "Flying") ? [] : Battlefield.Terrain(state).Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable)).ToList();
        var slow = difficult ? GfMoves.ReachTerrain(state, props, unit, live) : ((IReadOnlyList<WorldVolume> Difficult, IReadOnlyList<WorldVolume> Steep, double? Cap, bool InDifficult)?)null;
        var team = Teams.Of(state, unit);
        // p.15: "Units may use Charge actions to disembark". An occupant has no position, so its reach is the exit radius from
        // the container it is inside — anything it could be placed fully within 6" of is a unit it could then be in contact with.
        var inside = Lookup.ContainerOf(state, unit);
        var own = Lookup.LivingModels(state, unit);
        var terrain = Battlefield.Terrain(state);
        var vertical = OprCore.Of(state).MeleeVertical;
        bool? standsIn = null;
        var assumed = GfMoves.ActivationConditions(state, props, unit);
        var place = ChargePlacements(state, props, unit, own);
        var standing = live.Has(Side.Attacker, "Flying") || GfMoves.Traverses(state, props, unit) ? GfMoves.Others.None
            : GfMoves.Others.Except(state, state.Projection.Models.Values.Where(m => m.UnitId == unit).Select(m => m.Id).ToHashSet());
        return state.Projection.Units.Values.Where(u => Teams.Of(state, u.Id) != team && !GfMoves.IsAircraft(state, props, u.Id)).Select(u => u.Id).Where(t =>
        {
            var enemies = Lookup.LivingModels(state, t);
            var distance = ChargeDistance(state, props, unit, t, assumed);
            // A unit counted as in difficult terrain, or with a model standing in it (which moves in it as soon as it moves, capping the whole unit; a charge
            // whose other models leave it behind in coherency past the cap is the move's to find, not the offer's), reaches no farther than the cap.
            // A lone model standing in it with a placement may take that first and walk from clear ground, which the reach below judges.
            if (slow is { InDifficult: true } || (slow is { Cap: not null } terms && !(own.Count == 1 && place.Count == 1) && (standsIn ??= GfMoves.StandsIn(state, unit, terms.Difficult)))) distance = Math.Min(distance, GfNames.DifficultCap);
            // p.9: "within charge distance of one model from the target unit, and has a clear path to reach it", and "charge moves don't have to be in a
            // straight line": a path to base contact round every impassable volume (Movement.ContactDistance). The straight distance is a floor on the
            // path, and cheap: search only the pairs already within it.
            if (inside is { } container) return enemies.Any(e => Battlefield.Distance(state, container, e) <= GfNames.ExitWithin);
            // p.7 "(including any additional movement from special rules)": a model's placement on the charge (Teleport) adds to its reach, at any point
            // of the move and over whatever stands between ("anywhere fully within"); it is no move, so it counts toward neither the distance nor the cap.
            return own.Any(m => (place.GetValueOrDefault(m) is var extra) && enemies.Any(e => Battlefield.Placed(state, m) is { } from && Battlefield.Placed(state, e) is { } to
                && Battlefield.Distance(state, m, e) <= distance + extra
                && Movement.ContactInReach(from, to, distance, impassable, state.Board.Table.Size, terrain, vertical, slow?.Difficult, slow?.Cap, slow?.Steep,
                    standing.Models, standing.For(unit, [t]), jump: extra)));
        }).ToList();
    }

    /// <summary>
    /// Each living model's placement on a Charge before attacking, in inches (Teleport: "Once per activation, before attacking, you may place this model
    /// anywhere fully within 3" of its position when using Advance/Charge actions"): the longest fixed-distance place row its live set holds at
    /// before-attacking with the Charge taken; none for a unit that may not be moved. A rolled distance is unknown before the roll and adds nothing.
    /// </summary>
    static Dictionary<Guid, double> ChargePlacements(GameState state, PropertySet props, Guid unit, IReadOnlyList<Guid> models)
    {
        var reach = new Dictionary<Guid, double>();
        if (GfMoves.MayNotBeMoved(state, props, unit)) return reach;
        var terrain = Battlefield.TerrainUnder(state, unit);
        foreach (var m in models)
        {
            var live = LiveProperties.Settle(new Interaction(state, props, Party.Of(state, unit, [m], []), null, null, GfNames.Charge, null, terrain, GfNames.BeforeAttacking));
            var rows = live.AtPoint(Side.Attacker, GfNames.BeforeAttacking).Where(x => x.Effect is { Kind: EffectKind.Place, AmountDice: null }).ToList();
            if (rows.Count > 0) reach[m] = rows.Max(x => (double)x.Effect.EffectiveAmount(null));
        }
        return reach;
    }

    sealed class ChargeTargetStep : IStep
    {
        public string Name => "charge-target";
        public StepOutcome Run(StepContext ctx)
        {
            if (ctx.History.LastClosed() is { } answered)
            {
                var picked = GfAnswers.Pieces(answered.Single, answered.Ask);
                if (picked.Count == 0) return new Finish([]);   // an answer that names no offered unit is no target
                var range = Battlefield.UnitDistance(ctx.State, Charger(ctx), picked[0]) ?? 0;
                var values = new Dictionary<string, int> { [GfNames.ChargeRangeKey] = (int)Math.Round(range * 100) };
                foreach (var (key, value) in GfTargets.Keys((answered.Ask.Legal as PieceSelection)?.Closest, [picked[0]]) ?? new Dictionary<string, int>()) values[key] = value;
                return new Complete([], values);
            }
            var unit = Charger(ctx);
            var team = ctx.ActorTeam;
            var targets = ChargeTargets(ctx.State, ctx.Properties, unit);
            // Instinctive: "it must immediately attack the closest valid target".
            if (ctx.Projection.Units[unit].Conditions.Contains(GfNames.InstinctiveCondition)) targets = GrimdarkFutureRules.Closest(ctx.State, unit, targets);
            // p.7: "if being within charge distance becomes impossible (due to killed models, special rules, etc.)" after the action was taken.
            if (targets.Count == 0) return new Finish([]);
            return new OpenAsks([ctx.Ask("charge_target", "Charge which unit?", team!.Value, new PieceSelection(targets, 1, 1, Closest: GfTargets.Offered(ctx, unit, targets)))]);
        }
    }
}
