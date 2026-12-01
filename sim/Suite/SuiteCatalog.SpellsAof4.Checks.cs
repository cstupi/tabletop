using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// The checks of Age of Fantasy spell table 4 (SpellTablesAof4): one per spell shape, each named by the spell's AoF text (`spells[].effect`) and, for
/// a weapon rule its hits carry, that rule's AoF text. The numbers checked are the texts' literals, passed by the table.
/// </summary>
public static partial class SuiteCatalog
{
    /// <summary>One target's hits of a resolved cast: the cast, the spell-hits frame, its hit and score steps, its block rolls and the model a model-grain cast picked.</summary>
    sealed record HitCaseAof4(SpellCast Cast, LoggedFrame Hits, LoggedStep Hit, LoggedStep Score, IReadOnlyList<LoggedRoll> Blocks, Guid Target, Guid? Model);

    /// <summary>
    /// A weapon rule a spell's hits carry, as the hit dice, block rolls and wounds show it. ExtraAp: AP it adds on a case. Rerolls: whether a block die,
    /// as rolled, must be re-rolled; without one no block die is re-rolled. PerOne: extra wounds per failed unmodified 1 to block. Surge: an extra hit
    /// per unmodified 6 to hit. SelfPerOne: wounds on the caster per unmodified 1 to hit. Blast, Deadly: their X. Block: a further check of each block
    /// roll. Unjudged: a case the rule cannot place on either side of its line, left out. Need: cases the game must show, each named.
    /// </summary>
    sealed record WeaponRuleAof4(string Name, string Text)
    {
        public Func<LogQueries, HitCaseAof4, LoggedRoll, int>? ExtraAp { get; init; }
        public Func<LogQueries, HitCaseAof4, Die, bool>? Rerolls { get; init; }
        public int PerOne { get; init; }
        public bool Surge { get; init; }
        public int SelfPerOne { get; init; }
        public int Blast { get; init; }
        public int Deadly { get; init; }
        public Func<LogQueries, HitCaseAof4, LoggedRoll, string?>? Block { get; init; }
        public Func<LogQueries, HitCaseAof4, bool>? Unjudged { get; init; }
        public IReadOnlyList<(string What, Func<LogQueries, HitCaseAof4, bool> Seen)> Need { get; init; } = [];
    }

    /// <summary>The spell's resolved hits, one case per target, from SpellHits.</summary>
    static IReadOnlyList<HitCaseAof4> HitCasesAof4(LogQueries q, string spell)
    {
        var hits = SpellHits(q, spell);
        return [.. SpellGames.Casts(q, spell).Where(c => c.Passed).SelectMany(c => hits.Where(h => h.Hits.Parent == c.Frame).Select(h => new HitCaseAof4(c, h.Hits, h.Hit,
            h.Score, h.Blocks, h.Hits.Context.TargetUnitIds[0], c.Targets.FirstOrDefault(t => q.Final.Models.ContainsKey(t)) is var m && m != Guid.Empty ? m : null)))];
    }

    /// <summary>The assign steps of the case's deal-wounds from its blocks (an actor's; the self wounds' deal-wounds has none).</summary>
    static IEnumerable<LoggedStep> AssignsAof4(LogQueries q, HitCaseAof4 c, bool self = false) =>
        q.Descendants(c.Hits).Where(f => f.Sequence == "deal-wounds" && (f.Context.ActorUnitId is null) == self).SelectMany(f => f.Steps).Where(s => s.Name == "assign");

    /// <summary>The wounds the case's blocks dealt before Deadly's multiplier: the largest wounds_total its assign steps wrote (0 when none did).</summary>
    static int WoundsTotalAof4(LogQueries q, HitCaseAof4 c, bool self = false) =>
        AssignsAof4(q, c, self).Select(s => s.Value("wounds_total")).DefaultIfEmpty(0).Max();

    /// <summary>The models the assign steps wounded (took_&lt;model&gt; keys, the model id without dashes).</summary>
    static IReadOnlyList<string> TookAof4(LogQueries q, HitCaseAof4 c, bool self = false) =>
        [.. AssignsAof4(q, c, self).SelectMany(s => (s.Step.Values ?? new Dictionary<string, int>()).Keys).Where(k => k.StartsWith("took_", StringComparison.Ordinal)).Select(k => k[5..]).Distinct()];

