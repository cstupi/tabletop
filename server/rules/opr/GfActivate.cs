using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// An activation opened before its action is declared (spec 2026-12-21-charge-reach-and-activation-moves-design.md → 2, #133): a unit with a rule at
/// activation-start ("When this unit is activated, you may move all models with this rule in it by up to D3"": Wave-Step, Rapid Blink) is offered
/// `Activate` in place of its actions. The `activate` sequence runs activation-terrain and the activation-start window, then asks the action from where
/// the unit now stands (`declare-action`) and pushes that action's sequence, whose own two opening steps stand aside (Opened).
/// </summary>
public static class GfActivate
{
    public static Sequence Activate() => new(GfNames.ActivateSeq,
        [new GfMoves.ActivationTerrainStep(), new GfMoves.PointWindowStep(GfNames.ActivationStart, "activation-start"), new DeclareStep(), new ActStep()]);

    /// <summary>The action sequence was pushed by an opened activation, so its activation-terrain and activation-start steps have run.</summary>
    public static bool Opened(FrameView frame) => frame.Parent?.Frame.Sequence == GfNames.ActivateSeq;

    /// <summary>The unit's opened activation is running: what it reads of its start has been written.</summary>
    public static bool IsOpen(GameState state, Guid unit) => state.Projection.Stack.Any(f => f.Sequence == GfNames.ActivateSeq && f.Context.ActorUnitId == unit);

    /// <summary>
    /// The rules the unit would be offered at activation-start if it were activated now, by name, as GfHooks.ReactionsAt and OptionalRoll offer them. A
    /// use counted per activation is unused, since the activation has not begun; a use counted per game or round is read from the log.
    /// </summary>
    public static IReadOnlyList<string> StartRules(GameState state, PropertySet props, Guid unit)
    {
        if (state.Projection.Units[unit].Conditions.Contains(GfNames.Shaken) || Lookup.LivingModels(state, unit).Count == 0 || Teams.Of(state, unit) is null) return [];
        var names = new List<string>();
        if (GfReserves.SpawnOffers(state, unit).Any()) names.Add(GfReserves.Spawn);
        var terrain = Battlefield.TerrainUnder(state, unit);
        var unmoved = GfMoves.MayNotBeMoved(state, props, unit);
        foreach (var party in GfHooks.HolderParties(state, props, unit))
        {
            var live = LiveProperties.Settle(new Interaction(state, props, party, null, null, ActivationOption.Activate, null, terrain, GfNames.ActivationStart));
            foreach (var source in live.On(Side.Attacker))
                if (source.Effects.Any(e => e.Conditions.Any(c => c.Kind == ConditionKind.AtPoint && c.Values.Contains(GfNames.ActivationStart))
                        && (e.Kind == EffectKind.SetCondition || GfHooks.IsOptionalRoll(e) || !unmoved && e.Kind is EffectKind.Move or EffectKind.Place)
                        && e.Conditions.Where(c => !PerActivation(c)).All(c => Conditions.Holds(live.Interaction, source.Holder, c, source, null, live))))
                    names.Add(source.Entry.Name);
        }
        return names.Distinct().ToList();
    }

    static bool PerActivation(EffectCondition c) => c.Kind == ConditionKind.UsageCount && c.Values.FirstOrDefault() == "activation";

    /// <summary>What an activate Ask offers for the unit: `Activate` alone when a rule acts as it activates, else its actions (ActivationChoices).</summary>
    public static (IReadOnlyList<string> Actions, string? Note) Choices(GameState state, PropertySet props, UnitInPlay unit, IReadOnlyList<string> actionRows) =>
        StartRules(state, props, unit.Id) is { Count: > 0 } rules
            ? ([ActivationOption.Activate], $"{string.Join(", ", rules)}: used as the unit activates, before its action is picked")
            : GrimdarkFutureRules.ActivationChoices(state, props, unit, actionRows);

    /// <summary>The action an activation came to: the one declared inside it when it was opened with `Activate`, else its own.</summary>
    public static string ActionOf(GameState state, Guid unit, string action) =>
        action != ActivationOption.Activate ? action : state.Projection.Units[unit].Actions.LastOrDefault() ?? ActivationOption.Idle;

