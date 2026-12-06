using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

public static partial class GfAttack
{
    public static Sequence DealWounds() => new(GfNames.DealWounds, [new AssignStep(), new GfReserves.SplitStep(), new DisgorgeStep(), new GfSpellSupport.TransferStep(), new GfMarkers.DestroyedStep(), new GfRuleHits.RetaliationStep()]);

    /// <summary>The attack's interaction inside a running step: the frame-optional core, plus what only the frames know. A spell's hits carry its weapon
    /// rules and reach. Impact's and a rule's hits carry UnarmedHits. The spent_marker tokens the attack removed (GfChoice.Removed) ride it. A Takedown's picked model, or a model-grain spell's target, is the defender's party
    /// alone (3.6.0 p.15 Takedown: "resolved as if it was a unit of [1]"; the book's example: a Hero with Stealth in a unit without it still gives the
    /// attacker -1 to hit), so the defender's rules are judged over that model.</summary>
    public static Interaction AttackInteraction(StepContext ctx, Guid? actor, Guid target, IReadOnlyList<Guid> weapons, AttackKind? kind, string? action)
    {
        var ix = actor is { } a && kind == AttackKind.Spell && weapons.Count == 0
            ? AttackInteraction(ctx.State, ctx.Properties, ctx.Frame, actor, target, weapons, kind, action, GfCasting.WeaponRules(ctx, a, target)) with { SpellReach = GfCasting.Reach(ctx, target) }
            : AttackInteraction(ctx.State, ctx.Properties, ctx.Frame, actor, target, weapons, kind, action);
        ix = ix with { RemovedTokens = GfChoice.Removed(ctx.Frame) };   // Piercing / Precision Spotter: only the tokens this attack removed act
        if (actor is null) return ix;
        if (weapons.Count == 0 && kind == AttackKind.Melee && UnarmedHits(ctx.Frame)) ix = ix with { UnarmedHits = true };
        if (TakedownModel(ctx.Frame) is { } picked && Lookup.AliveModels(ctx.State, target).Contains(picked)) ix = ix with { Defender = Party.Of(ctx.State, target, [picked], []) };
        return ix;
    }

    /// <summary>The frame resolves hits no weapon makes: Impact's (its nearest resolve-hits frame, below any attack root, is the weapon-less one the melee
    /// pushed; 3.6.0 p.14 Impact: "roll X dice … For each 2+ the target takes 1 hit"), or a rule's (its nearest attack root is `rule-hits`: Retaliate "the
    /// attacker takes X hits per wound taken", Deathstrike and Self-Destruct "the attacking unit takes X hits", Surprise Attack "it takes one hit with
    /// AP(1)"). No attacker rule worded for its weapons or its attacks ("hits from this model's weapons", "AP(+1) on its weapons") acts on them; a rule's
    /// own AP is the rule's (Surprise Attack's in roll-to-block).</summary>
    static bool UnarmedHits(FrameView? frame)
    {
        for (var f = frame; f is not null; f = f.Parent)
        {
            if (f.Frame.Sequence == GfNames.RuleHitsSeq) return f.Frame.Context.WeaponIds.Count == 0;
            if (IsAttackRoot(f.Frame.Sequence)) return false;
            if (f.Frame.Sequence == GfNames.ResolveHits) return f.Frame.Context.WeaponIds.Count == 0 && f.Parent?.Frame.Sequence is GfNames.Melee or GfNames.RuleHitsSeq;
        }
        return false;
    }

    /// <summary>
    /// The attack's interaction from state, properties and, inside a running sequence, its frame: the frame gives a charge's recorded range and the
    /// nearest shooting or melee frame's faces. With no frame (a question asked outside Advance, such as who can shoot) the range is the units'
    /// distance and there are no faces. `spellRules` is the spell's weapon rules, which only a step context can read.
    /// </summary>
    public static Interaction AttackInteraction(GameState state, PropertySet properties, FrameView? frame, Guid? actor, Guid target, IReadOnlyList<Guid> weapons,
        AttackKind? kind, string? action, IReadOnlyList<(string Entry, int? Parameter)>? spellRules = null)
    {
        if (actor is not { } a) return new Interaction(state, properties, Party.Whole(state, target), null, kind, action, null, Battlefield.TerrainUnder(state, target));
        var models = weapons.Count > 0 ? state.Projection.Models.Values.Where(m => m.Slot.Weapons.Any(w => weapons.Contains(w.Id))).Select(m => m.Id).ToList() : Lookup.LivingModels(state, a);
        return new Interaction(state, properties, Party.Of(state, a, models, weapons), Party.Whole(state, target), kind, action, ChargeRange(frame) ?? Battlefield.UnitDistance(state, a, target), Battlefield.TerrainUnder(state, target),
            Faces: FacesFor(frame, a, target), SpellRules: spellRules, AttackerTerrain: Battlefield.TerrainUnder(state, a), OnceUnused: OnceUnused(state, properties, frame, a, target)) { ClosestTarget = GfTargets.IsClosest(frame, a, target) };
    }

