using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// The checks of AoF spell table 3 (SpellTablesAof3): a spell's hits read off its spell-hits frames (count, the dice rolled for them, each block's AP,
/// re-rolls and wounds), a grant read off the cast's effects steps (the picked units on the printed side, within the printed count and range, one
/// grant each unless already held), and Combat Possession's boosted Advance.
/// </summary>
public static partial class SuiteCatalog
{
    static int ApOfAof3(LoggedRoll block) => block.Roll.Modifiers.Where(m => m.Source == "AP").Sum(m => m.Amount);

    /// <summary>Where a model stood before a seq, centre on the table; null off it.</summary>
    static Point2? AtAof3(LogQueries q, Guid model, long seq) => q.LocationsBefore(seq).GetValueOrDefault(model) is OnTable t ? t.Placement.Position.Horizontal : null;

    /// <summary>
    /// A cast's picks against its text: at least one and at most the printed count, every one on the printed side (friendly: the caster's), and
    /// every one within the printed range of the caster, centre to centre less 1.3" (two bases' radii).
    /// </summary>
    static string? PickedAof3(LogQueries q, SpellCast cast, bool friendly, int most, double range)
    {
        if (cast.Targets.Count < 1 || cast.Targets.Count > most) return $"{cast.Targets.Count} picks, not 1 to {most}";
        var casterModel = q.Final.Units[cast.Unit].Definition.Models[0].Id;
        var from = AtAof3(q, casterModel, cast.Frame.Seq);
        foreach (var pick in cast.Targets)
        {
            var models = q.Final.Models.ContainsKey(pick) ? [pick] : q.Final.Units[pick].Definition.Models.Select(m => m.Id).ToList();
            var unit = q.Final.Models.ContainsKey(pick) ? q.UnitOf(pick) : pick;
            if ((q.Final.Units[unit].ParticipantId == q.Final.Units[cast.Unit].ParticipantId) != friendly)
                return $"{q.UnitName(unit)} is not {(friendly ? "a friendly" : "an enemy")} unit";
            var near = models.Select(m => AtAof3(q, m, cast.Frame.Seq)).OfType<Point2>().Select(p => from is { } f ? p.DistanceTo(f) : double.MaxValue).DefaultIfEmpty(double.MaxValue).Min();
            if (near - 1.3 > range) return $"{q.UnitName(unit)} picked {near:0.0}\" centre to centre from the caster, over {range}\"";
        }
        return null;
    }

    /// <summary>
    /// A grant spell: every resolved cast's picks are within its text (PickedAof3), and each picked unit takes one grant of the spell from the cast's effects
    /// steps unless it already holds one (AoF p.13: "Effects from multiple instances of the same special rule or spell don’t stack"); none goes elsewhere.
    /// </summary>
    static string? GrantedAof3(LogQueries q, string spell, bool friendly, int most, double range) => LogQueries.Each(
        SpellGames.Casts(q, spell).Where(c => c.Passed), $"{spell} cast", c =>
        {
            if (PickedAof3(q, c, friendly, most, range) is { } bad) return bad;
            var granted = c.Grants.Where(g => g.Grant.EntryName == spell).ToList();
            if (granted.Any(g => !c.Targets.Contains(g.UnitId))) return "a grant on a unit the cast did not pick";
            return c.Targets.Select(t => (Held: Held(q, t, spell, c.Frame.Seq), Written: granted.Count(g => g.UnitId == t)))
                .Where(x => x.Written != (x.Held ? 0 : 1)).Select(x => $"{x.Written} grants on a unit that {(x.Held ? "already held" : "did not hold")} it").FirstOrDefault();
        });

