using System.Runtime.CompilerServices;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>The hooks the scheduler calls, and who may react at a window. Every reading is of the projection and the log, never of a flag.</summary>
public static class GfHooks
{
    /// <summary>Round boundary: fatigue clears (action sequences → Fatigue); every Caster(X) gets X tokens, capped at 6, on the table or not (p.13).</summary>
    public static IReadOnlyList<StateChange> OnRoundStarted(GameState state, PropertySet props)
    {
        var changes = new List<StateChange>();
        foreach (var u in state.Projection.Units.Values.Where(u => u.Conditions.Contains(GfNames.Fatigued)))
            changes.Add(new ConditionSet(new Subject(SubjectKind.Unit, u.Id), GfNames.Fatigued, false));
        // p.13 gives tokens "even if they are not on the table" and says nothing of casualties; a dead model's tokens are never spent because ReactionsAt only counts AliveModels.
        foreach (var u in state.Projection.Units.Values)
            foreach (var c in new[] { GfNames.MovedThisRound, GfNames.ActivatedAndMoved, GfAmbush.AmbushedThisRound, GfAmbush.ReDeployed }.Concat(GfNames.RoundConditions).Where(u.Conditions.Contains))
                changes.Add(new ConditionSet(new Subject(SubjectKind.Unit, u.Id), c, false));
        // Caster Group's caster and Spell Accumulator's tokens with them (GfSpellSupport).
        changes.AddRange(GfSpellSupport.RoundStartTokens(state));
        // The Growths: "place one marker on it at the beginning of each round if it's on the table and isn't Shaken".
        changes.AddRange(GfMarkers.AtRoundStart(state, props));
        return changes;
    }

    /// <summary>turn_ended: the wounds-this-activation counters and moved clear (whole-design review → Gaps filled); an activation spent idle stops the unit being Shaken (p.10).</summary>
    public static IReadOnlyList<StateChange> OnTurnEnded(GameState state, PropertySet props, Tabletop.Engine.Scheduler.TurnContext turn)
    {
        var changes = state.Projection.Units.Values.Where(u => u.WoundsThisActivation > 0).Select(u => (StateChange)new WoundsThisActivationSet(u.Id, 0)).ToList();
        // moved is "moved this activation", which is what p.14 Indirect's "shooting after moving" reads under 3.5.1; 3.6.0 p.14 Indirect reads the Hold action instead (OprCore.IndirectNeedsHold).
        changes.AddRange(state.Projection.Units.Values.Where(u => u.Conditions.Contains(GfNames.Moved)).Select(u => (StateChange)new ConditionSet(new Subject(SubjectKind.Unit, u.Id), GfNames.Moved, false)));
        // Instinctive's mark is the activation's: "that attack".
        changes.AddRange(state.Projection.Units.Values.Where(u => u.Conditions.Contains(GfNames.InstinctiveCondition)).Select(u => (StateChange)new ConditionSet(new Subject(SubjectKind.Unit, u.Id), GfNames.InstinctiveCondition, false)));
        changes.AddRange(state.Projection.Units.Values.Where(u => u.Conditions.Contains(GfNames.CloseByStart)).Select(u => (StateChange)new ConditionSet(new Subject(SubjectKind.Unit, u.Id), GfNames.CloseByStart, false)));
        // AoF Ethereal ("until the end of that activation") and Grounded Speed ("during this activation").
        changes.AddRange(state.Projection.Models.Values.Where(m => m.Conditions.Contains(GfNames.Ethereal)).Select(m => (StateChange)new ConditionSet(new Subject(SubjectKind.Model, m.Id), GfNames.Ethereal, false)));
        changes.AddRange(state.Projection.Units.Values.Where(u => u.Conditions.Contains(GfNames.GroundedWhenActivated)).Select(u => (StateChange)new ConditionSet(new Subject(SubjectKind.Unit, u.Id), GfNames.GroundedWhenActivated, false)));
        // "until the end of the activation" (Vinci Tech, Versatile Expert, …): the activation's choice ends with it.
        changes.AddRange(GfChoice.ClearedAtActivationEnd(state, props));
        // Owner ruling: a granted Flying "applies to the whole move - its per activation": what this activation used and kept is spent now.
        changes.AddRange(GfMoves.FlyingHeldThisActivation(state, turn.AnsweredAtSeq));
        // p.10: "Shaken units must spend their activation being idle and doing nothing, which stops them from being Shaken at the end of their activation."
        // p.13: an Aircraft "may only use Advance actions … (even if Shaken)" and "their mandatory move doesn't break the staying idle requirement
        // to stop being Shaken" — so a Shaken Aircraft's Advance counts as having idled.
        if (turn.Activation is { } act) changes.AddRange(IdledOffShaken(state, props, GfActivate.Resolved(state, act)));
        changes.AddRange(GfActivate.Undeclared(state, turn));
        // p.14 Scout (3.6.0 p.15 the same): "May be set aside before deployment. After all other units are deployed, may be deployed ..." — once deployed it is no longer set aside.
        if (turn.Activation is { Action: GfNames.Deploy } deployed) changes.AddRange(ArrivedFromSetAside(state, deployed.UnitId));
        return changes;
    }