    /// <summary>"Charges enemies over 9" away", "charged from over 9" away": in the melee of a Charge, the distance the charge-target step recorded
    /// before the move (spell library, Grammar additions). Null outside a charge.</summary>
    internal static double? ChargeRange(FrameView? frame)
    {
        for (var f = frame; f is not null; f = f.Parent)
            if (f.Frame.Sequence == GfNames.ChargeSeq && f.Values.TryGetValue(GfNames.ChargeRangeKey, out var hundredths)) return hundredths / 100.0;
        return null;
    }

    /// <summary>p.8's steps; under OprCore.DefenderChoice the defender's `attacked` choice follows determine-attacks (GfChoice.DefenderChoiceStep); the
    /// attacking team's removal of Spotter tokens (GfChoice.SpotterTokensStep) comes before the hit roll.</summary>
    public static Sequence AttackSequence(OprCore e) => new(GfNames.AttackSequence, [new DetermineAttacksStep(), .. e.DefenderChoice ? [new GfChoice.DefenderChoiceStep()] : (IStep[])[], new PickTargetModelStep(), new GfChoice.SpotterTokensStep(), new RollToHitStep(), new ScoreHitsStep(), new PushStep("resolve", GfNames.ResolveHits), new SelfWoundsStep(), new AttackEndStep(generates: true)]);

    /// <summary>The block and the wounds; under OprCore.HasParry the Parry roll opens it (GfParry.ParryStep).
    /// The wounds of a weapon group's attack (OfWeaponGroups) are not dealt here: the shooting or the strike step deals every group's wounds at its
    /// target in one pooled deal-wounds (owner ruling 2026-12-05, GfAttack.Pooled.cs).</summary>
    public static Sequence ResolveHits(OprCore e) => new(GfNames.ResolveHits, [.. e.HasParry ? [new GfParry.ParryStep()] : (IStep[])[], new RollToBlockStep(), new DealStep()]);

    sealed class DealStep : IStep
    {
        public string Name => "deal";
        public StepOutcome Run(StepContext ctx) =>
            ctx.Frame.Parent is { } attack && OfWeaponGroups(attack) ? new Complete([])
                : ctx.History.Children.Any(ch => ch.Finished || ch.Abandoned) ? new Complete([]) : new Push(GfNames.DealWounds, ctx.Frame.Context);
    }

    /// <summary>The Limited weapons an attack-sequence used before the given frame started (the whole log without one): p.14 "Weapons with this rule may
    /// only be used once per game". A weapon is used when it attacked: its determine-attacks recorded it (`limited_<weapon>`: its model eligible and the
    /// group attacking), so a weapon whose model could not strike or shoot stays available.</summary>
    public static HashSet<Guid> FiredLimited(GameState state, Guid? before)
    {
        var used = new HashSet<Guid>();
        var frames = new HashSet<Guid>();
        foreach (var e in EventApplier.EffectiveLog(state.Applier.Log))
        {
            if (e.Payload is SequenceStarted s)
            {
                if (s.FrameId == before) break;
                if (s.Sequence == GfNames.AttackSequence) frames.Add(s.FrameId);
            }
            else if (e.Payload is StepCompleted { Step: "determine-attacks", Values: { } values } c && frames.Contains(c.FrameId))
                foreach (var key in values.Keys.Where(k => k.StartsWith(LimitedKey, StringComparison.Ordinal)))
                    if (Guid.TryParseExact(key[LimitedKey.Length..], "N", out var w)) used.Add(w);
        }
        return used;
    }

    /// <summary>A weapon an import added for a rule of its model is named after that rule (Takedown Shot, Takedown Strike): its attack is the rule acting.</summary>
    public static void ListRuleWeapons(StepContext ctx, IReadOnlyList<Guid> weapons)
    {
        foreach (var m in ctx.Projection.Models.Values)
            foreach (var w in m.Slot.Weapons.Where(w => weapons.Contains(w.Id) && m.Slot.Properties.Any(p => p.Name == w.Name)))
                ctx.Applied.Add(w.Name);
    }

