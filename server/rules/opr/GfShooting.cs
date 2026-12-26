using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

public static class GfShooting
{
    /// <summary>Outline labels: p.8 (Picking targets, each group's target "declared before rolling"; "all weapons are fired simultaneously").</summary>
    public static Sequence Shooting() => new(GfNames.Shooting, [new DeclareTargetsStep().Labelled("Pick targets"), new GfAttack.AttackStartStep(), new FireGroupsStep().Labelled("Fire"), new GfMoves.PointWindowStep(GfNames.AfterShooting, "after-shooting")]);

    /// <summary>
    /// One group per ranged weapon type over the living models (p.8), in GfGroups' order. A Limited weapon an attack-sequence used before this shooting
    /// frame (outside one, ever) is left out (p.14 "may only be used once per game"; GfAttack.FiredLimited: a carrier that could not shoot, or a group
    /// with no attacks, used nothing), so the groups this frame fires do not shrink the list `fire-groups` records.
    /// </summary>
    public static IReadOnlyList<WeaponGroup> Groups(GameState state, PropertySet props, Guid unit, Guid? shootingFrame)
    {
        var used = GfAttack.FiredLimited(state, shootingFrame);
        return GfGroups.Of(state, props, AttackKind.Shooting, Lookup.AliveModels(state, unit).SelectMany(m => state.Projection.Models[m].Slot.Weapons).Where(w => w.Stats.ContainsKey(GfNames.Range))
            .Where(w => !(w.Properties.Any(p => p.Name == "Limited") && used.Contains(w.Id)))
            .Where(w => !w.Properties.Any(p => GfNames.IsStrafing(p.Name))));   // Strafing (3.6.0 Crossing Strike): "This weapon may only be used in this way" (GfRuleHits.CrossingStep)
    }

    public static IReadOnlyList<Guid> ValidTargets(StepContext ctx, Guid unit, WeaponGroup group)
    {
        var targets = Valid(ctx, unit, group);
        if (!ctx.Projection.Units[unit].Conditions.Contains(GfNames.InstinctiveCondition)) return targets;
        // Instinctive: "it must immediately attack the closest valid target": the closest unit any of its groups could shoot.
        var closest = GrimdarkFutureRules.Closest(ctx.State, unit, [.. Groups(ctx.State, ctx.Properties, unit, null).SelectMany(g => Valid(ctx, unit, g)).Distinct()]);
        return [.. targets.Where(closest.Contains)];
    }

    static IReadOnlyList<Guid> Valid(StepContext ctx, Guid unit, WeaponGroup group)
    {
        var team = ctx.TeamOf(unit);
        // The in-play reading: an enemy unit inside a container is still a candidate, and EligibleModels is what rules it out (or, for a fellow occupant, in).
        return ctx.Projection.Units.Values.Where(u => ctx.TeamOf(u.Id) != team && Lookup.AliveModels(ctx.State, u.Id).Count > 0).Select(u => u.Id).Where(target =>
        {
            // Offering a target is no attack: the live set records nothing into Applied, so a once grant read here (a range Mark at a unit
            // it does not shoot) is neither listed nor spent; the attack that follows lists and spends what it reads.
            // The group fires as its parts (GfGroups.Split): a target is the group's when some part has a model that can shoot it.
            return GfGroups.Split(ctx.State, ctx.Properties, [group]).Any(part =>
            {
                var live = LiveProperties.Settle(GfAttack.AttackInteraction(ctx, unit, target, part.WeaponIds, AttackKind.Shooting, ctx.Frame.Context.Action));
                // p.7: "Rush - Moves 12" but can't shoot", unless Quick Shot is live for this target ("This model may shoot after using Rush actions"):
                // innate, or granted against this target (army-rule hooks → Shooting after Rush). Offering reads nothing; FireGroupsStep spends it.
                if (ctx.Frame.Context.Action == GfNames.Rush && !live.Has(Side.Attacker, GfNames.QuickShot)) return false;
                return GfAttack.EligibleModels(ctx.State, live, unit, target, part.WeaponIds, AttackKind.Shooting).Count > 0;
            });
        }).ToList();
    }