    /// <summary>p.10's Shaken clearing for an activation spent idle (or a Shaken Aircraft's Advance, p.13); nothing otherwise.</summary>
    public static IReadOnlyList<StateChange> IdledOffShaken(GameState state, PropertySet props, Tabletop.Engine.Scheduler.Activation act) =>
        state.Projection.Units[act.UnitId].Conditions.Contains(GfNames.Shaken)
            && (act.Action == Tabletop.Engine.Scheduler.ActivationOption.Idle || (act.Action == GfNames.Advance && GfMoves.IsAircraft(state, props, act.UnitId)))
            ? [new ConditionSet(new Subject(SubjectKind.Unit, act.UnitId), GfNames.Shaken, false)]
            : [];

    /// <summary>The set-aside conditions a deployed unit clears: its own, and (p.15: "units inside Transports are deployed at the same time as the Transport") those of the units inside its models.</summary>
    public static IReadOnlyList<StateChange> ArrivedFromSetAside(GameState state, Guid unitId)
    {
        var units = new[] { unitId }.Concat(state.Projection.Units[unitId].Definition.Models.SelectMany(m => Lookup.OccupantUnits(state, m.Id))).Distinct();
        return units.Where(u => state.Projection.Units[u].Conditions.Contains(GfNames.SetAside))
            .Select(u => (StateChange)new ConditionSet(new Subject(SubjectKind.Unit, u), GfNames.SetAside, false)).ToList();
    }

    /// <summary>p.10: at the end of an activation, a unit that took wounds leaving it at half or less tests; units that fought this melee compared wounds instead (3.6.0 p.10 compares the wounds each took during the activation, OprCore.MeleeLossByWoundsTaken). The actor bounds "this activation".</summary>
    public static IReadOnlyList<SequenceStart> EndOfTurnSequences(GameState state, PropertySet props, Guid? actor) =>
        UnitsToTestAtEndOfActivation(state, props, actor).Select(u => new SequenceStart(GfNames.MoraleTest, new SequenceContext(u, [], [], "wounds"))).ToList();

    public static IReadOnlyList<Guid> UnitsToTestAtEndOfActivation(GameState state, PropertySet props, Guid? actor)
    {
        var log = EventApplier.EffectiveLog(state.Applier.Log).ToList();
        var counted = GfActivationEnd.CountedMoraleWounds(log, actor);
        return state.Projection.Units.Values.Where(u => counted.GetValueOrDefault(u.Id).Count is var extra && u.WoundsThisActivation + extra > 0
                && Lookup.AliveModels(state, u.Id).Count > 0 && AtHalfOrLess(state, props, u.Id, extraWounds: extra) && !FoughtMeleeThisActivation(log, actor, u.Id))
            .Select(u => u.Id).ToList();
    }

    public static int StartingSize(GameState state, Guid unitId) => state.Projection.Units[unitId].Definition.Models.Count;

