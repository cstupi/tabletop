using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// Owner ruling (2026-12-05): the defender assigns a whole shooting's wounds, and a whole melee strike step's, once, after every weapon group has
/// rolled to hit and to block (spec `2026-12-05-pooled-wound-allocation-design.md`). The weapon groups' resolve-hits push no deal-wounds; the
/// shooting's fire-groups (one per declared target) or the strike step (GfMelee.EachGroup) pushes one deal-wounds whose `assign` reads every
/// group's wounds off the log and lays them: Takedown wounds on their picked models, then one `remove_casualties` card for Deadly picks first and
/// ordinary wounds after, then the rolls to ignore wounds per model and attack, then the wounds.
/// </summary>
public static partial class GfAttack
{
    /// <summary>One weapon-group attack's wounds at the pooled target: its attack-sequence frame, weapons, the wounds its block dealt (its defense dice as
    /// they stand, forced rerolls and edits applied, with each face's extra wounds), its hits' per-die grants, and its Takedown model.</summary>
    internal sealed record WoundSource(Guid Frame, IReadOnlyList<Guid> Weapons, int Wounds, IReadOnlyList<(string Entry, int Amount, int Count)> Granted, Guid? Takedown);

    /// <summary>The attacks the pusher's current step pushed (its attack-sequence children and the attacks they generated) at the target, in the order
    /// they started: GfGroups' order.</summary>
    internal static IReadOnlyList<WoundSource> PooledSources(GameState state, FrameView pusher, Guid target)
    {
        var roots = pusher.History.Children.Where(c => c.Sequence == GfNames.AttackSequence).Select(c => c.FrameId).ToHashSet();
        var attacks = new List<(Guid Id, SequenceContext Context)>();
        var attackIds = new HashSet<Guid>();
        var resolveOf = new Dictionary<Guid, Guid>();
        var steps = new Dictionary<Guid, List<StepCompleted>>();
        var replaced = new List<(Guid Frame, Guid Roll, IReadOnlyList<DieReplacement> Dice)>();
        var open = new List<Guid>();
        foreach (var e in EventApplier.EffectiveLog(state.Applier.Log))
            switch (e.Payload)
            {
                case SequenceStarted s:
                    Guid? top = open.Count > 0 ? open[^1] : null;
                    if (s.Sequence == GfNames.AttackSequence && (roots.Contains(s.FrameId) || top is { } p && attackIds.Contains(p))) { attackIds.Add(s.FrameId); attacks.Add((s.FrameId, s.Context)); }
                    else if (s.Sequence == GfNames.ResolveHits && top is { } a && attackIds.Contains(a)) resolveOf[s.FrameId] = a;
                    open.Add(s.FrameId);
                    break;
                case SequenceFinished f: open.Remove(f.FrameId); break;
                case SequenceAbandoned x when open.IndexOf(x.FrameId) is var i and >= 0: open.RemoveRange(i, open.Count - i); break;
                case StepCompleted c when attackIds.Contains(c.FrameId) || resolveOf.ContainsKey(c.FrameId):
                    (steps.TryGetValue(c.FrameId, out var list) ? list : steps[c.FrameId] = []).Add(c); break;
                case DiceRerolled d when resolveOf.ContainsKey(d.FrameId): replaced.Add((d.FrameId, d.RollId, d.Replaced)); break;
                case DiceEdited d when resolveOf.ContainsKey(d.FrameId): replaced.Add((d.FrameId, d.RollId, d.Replaced)); break;
            }
        var sources = new List<WoundSource>();
        foreach (var (id, context) in attacks.Where(a => a.Context.TargetUnitIds is [var t, ..] && t == target))
        {
            var own = steps.GetValueOrDefault(id) ?? [];
            var wounds = resolveOf.Where(kv => kv.Value == id).Sum(kv => BlockWounds(steps.GetValueOrDefault(kv.Key) ?? [], replaced.Where(r => r.Frame == kv.Key).ToList()));
            var values = Merged(own);
            var granted = values.Where(kv => kv.Key.StartsWith("granted_", StringComparison.Ordinal)).SelectMany(kv => ParseGrantSet(kv.Key).Select(g => (g.Entry, g.Amount, kv.Value))).ToList();
            var takedown = own.FirstOrDefault(s => s.Step == "pick-target-model")?.Answer is SelectedPieces { PieceIds.Count: 1 } picked ? picked.PieceIds[0] : (Guid?)null;
            sources.Add(new WoundSource(id, context.WeaponIds, wounds, granted, takedown));
        }
        return sources;
    }

