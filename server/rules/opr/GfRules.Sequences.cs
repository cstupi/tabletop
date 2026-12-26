using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>The interpreter plan's partial of GrimdarkFutureRules (identity is in the skeleton's GfRules.cs; the scheduler's hooks in GfRules.Scheduling.cs and GfRules.Deployment.cs; the answer judge in GfRules.Moves.cs). The sequence catalog fills in over Tasks 12–17.</summary>
public sealed partial class GrimdarkFutureRules
{
    /// <summary>A flagged interpretation, not a silent guess (action sequences → Rulings): the scope is the activation, so a caster that failed a spell may try it again in a later activation.</summary>
    public const string OneTryPerSpellScope = "activation";

    private readonly Lazy<IReadOnlyDictionary<string, Sequence>> _sequences;

    /// <summary>This edition's sequence catalog, built once per instance on first use.</summary>
    private IReadOnlyDictionary<string, Sequence> BuildSequences() => new Sequence[]
    {
        GfRolls.RollOffSequence(),
        GfAttack.DealWounds(),
        GfAttack.AttackSequence(Core),
        GfAttack.ResolveHits(Core),
        GfShooting.Shooting(),
        GfActivate.Activate(),
        GfMoves.Hold(),
        GfMoves.Advance(),
        GfMoves.Rush(),
        GfMoves.DangerousTerrain(),
        GfMoves.DangerousTerrain36(),
        GfMoves.Idle(),
        GfMoves.Reposition(),
        GfMorale.MoraleTest(Core),
        GfMelee.Charge(),
        GfMelee.Melee(Core, Game),
        GfCasting.Casting(Core.TargetBeforeSpend),
        GfCasting.SpellHits(),
        GfCasting.SpellTest(),
        GfPick.PickRule(),
        GfChoice.ChooseEffect(),
        GfActivationEnd.Window(),
        GfActivationEnd.Coordinate(),
        GfActivationEnd.AfterDeploy(),
        GfAmbush.AmbushRedeploy(),
        GfRuleHits.RuleHits(),
        GfRuleHits.RuleWounds(),
        GfStrikeRolls36.StrikeRolls(),
        GfMarkers.Rally(),
        GfContainers.TransportDestroyed(Core),
        GfReserves.PlaceReserve(),
        GfSpellSupport.Pick(),
        GfCarrying.PickUp(),
        GfCarrying.Drop(),
    }.ToDictionary(s => s.Name);

    public Sequence Sequence(string name) => _sequences.Value.TryGetValue(name, out var s) ? s : throw new UnknownSequenceException(name);
    /// <summary>A casting frame whose pick-spell recorded no target-first order keeps the spend-first order (GfCasting.SpendFirst).</summary>
    public Sequence SequenceOf(GameState state, Frame frame) =>
        Core.TargetBeforeSpend && GfCasting.SpendFirst(frame) ? SpendFirstCasting : Sequence(frame.Sequence);
    static readonly Sequence SpendFirstCasting = GfCasting.Casting(targetsFirst: false);
    public string? ActionSequence(string actionName) => actionName switch
    {
        GfNames.Hold => GfNames.HoldSeq, GfNames.Advance => GfNames.AdvanceSeq, GfNames.Rush => GfNames.RushSeq, GfNames.Charge => GfNames.ChargeSeq, ActivationOption.Idle => GfNames.IdleSeq, ActivationOption.Activate => GfNames.ActivateSeq,
        _ => null,   // an out-of-set action accepted under warn/silent: recorded, no sequence
    };
    public RollSpec RollSpec(string roll) => GfRolls.Spec(roll);
    public string HitRoll => GfNames.Hit;
    public string DefenseRoll => GfNames.DefenseRoll;
    /// <summary>The attack is "next time the effect would apply": a once grant read under an attack root is held to its `attack-end` (GfAttack.AttackEndStep).</summary>
    public bool HoldsOnceGrants(string sequence) => GfAttack.IsAttackRoot(sequence);
    public IReadOnlyList<Reaction> ReactionsAt(GameState state, PropertySet properties, string point, FrameView frame) => GfHooks.ReactionsAt(state, properties, point, frame);
    public IReadOnlyList<SequenceStart> EndOfTurnSequences(GameState state, PropertySet properties, TurnContext turn) => GfActivationEnd.Sequences(state, properties, turn.Activation);
    public IReadOnlyList<StateChange> OnRoundStarted(GameState state, PropertySet properties, int round) => round == 0 ? [] : GfHooks.OnRoundStarted(state, properties);
    public IReadOnlyList<StateChange> OnTurnEnded(GameState state, PropertySet properties, TurnContext turn) => GfHooks.OnTurnEnded(state, properties, turn);
    public IReadOnlyList<Guid>? OrderReactions(GameState state, Guid? actorTeam, IReadOnlyList<Guid> reactingTeams) => null;
}