    /// <summary>Half or less of starting size, or of the Tough value for a single-model unit (p.10), as Lookup.RemainingSize counts them. Counted over the models
    /// still in play: a unit inside a transport has not lost a model by being carried. Extra wounds are laid first as deal-wounds lays them (GfAttack.LaidCasualties),
    /// on a copy: wounds a rule makes the unit count as having taken.</summary>
    public static bool AtHalfOrLess(GameState state, PropertySet props, Guid unitId, int extraWounds = 0)
    {
        var (remaining, starting) = Lookup.RemainingSize(state, unitId, GfNames.Tough);
        if (extraWounds > 0) remaining = StartingSize(state, unitId) == 1 ? Math.Max(0, remaining - extraWounds) : remaining - GfAttack.LaidCasualties(state, props, unitId, extraWounds);
        return remaining * 2 <= starting;
    }

    /// <summary>A melee sequence started since the actor's activation began, with this unit as charger or target. No activation frame in the log means no melee this activation — never a scan of the whole log, which would report a melee from an earlier round.</summary>
    public static bool FoughtMeleeThisActivation(GameState state, Guid? actor, Guid unitId) =>
        FoughtMeleeThisActivation(EventApplier.EffectiveLog(state.Applier.Log).ToList(), actor, unitId);

    static bool FoughtMeleeThisActivation(IReadOnlyList<GameEvent> log, Guid? actor, Guid unitId)
    {
        var activation = ActivationStart(log, actor);
        if (activation < 0) return false;
        return log.Skip(activation).Any(e => e.Payload is SequenceStarted { Sequence: GfNames.Melee } m && (m.Context.ActorUnitId == unitId || m.Context.TargetUnitIds.Contains(unitId)));
    }

