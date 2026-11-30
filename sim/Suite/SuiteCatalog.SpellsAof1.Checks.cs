using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// The checks of Age of Fantasy spell table 1 (SpellTablesAof1): one per spell shape, each named by the spell's AoF text (`spells[].effect`) and, for
/// a weapon rule its hits carry, that rule's AoF text. The numbers checked are the texts' literals, passed by the table.
/// </summary>
public static partial class SuiteCatalog
{
    /// <summary>One target's hits of a resolved cast: the spell-hits frame, its hit step, its block rolls and the model a model-grain cast picked.</summary>
    sealed record HitCaseAof1(LoggedFrame Hits, LoggedStep Hit, IReadOnlyList<LoggedRoll> Blocks, Guid Target, Guid? Model);

    /// <summary>
    /// A weapon rule a spell's hits carry, as the block rolls and wounds show it. ExtraAp: AP it adds on a case (Purge, Pierce, Puncture, Destructive).
    /// Rerolls: whether a block die, as rolled, must be re-rolled (Bane, Lacerate, Smash, Decimate, Obliterate); without it no block die is re-rolled.
    /// PerOne: extra wounds per failed unmodified 1 (Shred). Blast: X of Blast(X). Deadly: X of Deadly(X). Block: a further check of each block roll.
    /// Need: cases the game must show, each with its name (the rule acting, and not acting where the rule draws a line).
    /// </summary>
    sealed record WeaponRuleAof1(string Name, string Text)
    {
        public Func<LogQueries, HitCaseAof1, LoggedRoll, int>? ExtraAp { get; init; }
        public Func<LogQueries, HitCaseAof1, Die, bool>? Rerolls { get; init; }
        public int PerOne { get; init; }
        public int Blast { get; init; }
        public int Deadly { get; init; }
        public Func<LogQueries, HitCaseAof1, LoggedRoll, string?>? Block { get; init; }
        public IReadOnlyList<(string What, Func<LogQueries, HitCaseAof1, bool> Seen)> Need { get; init; } = [];
    }

    /// <summary>The spell's resolved hits, one case per target, from SpellHits.</summary>
    static IReadOnlyList<HitCaseAof1> HitCasesAof1(LogQueries q, string spell) =>
        [.. SpellGames.Casts(q, spell).Where(c => c.Passed).SelectMany(c => SpellHits(q, spell).Where(h => h.Hits.Parent == c.Frame).Select(h => new HitCaseAof1(h.Hits, h.Hit, h.Blocks,
            h.Hits.Context.TargetUnitIds[0], c.Targets.FirstOrDefault(t => q.Final.Models.ContainsKey(t)) is var m && m != Guid.Empty ? m : null)))];

    /// <summary>The wounds the case's blocks dealt before Deadly's multiplier: the largest wounds_total its deal-wounds assign steps wrote (0 when none did).</summary>
    static int WoundsTotalAof1(LogQueries q, HitCaseAof1 c) =>
        AssignsAof1(q, c).Select(s => s.Value("wounds_total")).DefaultIfEmpty(0).Max();

    static IEnumerable<LoggedStep> AssignsAof1(LogQueries q, HitCaseAof1 c) =>
        q.Descendants(c.Hits).Where(f => f.Sequence == "deal-wounds").SelectMany(f => f.Steps).Where(s => s.Name == "assign");

    /// <summary>The models the case's assign steps wounded (took_&lt;model&gt; keys, the model id without dashes).</summary>
    static IReadOnlyList<string> TookAof1(LogQueries q, HitCaseAof1 c) =>
        [.. AssignsAof1(q, c).SelectMany(s => (s.Step.Values ?? new Dictionary<string, int>()).Keys).Where(k => k.StartsWith("took_", StringComparison.Ordinal)).Select(k => k[5..]).Distinct()];

