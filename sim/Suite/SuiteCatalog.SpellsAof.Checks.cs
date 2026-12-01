using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// The AoF spell tables' shared hit checks (SpellTablesAof1, SpellTablesAof4 and the repeated AoF games): a spell's hits read off its spell-hits frames,
/// each check named by the spell's AoF text (`spells[].effect`) and, for a weapon rule its hits carry, that rule's AoF text. The numbers checked are
/// the texts' literals, passed by the table.
/// </summary>
public static partial class SuiteCatalog
{
    /// <summary>One target's hits of a resolved cast: the cast, the spell-hits frame, its hit and score steps, its block rolls and the model a model-grain cast picked.</summary>
    sealed record HitCaseAof(SpellCast Cast, LoggedFrame Hits, LoggedStep Hit, LoggedStep Score, IReadOnlyList<LoggedRoll> Blocks, Guid Target, Guid? Model);

    /// <summary>
    /// A weapon rule a spell's hits carry, as the hit dice, block rolls and wounds show it. ExtraAp: AP it adds on a case. Rerolls: whether a block die,
    /// as rolled, must be re-rolled; without one no block die is re-rolled. PerOne: extra wounds per failed unmodified 1 to block. Surge: an extra hit
    /// per unmodified 6 to hit. SelfPerOne: wounds on the caster per unmodified 1 to hit. Blast, Deadly: their X. Block: a further check of each block
    /// roll. Unjudged: a case the rule cannot place on either side of its line, left out. Need: cases the game must show, each named. A need on a face
    /// as rolled (a re-rolled 6, a successful 4-6) is a repeated game's (SuiteCatalog.SpellsAof.Repeated.cs): a re-roll is decided inside roll-to-block
    /// on the dice as first rolled, before a DiceFix lands, so only enough dice hold it.
    /// </summary>
    sealed record WeaponRuleAof(string Name, string Text)
    {
        public Func<LogQueries, HitCaseAof, LoggedRoll, int>? ExtraAp { get; init; }
        public Func<LogQueries, HitCaseAof, Die, bool>? Rerolls { get; init; }
        public int PerOne { get; init; }
        public bool Surge { get; init; }
        public int SelfPerOne { get; init; }
        public int Blast { get; init; }
        public int Deadly { get; init; }
        public Func<LogQueries, HitCaseAof, LoggedRoll, string?>? Block { get; init; }
        public Func<LogQueries, HitCaseAof, bool>? Unjudged { get; init; }
        public IReadOnlyList<(string What, Func<LogQueries, HitCaseAof, bool> Seen)> Need { get; init; } = [];
    }

    /// <summary>The spell's resolved hits, one case per target, from SpellHits.</summary>
    static IReadOnlyList<HitCaseAof> HitCasesAof(LogQueries q, string spell)
    {
        var hits = SpellHits(q, spell);
        return [.. SpellGames.Casts(q, spell).Where(c => c.Passed).SelectMany(c => hits.Where(h => h.Hits.Parent == c.Frame).Select(h => new HitCaseAof(c, h.Hits, h.Hit,
            h.Score, h.Blocks, h.Hits.Context.TargetUnitIds[0], c.Targets.FirstOrDefault(t => q.Final.Models.ContainsKey(t)) is var m && m != Guid.Empty ? m : null)))];
    }

    /// <summary>The assign steps of the case's deal-wounds from its blocks (an actor's; the self wounds' deal-wounds has none).</summary>
    static IEnumerable<LoggedStep> AssignsAof(LogQueries q, HitCaseAof c, bool self = false) =>
        q.Descendants(c.Hits).Where(f => f.Sequence == "deal-wounds" && (f.Context.ActorUnitId is null) == self).SelectMany(f => f.Steps).Where(s => s.Name == "assign");

    /// <summary>The wounds the case's blocks dealt before Deadly's multiplier: the largest wounds_total its assign steps wrote (0 when none did).</summary>
    static int WoundsTotalAof(LogQueries q, HitCaseAof c, bool self = false) =>
        AssignsAof(q, c, self).Select(s => s.Value("wounds_total")).DefaultIfEmpty(0).Max();