    public static Activation Resolved(GameState state, Activation activation) => activation with { Action = ActionOf(state, activation.UnitId, activation.Action) };

    /// <summary>An opened activation that ended with no action declared (abandoned from the menu) is an activation all the same: recorded as idle, so the
    /// unit is not offered again this round. Nothing for a unit with no model left in play.</summary>
    public static IReadOnlyList<StateChange> Undeclared(GameState state, TurnContext turn) =>
        turn.Activation is { Action: ActivationOption.Activate } a && Lookup.AliveModels(state, a.UnitId).Count > 0
            && !EventApplier.EffectiveLog(state.Applier.Log).Where(e => e.Seq > turn.AnsweredAtSeq)
                .SelectMany(e => e.Payload is StepCompleted s ? s.Changes.Cast<EventPayload>() : [e.Payload]).Any(p => p is ActionRecorded r && r.UnitId == a.UnitId)
            ? [new ActionRecorded(a.UnitId, ActivationOption.Idle)] : [];

    /// <summary>Asks the unit's action, as the activate Ask does for a unit with no such rule, and records it. An answer outside the set (warn, silent) that
    /// names an action of this unit is played, as the scheduler plays one; a pass there is an idle activation.</summary>
    sealed class DeclareStep : IStep
    {
        public string Name => GfNames.DeclareActionStep;
        public StepOutcome Run(StepContext ctx)
        {
            var id = ctx.Frame.Context.ActorUnitId!.Value;
            if (Lookup.AliveModels(ctx.State, id).Count == 0) return new Finish([]);
            var unit = ctx.Projection.Units[id];
            if (ctx.History.LastClosed(AskQuestions.Activate) is not { } closed)
            {
                var (actions, note) = GrimdarkFutureRules.ActivationChoices(ctx.State, ctx.Properties, unit, ctx.Properties.Actions.Select(a => a.Name).ToList());
                // The first move ended within 1" of another unit: an action that moves it has to follow (GfMoves.StartSpacingBreach).
                if (GfMoves.MustGetClear(ctx.State, id) && actions.Any(a => a is GfNames.Advance or GfNames.Rush or GfNames.Charge))
                    (actions, note) = ([.. actions.Where(a => a != GfNames.Hold)], "Within 1\" of another unit: move away or charge");
                return actions.Count == 0 ? new Finish([new ActionRecorded(id, ActivationOption.Idle)])
                    : new OpenAsks([ctx.Ask(AskQuestions.Activate, "Pick an action", ctx.ActorTeam!.Value, new Options(actions.Select(a => ActivationOption.For(unit, a, note)).ToList()),
                        allowPass: ctx.State.Info.Enforcement != Enforcement.Strict)]);
            }
            var changes = GrimdarkFutureRules.ActivationChanges(ctx.State, id, Declared(closed.Single, id) ?? ActivationOption.Idle).ToList();
            // Instinctive: "if it is able to shoot/charge an enemy unit", read where the unit stands once its activation-start rules have acted.
            if (GrimdarkFutureRules.InstinctiveAttack(ctx.State, ctx.Properties, unit) is not null)
                changes.Add(new ConditionSet(new Subject(SubjectKind.Unit, id), GfNames.InstinctiveCondition, true));
            return new Complete(changes);
        }
    }

    static string? Declared(AskAnswer? answer, Guid unit) =>
        answer is Chosen c && ActivationOption.TryParse(c.OptionId, out var named, out var action) && named == unit && action is not (ActivationOption.Activate or GfNames.Delay) ? action : null;

    sealed class ActStep : IStep
    {
        public string Name => "act";
        public StepOutcome Run(StepContext ctx)
        {
            var unit = ctx.Frame.Context.ActorUnitId!.Value;
            var answer = ctx.Frame.Frame.Steps.LastOrDefault(s => s.Step == GfNames.DeclareActionStep)?.Answer;
            if (ctx.History.Children.Count > 0 || Declared(answer, unit) is not { } action || ctx.Rules.ActionSequence(action) is not { } sequence) return new Complete([]);
            return new Push(sequence, new SequenceContext(unit, [], [], action));
        }
    }
}