    /// <summary>p.14 Takedown is a weapon property, so a group carries it when one of its weapons does, or when a carrier holds a played rule granting it
    /// for the attack's kind (AoF Takedown when Shooting: "This model gets Takedown on its weapons when shooting"). GfGroups reads this for
    /// WeaponGroup.Takedown, and splits such a group so each holds one model's weapon.</summary>
    public static bool IsTakedownGroup(GameState state, IReadOnlyList<Guid> weapons, PropertySet? props = null, AttackKind? kind = null) =>
        state.Projection.Models.Values.SelectMany(m => m.Slot.Weapons.Where(w => weapons.Contains(w.Id)).Select(w => (Model: m, Weapon: w)))
            .Any(x => x.Weapon.Properties.Any(p => p.Name == GfNames.Takedown)
                || props is not null && kind is { } k && x.Model.Slot.Properties.Any(p => GrantsTakedown(props, p.Name, k)));

    /// <summary>The played rules of the weapons' carriers that grant them Takedown for the attack's kind, by name, each once.</summary>
    public static IReadOnlyList<string> TakedownGrantors(GameState state, IReadOnlyList<Guid> weapons, PropertySet props, AttackKind kind) =>
        [.. state.Projection.Models.Values.Where(m => m.Slot.Weapons.Any(w => weapons.Contains(w.Id)))
            .SelectMany(m => m.Slot.Properties).Select(p => p.Name).Where(n => GrantsTakedown(props, n, kind)).Distinct()];

    /// <summary>A played entry with a self grant_property Takedown row whose conditions are all attack_kind and name this kind.</summary>
    static bool GrantsTakedown(PropertySet props, string entry, AttackKind kind) =>
        props.Entry(entry) is { Played: true, Targeting: null } e && e.Effects.Any(f => f is { Kind: EffectKind.GrantProperty, Subject: EffectSubject.Self, TargetEntry: GfNames.Takedown }
            && f.Conditions.All(c => c.Kind == ConditionKind.AttackKind && c.Comparison == Comparison.Eq
                && c.Values.Contains(kind switch { AttackKind.Shooting => "shooting", AttackKind.Melee => "melee", _ => "spell" })));

    /// <summary>The attack kind of the frame's group: a weapon-less group under a spell-hits frame is a spell's hits (spell library → `spell`); a
    /// weapon-less group elsewhere is Impact's, which is melee; an attack-sequence the melee sequence pushed is melee, whatever its weapons
    /// (3.6.0 p.13 Assault strikes with a weapon that has a Range); otherwise the weapons decide.</summary>
    public static AttackKind KindOf(StepContext ctx)
    {
        for (var f = ctx.Frame; f is not null; f = f.Parent)
        {
            if (ctx.Frame.Context.WeaponIds.Count == 0 && f.Frame.Sequence == GfNames.SpellHitsSeq) return AttackKind.Spell;
            if (f.Frame.Sequence == GfNames.AttackSequence && f.Parent?.Frame.Sequence == GfNames.Melee) return AttackKind.Melee;
        }
        return KindOf(ctx.State, ctx.Frame.Context.WeaponIds);
    }

    /// <summary>The kind the weapons alone give: Shooting when one has a Range. A frame's kind is `KindOf(ctx)`, which knows a melee strike with an Assault weapon.</summary>
    public static AttackKind KindOf(GameState state, IReadOnlyList<Guid> weapons) =>
        state.Projection.Models.Values.SelectMany(m => m.Slot.Weapons).FirstOrDefault(w => weapons.Contains(w.Id))?.Stats.ContainsKey(GfNames.Range) == true ? AttackKind.Shooting : AttackKind.Melee;

    /// <summary>The attack-sequence frame was pushed by a melee, or generated by an attack the melee pushed: the nearest open frame below its
    /// attack-sequences when it started is a melee. Walks the effective log's frame stack.</summary>
    public static bool StartedInMelee(GameState state, Guid frameId)
    {
        var open = new List<(Guid Id, string Sequence)>();
        foreach (var e in EventApplier.EffectiveLog(state.Applier.Log))
            switch (e.Payload)
            {
                case SequenceStarted s when s.FrameId == frameId: return open.LastOrDefault(x => x.Sequence != GfNames.AttackSequence).Sequence == GfNames.Melee;
                case SequenceStarted s: open.Add((s.FrameId, s.Sequence)); break;
                case SequenceFinished f: open.RemoveAll(x => x.Id == f.FrameId); break;
                case SequenceAbandoned a when open.FindIndex(x => x.Id == a.FrameId) is var i and >= 0: open.RemoveRange(i, open.Count - i); break;
            }
        return false;
    }

