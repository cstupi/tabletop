using System.Runtime.CompilerServices;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;

namespace Tabletop.Rules.Opr;

/// <summary>AoF Grounded Speed: "If most models in this unit are within 1” of terrain when activated, this model may move +2” on Advance, and +4” on
/// Rush/Charge during this activation." activation-terrain writes GfNames.GroundedWhenActivated; a read made before the activation counts it as held.</summary>
public static partial class GfMoves
{
    static readonly ConditionalWeakTable<PropertySet, StrongBox<bool>> GroundedReaders = new();

    static bool ReadsGrounded(Effect e) => e.Conditions.Any(c => c.Kind == ConditionKind.ActorState && c.Values.Contains(GfNames.GroundedWhenActivated)) || e.Children.Any(ReadsGrounded);

    /// <summary>Whether activation-terrain writes GfNames.GroundedWhenActivated for the unit now: some model of it in play carries an entry whose rows read
    /// it (actor_state), and most living models are within 1" of terrain as position_terrain reads it for a lone party (Battlefield.TerrainUnder's
    /// "near"). Never for a set without such an entry (looked up once per set).</summary>
    public static bool GroundedWhenActivated(GameState state, PropertySet props, Guid unit)
    {
        if (!GroundedReaders.GetValue(props, p => new StrongBox<bool>(p.Entries.Any(e => e.Effects.Any(ReadsGrounded)))).Value) return false;
        if (!Battlefield.TerrainUnder(state, unit).Contains("near")) return false;
        return Lookup.AliveModels(state, unit).Any(m => LiveProperties.Settle(new Interaction(state, props, Party.Of(state, unit, [m], []), null, null, null, null, []))
            .On(Side.Attacker).Any(p => p.Entry.Effects.Any(ReadsGrounded)));
    }

    /// <summary>The unit conditions the unit's activation would write as it starts, for a read made before it (the activate Ask's charge reach,
    /// GfMelee.ChargeDistance): GfNames.GroundedWhenActivated when the unit has taken no action this round and GroundedWhenActivated holds; else none (nor inside an activation
    /// already opened, GfActivate, which wrote it where the unit stood).</summary>
    public static IReadOnlyList<string> ActivationConditions(GameState state, PropertySet props, Guid unit) =>
        state.Projection.Units[unit].Actions.Count == 0 && !GfActivate.IsOpen(state, unit) && GroundedWhenActivated(state, props, unit) ? [GfNames.GroundedWhenActivated] : [];
}