    /// <summary>The models the assign steps wounded (took_&lt;model&gt; keys, the model id without dashes).</summary>
    static IReadOnlyList<string> TookAof(LogQueries q, HitCaseAof c, bool self = false) =>
        [.. AssignsAof(q, c, self).SelectMany(s => (s.Step.Values ?? new Dictionary<string, int>()).Keys).Where(k => k.StartsWith("took_", StringComparison.Ordinal)).Select(k => k[5..]).Distinct()];

    /// <summary>The case's block dice that failed, as they stand.</summary>
    static int FailedAof(HitCaseAof c) => c.Blocks.Sum(r => r.Dice.Count(d => !d.Success));

    /// <summary>add_hit: "takes N hits", no hit die rolled (HitsCoreAof).</summary>
    static GameCheck HitsAof(string entry, string spell, string text, int hits, int ap, params WeaponRuleAof[] rules) => HitsCoreAof(entry, spell, text, hits, ap, false, rules);

    /// <summary>add_hit rolled: "Roll as many dice as hits" (HitsCoreAof).</summary>
    static GameCheck RolledHitsAof(string entry, string spell, string text, int hits, int ap, params WeaponRuleAof[] rules) => HitsCoreAof(entry, spell, text, hits, ap, true, rules);

    /// <summary>
    /// Every resolved cast's target takes `hits` hits: with no hit die rolled, or (rolled) one roll of `hits` dice none of which fails, whose unmodified 6s add
    /// a hit each under Surge and whose unmodified 1s put SelfPerOne wounds on the caster's model alone under Hazardous; it rolls one block per hit (times
    /// Blast's X, up to its living models; a model target counts as a unit of one), every block at AP(ap) plus the rules' own, re-rolls exactly the dice
    /// the rules name (none without one), and its deal-wounds counts one wound per failed block plus the rules' extra; Deadly's wounds land on no more
    /// models than there are failed blocks; a model-grain cast wounds the picked model alone and carries nothing over. At least one case, and each case
    /// the rules need.
    /// </summary>
    static GameCheck HitsCoreAof(string entry, string spell, string text, int hits, int ap, bool rolled, WeaponRuleAof[] rules) =>
        Exact($"add_hit{(rolled ? " rolled" : "")} ({spell}: \"{text}\"{string.Concat(rules.Select(r => $"; {r.Name}: \"{r.Text}\""))})", [entry], q =>
        {
            var cases = HitCasesAof(q, entry);
            if (cases.Count == 0) return $"{spell} never resolved hits";
            foreach (var rule in rules)
                foreach (var (what, seen) in rule.Need)
                    if (!cases.Any(c => seen(q, c))) return $"no {spell} case {what}";
            return LogQueries.Each(cases.Where(c => !rules.Any(r => r.Unjudged?.Invoke(q, c) == true)), $"{spell} target", c => JudgeHitsAof(q, c, hits, ap, rolled, rules));
        });

    /// <summary>
    /// One case of HitsCoreAof: the hit dice (rolled) or none, the hit count and multiplier, one block per hit, every block's AP and its re-rolled set
    /// (RerolledAof), the wounds counted from the blocks as they stand, Deadly's multiplier and model bound, and a model-grain cast's picked model. Tables 2
    /// and 3 judge their cases through it too; null when it holds.
    /// </summary>
    static string? JudgeHitsAof(LogQueries q, HitCaseAof c, int hits, int ap, bool rolled, IReadOnlyList<WeaponRuleAof> rules)
    {
        var surge = rules.Any(r => r.Surge);
        var selfPerOne = rules.Sum(r => r.SelfPerOne);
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
            if (WoundsTotalAof(q, c, self: true) != self) return $"{WoundsTotalAof(q, c, self: true)} self wounds dealt, expected {self}";
            var caster = q.Final.Units[c.Cast.Unit].Definition.Models.Single().Id.ToString("N");
            if (TookAof(q, c, self: true).Any(t => t != caster)) return "a self wound on a model other than the caster";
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
            if (RerolledAof(r, d => rules.Any(x => x.Rerolls?.Invoke(q, c, d) == true)) is { } rerolls) return rerolls;
            foreach (var rule in rules)
                if (rule.Block?.Invoke(q, c, r) is { } failure) return failure;
        }
        var now = c.Blocks.SelectMany(r => r.Dice).ToList();
        var wounds = now.Count(d => !d.Success) + rules.Sum(x => x.PerOne) * now.Count(d => !d.Success && d.Raw == 1);
        if (WoundsTotalAof(q, c) != wounds) return $"{WoundsTotalAof(q, c)} wounds from blocks [{string.Join(" ", now.Select(d => d.Raw))}], expected {wounds}";
        var deadly = rules.Select(r => r.Deadly).DefaultIfEmpty(0).Max();
        foreach (var a in AssignsAof(q, c).Where(s => (s.Step.Values ?? new Dictionary<string, int>()).Keys.Any(k => k.StartsWith("took_", StringComparison.Ordinal))))
        {
            if (deadly > 0 && a.Value("wound_multiplier") != deadly) return $"a wound multiplied by {a.Value("wound_multiplier")}, not {deadly}";
            if ((deadly > 0 || c.Model is not null) && a.Value("wounds_carried") != 0) return $"{a.Value("wounds_carried")} wounds carried over to another model";
        }
        if (deadly > 0 && TookAof(q, c).Count > now.Count(d => !d.Success)) return $"Deadly's wounds on {TookAof(q, c).Count} models from {now.Count(d => !d.Success)} failed blocks";
        if (c.Model is { } model && TookAof(q, c) is var took && took.Any(t => t != model.ToString("N")))
            return $"wounds on {took.Count} models, not the picked one alone";
        return null;
    }

    /// <summary>A block re-rolled exactly the dice that, as first rolled, the predicate names, and no other; null when it did.</summary>
    static string? RerolledAof(LoggedRoll r, Func<Die, bool> named)
    {
        var expected = r.Roll.Dice.Select((d, i) => (d, i)).Where(p => named(p.d)).Select(p => p.i).ToList();
        var rerolled = r.Rerolls.SelectMany(x => x.Replaced).Select(x => x.Index).Distinct().Order().ToList();
        return expected.SequenceEqual(rerolled) ? null
            : $"re-rolled [{string.Join(",", rerolled)}] of [{string.Join(" ", r.Roll.Dice.Select(d => d.Raw))}] as rolled, expected [{string.Join(",", expected)}]";
    }

    /// <summary>"More than half of their total size": more than half of the target unit's models living as the hits resolve (the targets are multi-model).</summary>
    static bool OverHalfSizeAof(LogQueries q, HitCaseAof c) =>
        q.Living(c.Target, c.Hit.Seq) * 2 > q.Final.Units[c.Target].Definition.Models.Count;

    /// <summary>
    /// "More than half of their total size or Tough value (for single-model units)": for a single-model target more than half its Tough in wounds left as
    /// the block is rolled, else more than half its models living.
    /// </summary>
    static bool OverHalfAof(LogQueries q, HitCaseAof c, LoggedRoll block)
    {
        var models = q.Final.Units[c.Target].Definition.Models;
        if (models.Count > 1) return OverHalfSizeAof(q, c);
        var tough = ToughOfAof(models[0]);
        return (tough - q.WoundsOn(models[0].Id, block.Step.Seq)) * 2 > tough;
    }

    /// <summary>A model's Tough value: its Tough(X) rule's X, 1 without one.</summary>
    static int ToughOfAof(Tabletop.Content.ModelSlot model) => model.Properties.FirstOrDefault(p => p.Name == "Tough")?.Parameter ?? 1;

    /// <summary>"Most models have Tough(3) or higher": more than half of the target unit's models.</summary>
    static bool MostToughThreeAof(LogQueries q, Guid unit)
    {
        var models = q.Final.Units[unit].Definition.Models;
        return models.Count(m => ToughOfAof(m) >= 3) * 2 > models.Count;
    }

    /// <summary>Whether the target unit is Shaken or Fatigued at a seq (the block's step; the hit step when none is given).</summary>
    static bool ShakenOrFatiguedAof(LogQueries q, HitCaseAof c, long? seq = null) =>
        q.HasCondition(c.Target, "shaken", seq ?? c.Hit.Seq) || q.HasCondition(c.Target, "fatigued", seq ?? c.Hit.Seq);

    /// <summary>A case with a block die, as first rolled, that the predicate names.</summary>
    static bool RolledAof(HitCaseAof c, Func<Die, bool> face) => c.Blocks.Any(r => r.Roll.Dice.Any(face));

    static WeaponRuleAof ShredAof => new("Shred", "For each unmodified result of 1 to block hits, this weapon deals 1 extra wound.")
    {
        PerOne = 1,
        Need = [("with a failed block of 1", (q, c) => c.Blocks.SelectMany(r => r.Dice).Any(d => d.Raw == 1))],
    };

    static WeaponRuleAof BlastAof => new("Blast", "Ignores Cover, and after resolving other special rules, each hit is multiplied by X, where X is up to as many hits as models in the target unit.")
    {
        Blast = 3,
        Need = [("multiplied by 3", (q, c) => c.Hit.Value("hit_multiplier") == 3)],
    };

    static WeaponRuleAof BaneAof => new("Bane", "Ignores Regeneration, and when attacking, the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (_, _, d) => d.Raw == 6,
    };

    static WeaponRuleAof LacerateAof => new("Lacerate", "When attacking, the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (_, _, d) => d.Raw == 6,
    };

    static WeaponRuleAof ObliterateAof => new("Obliterate", "Ignores Regeneration, and when attacking units where most models have Tough(3) or higher, the target must re-roll successful unmodified Defense results of 4-6.")
    {
        Rerolls = (q, c, d) => d.Success && d.Raw is >= 4 and <= 6 && MostToughThreeAof(q, c.Target),
    };

    static WeaponRuleAof FragmentAof => new("Fragment", "When attacking units where most models have Defense 4+ to Defense 6+, the target must re-roll successful unmodified Defense results of 4-6.")
    {
        // The block's threshold is the target's Defense.
        Rerolls = (_, c, d) => d.Success && d.Raw is >= 4 and <= 6 && c.Blocks.All(r => r.Roll.Threshold is >= 4 and <= 6),
    };

    static WeaponRuleAof ReapAof => new("Reap", "When attacking units that are Shaken or Fatigued, the target must re-roll successful unmodified Defense results of 4-6.")
    {
        Rerolls = (q, c, d) => d.Success && d.Raw is >= 4 and <= 6 && ShakenOrFatiguedAof(q, c),
        Need = [("at a Shaken or Fatigued unit", (q, c) => ShakenOrFatiguedAof(q, c)), ("at a unit neither Shaken nor Fatigued", (q, c) => !ShakenOrFatiguedAof(q, c))],
    };

    static WeaponRuleAof DecimateAof => new("Decimate", "When attacking units with more than half of their total size or Tough value (for single-model units), the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (q, c, d) => d.Raw == 6 && OverHalfSizeAof(q, c),
        Need = [("at more than half its models", OverHalfSizeAof), ("at half its models or less", (q, c) => !OverHalfSizeAof(q, c))],
    };

    static WeaponRuleAof SurgeAof => new("Surge", "For each unmodified result of 6 to hit, this weapon deals 1 extra hit (only the original hit counts as a 6 for special rules).")
    {
        Surge = true,
        Need = [("with a 6 to hit", (q, c) => c.Hit.Rolls("hit").Any(r => r.Raw(6) > 0))],
    };

    /// <summary>Hazardous: AP(4) on every block; on rolled hits a wound on the caster per unmodified 1 to hit (no Blast or Deadly on the spells that carry it).</summary>
    static WeaponRuleAof HazardousAof(bool rolled) => new("Hazardous", "Gets AP(4), but on unmodified results of 1 to hit this model takes one wound, or X wounds if this weapon has the Blast(X)/Deadly(X) rule.")
    {
        ExtraAp = (_, _, _) => 4,
        SelfPerOne = rolled ? 1 : 0,
        Need = rolled ? [("with a 1 to hit", (q, c) => c.Hit.Rolls("hit").Any(r => r.Raw(1) > 0))] : [],
    };

    /// <summary>Deadly(3); with `kills`, the game needs a failed block's 3 wounds to kill a model with wounds to spare (a Tough(2) model, or one already wounded).</summary>
    static WeaponRuleAof DeadlyAof(bool kills) => new("Deadly", "Assign each wound to one model, and multiply it by X. Hits from Deadly must be resolved first, and these wounds don’t carry over to other models if the original target is killed.")
    {
        Deadly = 3,
        // A failed block's 3 wounds kill the model with some to spare, which no other model takes (one model wounded per failed block).
        Need = !kills ? [("with a wound dealt", (q, c) => WoundsTotalAof(q, c) > 0)] : [("killing a model with wounds to spare", (q, c) => AssignsAof(q, c).Any(a => a.Value("wound_multiplier") == 3
            && (a.Step.Values ?? new Dictionary<string, int>()).Keys.Any(k => k.StartsWith("killed_", StringComparison.Ordinal)))
            && AssignsAof(q, c).Select(a => a.Value("wounds_dealt")).DefaultIfEmpty(0).Max() < 3 * FailedAof(c))],
    };

    /// <summary>Smash on a spell of that range: 6s re-rolled from over half the range, none at or under; a case each side (OverHalfRange: a case in neither is left out).</summary>
    static WeaponRuleAof SmashAof(double range) => new("Smash", "When attacking units over half of this weapon's range away, the target must re-roll unmodified Defense results of 6.")
    {
        Rerolls = (q, c, d) => d.Raw == 6 && OverHalfRange(q, c.Hits, range) == true,
        Unjudged = (q, c) => OverHalfRange(q, c.Hits, range) is null,
        Need = [($"from over {range / 2}\"", (q, c) => OverHalfRange(q, c.Hits, range) == true), ($"from {range / 2}\" or under", (q, c) => OverHalfRange(q, c.Hits, range) == false)],
    };

    /// <summary>
    /// Pierce on a spell of that range, at targets whose Sturdy with Enhanced Sturdy always gives +1 to Defense: every block carries no positive
    /// modifier and lists one ignored by Pierce; AP(+1) from over half the range, none at or under; a case each side.
    /// </summary>
    static WeaponRuleAof PierceAof(double range) => new("Pierce", "Ignores all positive Defense modifiers on the target, and when attacking units over half of this weapon's range away, this weapon gets AP(+1).")
    {
        ExtraAp = (q, c, _) => OverHalfRange(q, c.Hits, range) == true ? 1 : 0,
        Unjudged = (q, c) => OverHalfRange(q, c.Hits, range) is null,
        Block = (_, _, r) => r.Roll.Modifiers.FirstOrDefault(m => m.Amount > 0) is { } plus ? $"a block under {plus.Source} +{plus.Amount}"
            : (r.Roll.Ignored ?? []).Any(i => i.By == "Pierce" && i.Amount > 0) ? null : "no positive Defense modifier ignored by Pierce",
        Need = [($"from over {range / 2}\"", (q, c) => OverHalfRange(q, c.Hits, range) == true), ($"from {range / 2}\" or under", (q, c) => OverHalfRange(q, c.Hits, range) == false)],
    };

    static WeaponRuleAof PurgeAof => new("Purge", "When attacking units that are Shaken or Fatigued, this weapon gets AP(+2).")
    {
        ExtraAp = (q, c, r) => ShakenOrFatiguedAof(q, c, r.Step.Seq) ? 2 : 0,
    };

    static WeaponRuleAof DestructiveAof => new("Destructive", "When attacking units with more than half of their total size or Tough value (for single-model units), those hits get AP(+1).")
    {
        ExtraAp = (q, c, _) => OverHalfSizeAof(q, c) ? 1 : 0,
    };

    /// <summary>Puncture: AP(+2) on a block whose threshold, the target's Defense, is 2+ or 3+; none at 4+ or worse.</summary>
    static WeaponRuleAof PunctureAof => new("Puncture", "Ignores Regeneration, and when attacking units where most models have Defense 2+ to Defense 3+, this weapon gets AP(+2).")
    {
        ExtraAp = (_, _, r) => r.Roll.Threshold is >= 2 and <= 3 ? 2 : 0,
    };

    /// <summary>A model-grain spell ("resolved as if the target was a unit of [1]"): a case whose wounds outran the picked model, none carried.</summary>
    static WeaponRuleAof UnitOfOneAof => new("unit of [1]", "This effect is resolved as if the target was a unit of [1].")
    {
        Need = [("killing the picked model with wounds to spare", (q, c) => c.Model is not null && AssignsAof(q, c).Any(a => a.Value("wounds_total") > a.Value("wounds_dealt")))],
    };
}