    /// <summary>p.9 who can strike, model to model: 3.5.1 "within 2” horizontally and 4” vertically"; 3.6.0 p.9 "All models that are within 3” of an
    /// enemy model from the target unit (horizontally or vertically), may attack it." Read from the game's edition.</summary>
    internal static bool WithinStrike(GameState state, Guid model, Guid enemy)
    {
        var edition = OprCore.Of(state);
        return Battlefield.Distance(state, model, enemy) <= edition.MeleeHorizontal && Battlefield.Vertical(state, model, enemy) <= edition.MeleeVertical;
    }

    /// <summary>
    /// Attack counts keyed by the Quality value they are rolled at, read back off a frame's `Values`: `&lt;prefix&gt;&lt;n&gt;` holds the
    /// attacks tested against `n`+. `determine-attacks` writes `attacks_q&lt;n&gt;` on its own frame and `fire-groups` writes
    /// `attacks_&lt;i&gt;_q&lt;n&gt;` on the pushing one, so one reader serves both.
    /// </summary>
    public static IReadOnlyList<(int Quality, int Attacks)> ByQuality(IReadOnlyDictionary<string, int> values, string prefix) =>
        values.Where(kv => kv.Key.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(kv.Key.AsSpan(prefix.Length), out _))
              .Select(kv => (Quality: int.Parse(kv.Key[prefix.Length..]), Attacks: kv.Value))
              .OrderBy(x => x.Quality).ToList();

    public static int HitsFrom(FrameView parent)
    {
        var hitRolls = parent.Frame.Steps.SelectMany(s => s.Rolls).Where(r => r.Roll == GfNames.Hit).ToList();
        if (hitRolls.Count == 0) return (GfMelee.ImpactHits(parent) ?? parent.Value("hits")) * Math.Max(1, parent.Value("hit_multiplier", 1));
        return (hitRolls.Sum(Tabletop.Engine.Dice.RollOutcome.Successes) + parent.Value("extra_hits")) * Math.Max(1, parent.Value("hit_multiplier", 1));
    }

    /// <summary>The sequences an attack's once grants are held under (StepContext.Consume) and released at the end of.</summary>
    public static bool IsAttackRoot(string sequence) => sequence is GfNames.AttackSequence or GfNames.SpellHitsSeq or GfNames.RuleHitsSeq;

    /// <summary>
    /// "Next time the effect would apply" is the attack: every grant a step of this frame or of a frame it pushed read and held (`held_&lt;unit&gt;_&lt;grant&gt;`),
    /// with this run's own, released by Consume's rule (RollEffects.Release), so every row of a once entry applies across the attack and the entry goes once.
    /// A frame the log never started releases nothing.
    /// </summary>
    public static IReadOnlyList<StateChange> ReleaseHeld(StepContext ctx)
    {
        var log = EventApplier.EffectiveLog(ctx.State.Applier.Log).ToList();
        var start = log.FindIndex(e => e.Payload is SequenceStarted s && s.FrameId == ctx.Frame.Id);
        if (start < 0) return [];   // FrameReader reads every frame off the log, so a running frame's start is always there
        var keys = log.Skip(start).Select(e => e.Payload).OfType<StepCompleted>().SelectMany(s => s.Values?.Keys ?? []).Concat(ctx.Held.Keys);
        var held = new List<(Guid, Guid)>();
        foreach (var key in keys.Where(k => k.StartsWith(StepContext.HeldPrefix, StringComparison.Ordinal)).Distinct())
        {
            var ids = key[StepContext.HeldPrefix.Length..].Split('_');
            if (ids.Length == 2 && Guid.TryParseExact(ids[0], "N", out var unit) && Guid.TryParseExact(ids[1], "N", out var grant)) held.Add((unit, grant));
        }
        return RollEffects.Release(ctx.State, ctx.Properties, held);
    }

    /// <summary>What an attack's close writes: its held once grants go (ReleaseHeld), unless the attack is one weapon group of a unit's shooting or melee
    /// (OfWeaponGroups), and the defender's `attacked` choice is cleared (GfChoice.ClearedAtPoint), so the next attack at it is asked again.</summary>
    public static IReadOnlyList<StateChange> Closing(StepContext ctx) =>
        [.. OfWeaponGroups(ctx.Frame) ? [] : ReleaseHeld(ctx), .. ctx.Frame.Context.TargetUnitIds is [var defender, ..] && ctx.Projection.Units.ContainsKey(defender) ? GfChoice.ClearedAtPoint(ctx.State, ctx.Properties, defender, GfNames.Attacked) : []];