    /// <summary>
    /// add_hit: every resolved cast's target takes `hits` hits with no hit die rolled, rolls one block per hit (times Blast's X, up to its living models;
    /// a model target counts as a unit of one), every block at AP(ap) plus the rules' own, re-rolls exactly the dice the rules name (none without one),
    /// and its deal-wounds counts one wound per failed block plus the rules' extra; a model-grain cast wounds the picked model alone and carries nothing
    /// over. At least one case, and each case the rules need.
    /// </summary>
    static GameCheck HitsAof1(string entry, string spell, string text, int hits, int ap, params WeaponRuleAof1[] rules) =>
        Exact($"add_hit ({spell}: \"{text}\"{string.Concat(rules.Select(r => $"; {r.Name}: \"{r.Text}\""))})", [entry], q =>
        {
            var cases = HitCasesAof1(q, entry);
            if (cases.Count == 0) return $"{spell} never resolved hits";
            foreach (var rule in rules)
                foreach (var (what, seen) in rule.Need)
                    if (!cases.Any(c => seen(q, c))) return $"no {spell} case {what}";
            return LogQueries.Each(cases, $"{spell} target", c =>
            {
                if (c.Hit.AllRolls.Count > 0) return $"the hits rolled {c.Hit.AllRolls.Count} rolls; the text rolls none";
                if (c.Hit.Value("hits") != hits) return $"hits {c.Hit.Value("hits")}, not {hits}";
                var blast = rules.Select(r => r.Blast).DefaultIfEmpty(0).Max();
                var multiplier = blast == 0 ? 1 : Math.Min(blast, c.Model is null ? q.Living(c.Target, c.Hit.Seq) : 1);
                if (c.Hit.Value("hit_multiplier") != multiplier) return $"hit multiplier {c.Hit.Value("hit_multiplier")}, expected {multiplier}";
                var dice = c.Blocks.Sum(r => r.Dice.Count);
                if (dice != hits * multiplier) return $"{dice} blocks rolled for {hits * multiplier} hits";
                foreach (var r in c.Blocks)
                {
                    var expectedAp = ap + rules.Sum(x => x.ExtraAp?.Invoke(q, c, r) ?? 0);
                    var apNow = -r.Roll.Modifiers.Where(m => m.Source == "AP").Sum(m => m.Amount);
                    if (apNow != expectedAp) return $"a block at AP({apNow}), expected AP({expectedAp}): {LogQueries.Show(r)}";
                    var expected = r.Roll.Dice.Select((d, i) => (d, i)).Where(p => rules.Any(x => x.Rerolls?.Invoke(q, c, p.d) == true)).Select(p => p.i).ToList();
                    var rerolled = r.Rerolls.SelectMany(x => x.Replaced).Select(x => x.Index).Distinct().Order().ToList();
                    if (!expected.SequenceEqual(rerolled))
                        return $"re-rolled [{string.Join(",", rerolled)}] of [{string.Join(" ", r.Roll.Dice.Select(d => d.Raw))}] as rolled, expected [{string.Join(",", expected)}]";
                    foreach (var rule in rules)
                        if (rule.Block?.Invoke(q, c, r) is { } failure) return failure;
                }
                var now = c.Blocks.SelectMany(r => r.Dice).ToList();
                var wounds = now.Count(d => !d.Success) + rules.Sum(x => x.PerOne) * now.Count(d => !d.Success && d.Raw == 1);
                if (WoundsTotalAof1(q, c) != wounds) return $"{WoundsTotalAof1(q, c)} wounds from blocks [{string.Join(" ", now.Select(d => d.Raw))}], expected {wounds}";
                var deadly = rules.Select(r => r.Deadly).DefaultIfEmpty(0).Max();
                foreach (var a in AssignsAof1(q, c).Where(s => (s.Step.Values ?? new Dictionary<string, int>()).Keys.Any(k => k.StartsWith("took_", StringComparison.Ordinal))))
                {
                    if (deadly > 0 && a.Value("wound_multiplier") != deadly) return $"a wound multiplied by {a.Value("wound_multiplier")}, not {deadly}";
                    if ((deadly > 0 || c.Model is not null) && a.Value("wounds_carried") != 0) return $"{a.Value("wounds_carried")} wounds carried over to another model";
                }
                if (c.Model is { } model && TookAof1(q, c) is var took && took.Any(t => t != model.ToString("N")))
                    return $"wounds on {took.Count} models, not the picked one alone";
                return null;
            });
        });

    /// <summary>Over half the spell's range, read as OverHalfRange reads it (null: neither, the case is not counted).</summary>
    static bool? OverRangeAof1(LogQueries q, HitCaseAof1 c, double range) => OverHalfRange(q, c.Hits, range);

    /// <summary>"More than half of their total size": more than half of the target unit's models living as the hits resolve (the targets are multi-model).</summary>
    static bool OverHalfSizeAof1(LogQueries q, HitCaseAof1 c) =>
        q.Living(c.Target, c.Hit.Seq) * 2 > q.Final.Units[c.Target].Definition.Models.Count;

    /// <summary>Whether the target unit is Shaken or Fatigued before the block roll.</summary>
    static bool ShakenOrFatiguedAof1(LogQueries q, HitCaseAof1 c, long seq) =>
        q.HasCondition(c.Target, "shaken", seq) || q.HasCondition(c.Target, "fatigued", seq);

    static WeaponRuleAof1 ShredAof1 => new("Shred", "For each unmodified result of 1 to block hits, this weapon deals 1 extra wound.")
    {
        PerOne = 1,
        Need = [("with a failed block of 1", (q, c) => c.Blocks.SelectMany(r => r.Dice).Any(d => d.Raw == 1))],
    };

    static WeaponRuleAof1 PurgeAof1 => new("Purge", "When attacking units that are Shaken or Fatigued, this weapon gets AP(+2).")
    {
        ExtraAp = (q, c, r) => ShakenOrFatiguedAof1(q, c, r.Step.Seq) ? 2 : 0,
    };

    static WeaponRuleAof1 BlastAof1 => new("Blast", "Ignores Cover, and after resolving other special rules, each hit is multiplied by X, where X is up to as many hits as models in the target unit.")
    {
        Blast = 3,
        Need = [("multiplied by 3", (q, c) => c.Hit.Value("hit_multiplier") == 3)],
    };

    static WeaponRuleAof1 BaneAof1 => new("Bane", "Ignores Regeneration, and when attacking, the target must re-roll unmodified Defense results of 6.\nNote that a die roll may only be re-rolled once, so if another 6 is rolled after re-rolling Defense, then the hit is blocked.")
    {
        Rerolls = (_, _, d) => d.Raw == 6,
    };

    static WeaponRuleAof1 LacerateAof1 => new("Lacerate", "When attacking, the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (_, _, d) => d.Raw == 6,
    };

    static WeaponRuleAof1 ObliterateAof1 => new("Obliterate", "Ignores Regeneration, and when attacking units where most models have Tough(3) or higher, the target must re-roll successful unmodified Defense results of 4-6.")
    {
        // The targets are Tough(6), Tough(3) or higher.
        Rerolls = (_, _, d) => d.Success && d.Raw is >= 4 and <= 6,
        Need = [("with a successful block of 4-6 re-rolled", (q, c) => c.Blocks.Any(r => r.Roll.Dice.Any(d => d.Success && d.Raw >= 4)))],
    };

    static WeaponRuleAof1 DecimateAof1 => new("Decimate", "When attacking units with more than half of their total size or Tough value (for single-model units), the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (q, c, d) => d.Raw == 6 && OverHalfSizeAof1(q, c),
        Need = [("at a unit over half its models", OverHalfSizeAof1), ("at a unit at half its models or less", (q, c) => !OverHalfSizeAof1(q, c))],
    };

    static WeaponRuleAof1 DestructiveAof1 => new("Destructive", "When attacking units with more than half of their total size or Tough value (for single-model units), those hits get AP(+1).")
    {
        ExtraAp = (q, c, _) => OverHalfSizeAof1(q, c) ? 1 : 0,
    };

    static WeaponRuleAof1 PunctureAof1 => new("Puncture", "Ignores Regeneration, and when attacking units where most models have Defense 2+ to Defense 3+, this weapon gets AP(+2).")
    {
        // The block's threshold is the target's Defense.
        ExtraAp = (_, _, r) => r.Roll.Threshold is >= 2 and <= 3 ? 2 : 0,
    };

    static WeaponRuleAof1 DeadlyAof1 => new("Deadly", "Assign each wound to one model, and multiply it by X. Hits from Deadly must be resolved first, and these wounds don’t carry over to other models if the original target is killed.")
    {
        Deadly = 3,
        Need = [("with a multiplied wound outrunning its model, none carried", (q, c) => AssignsAof1(q, c).Any(a => a.Value("wound_multiplier") == 3 && a.Value("wounds_dealt") < 3 * a.Value("wounds_total")))],
    };

    /// <summary>Smash on a spell of that range: 6s re-rolled from over half the range, none at or under; a case each side.</summary>
    static WeaponRuleAof1 SmashAof1(double range) => new("Smash", "When attacking units over half of this weapon's range away, the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (q, c, d) => d.Raw == 6 && OverRangeAof1(q, c, range) == true,
        Need = [($"from over {range / 2}\"", (q, c) => OverRangeAof1(q, c, range) == true), ($"from {range / 2}\" or under", (q, c) => OverRangeAof1(q, c, range) == false)],
    };

    /// <summary>
    /// Pierce on a spell of that range, at targets whose Sturdy with Enhanced Sturdy always gives +1 to Defense: every block carries no positive
    /// modifier and lists one ignored by Pierce; AP(+1) from over half the range, none at or under; a case each side.
    /// </summary>
    static WeaponRuleAof1 PierceAof1(double range) => new("Pierce", "Ignores all positive Defense modifiers on the target, and when attacking units over half of this weapon's range away, this weapon gets AP(+1).")
    {
        ExtraAp = (q, c, _) => OverRangeAof1(q, c, range) == true ? 1 : 0,
        Block = (_, _, r) => r.Roll.Modifiers.FirstOrDefault(m => m.Amount > 0) is { } plus ? $"a block under {plus.Source} +{plus.Amount}"
            : (r.Roll.Ignored ?? []).Any(i => i.By == "Pierce" && i.Amount > 0) ? null : "no positive Defense modifier ignored by Pierce",
        Need = [($"from over {range / 2}\"", (q, c) => OverRangeAof1(q, c, range) == true), ($"from {range / 2}\" or under", (q, c) => OverRangeAof1(q, c, range) == false)],
    };

    /// <summary>A model-grain spell ("resolved as if the target was a unit of [1]"): a case whose wounds outran the picked model, none carried.</summary>
    static WeaponRuleAof1 UnitOfOneAof1 => new("unit of [1]", "This effect is resolved as if the target was a unit of [1].")
    {
        Need = [("killing the picked model with wounds to spare", (q, c) => c.Model is not null && AssignsAof1(q, c).Any(a => a.Value("wounds_total") > a.Value("wounds_dealt")))],
    };

    /// <summary>
    /// A once-grant spell: each resolved cast picks 1 to `count` units of the side the text names, writes one grant of the spell (one use) on each
    /// target not holding one and none on a target that does ("Effects from multiple instances of the same special rule or spell don't stack"), and on no
    /// other unit. When `both`, the game shows a fresh target and one already holding it.
    /// </summary>
    static GameCheck GrantsAof1(string entry, string spell, string text, bool friendly, int count, bool both = true) =>
        Exact($"grant_property ({spell}: \"{text}\")", [entry], q =>
        {
            var casts = SpellGames.Casts(q, entry).Where(c => c.Passed).ToList();
            var cases = casts.SelectMany(c => c.Targets.Select(t => (Cast: c, Target: t, Held: Held(q, t, entry, c.Frame.Seq)))).ToList();
            if (cases.Count == 0) return $"{spell} never resolved";
            if (both && (cases.All(c => c.Held) || cases.All(c => !c.Held))) return $"{cases.Count(c => c.Held)} of {cases.Count} targets already held {spell}; the script recasts so both happen";
            return LogQueries.Each(casts, $"{spell} cast", c =>
                c.Targets.Count < 1 || c.Targets.Count > count ? $"{c.Targets.Count} targets, not 1 to {count}"
                : c.Grants.FirstOrDefault(g => !c.Targets.Contains(g.UnitId)) is { } stray ? $"a grant on {q.UnitName(stray.UnitId)}, no target"
                : null) ?? LogQueries.Each(cases, $"{spell} target", c =>
                {
                    var side = q.Final.Units[c.Target].ParticipantId == q.Final.Units[c.Cast.Unit].ParticipantId;
                    if (side != friendly) return $"{(side ? "a friendly" : "an enemy")} unit was a target";
                    var written = c.Cast.Grants.Where(g => g.UnitId == c.Target && g.Grant.EntryName == entry).ToList();
                    if (written.Count != (c.Held ? 0 : 1)) return $"{written.Count} grants on a target that {(c.Held ? "already held" : "did not hold")} it";
                    return written.Any(g => g.Grant.RemainingUses != 1) ? "a grant of more than one use" : null;
                });
        });

    /// <summary>
    /// A once modify_roll on a target's Morale Test rolls: every morale roll of a unit holding the spell's grant carries the spell's modifier of `amount`, every
    /// other carries none, and the test that read it spends the grant; at least one roll under it.
    /// </summary>
    static GameCheck MoraleRollAof1(string entry, string text, int amount) =>
        Exact($"modify_roll ({entry}: \"{text}\")", [entry], q =>
        {
            var tests = q.FramesOf("morale-test").Select(f => (Frame: f, Unit: f.Context.ActorUnitId!.Value, Held: Held(q, f.Context.ActorUnitId!.Value, entry, f.Seq),
                Rolls: q.Descendants(f).Prepend(f).SelectMany(x => x.Steps).SelectMany(s => s.Rolls("morale")).ToList())).Where(t => t.Rolls.Count > 0).ToList();
            if (!tests.Any(t => t.Held)) return $"no Morale Test of a unit holding {entry}";
            return LogQueries.Each(tests, "Morale Test", t =>
            {
                var mods = t.Rolls.Take(1).SelectMany(r => r.Roll.Modifiers).Where(m => m.Source == entry).Select(m => m.Amount).ToList();
                if (!mods.SequenceEqual(t.Held ? [amount] : [])) return $"{entry} modifiers [{string.Join(",", mods)}] on a unit {(t.Held ? "holding" : "not holding")} it";
                var after = q.Descendants(t.Frame).Prepend(t.Frame).SelectMany(x => x.Steps).Select(s => s.Seq).DefaultIfEmpty(t.Frame.Seq).Max() + 1;
                return t.Held && Held(q, t.Unit, entry, after) ? $"{entry} still held after the test that read it" : null;
            });
        });

    /// <summary>
    /// A once count_as_terrain Difficult on a target that Rushes: every action move of a unit holding the spell's grant allows 6", every Rush of one
    /// that does not 12" (Rush "up to 12”"), and the move spends the grant; at least one move under it.
    /// </summary>
    static GameCheck DifficultAof1(string entry, string text) =>
        Exact($"count_as_terrain ({entry}: \"{text}\"; AoF p.12: \"all models in the unit may not move more than 6” for that movement\")", [entry], q =>
        {
            var moves = q.Asks.Where(a => a.Ask.Question == "move" && a.Frame is { Sequence: "advance" or "rush" or "charge" } && a.Ask.Legal is MoveRegion)
                .GroupBy(a => a.Frame!.Id).Select(g => g.First())
                .Select(a => (Ask: a, Unit: a.Frame!.Context.ActorUnitId!.Value, Held: Held(q, a.Frame!.Context.ActorUnitId!.Value, entry, a.Seq))).ToList();
            if (!moves.Any(m => m.Held)) return $"no move of a unit holding {entry}";
            if (!moves.Any(m => !m.Held && m.Ask.Frame!.Sequence == "rush")) return $"no Rush of a unit not holding {entry}";
            return LogQueries.Each(moves.Where(m => m.Held || m.Ask.Frame!.Sequence == "rush"), "move", m =>
            {
                var allowance = ((MoveRegion)m.Ask.Ask.Legal).Allowance;
                var expected = m.Held ? 6 : 12;
                if (Math.Abs(allowance - expected) > 0.001) return $"{m.Ask.Frame!.Sequence} allowed {allowance}\" {(m.Held ? "holding" : "not holding")} {entry}, expected {expected}\"";
                var end = q.Frames.Where(f => f.Under(m.Ask.Frame!)).SelectMany(f => f.Steps).Select(s => s.Seq).DefaultIfEmpty(m.Ask.Seq).Max() + 1;
                return m.Held && Held(q, m.Unit, entry, end) ? $"{entry} still held after the move it limited" : null;
            });
        });

    /// <summary>remove_spell_tokens as Shifting Form's check reads it (ShiftingForm), for another spell: 2 tokens off the target unit, or all it holds.</summary>
    static GameCheck TokensAof1(string entry, string text) =>
        Exact($"remove_spell_tokens ({entry}: \"{text}\")", [entry], q =>
        {
            var cases = SpellGames.Casts(q, entry).Where(c => c.Passed).SelectMany(c => c.Frame.Steps.Where(s => s.Name == "effects")
                .SelectMany(s => c.Targets.Select(t => (Step: s, Target: t)))).ToList();
            if (!cases.Any(c => q.Final.Units[c.Target].Definition.Models.Sum(m => q.TokensBefore(m.Id, c.Step.Seq)) >= 2))
                return $"no {entry} target held 2 spell tokens";
            return LogQueries.Each(cases, $"{entry} target", c =>
            {
                var models = q.Final.Units[c.Target].Definition.Models.Select(m => m.Id).ToHashSet();
                var sets = c.Step.Step.Changes.OfType<SpellTokensSet>().ToList();
                if (sets.Any(t => !models.Contains(t.ModelId))) return "tokens set on a model outside the target unit";
                var before = models.Sum(m => q.TokensBefore(m, c.Step.Seq));
                var after = models.Sum(m => sets.LastOrDefault(t => t.ModelId == m)?.Tokens ?? q.TokensBefore(m, c.Step.Seq));
                return before - after == Math.Min(2, before) ? null : $"the target held {before} tokens and lost {before - after}";
            });
        });

    /// <summary>Unit k of the army passes its ordinal-th cast (counted from zero).</summary>
    static DiceFix PassAof1(string army, int k, int ordinal) => new("casting", ordinal, [6], new RollKey(Actor: SpellGames.UnitName(army, k)));

    /// <summary>Unit k's first block roll (its first resolved cast's first target's) set to the faces, one per die.</summary>
    static DiceFix BlocksAof1(string army, int k, params int[] faces) => BlocksAtAof1(army, k, 0, faces);

    /// <summary>Unit k's ordinal-th block roll (counted from zero) set to the faces, one per die.</summary>
    static DiceFix BlocksAtAof1(string army, int k, int ordinal, params int[] faces) => new("defense", ordinal, faces, new RollKey(Actor: SpellGames.UnitName(army, k)));

    /// <summary>Target unit j's first Morale Test die set to the face.</summary>
    static DiceFix MoraleAof1(int j, int face) => new("morale", 0, [face], new RollKey(Actor: SpellGames.UnitName(SpellGames.TargetArmy, j)));
}