    static Dictionary<string, int> Merged(IEnumerable<StepCompleted> steps)
    {
        var values = new Dictionary<string, int>();
        foreach (var s in steps) foreach (var (k, v) in s.Values ?? new Dictionary<string, int>()) if (k != StepRepeat.Key) values[k] = v;
        return values;
    }

    /// <summary>A resolve-hits frame's wounds, as WoundsToDeal reads them off a running frame: each defense roll's failures and its faces' extra wounds.</summary>
    static int BlockWounds(IReadOnlyList<StepCompleted> steps, IReadOnlyList<(Guid Frame, Guid Roll, IReadOnlyList<DieReplacement> Dice)> replaced)
    {
        var values = Merged(steps);
        var rolls = steps.SelectMany(s => s.Rolls).Where(r => r.Roll == GfNames.DefenseRoll).Select(r =>
        {
            var dice = r.Dice.ToList();
            foreach (var (_, _, set) in replaced.Where(x => x.Roll == r.Id)) foreach (var d in set) if (d.Index >= 0 && d.Index < dice.Count) dice[d.Index] = d.New;
            return r with { Dice = dice };
        }).ToList();
        return rolls.Select((r, i) => Tabletop.Engine.Dice.RollOutcome.Failures(r) + r.Dice.Sum(d => values.GetValueOrDefault(ExtraWoundsKey(i, d.Raw)))).Sum();
    }

    sealed partial class AssignStep
    {
        /// <summary>A deal-wounds a shooting's fire-groups or a melee's strike step pushed: every group's wounds at its target at once.</summary>
        static bool IsPooled(FrameView frame) => frame.Parent?.Frame.Sequence is GfNames.Shooting or GfNames.Melee;

        /// <summary>A source as the wounds read it: Deadly's multiplier and the roll to ignore its wounds, if any (none when its weapon ignores Regeneration).</summary>
        sealed record Batch(WoundSource Source, int Multiplier, (LiveProperty Source, Effect Roll) Regen, LiveSet Live, bool Takedown);

        /// <summary>One model's wounds from one batch: the wounds that land on it before any is ignored (a Deadly pick's X whole).</summary>
        record struct Laid(Guid Model, int Batch, int Incoming);

        const string LaidPrefix = "laid_";