    /// <summary>
    /// Who may react at a point. At before-attacking the acting unit's team may cast if a caster can afford an untried spell (p.13: "at any point before attacking"); under 3.6.0
    /// only until the activation's one cast window is over. At every point,
    /// each unit the point concerns (the actor; at after-melee the charger and then the defender) offers its live move rows at that point
    /// (army-rule hooks spec), one reaction per entry, pushing `reposition`; not a placement the action's move carries as a jump (GfMoves.Drags). A Shaken unit offers nothing: 3.5.1 p.10 says being idle means it "can't
    /// take any actions, or use any active special rules, such as casting spells, using buffs/debuffs on units, re-positioning, etc.".
    /// At before-attacking each carrying model also offers its Buff, Mark or Debuff (GfPick), pushing `pick-rule`.
    /// </summary>
    public static IReadOnlyList<Reaction> ReactionsAt(GameState state, PropertySet props, string point, FrameView frame)
    {
        if (frame.Context.ActorUnitId is not { } actor) return [];
        var reactions = new List<Reaction>();
        // 3.6.0 p.13 "Once per activation": no cast once the activation's one window is over (GfCasting.WindowClosed).
        if (point == GfNames.BeforeAttacking && !Shaken(state, actor) && !(OprCore.Of(state).OneCastWindow && GfCasting.WindowClosed(frame, actor))
            && GfCasting.SpellOptions(state, props, actor).Count > 0 && Teams.Of(state, actor) is { } own)
            reactions.Add(new Reaction(own, GfCasting.CastOption, "Cast a spell", GfNames.CastingSeq, new SequenceContext(actor, [], [], null), Direct: true));
        IEnumerable<Guid> units = point == GfNames.AfterMelee ? [actor, .. frame.Context.TargetUnitIds.Take(1)] : [actor];
        foreach (var unit in units)
        {
            // A unit inside a Transport is activated there and makes the choices of its activation's start; it has no position for any other point's rules.
            var standing = Lookup.LivingModels(state, unit).Count > 0;
            if (Shaken(state, unit) || !(standing || point == GfNames.ActivationStart && Lookup.AliveModels(state, unit).Count > 0) || Teams.Of(state, unit) is not { } team) continue;
            // Army-book rules spec → the pick: one use per carrying model that has not used it this activation and has a target now.
            if (point == GfNames.BeforeAttacking)
                foreach (var (entry, model) in GfPick.Offers(state, props, unit))
                    reactions.Add(new Reaction(team, GfPick.Key(entry.Name, model), $"{entry.Name} ({state.Projection.Models[model].Slot.Name}): pick a target",
                        GfNames.PickRuleSeq, new SequenceContext(unit, [], [], GfPick.Key(entry.Name, model)), new TargetRange(entry.Name, entry.Targeting!.Range, model), GfPick.OpensDirectly(entry)));
            // Spawn: "Once per game, when this model is activated, you may place a new unit of X" (GfReserves).
            if (point == GfNames.ActivationStart)
                foreach (var (model, reserve) in GfReserves.SpawnOffers(state, unit))
                    reactions.Add(new Reaction(team, $"{GfReserves.Spawn}|{model:N}", $"{GfReserves.Spawn} ({state.Projection.Models[model].Slot.Name}): place {state.Projection.Units[reserve].Definition.Name}",
                        GfReserves.PlaceReserveSeq, new SequenceContext(unit, [reserve], [], GfReserves.Spawn)));
            // "When this unit is activated, pick one effect: … all models with this rule in this unit …": offered when any model in play holds the
            // rule, asked over each holder party (HolderParties); the chosen effect's rows reach the holders.
            var terrain = Battlefield.TerrainUnder(state, unit);
            var atPoint = HolderParties(state, props, unit)
                .SelectMany(p => LiveProperties.Settle(new Interaction(state, props, p, null, null, frame.Context.Action, null, terrain, point)).AtPoint(Side.Attacker, point)).ToList();
            if (point == GfNames.ActivationEnd && GfAmbush.MayReDeploy(state, unit))
                reactions.Add(new Reaction(team, $"{GfAmbush.AmbushReDeployment}|{unit:N}", $"{GfAmbush.AmbushReDeployment}: remove, and deploy as an Ambusher next round",
                    GfAmbush.AmbushRedeploySeq, new SequenceContext(unit, [], [], GfAmbush.AmbushReDeployment)));
            // A set_condition row at a point is one effect of a rule's choice ("pick one effect"): the rule offers one choose-effect use, which asks which.
            var unmoved = Unmoved(state, props, unit);
            foreach (var (source, row) in atPoint.Where(x => x.Effect.Kind is EffectKind.SetCondition || !unmoved && x.Effect.Kind is EffectKind.Move or EffectKind.Place).DistinctBy(x => x.Source.Entry.Name)
                .Where(x => !(point == GfNames.BeforeAttacking && GfMoves.IsJump(x.Effect) && GfMoves.Drags(state, props, unit, frame) && !Prompted(state, frame, unit, x.Source.Entry.Name))))
                reactions.Add(new Reaction(team, $"{source.Entry.Name}|{unit:N}", Label(source, row),
                    row.Kind == EffectKind.SetCondition ? GfNames.ChooseEffectSeq : GfNames.RepositionSeq, new SequenceContext(unit, [], [], source.Entry.Name), Direct: !OncePerGame(source.Entry)));
        }
        return reactions;
    }

    /// <summary>No rule moves or places the unit now: it may not be moved (GfMoves.MayNotBeMoved), or it is inside a Transport and has no position to move from.</summary>
    internal static bool Unmoved(GameState state, PropertySet props, Guid unit) => Lookup.LivingModels(state, unit).Count == 0 || GfMoves.MayNotBeMoved(state, props, unit);

    /// <summary>This frame's window has offered the rule's placement on its own, and no move has taken it as a jump since: a game saved with that Ask open,
    /// before a move carried its jumps (GfMoves.JumpsLeft), finishes it as it began.</summary>
    static bool Prompted(GameState state, FrameView frame, Guid unit, string rule) =>
        FrameReader.Recorded(state, frame.Id, AskQuestions.React)?.Legal is Options asked && asked.Choices.Any(c => c.Id == $"{rule}|{unit:N}") && !GfMoves.Jumped(state, unit, rule);