    /// <summary>The shooting a Rush's Quick Shot enables is where it is applied: read its source on this target's live set and spend it, so a once grant goes with the shooting and an innate rule is untouched.</summary>
    static IReadOnlyList<StateChange> SpendQuickShot(StepContext ctx, Guid unit, Guid target, IReadOnlyList<Guid> weapons)
    {
        var live = ctx.Settle(GfAttack.AttackInteraction(ctx, unit, target, weapons, AttackKind.Shooting, ctx.Frame.Context.Action));
        foreach (var p in live.On(Side.Attacker).Where(p => p.Entry.Name == GfNames.QuickShot)) live.Read(p);
        return ctx.Consume(live);
    }

    /// <summary>The declare-targets answer cut to what the Ask offered: only a group it listed, aimed at a unit it offered that group (p.8). Null when nothing was answered with an Assigned.</summary>
    public static Assigned? Declared(StepContext ctx)
    {
        if (ctx.Frame.Frame.Steps.FirstOrDefault(s => s.Step == "declare-targets")?.Answer is not Assigned answered || FrameReader.Recorded(ctx.State, ctx.Frame.Id, "declare_targets")?.Legal is not Assignment offer) return null;
        var targets = answered.Targets.Where(kv => offer.Items.Any(i => i.Id == kv.Key) && offer.TargetsOf(kv.Key).Contains(kv.Value)).ToDictionary(kv => kv.Key, kv => kv.Value);
        return answered with { Targets = targets.Where(kv => TakedownShotHolds(ctx, offer, targets, kv.Key, kv.Value)).ToDictionary(kv => kv.Key, kv => kv.Value) };
    }

    /// <summary>Takedown Shot: "when this model shoots, it may make X extra attacks against the target": the import's Takedown Shot weapon fires only at
    /// a unit its model's other weapons are declared at; a model firing nothing else may aim it at any target offered. Every other group holds.</summary>
    static bool TakedownShotHolds(StepContext ctx, Assignment offer, IReadOnlyDictionary<string, Guid> targets, string group, Guid target)
    {
        var weapons = offer.Items.First(i => i.Id == group).Pieces;
        var carriers = ctx.Projection.Models.Values.Where(m => m.Slot.Properties.Any(p => p.Name == GfNames.TakedownShot)
            && m.Slot.Weapons.Any(w => weapons.Contains(w.Id) && w.Name == GfNames.TakedownShot)).ToList();
        if (carriers.Count == 0) return true;
        var others = carriers.SelectMany(m => m.Slot.Weapons).Where(w => !weapons.Contains(w.Id)).Select(w => w.Id).ToHashSet();
        var aimed = targets.Where(kv => kv.Key != group && offer.Items.First(i => i.Id == kv.Key).Pieces.Any(others.Contains)).Select(kv => kv.Value).ToList();
        return aimed.Count == 0 || aimed.Contains(target);
    }