    /// <summary>
    /// A hits spell: every resolved cast's picks are within its text (enemy units), each picked unit has its own spell-hits frame and no other unit
    /// has one, and every target's hits (HitCasesAof) pass the given check; at least one target. Need, when given, names what the targets as a whole must show.
    /// </summary>
    static string? HitsAof3(LogQueries q, string spell, int most, double range, Func<LogQueries, HitCaseAof, string?> each,
        Func<IReadOnlyList<HitCaseAof>, string?>? need = null)
    {
        var all = HitCasesAof(q, spell);
        var casts = SpellGames.Casts(q, spell).Where(c => c.Passed).Select(c => (Cast: c, Hits: all.Where(h => h.Cast.Frame == c.Frame).ToList())).ToList();
        var failure = LogQueries.Each(casts, $"{spell} cast", c =>
            PickedAof3(q, c.Cast, friendly: false, most, range)
            ?? (c.Hits.Select(h => h.Target).Order().SequenceEqual(c.Cast.Targets.Select(t => q.Final.Models.ContainsKey(t) ? q.UnitOf(t) : t).Order()) ? null
                : $"hits on [{string.Join(", ", c.Hits.Select(h => q.UnitName(h.Target)))}] for picks [{string.Join(", ", c.Cast.Targets.Select(q.UnitName))}]")
            ?? LogQueries.Each(c.Hits, $"{spell} target", h => each(q, h)));
        return failure ?? need?.Invoke(all);
    }

    /// <summary>"takes N hits [with AP(X)]": judged by the shared core (JudgeHitsAof) with no rule: no die rolled, N hits at no multiplier, N blocks at AP(X), one wound per failed block.</summary>
    static Func<LogQueries, HitCaseAof, string?> PlainHitsAof3(int hits, int ap, params WeaponRuleAof[] rules) => (q, h) => JudgeHitsAof(q, h, hits, ap, false, rules);

    /// <summary>PlainHitsAof3 with each block's AP given by the target and block (a rule whose AP(+X) acts on a condition: Purge, Destructive).</summary>
    static Func<LogQueries, HitCaseAof, string?> PlainHitsAof3(int hits, Func<LogQueries, HitCaseAof, LoggedRoll, int> ap) =>
        PlainHitsAof3(hits, 0, new WeaponRuleAof("AP", "") { ExtraAp = ap });

    /// <summary>
    /// Hits whose rule re-rolls some unmodified Defense results: the hits as PlainHitsAof3 (no AP), and each block re-rolls exactly the dice that, as first
    /// rolled, are the ones the rule names (Lacerate: a 6; Fragment: a successful 4-6), once each (JudgeHitsAof, RerolledAof).
    /// </summary>
    static Func<LogQueries, HitCaseAof, string?> RerollsAof3(int hits, Func<Die, bool> named) => PlainHitsAof3(hits, 0, new WeaponRuleAof("re-roll", "") { Rerolls = (_, _, d) => named(d) });

    /// <summary>Every resolved cast's picks within its text (PickedAof3).</summary>
    static string? PicksAof3(LogQueries q, string spell, bool friendly, int most, double range) =>
        LogQueries.Each(SpellGames.Casts(q, spell).Where(c => c.Passed), $"{spell} cast", c => PickedAof3(q, c, friendly, most, range));

    /// <summary>
    /// "Pick one enemy model ..., which takes N hits with AP(X). This effect is resolved as if the target was a unit of [1]": the hits as PlainHitsAof3
    /// on the picked model's unit, every wound on the picked model and none carried (JudgeHitsAof's model grain).
    /// </summary>
    static string? ModelHitsAof3(LogQueries q, string spell, double range, int hits, int ap) => HitsAof3(q, spell, 1, range,
        (q, h) => h.Model is null ? "the cast picked no model" : PlainHitsAof3(hits, ap)(q, h));

    /// <summary>"takes N hits with Blast(3)": no die rolled, N hits multiplied by 3 or the target's living models when fewer, as many blocks, no AP; at least one target took the whole 3.</summary>
    static string? BlastAof3(LogQueries q, string spell, double range, int hits, int x) => HitsAof3(q, spell, 1, range, PlainHitsAof3(hits, 0, BlastAof with { Blast = x, Need = [] }),
        all => all.Any(h => h.Hit.Value("hit_multiplier") == x) ? null : $"no target took the hits x{x}");