    /// <summary>
    /// A rule's optional roll at a point (Reckless Piercing: "When … activated, you may roll one die. On a 2+ … but on a 1 …"): a `roll` row at the point
    /// whose children are all `set_condition`. The actor's team is asked `use_rule` (Yes or No, a pass is No) once per entry; Yes rolls the row's dice
    /// against its threshold, and the step's repeat sets the plain children's unit conditions on a success of the dice as they then stand, the `onFail`
    /// ones on a failure (opr-sequences.md → Dice edits). Each answer rides the frame as
    /// `use_&lt;unit&gt;_&lt;entry&gt;` (GfAttack.FeatKey) and the step repeats, so the point's window follows. Null when nothing is left to ask.
    /// A Shaken unit is asked nothing: AoF 3.6.1 p.10 "When activated, Shaken units must spend their activation being idle (can't use any actions, or use
    /// any active special rules …)", and "you may roll one die" when "activated" is such a rule.
    /// </summary>
    public static StepOutcome? OptionalRoll(StepContext ctx, string point)
    {
        if (!HasOptionalRoll(ctx.Properties) || ctx.Frame.Context.ActorUnitId is not { } unit || !ctx.Projection.Units.ContainsKey(unit) || Shaken(ctx.State, unit)
            || Lookup.AliveModels(ctx.State, unit).Count == 0 || ctx.TeamOf(unit) is null) return null;
        var terrain = Battlefield.TerrainUnder(ctx.State, unit);
        string Key(string entry) => GfAttack.FeatKey(unit, entry);
        var rows = HolderParties(ctx.State, ctx.Properties, unit)
            .SelectMany(p => LiveProperties.Settle(new Interaction(ctx.State, ctx.Properties, p, null, null, ctx.Frame.Context.Action, null, terrain, point)).AtPoint(Side.Attacker, point))
            .Where(x => IsOptionalRoll(x.Effect))
            .DistinctBy(x => x.Source.Entry.Name).ToList();
        // opr-sequences.md → Dice edits: the roll's run records the dice and the repeat sets the conditions from the die as it then stands.
        if (rows.FirstOrDefault(x => ctx.Frame.Values.GetValueOrDefault(Key(x.Source.Entry.Name)) == Rolled) is { Source: not null } rolled)
        {
            var name = rolled.Source.Entry.Name;
            var stands = ctx.Frame.Frame.Steps.SelectMany(s => s.Rolls).LastOrDefault(r => r.Roll == name);
            if (stands is null) return new Complete([], new Dictionary<string, int> { [Key(name)] = 1 }, Repeat: true);
            var success = Tabletop.Engine.Dice.RollOutcome.Successes(stands) > 0;
            ctx.Applied.Add(name);
            var changes = rolled.Effect.Children.Where(c => c.OnFail != success && c.TargetCondition is not null)
                .Select(c => (StateChange)new ConditionSet(new Subject(SubjectKind.Unit, unit), c.TargetCondition!, true)).ToList();
            return new Complete(changes, new Dictionary<string, int> { [Key(name)] = 1 }, Repeat: true);
        }
        var pending = rows.FirstOrDefault(x => !ctx.Frame.Values.ContainsKey(Key(x.Source.Entry.Name)));
        if (pending.Source is null) return null;
        var (source, row) = pending;
        var entry = source.Entry.Name;
        if (ctx.History.LastClosed(GfAttack.UseRule) is not { } use)
            return new OpenAsks([GfAttack.UseAsk(ctx, unit, entry)]);
        if (use.Single is not Chosen { OptionId: "yes" }) return new Complete([], new Dictionary<string, int> { [Key(entry)] = 0 }, Repeat: true);
        GfAttack.RawRoll(ctx, entry, row);
        return new Complete([], new Dictionary<string, int> { [Key(entry)] = Rolled }, Repeat: true);
    }

    internal static bool IsOptionalRoll(Effect e) => e is { Kind: EffectKind.Roll, Children.Count: > 0 } && e.Children.All(c => c.Kind == EffectKind.SetCondition);

    /// <summary>The set has a row of OptionalRoll's shape, so no point window of a set without one settles a unit for it. Cached per set.</summary>
    static bool HasOptionalRoll(PropertySet props) => OptionalRollSets.GetValue(props, p => new StrongBox<bool>(p.AllEffects().Any(IsOptionalRoll))).Value!;