    /// <summary>
    /// p.8: "Each group may be fired at a different target, however you may fire only at up to two different targets". The Ask offers
    /// each group only its own valid targets (TargetsByItem): a unit some model can see with a weapon of that group in range of it. A pass is
    /// not shooting.
    /// </summary>
    sealed class DeclareTargetsStep : IStep
    {
        public string Name => "declare-targets";
        public StepOutcome Run(StepContext ctx)
        {
            var unit = ctx.Frame.Context.ActorUnitId!.Value;
            var closed = ctx.History.LastClosed();
            var aimed = closed is { Ask.Legal: Assignment asked, Single: Assigned named } ? named.Targets.Where(kv => asked.TargetsOf(kv.Key).Contains(kv.Value)).Select(kv => kv.Value).ToList() : [];
            // Don't shoot: no weapon is aimed, so the unit did not shoot and nothing that starts or follows a shooting runs.
            if (closed is not null && aimed.Count == 0) return new Finish([]);
            var all = GfShooting.Groups(ctx.State, ctx.Properties, unit, ctx.Frame.Id);
            // p.14 Limited: a weapon already fired this game is left out of the groups, which is the rule acting. Recorded on the run that completes.
            var offered = all.SelectMany(g => g.WeaponIds).ToHashSet();
            if (Lookup.AliveModels(ctx.State, unit).SelectMany(m => ctx.Projection.Models[m].Slot.Weapons)
                    .Any(w => w.Stats.ContainsKey(GfNames.Range) && w.Properties.Any(p => p.Name == "Limited") && !offered.Contains(w.Id)))
                ctx.Applied.Add("Limited");
            // "The closest valid target": the declared targets the Ask listed as closest are recorded on this frame (GfTargets).
            if (closed is not null) return new Complete([], closed.Ask.Legal is Assignment { Closest: { } closest } ? GfTargets.Keys(closest, aimed) : null);
            var groups = all.Select(g => (Group: g, Targets: ValidTargets(ctx, unit, g))).Where(x => x.Targets.Count > 0).ToList();
            if (groups.Count == 0) return new Finish([]);
            var targets = groups.SelectMany(x => x.Targets).Distinct().ToList();
            return new OpenAsks([ctx.Ask("declare_targets", "Declare weapon groups and up to two targets", ctx.ActorTeam!.Value,
                new Assignment(groups.Select(x => new AskOption(x.Group.Name, x.Group.Name, x.Group.WeaponIds)).ToList(), targets, 2,
                    groups.ToDictionary(x => x.Group.Name, x => x.Targets), GfTargets.Offered(ctx, unit, targets)),
                allowPass: !ctx.Projection.Units[unit].Conditions.Contains(GfNames.InstinctiveCondition))]);   // Instinctive: "it must immediately attack"
        }
    }

    /// <summary>
    /// p.8: a unit's weapons are fired simultaneously, so every group's attack counts and the defending unit's model count are settled
    /// on this frame before the first group is pushed, and a later group is neither shortened, nor capped lower, nor left blocking a
    /// joined hero on its own Defense by an earlier group's casualties. Two phases over
    /// `attacks_0`: record, then push one `attack-sequence` at a time, groups in GfGroups' order (Takedown, Deadly, the rest). The pushes read
    /// the group list the recording run froze (GfGroups.Freeze, with each part's target), so a model a Hazardous 1 kills between groups
    /// neither drops nor shifts a later one.
    ///
    /// A group's attacks are recorded per Quality value as `attacks_&lt;i&gt;_q&lt;n&gt;`, since p.4 tests each against *"the model's Quality
    /// value"* and a joined hero brings its own, with `attacks_&lt;i&gt;` kept as the group's total for a reader that wants one number.
    /// `defender_models_&lt;i&gt;` is read by p.13's `Blast` cap and by p.14's *"until all other models have been killed"*.
    /// `in_cover_&lt;i&gt;` is p.11's majority, with `cover_models_&lt;i&gt;`, `cover_of_&lt;i&gt;` and `cover_indirect_&lt;i&gt;` (the verdict the log
    /// carries), settled here for the same reason and read by `roll-to-block`.
    /// </summary>
    sealed class FireGroupsStep : IStep
    {
        const string TargetPrefix = "group_target_";
        public string Name => "fire-groups";
        public StepOutcome Run(StepContext ctx)
        {
            var unit = ctx.Frame.Context.ActorUnitId!.Value;
            if (Declared(ctx) is not { } assigned) return new Complete([]);
            if (!ctx.Frame.Values.ContainsKey("attacks_0"))
            {
                var groups = Live(ctx, unit, assigned);
                if (groups.Count == 0) return new Complete([]);                               // nothing was assigned a target: also the guard that bounds the recording phase
                var settled = new Dictionary<string, int>();
                var spent = new List<StateChange>();
                foreach (var (g, i) in groups.Select((g, i) => (g, i)))
                {
                    var target = assigned.Targets[g.Name];
                    GfAttack.ListRuleWeapons(ctx, g.WeaponIds);
                    var byQuality = GfAttack.AttacksAgainst(ctx, unit, target, g.WeaponIds, AttackKind.Shooting, ctx.Frame.Context.Action, out var limited);
                    GfAttack.WriteLimited(settled, i, limited);
                    if (ctx.Frame.Context.Action == GfNames.Rush) spent.AddRange(SpendQuickShot(ctx, unit, target, g.WeaponIds));
                    settled[$"attacks_{i}"] = byQuality.Sum(x => x.Attacks);
                    foreach (var (quality, attacks) in byQuality) settled[$"attacks_{i}_q{quality}"] = attacks;
                    settled[$"defender_models_{i}"] = Lookup.LivingModels(ctx.State, target).Count;   // p.13's Blast cap and p.14's Hero sunset, frozen with the counts
                    GfAttack.WriteCover(settled, GfAttack.InCoverAgainst(ctx, unit, target, g.WeaponIds), $"_{i}");   // p.11's majority, frozen with them
                    settled[$"{TargetPrefix}{i}_{target:N}"] = 1;
                }
                GfGroups.Freeze(settled, groups);                                                 // the parts with their targets, frozen with them
                return new Complete(spent.Distinct().ToList(), settled, Repeat: true);
            }
            var fired = Frozen(ctx.Frame.Values) ?? [.. Live(ctx, unit, assigned).Select(g => (g.WeaponIds, assigned.Targets[g.Name]))];   // a frame recorded before the frozen list
            if (fired.Count == 0) return new Complete([]);
            var pushed = ctx.History.Children.Count;
            if (pushed > 0 && !(ctx.History.Children[^1].Finished || ctx.History.Children[^1].Abandoned)) return new OpenAsks([]);
            if (pushed < fired.Count)
                return new Push(GfNames.AttackSequence, new SequenceContext(unit, [fired[pushed].Target], fired[pushed].Weapons, ctx.Frame.Context.Action));
            // Owner ruling (2026-12-05): every group has rolled, so each target's wounds are assigned once, in the order its groups were declared,
            // before the once grants the groups held are released.
            var targets = assigned.Targets.Values.Distinct().Where(t => fired.Any(f => f.Target == t)).ToList();
            if (pushed - fired.Count < targets.Count)
            {
                var target = targets[pushed - fired.Count];
                return new Push(GfNames.DealWounds, new SequenceContext(unit, [target], [.. fired.Where(f => f.Target == target).SelectMany(f => f.Weapons).Distinct()], ctx.Frame.Context.Action));
            }
            // The once grants every group's attack read and held (GfAttack.OfWeaponGroups) go now that the shooting's last group is done.
            return new Complete(((IEnumerable<StateChange>)[.. GfAttack.SpendAttackStart(ctx, unit, assigned.Targets.Values.Distinct().ToList(), AttackKind.Shooting), .. GfAttack.ReleaseHeld(ctx)]).Distinct().ToList());
        }