    /// <summary>
    /// "takes N hits with [AP(A) and] a rule giving AP(+B) to hits of an unmodified 6 to hit. Roll as many dice as hits": N dice, none failing, no extra
    /// hits, the score step's granted_AP_B the 6s as they stand, N blocks, as many at AP(A+B) as there are 6s and the rest at AP(A), one wound per failed
    /// block; at least one 6. The per-die AP is this rule's own; the wounds are counted as JudgeHitsAof counts them (WoundsTotalAof, FailedAof).
    /// </summary>
    static string? SixesApAof3(LogQueries q, string spell, double range, int hits, int ap, int plus) => HitsAof3(q, spell, 1, range, (q, h) =>
    {
        if (h.Hit.Rolls("hit").SingleOrDefault() is not { } roll || roll.Dice.Count != hits) return $"did not roll {hits} dice for {hits} hits";
        if (roll.Dice.Any(d => !d.Success)) return $"a spell hit die failed: {LogQueries.Show(roll)}";
        var sixes = roll.Raw(6);
        if (h.Score.Value("extra_hits") != 0) return $"{h.Score.Value("extra_hits")} extra hits";
        if (h.Score.Value($"granted_AP_{plus}") != sixes) return $"granted_AP_{plus} {h.Score.Value($"granted_AP_{plus}")} for {sixes} sixes in {LogQueries.Show(roll)}";
        var dice = h.Blocks.Sum(r => r.Dice.Count);
        if (dice != hits) return $"{dice} blocks rolled for {hits} hits";
        var boosted = h.Blocks.Where(r => ApOfAof3(r) == -(ap + plus)).Sum(r => r.Dice.Count);
        var plain = h.Blocks.Where(r => ApOfAof3(r) == -ap).Sum(r => r.Dice.Count);
        if (boosted != sixes || plain != hits - sixes)
            return $"{boosted} blocks at AP({ap + plus}) and {plain} at AP({ap}) for {sixes} sixes: {string.Join("; ", h.Blocks.Select(LogQueries.Show))}";
        if (h.Blocks.Select(r => RerolledAof(r, _ => false)).FirstOrDefault(f => f is not null) is { } rerolled) return rerolled;
        return WoundsTotalAof(q, h) == FailedAof(h) ? null : $"{WoundsTotalAof(q, h)} wounds from {FailedAof(h)} failed blocks";
    }, all => all.Any(h => h.Score.Value($"granted_AP_{plus}") > 0) ? null : $"no {spell} die rolled a 6");

    /// <summary>
    /// Brutal Massacre (3 hits, AP(1) and Purge): every block at AP(1), or AP(3) when the target was Shaken or Fatigued as it blocked (PurgeAof); at least
    /// one target of each (Terrifying Fury's failed test leaves target unit 1 both before Brutal Massacre's first cast).
    /// </summary>
    static string? BrutalMassacreAof3(LogQueries q) => HitsAof3(q, "Brutal Massacre", 1, 6, PlainHitsAof3(3, 1, PurgeAof),
        all => all.Any(h => ShakenOrFatiguedAof(q, h)) && all.Any(h => !ShakenOrFatiguedAof(q, h)) ? null
            : $"{all.Count(h => ShakenOrFatiguedAof(q, h))} of {all.Count} targets Shaken or Fatigued; both must occur");

    /// <summary>
    /// Neurotoxin Gas (6 hits, Shred): the hits as PlainHitsAof3, and the wounds to deal are the failed blocks plus one per failed unmodified 1, the dice as
    /// they stand (ShredAof); at least one 1 (its caster's first block die is set to 1).
    /// </summary>
    static string? NeurotoxinGasAof3(LogQueries q) => HitsAof3(q, "Neurotoxin Gas", 1, 18, PlainHitsAof3(6, 0, ShredAof),
        all => all.Any(h => h.Blocks.Any(r => r.Raw(1) > 0)) ? null : "no Neurotoxin Gas block rolled a 1");