    static readonly ConditionalWeakTable<PropertySet, StrongBox<bool>> OptionalRollSets = new();

    /// <summary>OptionalRoll's `use_&lt;unit&gt;_&lt;entry&gt;` while the die is rolled and its conditions not yet set.</summary>
    const int Rolled = 2;

    /// <summary>
    /// The parties a unit-level trigger is asked over: the whole unit, then, for each played model entry of aggregation all whose text acts on
    /// "models with this rule" ("roll one die and apply one effect to all models with this rule", "pick one effect: … all models with this rule in
    /// this unit") and that some but not all of the unit's models in play hold, the models holding it. Army Forge puts a joined Hero's rules on its
    /// own slot only, so such a rule triggers when any model holds it and its effect reaches the holders (LiveProperties.Gather admits an all entry
    /// over a party only when every model of it holds the entry). A rule worded "all its models have this rule" stays the whole unit's.
    /// </summary>
    public static IReadOnlyList<Party> HolderParties(GameState state, PropertySet props, Guid unit)
    {
        var whole = Party.Whole(state, unit);
        var parties = new List<Party> { whole };
        var seen = new HashSet<string> { string.Join(",", whole.ModelIds.Order()) };
        foreach (var group in Lookup.ModelProperties(state, unit, whole.ModelIds).GroupBy(x => x.Property.Name))
        {
            if (props.Entry(group.Key) is not { Kind: CatalogKind.Model, Aggregation: Aggregation.All, Played: true } e || !HoldersText(e)) continue;
            var holders = group.Select(x => x.ModelId).Distinct().ToList();
            if (holders.Count == whole.ModelIds.Count || !seen.Add(string.Join(",", holders.Order()))) continue;
            parties.Add(whole with { ModelIds = holders });
        }
        return parties;
    }

    /// <summary>"… all models with this rule …", or a model's enhancement of such a rule ("If this model has Versatile Attack, it always gets …").</summary>
    static bool HoldersText(CatalogEntry e) => e.RuleText.Contains("models with this rule", StringComparison.Ordinal) || e.RuleText.StartsWith("If this model has", StringComparison.Ordinal);

    /// <summary>The effective log's index of the actor's activation: its last root sequence, which only the scheduler starts (nested frames inherit the
    /// action name in their context, R-N3). -1 when there is none.</summary>
    public static int ActivationStart(IReadOnlyList<GameEvent> log, Guid? actor)
    {
        for (var i = log.Count - 1; i >= 0; i--)
            if (log[i].Payload is SequenceStarted { Sequence: GfNames.HoldSeq or GfNames.AdvanceSeq or GfNames.RushSeq or GfNames.ChargeSeq } s && (actor is null || s.Context.ActorUnitId == actor)) return i;
        return -1;
    }

    internal static bool Shaken(GameState state, Guid unit) => state.Projection.Units[unit].Conditions.Contains(GfNames.Shaken);
    /// <summary>"Once per game" on an entry: a usage_count row scoped to the game. Such a rule is asked for by name before it opens (Reaction.Direct).</summary>
    internal static bool OncePerGame(CatalogEntry e) => e.Effects.Any(f => f.Conditions.Any(c => c is { Kind: ConditionKind.UsageCount, Values: ["game", ..] }));
    static string Label(LiveProperty source, Effect row) => row.Kind == EffectKind.Place
        ? $"{source.Entry.Name}: place within {Amount(source, row)}\""
        : row.Kind == EffectKind.SetCondition ? $"{source.Entry.Name}: pick an effect"
        : $"{source.Entry.Name}: move up to {Amount(source, row)}\"";
    static string? Amount(LiveProperty source, Effect row) => row.AmountDice is null ? row.Amount?.ToString()
        : (GfMoves.RepositionStep.DiceCount(source, row) is var n && n == 1 ? "" : n.ToString()) + (row.AmountDice == "d3+1" ? "D3+1" : "D3");
}