        /// <summary>Each declared group as it fires, one attack per carrier signature (GfGroups.Split), at the target declared for its name: over the
        /// living models and the weapons the declare Ask offered.</summary>
        static IReadOnlyList<WeaponGroup> Live(StepContext ctx, Guid unit, Assigned assigned)
        {
            var offered = (FrameReader.Recorded(ctx.State, ctx.Frame.Id, "declare_targets")?.Legal as Assignment)?.Items.SelectMany(i => i.Pieces).ToHashSet() ?? [];
            return GfGroups.Split(ctx.State, ctx.Properties, GfShooting.Groups(ctx.State, ctx.Properties, unit, ctx.Frame.Id).Where(g => assigned.Targets.ContainsKey(g.Name))
                .Select(g => g with { WeaponIds = [.. g.WeaponIds.Where(offered.Contains)] }).Where(g => g.WeaponIds.Count > 0));
        }

        /// <summary>The parts and targets the recording run froze (GfGroups.Freeze, `group_target_&lt;i&gt;_&lt;unit&gt;`); null for a frame recorded before them.</summary>
        static IReadOnlyList<(IReadOnlyList<Guid> Weapons, Guid Target)>? Frozen(IReadOnlyDictionary<string, int> values)
        {
            if (GfGroups.Frozen(values) is not { } parts) return null;
            var targets = values.Keys.Where(k => k.StartsWith(TargetPrefix, StringComparison.Ordinal)).Select(k => k[TargetPrefix.Length..].Split('_'))
                .ToDictionary(x => int.Parse(x[0]), x => Guid.ParseExact(x[1], "N"));
            return [.. parts.Select((weapons, i) => (weapons, targets[i]))];
        }
    }
}