    /// <summary>add_hit: "takes N hits", no hit die rolled (HitsCoreAof4).</summary>
    static GameCheck HitsAof4(string entry, string spell, string text, int hits, int ap, params WeaponRuleAof4[] rules) => HitsCoreAof4(entry, spell, text, hits, ap, false, rules);

    /// <summary>add_hit rolled: "Roll as many dice as hits" (HitsCoreAof4).</summary>
    static GameCheck RolledHitsAof4(string entry, string spell, string text, int hits, int ap, params WeaponRuleAof4[] rules) => HitsCoreAof4(entry, spell, text, hits, ap, true, rules);

    /// <summary>
    /// Every resolved cast's target takes `hits` hits: with no hit die rolled, or (rolled) one roll of `hits` dice none of which fails, whose unmodified 6s add
    /// a hit each under Surge and whose unmodified 1s put SelfPerOne wounds on the caster's model alone under Hazardous; it rolls one block per hit (times
    /// Blast's X, up to its living models; a model target counts as a unit of one), every block at AP(ap) plus the rules' own, re-rolls exactly the dice
    /// the rules name (none without one), and its deal-wounds counts one wound per failed block plus the rules' extra; a model-grain cast wounds the picked
    /// model alone and carries nothing over. At least one case, and each case the rules need.
    /// </summary>
    static GameCheck HitsCoreAof4(string entry, string spell, string text, int hits, int ap, bool rolled, WeaponRuleAof4[] rules) =>
        Exact($"add_hit{(rolled ? " rolled" : "")} ({spell}: \"{text}\"{string.Concat(rules.Select(r => $"; {r.Name}: \"{r.Text}\""))})", [entry], q =>
        {
            var cases = HitCasesAof4(q, entry);
            if (cases.Count == 0) return $"{spell} never resolved hits";
            foreach (var rule in rules)
                foreach (var (what, seen) in rule.Need)
                    if (!cases.Any(c => seen(q, c))) return $"no {spell} case {what}";
            var surge = rules.Any(r => r.Surge);
            var selfPerOne = rules.Sum(r => r.SelfPerOne);
            return LogQueries.Each(cases.Where(c => !rules.Any(r => r.Unjudged?.Invoke(q, c) == true)), $"{spell} target", c =>
            {
                var total = hits;
                if (rolled)
                {
                    var rolls = c.Hit.Rolls("hit").ToList();
                    if (rolls.Count != 1 || rolls[0].Dice.Count != hits) return $"did not roll {hits} dice for {hits} hits: [{string.Join("; ", rolls.Select(LogQueries.Show))}]";
                    if (rolls[0].Dice.Any(d => !d.Success)) return $"a spell hit die failed: {LogQueries.Show(rolls[0])}";
                    var sixes = surge ? rolls[0].Raw(6) : 0;
                    if (c.Score.Value("extra_hits") != sixes) return $"{LogQueries.Show(rolls[0])} gave {c.Score.Value("extra_hits")} extra hits, expected {sixes}";
                    var self = selfPerOne * rolls[0].Raw(1);
                    if (c.Score.Value("self_wounds") != self) return $"{LogQueries.Show(rolls[0])} gave {c.Score.Value("self_wounds")} self wounds, expected {self}";
                    if (WoundsTotalAof4(q, c, self: true) != self) return $"{WoundsTotalAof4(q, c, self: true)} self wounds dealt, expected {self}";
                    var caster = q.Final.Units[c.Cast.Unit].Definition.Models.Single().Id.ToString("N");
                    if (TookAof4(q, c, self: true).Any(t => t != caster)) return "a self wound on a model other than the caster";
                    total += sixes;
                }
                else
                {
                    if (c.Hit.AllRolls.Count > 0) return $"the hits rolled {c.Hit.AllRolls.Count} rolls; the text rolls none";
                    if (c.Hit.Value("hits") != hits) return $"hits {c.Hit.Value("hits")}, not {hits}";
                }
                var blast = rules.Select(r => r.Blast).DefaultIfEmpty(0).Max();
                var multiplier = blast == 0 ? 1 : Math.Min(blast, c.Model is null ? q.Living(c.Target, c.Hit.Seq) : 1);
                if ((!rolled || blast > 0) && c.Hit.Value("hit_multiplier") != multiplier) return $"hit multiplier {c.Hit.Value("hit_multiplier")}, expected {multiplier}";
                var dice = c.Blocks.Sum(r => r.Dice.Count);
                if (dice != total * multiplier) return $"{dice} blocks rolled for {total * multiplier} hits";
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
                if (WoundsTotalAof4(q, c) != wounds) return $"{WoundsTotalAof4(q, c)} wounds from blocks [{string.Join(" ", now.Select(d => d.Raw))}], expected {wounds}";
                var deadly = rules.Select(r => r.Deadly).DefaultIfEmpty(0).Max();
                foreach (var a in AssignsAof4(q, c).Where(s => (s.Step.Values ?? new Dictionary<string, int>()).Keys.Any(k => k.StartsWith("took_", StringComparison.Ordinal))))
                {
                    if (deadly > 0 && a.Value("wound_multiplier") != deadly) return $"a wound multiplied by {a.Value("wound_multiplier")}, not {deadly}";
                    if ((deadly > 0 || c.Model is not null) && a.Value("wounds_carried") != 0) return $"{a.Value("wounds_carried")} wounds carried over to another model";
                }
                if (deadly > 0 && TookAof4(q, c).Count > now.Count(d => !d.Success)) return $"Deadly's wounds on {TookAof4(q, c).Count} models from {now.Count(d => !d.Success)} failed blocks";
                if (c.Model is { } model && TookAof4(q, c) is var took && took.Any(t => t != model.ToString("N")))
                    return $"wounds on {took.Count} models, not the picked one alone";
                return null;
            });
        });

    /// <summary>"More than half of their total size": more than half of the target unit's models living as the hits resolve (the targets are multi-model).</summary>
    static bool OverHalfSizeAof4(LogQueries q, HitCaseAof4 c) =>
        q.Living(c.Target, c.Hit.Seq) * 2 > q.Final.Units[c.Target].Definition.Models.Count;

    /// <summary>Whether the target unit is Shaken or Fatigued as the hits resolve.</summary>
    static bool ShakenOrFatiguedAof4(LogQueries q, HitCaseAof4 c) =>
        q.HasCondition(c.Target, "shaken", c.Hit.Seq) || q.HasCondition(c.Target, "fatigued", c.Hit.Seq);

    static WeaponRuleAof4 ShredAof4 => new("Shred", "For each unmodified result of 1 to block hits, this weapon deals 1 extra wound.")
    {
        PerOne = 1,
        Need = [("with a failed block of 1", (q, c) => c.Blocks.SelectMany(r => r.Dice).Any(d => d.Raw == 1))],
    };

    static WeaponRuleAof4 BlastAof4 => new("Blast", "Ignores Cover, and after resolving other special rules, each hit is multiplied by X, where X is up to as many hits as models in the target unit.")
    {
        Blast = 3,
        Need = [("multiplied by 3", (q, c) => c.Hit.Value("hit_multiplier") == 3)],
    };

    static WeaponRuleAof4 BaneAof4 => new("Bane", "Ignores Regeneration, and when attacking, the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (_, _, d) => d.Raw == 6,
    };

    static WeaponRuleAof4 LacerateAof4 => new("Lacerate", "When attacking, the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (_, _, d) => d.Raw == 6,
    };

    static WeaponRuleAof4 ObliterateAof4 => new("Obliterate", "Ignores Regeneration, and when attacking units where most models have Tough(3) or higher, the target must re-roll successful unmodified Defense results of 4-6.")
    {
        // The targets are Tough(6), Tough(3) or higher.
        Rerolls = (_, _, d) => d.Success && d.Raw is >= 4 and <= 6,
        Need = [("with a successful block of 4-6 re-rolled", (q, c) => c.Blocks.Any(r => r.Roll.Dice.Any(d => d.Success && d.Raw >= 4)))],
    };

    static WeaponRuleAof4 FragmentAof4 => new("Fragment", "When attacking units where most models have Defense 4+ to Defense 6+, the target must re-roll successful unmodified Defense results of 4-6.")
    {
        // The block's threshold is the target's Defense.
        Rerolls = (_, c, d) => d.Success && d.Raw is >= 4 and <= 6 && c.Blocks.All(r => r.Roll.Threshold is >= 4 and <= 6),
        Need = [("with a successful block of 4-6 re-rolled", (q, c) => c.Blocks.Any(r => r.Roll.Dice.Any(d => d.Success && d.Raw >= 4)))],
    };

    static WeaponRuleAof4 ReapAof4 => new("Reap", "When attacking units that are Shaken or Fatigued, the target must re-roll successful unmodified Defense results of 4-6.")
    {
        Rerolls = (q, c, d) => d.Success && d.Raw is >= 4 and <= 6 && ShakenOrFatiguedAof4(q, c),
        Need = [("at a Shaken or Fatigued unit", (q, c) => ShakenOrFatiguedAof4(q, c)), ("at a unit neither Shaken nor Fatigued", (q, c) => !ShakenOrFatiguedAof4(q, c))],
    };

    static WeaponRuleAof4 DecimateAof4 => new("Decimate", "When attacking units with more than half of their total size or Tough value (for single-model units), the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (q, c, d) => d.Raw == 6 && OverHalfSizeAof4(q, c),
        Need = [("at more than half its models", OverHalfSizeAof4), ("at half its models or less", (q, c) => !OverHalfSizeAof4(q, c))],
    };

    static WeaponRuleAof4 SurgeAof4 => new("Surge", "For each unmodified result of 6 to hit, this weapon deals 1 extra hit (only the original hit counts as a 6 for special rules).")
    {
        Surge = true,
        Need = [("with a 6 to hit", (q, c) => c.Hit.Rolls("hit").Any(r => r.Raw(6) > 0))],
    };

    /// <summary>Hazardous: AP(4) on every block; on rolled hits a wound on the caster per unmodified 1 to hit (no Blast or Deadly on the spells that carry it).</summary>
    static WeaponRuleAof4 HazardousAof4(bool rolled) => new("Hazardous", "Gets AP(4), but on unmodified results of 1 to hit this model takes one wound, or X wounds if this weapon has the Blast(X)/Deadly(X) rule.")
    {
        ExtraAp = (_, _, _) => 4,
        SelfPerOne = rolled ? 1 : 0,
        Need = rolled ? [("with a 1 to hit", (q, c) => c.Hit.Rolls("hit").Any(r => r.Raw(1) > 0))] : [],
    };

    /// <summary>Deadly(3); with `kills`, the game needs a failed block's 3 wounds to kill a Tough(2) model with one to spare.</summary>
    static WeaponRuleAof4 DeadlyAof4(bool kills) => new("Deadly", "Assign each wound to one model, and multiply it by X. Hits from Deadly must be resolved first, and these wounds don’t carry over to other models if the original target is killed.")
    {
        Deadly = 3,
        // A failed block's 3 wounds on a Tough(2) model kill it with one to spare, which no other model takes (one model wounded per failed block).
        Need = !kills ? [("with a wound dealt", (q, c) => WoundsTotalAof4(q, c) > 0)] : [("killing a model with wounds to spare", (q, c) => AssignsAof4(q, c).Any(a => a.Value("wound_multiplier") == 3
            && (a.Step.Values ?? new Dictionary<string, int>()).Keys.Any(k => k.StartsWith("killed_", StringComparison.Ordinal)))
            && AssignsAof4(q, c).Select(a => a.Value("wounds_dealt")).DefaultIfEmpty(0).Max() < 3 * c.Blocks.SelectMany(r => r.Dice).Count(d => !d.Success))],
    };

    /// <summary>
    /// Smash on a spell of that range: 6s re-rolled from over half the range, none at or under; a case each side. A 6 from over half is the seed's: the
    /// re-rolls are decided inside roll-to-block on the faces as rolled, before a DiceFix lands.
    /// </summary>
    static WeaponRuleAof4 SmashAof4(double range) => new("Smash", "When attacking units over half of this weapon's range away, the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (q, c, d) => d.Raw == 6 && OverHalfRange(q, c.Hits, range) == true,
        Unjudged = (q, c) => OverHalfRange(q, c.Hits, range) is null,
        Need = [($"from over {range / 2}\"", (q, c) => OverHalfRange(q, c.Hits, range) == true), ($"from {range / 2}\" or under", (q, c) => OverHalfRange(q, c.Hits, range) == false)],
    };

    /// <summary>
    /// Pierce on a spell of that range, at targets whose Sturdy with Enhanced Sturdy always gives +1 to Defense: every block carries no positive
    /// modifier and lists one ignored by Pierce; AP(+1) from over half the range, none at or under; a case each side.
    /// </summary>
    static WeaponRuleAof4 PierceAof4(double range) => new("Pierce", "Ignores all positive Defense modifiers on the target, and when attacking units over half of this weapon's range away, this weapon gets AP(+1).")
    {
        ExtraAp = (q, c, _) => OverHalfRange(q, c.Hits, range) == true ? 1 : 0,
        Unjudged = (q, c) => OverHalfRange(q, c.Hits, range) is null,
        Block = (_, _, r) => r.Roll.Modifiers.FirstOrDefault(m => m.Amount > 0) is { } plus ? $"a block under {plus.Source} +{plus.Amount}"
            : (r.Roll.Ignored ?? []).Any(i => i.By == "Pierce" && i.Amount > 0) ? null : "no positive Defense modifier ignored by Pierce",
        Need = [($"from over {range / 2}\"", (q, c) => OverHalfRange(q, c.Hits, range) == true), ($"from {range / 2}\" or under", (q, c) => OverHalfRange(q, c.Hits, range) == false)],
    };

    /// <summary>A model-grain spell ("resolved as if the target was a unit of [1]"): a case whose wounds outran the picked model, none carried.</summary>
    static WeaponRuleAof4 UnitOfOneAof4 => new("unit of [1]", "This effect is resolved as if the target was a unit of [1].")
    {
        Need = [("killing the picked model with wounds to spare", (q, c) => c.Model is not null && AssignsAof4(q, c).Any(a => a.Value("wounds_total") > a.Value("wounds_dealt")))],
    };

    /// <summary>
    /// A once-grant spell (a granted rule, or a once modify_roll, written as a grant of the spell): each resolved cast picks 1 to `count` units of the
    /// side the text names, writes one grant of the spell (one use) on each target not holding one and none on a target that does, and on no other
    /// unit. When `both`, the game shows a fresh target and one already holding it (a grant its target spends at once, as Teleport's, leaves none held).
    /// </summary>
    static GameCheck GrantsAof4(string entry, string text, bool friendly, int count, string kind = "grant_property", bool both = true) =>
        Exact($"{kind} ({entry}: \"{text}\")", [entry], q => GrantsWrittenAof4(q, entry, friendly, count, both));

    /// <summary>GrantsAof4's reading of the casts and the grants they wrote; null when it holds.</summary>
    static string? GrantsWrittenAof4(LogQueries q, string entry, bool friendly, int count, bool both)
    {
        var casts = SpellGames.Casts(q, entry).Where(c => c.Passed).ToList();
        var cases = casts.SelectMany(c => c.Targets.Select(t => (Cast: c, Target: t, Held: Held(q, t, entry, c.Frame.Seq)))).ToList();
        if (cases.Count == 0) return $"{entry} never resolved";
        if (both && (cases.All(c => c.Held) || cases.All(c => !c.Held))) return $"{cases.Count(c => c.Held)} of {cases.Count} targets already held {entry}; the script recasts so both happen";
        return LogQueries.Each(casts, $"{entry} cast", c =>
            c.Targets.Count < 1 || c.Targets.Count > count ? $"{c.Targets.Count} targets, not 1 to {count}"
            : c.Grants.FirstOrDefault(g => !c.Targets.Contains(g.UnitId)) is { } stray ? $"a grant on {q.UnitName(stray.UnitId)}, no target"
            : null) ?? LogQueries.Each(cases, $"{entry} target", c =>
            {
                var side = q.Final.Units[c.Target].ParticipantId == q.Final.Units[c.Cast.Unit].ParticipantId;
                if (side != friendly) return $"{(side ? "a friendly" : "an enemy")} unit was a target";
                var written = c.Cast.Grants.Where(g => g.UnitId == c.Target && g.Grant.EntryName == entry).ToList();
                if (written.Count != (c.Held ? 0 : 1)) return $"{written.Count} grants on a target that {(c.Held ? "already held" : "did not hold")} it";
                return written.Any(g => g.Grant.RemainingUses != 1) ? "a grant of more than one use" : null;
            });
    }

    /// <summary>
    /// A once modify_roll on Defense rolls: the casts' targets and grants as GrantsAof4 reads them (a block spends the grant, so no recast meets one held);
    /// every block step of a unit holding the spell's grant carries the spell's modifier of `amount` on each defense roll, every other carries none,
    /// and the attack that read it spends the grant; at least one block under it.
    /// </summary>
    static GameCheck DefenseRollAof4(string entry, string text, int amount, bool friendly, int count) =>
        Exact($"modify_roll ({entry}: \"{text}\")", [entry], q =>
        {
            if (GrantsWrittenAof4(q, entry, friendly, count, both: false) is { } cast) return cast;
            var blocks = q.Steps.Where(s => s.Name == "roll-to-block" && s.Rolls("defense").Any() && s.Frame.Context.TargetUnitIds.Count > 0)
                .Select(s => (Step: s, Unit: s.Frame.Context.TargetUnitIds[0], Held: Held(q, s.Frame.Context.TargetUnitIds[0], entry, s.Seq))).ToList();
            if (!blocks.Any(b => b.Held)) return $"no block by a unit holding {entry}";
            return LogQueries.Each(blocks, "block", b =>
            {
                var mods = b.Step.Rolls("defense").Select(r => r.Roll.Modifiers.Where(m => m.Source == entry).Sum(m => m.Amount)).ToList();
                if (mods.Any(m => m != (b.Held ? amount : 0))) return $"{entry} modifiers [{string.Join(",", mods)}] on a unit {(b.Held ? "holding" : "not holding")} it";
                if (!b.Held) return null;
                var attack = b.Step.Frame.Nearest("attack-sequence", "spell-hits", "rule-hits") ?? b.Step.Frame;
                var end = q.StepsUnder(attack).Max(s => s.Seq) + 1;
                return Held(q, b.Unit, entry, end) ? $"{entry} still held after the attack that read it" : null;
            });
        });

    /// <summary>
    /// A once grant of an Enhanced move rule to units of the book's army, every model of which holds the base rule: the casts' targets and grants as
    /// GrantsAof4 reads them (the next Advance spends the grant, so no recast meets one held); each Advance of a book unit allows 6" + 2" while it holds
    /// the grant and 6" + 1" otherwise, and the Advance spends it; at least one Advance of each.
    /// </summary>
    static GameCheck BoostedAdvanceAof4(string entry, string text, int count, string rule, string ruleText, string enhanced, string enhancedText) =>
        Exact($"grant_property {enhanced} ({entry}: \"{text}\"; {enhanced}: \"{enhancedText}\"; {rule}: \"{ruleText}\"; AoF p.7: \"Advance - Moves 6” and can shoot after moving.\")", [entry], q =>
        {
            if (GrantsWrittenAof4(q, entry, friendly: true, count, both: false) is { } cast) return cast;
            var moves = q.Asks.Where(a => a.Ask.Question == "move" && a.Frame is { Sequence: "advance" } && a.Ask.Legal is MoveRegion
                    && !q.UnitName(a.Frame.Context.ActorUnitId!.Value).StartsWith(SpellGames.TargetArmy, StringComparison.Ordinal))
                .GroupBy(a => a.Frame!.Id).Select(g => g.First())
                .Select(a => (Ask: a, Unit: a.Frame!.Context.ActorUnitId!.Value, Held: Held(q, a.Frame!.Context.ActorUnitId!.Value, entry, a.Seq))).ToList();
            if (!moves.Any(m => m.Held)) return $"no Advance of a unit holding {entry}";
            if (!moves.Any(m => !m.Held)) return $"no Advance of a unit not holding {entry}";
            return LogQueries.Each(moves, "Advance", m =>
            {
                var allowance = ((MoveRegion)m.Ask.Ask.Legal).Allowance;
                var expected = m.Held ? 8 : 7;
                if (Math.Abs(allowance - expected) > 0.001) return $"Advance allowed {allowance}\" {(m.Held ? "holding" : "not holding")} {entry}, expected {expected}\"";
                var end = q.Frames.Where(f => f.Under(m.Ask.Frame!)).SelectMany(f => f.Steps).Select(s => s.Seq).DefaultIfEmpty(m.Ask.Seq).Max() + 1;
                return m.Held && Held(q, m.Unit, entry, end) ? $"{entry} still held after the Advance it boosted" : null;
            });
        });

    /// <summary>
    /// A once count_as_terrain Difficult on a target that Rushes: every action move of a unit holding the spell's grant allows 6", every Rush of one
    /// that does not 12" (AoF p.7: "Rush - Moves 12” but can’t shoot."), and the move spends the grant; at least one move under it and one Rush without.
    /// </summary>
    static GameCheck DifficultAof4(string entry, string text) =>
        Exact($"count_as_terrain ({entry}: \"{text}\"; AoF p.12: \"all models in the unit may not move more than 6” for that movement\"; AoF p.7: \"Rush - Moves 12” but can’t shoot.\")", [entry], q =>
        {
            var moves = q.Asks.Where(a => a.Ask.Question == "move" && a.Frame is { Sequence: "advance" or "rush" or "charge" } && a.Ask.Legal is MoveRegion)
                .GroupBy(a => a.Frame!.Id).Select(g => g.First())
                .Select(a => (Ask: a, Unit: a.Frame!.Context.ActorUnitId!.Value, Held: Held(q, a.Frame!.Context.ActorUnitId!.Value, entry, a.Seq))).ToList();
            if (!moves.Any(m => m.Held && m.Ask.Frame!.Sequence is "rush" or "charge")) return $"no Rush or Charge of a unit holding {entry}";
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

    /// <summary>
    /// A take_test spell whose failure lets the caster's side move the target (Tests, BothOutcomes): a failed test offers one move of the target's models
    /// alone, up to `inches`; a passed one offers none; both outcomes (the dice fix the first test to fail and the second to pass).
    /// </summary>
    static GameCheck MovedOnFailAof4(string entry, string text, double inches) =>
        Exact($"take_test, move ({entry}: \"{text}\")", [entry], q =>
        {
            var tests = Tests(q, entry);
            return LogQueries.Each(tests, $"{entry} test", t =>
            {
                var moves = q.Asks.Where(a => a.Frame == t.Frame && a.Ask.Question == "move").ToList();
                if (!t.Failed) return moves.Count > 0 ? "a passed test offered a move" : null;
                if (moves.Count != 1 || moves[0].Ask.Legal is not MoveRegion region) return $"a failed test offered {moves.Count} moves";
                return Math.Abs(region.Allowance - inches) > 0.001 || !region.ModelIds.All(m => q.UnitOf(m) == t.Target)
                    ? $"the move allows {region.Allowance}\" over models not all the target's" : null;
            }) ?? BothOutcomes(tests);
        });

    /// <summary>Unit k of the army passes its ordinal-th cast (counted from zero).</summary>
    static DiceFix PassAof4(string army, int k, int ordinal) => new("casting", ordinal, [6], new RollKey(Actor: SpellGames.UnitName(army, k)));

    /// <summary>Unit k's ordinal-th block roll (its resolved casts' targets' blocks, counted from zero) set to the faces, one per die.</summary>
    static DiceFix BlocksAof4(string army, int k, int ordinal, params int[] faces) => new("defense", ordinal, faces, new RollKey(Actor: SpellGames.UnitName(army, k)));

    /// <summary>Unit k's first hit roll (a rolled spell's dice), its first dice set to the faces.</summary>
    static DiceFix HitDiceAof4(string army, int k, params int[] faces) => new("hit", 0, faces, new RollKey(Actor: SpellGames.UnitName(army, k)));
}