    /// <summary>
    /// An attack-sequence a unit's `shooting` or `melee` pushed for one of its weapon groups (GfShooting.FireGroupsStep, GfMelee.EachGroup), or an attack such an
    /// attack generated. p.8 fires all of a unit's weapons simultaneously, so "the next time the effect would apply" is the whole shooting or strike, not the
    /// first group of it: a once grant read there (the shooter's Precision Shooter Buff, or a defender's grant every group rolls against) stays held, its
    /// `held_` keys on the log, and the pushing step releases them when its last group is done (ReleaseHeld from the shooting or melee frame).
    /// </summary>
    internal static bool OfWeaponGroups(FrameView frame)
    {
        if (frame.Frame.Sequence != GfNames.AttackSequence) return false;
        var f = frame.Parent;
        while (f is not null && f.Frame.Sequence == GfNames.AttackSequence) f = f.Parent;
        return f?.Frame.Sequence is GfNames.Shooting or GfNames.Melee;
    }

    /// <summary>Closes `attack-sequence`, `spell-hits` and `rule-hits` (Closing). A frame that finishes early closes in the finishing step. The
    /// attack-sequence's (`generates`) first pushes the attacks its block roll generated (GfAttack.Generated.cs).</summary>
    public sealed class AttackEndStep(bool generates = false) : IStep
    {
        public string Name => "attack-end";
        public StepOutcome Run(StepContext ctx) => (generates ? Generated(ctx) : null) ?? new Complete(Closing(ctx));
    }

    /// <summary>Pushes a child once and completes when it has finished. Values pass through the frame stack, not through this step.</summary>
    public sealed class PushStep(string name, string sequence, Func<StepContext, SequenceContext>? context = null) : IStep
    {
        public string Name => name;
        public StepOutcome Run(StepContext ctx) => ctx.History.Children.Any(ch => ch.Finished || ch.Abandoned) ? new Complete([]) : new Push(sequence, context?.Invoke(ctx) ?? ctx.Frame.Context);
    }

    /// <summary>
    /// p.8's first step. The counts are not this frame's to compute when a pushing step already settled them: `fire-groups` fixes
    /// every group's attacks before the first shot, because p.8 fires a unit's weapons simultaneously, and melee's striking steps
    /// fix them before the first strike, because p.9 sums "how many attacks the unit has in total for this melee"; this reads
    /// `attacks_&lt;i&gt;_q&lt;n&gt;` back off the pushing frame. Only a push that recorded nothing is counted here and now.
    /// `eligible_models` is the live figure either way, so a recorded count standing over an empty eligible set is visible in the log.
    ///
    /// The counts are per Quality value, one key each, because p.4 tests every attack against *"the model's Quality value"* and a
    /// joined hero brings its own. `attacks` stays the total, which is what the log line and the readers that do
    /// not care about the split read. `defender_models` is the defending unit's living models, settled at the same moment and for
    /// the same reason, and carried here so `roll-to-hit` can cap `Blast` with it (p.13) and `roll-to-block` can decide whether
    /// p.14's joined hero is alone. `in_cover` is p.11's majority, settled at that same moment and carried here for
    /// `roll-to-block`. A melee push settles no `in_cover`, which melee does not read; a push that settled nothing falls back to the live reading.
    /// </summary>
    /// <summary>The attack's range as its interaction measured it, in hundredths of an inch, on determine-attacks (OprCore.AttackRangeRecorded).</summary>
    public const string RangeKey = "range_hundredths";

    /// <summary>`granted_&lt;entry&gt;_&lt;amount&gt;`: the entry may hold underscores, the amount never does, so the split is at the last one.</summary>
    public static (string Entry, int Amount) ParseGrantKey(string key)
    {
        var cut = key.LastIndexOf('_');
        return (key["granted_".Length..cut], int.TryParse(key[(cut + 1)..], out var amount) ? amount : 0);
    }

    /// <summary>`granted_&lt;entry&gt;_&lt;amount&gt;` for one per-die grant on a hit; a hit carrying several is keyed by the whole set, `granted_&lt;a&gt;_&lt;n&gt;|&lt;b&gt;_&lt;m&gt;`,
    /// in name order, so it is counted in one key and blocked once. Null when the die carries none.</summary>
    public static string? GrantKey(IEnumerable<(string Entry, int? Amount)> grants) =>
        grants.Select(g => $"{g.Entry}_{g.Amount ?? 0}").Distinct().Order(StringComparer.Ordinal).ToList() is { Count: > 0 } set ? "granted_" + string.Join('|', set) : null;

    /// <summary>The grants a `granted_` key names: one for a single grant, several for a set.</summary>
    public static IReadOnlyList<(string Entry, int Amount)> ParseGrantSet(string key) =>
        key["granted_".Length..].Split('|').Select(m => ParseGrantKey("granted_" + m)).ToList();
}