        static StepOutcome RunPooled(StepContext ctx, Guid target)
        {
            var rolling = ctx.Frame.Frame.Steps is [.., { Step: "assign", Values: { } rolled } last] && rolled.ContainsKey(IgnoreWoundsKey) ? last : null;
            var sources = PooledSources(ctx.State, ctx.Frame.Parent!, target).Where(s => s.Wounds > 0).ToList();
            var wounds = sources.Sum(s => s.Wounds);
            if (rolling is not null) return ApplyPooled(ctx, target, Batches(ctx, target, sources, record: false), RecordedLaid(rolling.Values!), rolling.Rolls, wounds);
            var alive = Lookup.AliveModels(ctx.State, target);
            if (wounds <= 0 || alive.Count == 0) return new Finish([]);
            // Protection Feat: asked once for the whole pooled step.
            if (OnceUnused(ctx, target) is { } once && !ctx.Frame.Values.ContainsKey(UseKey(once)))
            {
                if (ctx.History.LastClosed(UseRule) is not { } use)
                    return new OpenAsks([ctx.Ask(UseRule, $"Use {once} on {wounds} {(wounds == 1 ? "wound" : "wounds")}?", ctx.TeamOf(target)!.Value,
                        new Options([new AskOption("yes", "Yes", [target]), new AskOption("no", "No", [])]), allowPass: true)]);
                return new Complete([], new Dictionary<string, int> { [UseKey(once)] = use.Single is Chosen { OptionId: "yes" } ? 1 : 0 }, Repeat: true);
            }
            var batches = Batches(ctx, target, sources, record: true);
            var taken = alive.ToDictionary(m => m, m => ctx.Projection.Models[m].Wounds);
            var laid = new List<Laid>();
            int Room(Guid m) => Size(ctx.State, m) - taken.GetValueOrDefault(m);
            bool Lay(Guid m, int b)
            {
                if (Room(m) <= 0) return false;
                var x = batches[b].Multiplier;
                laid.Add(new Laid(m, b, x));
                taken[m] += Math.Min(Room(m), x);
                return true;
            }
            IReadOnlyList<Guid> Eligible() => EligibleForNextWound(ctx.State, target, m => taken.GetValueOrDefault(m));

            // Takedown wounds on their models (a unit of one, p.15): nothing asked, the excess lost.
            foreach (var (b, i) in batches.Select((b, i) => (b, i)).Where(x => x.b.Takedown))
            {
                ctx.Applied.Add(GfNames.Takedown);
                for (var w = 0; w < b.Source.Wounds; w++) Lay(b.Source.Takedown!.Value, i);
            }
            // The card's picks: Deadly first (p.14 "Hits from Deadly must be resolved first"), then the ordinary wounds, each batch in GfGroups' order.
            var picks = new Queue<int>(batches.Select((b, i) => (b, i)).Where(x => !x.b.Takedown).OrderByDescending(x => x.b.Multiplier > 1)
                .SelectMany(x => Enumerable.Repeat(x.i, x.b.Source.Wounds)));
            if (picks.Count > 0 && HeroDeferred(ctx.State, target)) ctx.Applied.Add(GfNames.Hero);
            // A model that is the only choice takes its picks without asking, until the choice opens up.
            while (picks.Count > 0 && Eligible() is [var only] && Lay(only, picks.Peek())) picks.Dequeue();
            if (picks.Count > 0 && Eligible() is { Count: > 1 } eligible)
            {
                if (ctx.History.LastClosed("remove_casualties") is { Single: Allocated } closed)
                {
                    foreach (var (model, count) in GfAnswers.Allocated(closed, Lookup.AliveModels(ctx.State, target), picks.Count))
                        for (var n = 0; n < count && picks.Count > 0; n++)
                        {
                            if (!Eligible().Contains(model) || !Lay(model, picks.Peek())) break;   // a pick out of p.15's order or past a full model is laid below
                            picks.Dequeue();
                        }
                }
                else if (!KillsEveryModel(ctx, target, batches, picks, taken))
                {
                    var asked = WoundBatches(batches, picks);
                    return new OpenAsks([ctx.Ask("remove_casualties", $"Assign {picks.Count} wound(s)", ctx.TeamOf(target) ?? throw new InvalidOperationException("target unit has no team"),
                        new Allocation(eligible, picks.Count, null, asked))]);
                }
            }
            // Whatever is left goes in p.15's order (the wounds of a forced removal, an answer's surplus); past the last model it is lost.
            while (picks.Count > 0 && Eligible() is [var next, ..] && Lay(next, picks.Peek())) picks.Dequeue();
            // #138: an ordinary wound past every model's room still rolls to ignore when its attack does (p.8 one roll per wound taken), laid on the last
            // model laid; its failure lands where an ignored wound left room (ApplyPooled), else it is lost.
            while (picks.TryDequeue(out var over))
                if (laid.Count > 0 && batches[over] is { Multiplier: 1, Regen.Roll: not null }) laid.Add(new Laid(laid[^1].Model, over, 1));

            var merged = Merge(laid);
            if (merged.Any(l => batches[l.Batch].Regen.Roll is not null))
            {
                var recorded = new Dictionary<string, int> { [IgnoreWoundsKey] = wounds, [WoundsTotalKey] = wounds };
                var roll = 0;
                foreach (var (l, k) in merged.Select((l, k) => (l, k)))
                {
                    recorded[$"{LaidPrefix}{k}_{l.Batch}_{l.Model:N}"] = l.Incoming;
                    if (batches[l.Batch].Regen is not { Roll: { } r } regen) continue;
                    ctx.Roll(new Tabletop.Engine.Dice.RollPlan(regen.Source.Entry.Name, r.Threshold, [], ctx.Rules.RollSpec(GfNames.Hit).Convention, null, new HashSet<int>()), l.Incoming);
                    recorded[$"ignore_{roll++}_{batches[l.Batch].Source.Frame:N}"] = 1;   // the attack the roll ignores wounds of, for the combat log
                }
                return new Complete([], recorded, Repeat: true);
            }
            return ApplyPooled(ctx, target, batches, merged, null, wounds);
        }

