using Tabletop.Engine.Effects;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.Protocol;
using static Tabletop.Rules.Opr.GfNames;

namespace Tabletop.Rules.Opr;

/// <summary>The scheduler plan's partial: phases, first team, the turn's legal set and how an answer is read. Every member is a pure reading of GameState.</summary>
public sealed partial class GrimdarkFutureRules
{
    public IReadOnlyList<string> PhasesBeforeRounds { get; } = [Deployment, Scouts];
    public IReadOnlyList<string> PhasesInTurn { get; } = [];

    /// <summary>
    /// Page 6: deployment order is a roll-off, and page 50 keeps one for a free-for-all's deploy order. Turn order is not a roll-off
    /// at any team count: page 7 gives round one to the team that deployed first and every later round to whoever finished activating
    /// first, and page 50 says the same for 3 and 4 players. One rule for two teams and for many, so nothing branches on the team count.
    /// </summary>
    public FirstTeamDecision FirstTeam(GameState state, int round, IReadOnlyList<Guid> teams)
    {
        if (round == 0) return new RollOffNeeded(RollOffSeq);
        var previous = state.Projection.Scheduler.Order.Count > 0 ? state.Projection.Scheduler.Order : teams;
        if (round == 1) return new OrderedTeams(previous);
        var log = SchedulerLog.Of(state);
        var ended = log.LastTurnEndedByTeam(log.SinceRound);           // the round just finished: its round_started is still the last
        return new OrderedTeams(previous.OrderBy(t => ended.GetValueOrDefault(t, 0L)).ThenBy(t => TeamUnits.IndexOf(previous, t)).ToList());
    }

    public TurnAsk? LegalTurn(GameState state, PropertySet props, Guid teamId)
    {
        var phase = state.Projection.Scheduler.Phase;
        if (phase is Deployment or Scouts) return DeployAsk(state, props, teamId, phase);
        var options = ActivationOptions(state, props, teamId, ActionRows(props)).ToList();
        // p.7: "Players must activate one unit that has not been activated yet". An Ask exists only while the team holds a legal activation,
        // so strict offers no pass; warn and silent keep it in the set, and warn's AnswerBreach (PassBreach) records it.
        return options.Count == 0 ? null
            : new TurnAsk(AskQuestions.Activate, "Activate a unit", new Options(options), AllowPass: state.Info.Enforcement != Enforcement.Strict);
    }

    /// <summary>Stops at the first option: each unit's options cost a charge search over every enemy.</summary>
    public bool HasLegalTurn(GameState state, PropertySet props, Guid teamId) => state.Projection.Scheduler.Phase is Deployment or Scouts
        ? LegalTurn(state, props, teamId) is not null
        : ActivationOptions(state, props, teamId, ActionRows(props)).Any();

    static IReadOnlyList<string> ActionRows(PropertySet props) => props.Actions.Select(a => a.Name).ToList();

    /// <summary>p.7: "Players must activate one unit that has not been activated yet". A pass to an activate Ask, which is open only while the team holds a legal activation.</summary>
    static AnswerBreachFound? PassBreach(Ask ask, AskAnswer answer) =>
        answer is Passed && ask.FrameId is null && ask.Question == AskQuestions.Activate
            ? new(GfNames.ActivationRequiredRule, "a team with an unactivated unit must activate one")
            : null;

    /// <summary>
    /// Page 13: Aircraft "may only use Advance actions ... (even if Shaken)", and "their mandatory move doesn't break the staying idle
    /// requirement to stop being Shaken" — so Aircraft is read before Shaken, and a Shaken Aircraft is offered Advance, not Idle.
    /// Page 10: every other Shaken unit "must spend their activation being idle". Page 14: Immobile and 3.5.1 p.13 Artillery mean Hold only (3.6.1 p.14 Immobile also "may not move or be moved": GfMoves.MayNotBeMoved) (3.6.0 p.13 Artillery may move: OprCore.ArtilleryHoldOnly);
    /// 3.6.0 p.14 Cumbersome means Hold or Advance (OprCore.HasCumbersome). Each restricts the whole unit when any model in play holds it (GfMoves.AnyModelHas).
    /// Page 7: Charge needs an enemy unit within charge distance.
    /// </summary>
    public static IReadOnlyList<string> ActionsFor(GameState state, PropertySet props, UnitInPlay unit, IReadOnlyList<string> actionRows) =>
        ActivationChoices(state, props, unit, actionRows).Actions;