    /// <summary>
    /// Spectral Light (1 hit, AP(2) and Deadly(3)): the hit as PlainHitsAof3 with Deadly(3) (DeadlyAof: each wound ×3 on one model, none carried), and a
    /// failed block's wound lands on one model, which takes 3 wounds or is killed; at least one failed block (its caster's first block die is set to 1).
    /// </summary>
    static string? SpectralLightAof3(LogQueries q) => HitsAof3(q, "Spectral Light", 1, 6, (q, h) =>
    {
        if (PlainHitsAof3(1, 2, DeadlyAof(kills: false))(q, h) is { } plain) return plain;
        if (FailedAof(h) == 0) return null;
        var assign = AssignsAof(q, h).ToList();
        if (assign.Count != 1 || assign[0].Value("wound_multiplier") != 3) return $"the failed block's wound assigned x{assign.FirstOrDefault()?.Value("wound_multiplier")} in {assign.Count} steps, not x3 once";
        var took = assign[0].Step.Values!.Where(kv => kv.Key.StartsWith("took_", StringComparison.Ordinal)).ToList();
        var killed = assign[0].Step.Values!.Keys.Any(k => k.StartsWith("killed_", StringComparison.Ordinal));
        return took.Count == 1 && (took[0].Value == 3 || killed) ? null : $"wounds taken [{string.Join(", ", took.Select(kv => kv.Value))}] (killed {killed}), not 3 on one model";
    }, all => all.Any(h => FailedAof(h) > 0) ? null : "no Spectral Light block failed");

    /// <summary>
    /// Maze Vines (4 hits, Destructive) at single-model Tough(8) targets: the hits as PlainHitsAof3 but the AP, and every block at AP(1) while the target has
    /// more than 4 of its 8 wounds left as it blocks (OverHalf8), at none otherwise; at least one block of each (Maze Vines' fixed first blocks leave target
    /// unit 1 with 4, and its second cast passes).
    /// </summary>
    static string? MazeVinesAof3(LogQueries q) => HitsAof3(q, "Maze Vines", 1, 18, PlainHitsAof3(4, (q, h, b) => OverHalf8(q, h.Hits, b) ? 1 : 0),
        all => all.Any(h => h.Blocks.Any(b => OverHalf8(q, h.Hits, b))) && all.Any(h => h.Blocks.Any(b => !OverHalf8(q, h.Hits, b))) ? null
            : "no block at a target over half its Tough(8), or none at half or less");

    /// <summary>
    /// Hunting Roar: the picks within its text (enemy, one, 18"), and the target's next Morale Test after the grant (target unit 1's, at half or less
    /// after Destructive Flame's fixed blocks) is rolled with -1 from Hunting Roar, and that test spends the grant ("once (next time the effect would
    /// apply)"), as TechSickness reads a 3.6 modify_roll grant.
    /// </summary>
    static string? HuntingRoarAof3(LogQueries q)
    {
        if (PicksAof3(q, "Hunting Roar", friendly: false, 1, 18) is { } bad) return bad;
        if (FirstGrant(q, "Hunting Roar") is not var (at, grant)) return "Hunting Roar never granted";
        var test = q.FramesOf("morale-test").FirstOrDefault(f => f.Seq > at.Seq && f.Context.ActorUnitId == grant.UnitId);
        if (test is null) return "the target never took a Morale Test after the grant";
        var mods = test.Steps.SelectMany(s => s.Rolls("morale")).SelectMany(r => r.Roll.Modifiers).Where(m => m.Source == "Hunting Roar").ToList();
        if (mods.Count != 1 || mods[0].Amount != -1) return $"the test's Hunting Roar modifiers: [{string.Join(", ", mods.Select(m => m.Amount))}]";
        var end = q.Frames.FirstOrDefault(f => f.Seq > test.Seq && !f.Under(test))?.Seq ?? long.MaxValue;
        return Held(q, grant.UnitId, "Hunting Roar", end) ? "the test that used the grant did not remove it" : null;
    }

    /// <summary>"takes N hits [with AP(X)]" (PlainHitsAof3), and the caster's fixed first block roll is this spell's, its failures dealt as wounds (FixedBlock).</summary>
    static Func<LogQueries, string?> PlainAof3(string spell, int most, double range, int hits, int ap, string caster, int failures) => q =>
        HitsAof3(q, spell, most, range, PlainHitsAof3(hits, ap)) ?? FixedBlock(q, spell, caster, failures);
}