        /// <summary>The sources settled for the wounds: each its own live set (its weapons, its hits' grants, a Takedown's model alone), Deadly's multiplier
        /// and the roll to ignore its wounds. `record`: list what acted in Applied (the run that decides, not the one that reads its ignore dice).</summary>
        static IReadOnlyList<Batch> Batches(StepContext ctx, Guid target, IReadOnlyList<WoundSource> sources, bool record)
        {
            var actor = ctx.Frame.Context.ActorUnitId;
            var melee = ctx.Frame.Parent?.Frame.Sequence == GfNames.Melee;
            var alive = Lookup.AliveModels(ctx.State, target);
            return [.. sources.Select(s =>
            {
                var kind = melee ? AttackKind.Melee : KindOf(ctx.State, s.Weapons);
                var ix = AttackInteraction(ctx, actor, target, s.Weapons, kind, ctx.Frame.Context.Action);
                var takedown = s.Takedown is { } t && alive.Contains(t);
                if (takedown) ix = ix with { Defender = Party.Of(ctx.State, target, [s.Takedown!.Value], []) };
                var live = record ? ctx.Settle(ix) : LiveProperties.Settle(ix);
                var withGranted = s.Granted.Aggregate(live, (l, g) => l.WithGranted(Side.Attacker, g.Entry, g.Amount));
                var multiplier = actor is null ? 1 : RollEffects.WoundMultiplier(withGranted, Side.Attacker);
                var regen = IgnoreRolls(ctx, live, (source, roll) => !OncePerGame(roll) || (!RolledInAnotherFrame(ctx, source.Entry.Name, target) && ctx.Frame.Value(UseKey(source.Entry.Name)) == 1)).FirstOrDefault();
                return new Batch(s, Math.Max(1, multiplier), regen, live, takedown);
            })];
        }

        /// <summary>The card's batches: consecutive picks of one multiplier are one batch, Deadly's named by its X, the ordinary wounds "Wounds".</summary>
        static IReadOnlyList<WoundBatch> WoundBatches(IReadOnlyList<Batch> batches, IEnumerable<int> picks)
        {
            var result = new List<WoundBatch>();
            foreach (var x in picks.Select(p => batches[p].Multiplier))
                if (result is [.., var tail] && tail.Multiplier == x) result[^1] = tail with { Amount = tail.Amount + 1 };
                else result.Add(new WoundBatch(x > 1 ? $"Deadly({x})" : "Wounds", 1, x, x == 1));
            return result;
        }

        /// <summary>Owner ruling (2026-11-09) over the pool: laying every pick in p.15's order removes the whole unit and no wound rolls to be ignored, so no
        /// answer changes the outcome.</summary>
        static bool KillsEveryModel(StepContext ctx, Guid target, IReadOnlyList<Batch> batches, IEnumerable<int> picks, IReadOnlyDictionary<Guid, int> taken)
        {
            if (batches.Any(b => b.Regen.Roll is not null)) return false;
            var copy = new Dictionary<Guid, int>(taken);
            foreach (var p in picks)
            {
                if (EligibleForNextWound(ctx.State, target, m => copy.GetValueOrDefault(m)) is not [var next, ..]) break;
                copy[next] = Math.Min(Size(ctx.State, next), copy[next] + batches[p].Multiplier);
            }
            return EligibleForNextWound(ctx.State, target, m => copy.GetValueOrDefault(m)).Count == 0;
        }

        /// <summary>One entry per model and batch, in the order first laid.</summary>
        static IReadOnlyList<Laid> Merge(IEnumerable<Laid> laid)
        {
            var merged = new List<Laid>();
            foreach (var l in laid)
                if (merged.FindIndex(m => m.Model == l.Model && m.Batch == l.Batch) is var i and >= 0) merged[i] = merged[i] with { Incoming = merged[i].Incoming + l.Incoming };
                else merged.Add(l);
            return merged;
        }

        static IReadOnlyList<Laid> RecordedLaid(IReadOnlyDictionary<string, int> values) =>
            [.. values.Where(kv => kv.Key.StartsWith(LaidPrefix, StringComparison.Ordinal)).Select(kv => (Parts: kv.Key[LaidPrefix.Length..].Split('_'), kv.Value))
                .OrderBy(x => int.Parse(x.Parts[0])).Select(x => new Laid(Guid.ParseExact(x.Parts[2], "N"), int.Parse(x.Parts[1]), x.Value))];