    /// <summary>ActionsFor with the reason the set is limited, in the book's words, for AskOption.Note; null when nothing limits it.</summary>
    public static (IReadOnlyList<string> Actions, string? Note) ActivationChoices(GameState state, PropertySet props, UnitInPlay unit, IReadOnlyList<string> actionRows)
    {
        if (GfMoves.IsAircraft(state, props, unit.Id)) return (actionRows.Where(a => a == Advance).ToList(), AircraftNote);
        if (unit.Conditions.Contains(Shaken)) return ([ActivationOption.Idle], ShakenNote);
        if (GfMoves.AnyModelHas(state, props, unit.Id, Immobile)) return (actionRows.Where(a => a == Hold).ToList(), OprCore.Of(state).ImmobileNote);
        if (OprCore.Of(state) is { ArtilleryHoldOnly: true } edition && GfMoves.AnyModelHas(state, props, unit.Id, Artillery))
            return (actionRows.Where(a => a == Hold).ToList(), edition.ArtilleryNote);
        if (OprCore.Of(state) is { HasCumbersome: true } cumbersome && GfMoves.AnyModelHas(state, props, unit.Id, GfNames.Cumbersome))
            return (actionRows.Where(a => a is Hold or Advance).ToList(), cumbersome.CumbersomeNote);
        // Instinctive: "must immediately attack the closest valid target": a Charge when one is open, or an action it shoots in when it can
        // shoot (p.7: Rush "can't shoot"); the player picks between the two.
        if (InstinctiveAttack(state, props, unit) is { } attack)
            return (actionRows.Where(a => a == Charge ? attack.Charge : attack.Shoot && a != Rush).ToList(), InstinctiveNote);
        // p.7: "Units may only take a Charge action if at least one model is within charge distance of the target unit"; 3.5.1 p.11, 3.6.0 p.12 hold a
        // move in or through Difficult terrain to 6", so a target only that cap keeps out of reach gets its own note.
        var distances = new Dictionary<Guid, double>();
        if (!actionRows.Contains(Charge) || GfMelee.HasChargeTarget(state, props, unit.Id, distances: distances)) return (actionRows, null);
        var note = GfMelee.HasChargeTarget(state, props, unit.Id, difficult: false, distances) ? DifficultNoChargeNote : NoChargeNote;
        return (actionRows.Where(a => a != Charge).ToList(), note);
    }

    public const string AircraftNote = "Aircraft: may only use Advance actions, even if Shaken";
    public const string ShakenNote = "Shaken: must spend this activation being idle, which stops it being Shaken at the end of the activation";
    public const string NoChargeNote = "No Charge: no enemy unit within charge distance";
    public const string DifficultNoChargeNote = "No Charge: moving in or through Difficult terrain limits the move to 6\", which reaches no enemy unit";

    public Activation? ReadAnswer(GameState state, Guid teamId, AskAnswer answer) => answer switch
    {
        // Re-Deployment's pick of a unit on the table in the Scouts phase: its models leave the table, to be deployed again.
        SelectedPieces { PieceIds: [var unit] } when state.Projection.Units.TryGetValue(unit, out var picked) && state.Projection.Scheduler.Phase == Scouts
            && TeamUnits.ModelsOf(state, picked).Any(m => m.Location is OnTable) && GfAmbush.ReDeployable(state, teamId).Contains(unit) && !GfAmbush.PlacedSincePicked(state, picked)
            => new Activation(unit, Deploy, false, [new ModelsMoved(TeamUnits.ModelsOf(state, picked).Where(m => m.Location is OnTable).Select(m => new ModelRelocation(m.Id, m.Location, new OnShelf())).ToList()),
                new ConditionSet(new Subject(SubjectKind.Unit, unit), GfAmbush.ReDeployed, true)]),
        SelectedPieces { PieceIds: [var unit] } when state.Projection.Units.ContainsKey(unit) => new Activation(unit, Deploy, false, []),
        // Delayed Action: the turn passes with the unit unrecorded, so it may still be activated later.
        Chosen c when ActivationOption.TryParse(c.OptionId, out var unit, out var action) && state.Projection.Units.ContainsKey(unit) && action == Delay
            => new Activation(unit, action, false, []),
        // The activation is opened: its sequence asks the action and records it (GfActivate).
        Chosen c when ActivationOption.TryParse(c.OptionId, out var unit, out var action) && state.Projection.Units.ContainsKey(unit) && action == ActivationOption.Activate
            => new Activation(unit, action, true, []),
        Chosen c when ActivationOption.TryParse(c.OptionId, out var unit, out var action) && state.Projection.Units.ContainsKey(unit)
            => new Activation(unit, action, true, ActivationChanges(state, unit, action)),
        _ => null,
    };

    /// <summary>Deploying ends when the last model of the unit has a placement (scheduler → Deployment). Idle runs its own sequence (p.10, p.11 "or is activated in it").</summary>
    public bool ActivationComplete(GameState state, Activation activation) =>
        activation.Action != Deploy || !TeamUnits.ModelsOf(state, state.Projection.Units[activation.UnitId]).Any(m => m.Location is OnShelf);

    /// <summary>
    /// A deploy pick whose unit, every model still on the shelf, was set aside since (Deployment: p.13 Ambush "may be set aside before
    /// deployment") or returned to deployment since (Scouts: no longer a set-aside Scout). Re-Deployment's units are not set aside and stand.
    /// </summary>
    public bool ActivationWithdrawn(GameState state, Activation activation, long answeredAt)
    {
        var p = state.Projection;
        if (activation.Action != Deploy || p.Scheduler.Round != 0 || !p.Units.TryGetValue(activation.UnitId, out var unit) || !TeamUnits.AllShelved(state, unit)) return false;
        var aside = unit.Conditions.Contains(SetAside);
        var outOfPhase = p.Scheduler.Phase switch
        {
            Deployment => aside,
            Scouts => !aside && !unit.Conditions.Contains(GfAmbush.ReDeployed),
            _ => false,
        };
        return outOfPhase && EventApplier.EffectiveLog(state.Applier.Log).Any(e => e.Seq > answeredAt && e.Payload is ConditionSet c
            && c.Subject.Id == unit.Id && c.Condition == SetAside);
    }
}