        /// <summary>The laid wounds on their models: a model's wounds from a batch that rolls to ignore are its failures on that batch's die record (as
        /// the dice now stand); each model takes what it has room for. The grants read are held for the shooting or strike step to release.</summary>
        static StepOutcome ApplyPooled(StepContext ctx, Guid target, IReadOnlyList<Batch> batches, IReadOnlyList<Laid> laid, IReadOnlyList<RollRecord>? ignoreRolls, int wounds)
        {
            var changes = new List<StateChange>(); var landed = 0; var moves = new List<ModelRelocation>(); var dead = new HashSet<Guid>();
            var values = new Dictionary<string, int>();
            var incoming = new List<(Guid Model, int Wounds)>();
            var spill = new List<(int Batch, int Count)>();
            var next = 0;
            foreach (var l in laid)
            {
                var w = l.Incoming;
                if (ignoreRolls is not null && l.Batch < batches.Count && batches[l.Batch].Regen.Roll is not null && next < ignoreRolls.Count)
                {
                    var record = ignoreRolls[next++];
                    w = Tabletop.Engine.Dice.RollOutcome.Failures(record);   // each success overrides one wound
                    if (Tabletop.Engine.Dice.RollOutcome.Successes(record) is > 0 and var ignored) values[$"ignored_{l.Model:N}"] = values.GetValueOrDefault($"ignored_{l.Model:N}") + ignored;
                }
                if (incoming.FindIndex(x => x.Model == l.Model) is var i and >= 0) incoming[i] = (l.Model, incoming[i].Wounds + w); else incoming.Add((l.Model, w));
                // Which attack's wounds landed where, in the order laid (a model's room filled first by the first laid): `dealt_<attack frame>_<model>`.
                var room = Size(ctx.State, l.Model) - ctx.Projection.Models[l.Model].Wounds - incoming.Where(x => x.Model == l.Model).Sum(x => x.Wounds) + w;
                if (Math.Min(Math.Max(0, room), w) is > 0 and var landedHere && l.Batch < batches.Count)
                    values[$"dealt_{batches[l.Batch].Source.Frame:N}_{l.Model:N}"] = values.GetValueOrDefault($"dealt_{batches[l.Batch].Source.Frame:N}_{l.Model:N}") + landedHere;
                // An ordinary wound that found no room carries over (p.8) to a model an ignored wound left room on; a Deadly wound's excess is lost (p.14).
                if (ignoreRolls is not null && l.Batch < batches.Count && batches[l.Batch].Multiplier == 1 && w - Math.Max(0, room) is > 0 and var excess)
                    spill.Add((l.Batch, excess));
            }
            foreach (var (b, count) in spill)
                for (var n = 0; n < count && EligibleForNextWound(ctx.State, target, m => ctx.Projection.Models[m].Wounds + Math.Min(Size(ctx.State, m) - ctx.Projection.Models[m].Wounds, incoming.Where(x => x.Model == m).Sum(x => x.Wounds))) is [var to, ..]; n++)
                {
                    if (incoming.FindIndex(x => x.Model == to) is var i and >= 0) incoming[i] = (to, incoming[i].Wounds + 1); else incoming.Add((to, 1));
                    values[$"dealt_{batches[b].Source.Frame:N}_{to:N}"] = values.GetValueOrDefault($"dealt_{batches[b].Source.Frame:N}_{to:N}") + 1;
                }
            foreach (var (modelId, w) in incoming)
            {
                var model = ctx.Projection.Models[modelId];
                var capacity = Size(ctx.State, modelId);
                if (capacity > 1) ctx.Applied.Add(GfNames.Tough);
                var applied = Math.Max(0, Math.Min(capacity - model.Wounds, w));
                landed += applied;
                changes.Add(new WoundsSet(modelId, model.Wounds + applied));
                if (applied > 0) values[$"took_{modelId:N}"] = applied;
                if (model.Wounds + applied < capacity) continue;
                values[$"killed_{modelId:N}"] = 1;
                dead.Add(modelId);
                if (!(GfMoves.IsContainer(ctx.State, modelId) && Lookup.OccupantUnits(ctx.State, modelId).Count > 0)) moves.Add(new ModelRelocation(modelId, model.Location, new OnShelf()));
            }
            if (moves.Count > 0 && !Lookup.AliveModels(ctx.State, target).Any(m => !dead.Contains(m) && !AtCapacity(ctx.State, m)) && GfReserves.KeepsLastModel(ctx.State, target))
                moves.RemoveAt(moves.Count - 1);
            if (moves.Count > 0) changes.Add(new ModelsMoved(moves));
            // The grants every batch read stay held (`held_` keys) until the shooting or strike releases its groups' (GfAttack.ReleaseHeld), so a once
            // grant read for one target's wounds still acts on the other's.
            foreach (var (unit, grant) in batches.SelectMany(b => b.Live.GrantsRead).Distinct()) values[$"{StepContext.HeldPrefix}{unit:N}_{grant:N}"] = 1;
            changes.Add(new WoundsThisActivationSet(target, ctx.Projection.Units[target].WoundsThisActivation + landed));
            values["wounds_dealt"] = landed; values["wounds_left"] = 0; values["wounds_carried"] = 0; values[WoundsTotalKey] = wounds;
            foreach (var b in batches.Where(b => b.Multiplier > 1)) values[$"wound_multiplier_{b.Source.Frame:N}"] = b.Multiplier;   // Deadly's ×X on that attack's wounds, for the combat log
            return new Complete(changes, values);
        }
    }
}
