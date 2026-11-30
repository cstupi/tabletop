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
    /// <summary>One target's hits of a resolved cast: the cast, its spell-hits frame, the hit and score-hits steps, and the block rolls under it.</summary>
    sealed record SpellHitAof3(SpellCast Cast, LoggedFrame Frame, LoggedStep Hit, LoggedStep Score, IReadOnlyList<LoggedRoll> Blocks)
    {
        public Guid Target => Frame.Context.TargetUnitIds[0];
        public int BlockDice => Blocks.Sum(r => r.Dice.Count);
    }

    /// <summary>Every resolved cast of the spell with the spell-hits frames under it, one per target.</summary>
    static IReadOnlyList<(SpellCast Cast, IReadOnlyList<SpellHitAof3> Hits)> HitCastsAof3(LogQueries q, string spell) =>
        [.. SpellGames.Casts(q, spell).Where(c => c.Passed).Select(c => (c, (IReadOnlyList<SpellHitAof3>)[.. q.Children(c.Frame).Where(f => f.Sequence == "spell-hits").Select(h =>
            new SpellHitAof3(c, h, h.Steps.Single(s => s.Name == "hit"), h.Steps.Single(s => s.Name == "score-hits"),
                [.. q.Children(h).Where(r => r.Sequence == "resolve-hits").SelectMany(r => r.Steps).Where(s => s.Name == "roll-to-block").SelectMany(s => s.Rolls("defense"))]))]))];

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
            return c.Targets.Select(t => (Held: HeldAof3(q, t, spell, c.Frame.Seq), Written: granted.Count(g => g.UnitId == t)))
                .Where(x => x.Written != (x.Held ? 0 : 1)).Select(x => $"{x.Written} grants on a unit that {(x.Held ? "already held" : "did not hold")} it").FirstOrDefault();
        });

    /// <summary>
    /// Whether a unit holds a grant of that spell before a seq: added and not yet removed by any event (a step's, a round's or a turn's changes: Flying's
    /// grant is spent as the unit's turn ends).
    /// </summary>
    static bool HeldAof3(LogQueries q, Guid unit, string spell, long before)
    {
        var live = new HashSet<Guid>();
        foreach (var e in q.Events.TakeWhile(e => e.Seq < before))
            foreach (var change in LogQueries.ChangesOf(e.Payload))
                if (change is GrantAdded a && a.UnitId == unit && a.Grant.EntryName == spell) live.Add(a.Grant.Id);
                else if (change is GrantRemoved r && r.UnitId == unit) live.Remove(r.GrantId);
        return live.Count > 0;
    }

    /// <summary>
    /// A hits spell: every resolved cast's picks are within its text (enemy units), each picked unit has its own spell-hits frame and no other unit
    /// has one, and every target's hits pass the given check; at least one target. Need, when given, names what the targets as a whole must show.
    /// </summary>
    static string? HitsAof3(LogQueries q, string spell, int most, double range, Func<LogQueries, SpellHitAof3, string?> each,
        Func<IReadOnlyList<SpellHitAof3>, string?>? need = null)
    {
        var casts = HitCastsAof3(q, spell);
        var failure = LogQueries.Each(casts, $"{spell} cast", c =>
            PickedAof3(q, c.Cast, friendly: false, most, range)
            ?? (c.Hits.Select(h => h.Target).Order().SequenceEqual(c.Cast.Targets.Select(t => q.Final.Models.ContainsKey(t) ? q.UnitOf(t) : t).Order()) ? null
                : $"hits on [{string.Join(", ", c.Hits.Select(h => q.UnitName(h.Target)))}] for picks [{string.Join(", ", c.Cast.Targets.Select(q.UnitName))}]")
            ?? LogQueries.Each(c.Hits, $"{spell} target", h => each(q, h)));
        return failure ?? need?.Invoke([.. casts.SelectMany(c => c.Hits)]);
    }

    /// <summary>"takes N hits [with AP(X)]": no die rolled for them, N hits at no multiplier, N blocks, every block at AP(X) (none when X is 0).</summary>
    static Func<LogQueries, SpellHitAof3, string?> PlainHitsAof3(int hits, int ap) => PlainHitsAof3(hits, (_, _, _) => ap);

    /// <summary>PlainHitsAof3 with each block's AP given by the target and block (a rule whose AP(+X) acts on a condition: Purge, Destructive).</summary>
    static Func<LogQueries, SpellHitAof3, string?> PlainHitsAof3(int hits, Func<LogQueries, SpellHitAof3, LoggedRoll, int> ap) => (q, h) =>
        h.Hit.AllRolls.Count > 0 ? $"the hits rolled {h.Hit.AllRolls.Count} rolls; the text rolls none"
        : h.Hit.Value("hits") != hits || h.Hit.Value("hit_multiplier") != 1 ? $"hits {h.Hit.Value("hits")} x{h.Hit.Value("hit_multiplier")}, not {hits}"
        : h.BlockDice != hits ? $"{h.BlockDice} blocks rolled for {hits} hits"
        : h.Blocks.FirstOrDefault(r => ApOfAof3(r) != -ap(q, h, r)) is { } off ? $"a block not at AP({ap(q, h, off)}): {LogQueries.Show(off)}" : null;

    /// <summary>
    /// Hits whose rule re-rolls some unmodified Defense results: the hits as PlainHitsAof3 (no AP), and each block re-rolls exactly the dice that, as first
    /// rolled, are the ones the rule names (Lacerate: a 6; Fragment: a successful 4-6), once each.
    /// </summary>
    static Func<LogQueries, SpellHitAof3, string?> RerollsAof3(int hits, Func<Die, bool> named) => (q, h) => PlainHitsAof3(hits, 0)(q, h) ?? h.Blocks.Select(b =>
    {
        var replaced = b.Rerolls.SelectMany(r => r.Replaced).ToList();
        var asRolled = b.Dice.Select((d, i) => replaced.FirstOrDefault(r => r.Index == i)?.Old ?? d).ToList();
        var expected = asRolled.Select((d, i) => (d, i)).Where(x => named(x.d)).Select(x => x.i).ToList();
        var rerolled = replaced.Select(r => r.Index).Order().ToList();
        return expected.SequenceEqual(rerolled) ? null
            : $"re-rolled [{string.Join(",", rerolled)}] of [{string.Join(" ", asRolled.Select(d => d.Raw))}] as rolled ({string.Join(" ", asRolled.Select(d => d.Success ? "pass" : "fail"))}), not the ones the rule names";
    }).FirstOrDefault(f => f is not null);

    /// <summary>Every resolved cast's picks within its text (PickedAof3).</summary>
    static string? PicksAof3(LogQueries q, string spell, bool friendly, int most, double range) =>
        LogQueries.Each(SpellGames.Casts(q, spell).Where(c => c.Passed), $"{spell} cast", c => PickedAof3(q, c, friendly, most, range));

    /// <summary>Some block of the hits re-rolled a die.</summary>
    static string? ARerollAof3(IReadOnlyList<SpellHitAof3> hits) => hits.Any(h => h.Blocks.Any(b => b.Rerolls.Count > 0)) ? null : "no block re-rolled a die";

    /// <summary>
    /// "Pick one enemy model ..., which takes N hits with AP(X). This effect is resolved as if the target was a unit of [1]": the hits as PlainHitsAof3
    /// on the picked model's unit, and every wound of them set on the picked model.
    /// </summary>
    static string? ModelHitsAof3(LogQueries q, string spell, double range, int hits, int ap) => HitsAof3(q, spell, 1, range, (q, h) =>
        PlainHitsAof3(hits, ap)(q, h)
        ?? (q.StepsUnder(h.Frame).SelectMany(s => s.Step.Changes).OfType<WoundsSet>().FirstOrDefault(w => w.ModelId != h.Cast.Targets[0]) is { } stray
            ? $"a wound set on {q.ModelName(stray.ModelId)}, not the picked {q.ModelName(h.Cast.Targets[0])}" : null));

    /// <summary>
    /// "takes N hits with Blast(X)": no die rolled, N hits multiplied by X or the target's living models when fewer, as many blocks, no AP; at least one
    /// target took the whole X.
    /// </summary>
    static string? BlastAof3(LogQueries q, string spell, double range, int hits, int x) => HitsAof3(q, spell, 1, range, (q, h) =>
    {
        var living = q.Living(h.Target, h.Hit.Seq);
        var multiplier = Math.Min(x, living);
        return h.Hit.AllRolls.Count > 0 ? "the hits rolled dice; the text rolls none"
            : h.Hit.Value("hits") != hits || h.Hit.Value("hit_multiplier") != multiplier ? $"hits {h.Hit.Value("hits")} x{h.Hit.Value("hit_multiplier")} at {living} living models, not {hits} x{multiplier}"
            : h.BlockDice != hits * multiplier ? $"{h.BlockDice} blocks for {hits} x{multiplier} hits"
            : h.Blocks.Any(r => ApOfAof3(r) != 0) ? "a block with AP" : null;
    }, all => all.Any(h => h.Hit.Value("hit_multiplier") == x) ? null : $"no target took the hits x{x}");

    /// <summary>
    /// "takes N hits with [AP(A) and] a rule giving AP(+B) to hits of an unmodified 6 to hit. Roll as many dice as hits": N dice, none failing, no extra
    /// hits, the score step's granted_AP_B the 6s as they stand, N blocks, as many at AP(A+B) as there are 6s and the rest at AP(A); at least one 6.
    /// </summary>
    static string? SixesApAof3(LogQueries q, string spell, double range, int hits, int ap, int plus) => HitsAof3(q, spell, 1, range, (q, h) =>
    {
        if (h.Hit.Rolls("hit").SingleOrDefault() is not { } roll || roll.Dice.Count != hits) return $"did not roll {hits} dice for {hits} hits";
        if (roll.Dice.Any(d => !d.Success)) return $"a spell hit die failed: {LogQueries.Show(roll)}";
        var sixes = roll.Raw(6);
        if (h.Score.Value("extra_hits") != 0) return $"{h.Score.Value("extra_hits")} extra hits";
        if (h.Score.Value($"granted_AP_{plus}") != sixes) return $"granted_AP_{plus} {h.Score.Value($"granted_AP_{plus}")} for {sixes} sixes in {LogQueries.Show(roll)}";
        if (h.BlockDice != hits) return $"{h.BlockDice} blocks rolled for {hits} hits";
        var boosted = h.Blocks.Where(r => ApOfAof3(r) == -(ap + plus)).Sum(r => r.Dice.Count);
        var plain = h.Blocks.Where(r => ApOfAof3(r) == -ap).Sum(r => r.Dice.Count);
        return boosted == sixes && plain == hits - sixes ? null
            : $"{boosted} blocks at AP({ap + plus}) and {plain} at AP({ap}) for {sixes} sixes: {string.Join("; ", h.Blocks.Select(LogQueries.Show))}";
    }, all => all.Any(h => h.Score.Value($"granted_AP_{plus}") > 0) ? null : $"no {spell} die rolled a 6");

    /// <summary>
    /// Brutal Massacre (3 hits, AP(1) and Purge): every block at AP(1), or AP(3) when the target was Shaken or Fatigued as it blocked; at least one block
    /// of each (Terrifying Fury's failed test leaves target unit 1 both before Brutal Massacre's first cast).
    /// </summary>
    static string? BrutalMassacreAof3(LogQueries q)
    {
        bool Purged(SpellHitAof3 h) => q.HasCondition(h.Target, "shaken", h.Hit.Seq) || q.HasCondition(h.Target, "fatigued", h.Hit.Seq);
        return HitsAof3(q, "Brutal Massacre", 1, 6, PlainHitsAof3(3, (_, h, _) => Purged(h) ? 3 : 1),
            all => all.Any(Purged) && all.Any(h => !Purged(h)) ? null : $"{all.Count(Purged)} of {all.Count} targets Shaken or Fatigued; both must occur");
    }

    /// <summary>
    /// Neurotoxin Gas (6 hits, Shred): the hits as PlainHitsAof3, and the wounds to deal are the failed blocks plus one per unmodified 1, the dice as they
    /// stand (deal-wounds' wounds_total); at least one 1 (its caster's first block die is set to 1).
    /// </summary>
    static string? NeurotoxinGasAof3(LogQueries q) => HitsAof3(q, "Neurotoxin Gas", 1, 18, (q, h) =>
    {
        if (PlainHitsAof3(6, 0)(q, h) is { } plain) return plain;
        var failed = h.Blocks.Sum(r => r.Dice.Count(d => !d.Success));
        var ones = h.Blocks.Sum(r => r.Raw(1));
        var total = q.Descendants(h.Frame).Where(f => f.Sequence == "deal-wounds").SelectMany(f => f.Steps).FirstOrDefault(s => s.Name == "assign")?.Value("wounds_total") ?? 0;
        return total == failed + ones ? null : $"{total} wounds to deal for {failed} failed blocks and {ones} 1s";
    }, all => all.Any(h => h.Blocks.Any(r => r.Raw(1) > 0)) ? null : "no Neurotoxin Gas block rolled a 1");

    /// <summary>
    /// Spectral Light (1 hit, AP(2) and Deadly(3)): the hit as PlainHitsAof3, and a failed block's wound is multiplied by 3 (assign's wound_multiplier)
    /// onto one model, which takes 3 wounds or is killed; at least one failed block (its caster's first block die is set to 1).
    /// </summary>
    static string? SpectralLightAof3(LogQueries q) => HitsAof3(q, "Spectral Light", 1, 6, (q, h) =>
    {
        if (PlainHitsAof3(1, 2)(q, h) is { } plain) return plain;
        if (h.Blocks.Sum(r => r.Dice.Count(d => !d.Success)) == 0) return null;
        var assign = q.Descendants(h.Frame).Where(f => f.Sequence == "deal-wounds").SelectMany(f => f.Steps).Where(s => s.Name == "assign").ToList();
        if (assign.Count != 1 || assign[0].Value("wound_multiplier") != 3) return $"the failed block's wound assigned x{assign.FirstOrDefault()?.Value("wound_multiplier")} in {assign.Count} steps, not x3 once";
        var took = assign[0].Step.Values!.Where(kv => kv.Key.StartsWith("took_", StringComparison.Ordinal)).ToList();
        var killed = assign[0].Step.Values!.Keys.Any(k => k.StartsWith("killed_", StringComparison.Ordinal));
        return took.Count == 1 && (took[0].Value == 3 || killed) ? null : $"wounds taken [{string.Join(", ", took.Select(kv => kv.Value))}] (killed {killed}), not 3 on one model";
    }, all => all.Any(h => h.Blocks.Any(r => r.Dice.Any(d => !d.Success))) ? null : "no Spectral Light block failed");

    /// <summary>
    /// Maze Vines (4 hits, Destructive) at single-model Tough(8) targets: the hits as PlainHitsAof3 but the AP, and every block at AP(1) while the target has
    /// more than 4 of its 8 wounds left as it blocks (OverHalf8), at none otherwise; at least one block of each (Maze Vines' fixed first blocks leave target
    /// unit 1 with 4, and its second cast passes).
    /// </summary>
    static string? MazeVinesAof3(LogQueries q) => HitsAof3(q, "Maze Vines", 1, 18, PlainHitsAof3(4, (q, h, b) => OverHalf8(q, h.Frame, b) ? 1 : 0),
        all => all.Any(h => h.Blocks.Any(b => OverHalf8(q, h.Frame, b))) && all.Any(h => h.Blocks.Any(b => !OverHalf8(q, h.Frame, b))) ? null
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
        return HeldAof3(q, grant.UnitId, "Hunting Roar", end) ? "the test that used the grant did not remove it" : null;
    }

    /// <summary>"takes N hits [with AP(X)]" (PlainHitsAof3), and the caster's fixed first block roll is this spell's, its failures dealt as wounds (FixedBlockAof3).</summary>
    static Func<LogQueries, string?> PlainAof3(string spell, int most, double range, int hits, int ap, string caster, int failures) => q =>
        HitsAof3(q, spell, most, range, PlainHitsAof3(hits, ap)) ?? FixedBlockAof3(q, spell, caster, failures);

    /// <summary>
    /// The caster's first block roll, set by the game's dice: a block of this spell's hits, with that many failures as it stands, and its spell-hits frame
    /// deals that many wounds (AoF p.8: "all failed rolls cause one wound each to the target"), as FixedHits reads a 3.6 spell's first block roll.
    /// </summary>
    static string? FixedBlockAof3(LogQueries q, string spell, string caster, int failures)
    {
        var first = q.Rolls("defense").FirstOrDefault(r => r.Frame.Context.ActorUnitId is { } a && q.UnitName(a) == caster);
        if (first is null || !first.Edited) return $"{caster}'s fixed block roll never happened";
        var casts = SpellGames.Casts(q, spell).Select(c => c.Frame).ToHashSet();
        if (first.Frame.Nearest("spell-hits") is not { } hits || hits.Parent is null || !casts.Contains(hits.Parent)) return $"{caster}'s first block roll is not {spell}'s";
        if (first.Dice.Count(d => !d.Success) != failures) return $"the fixed blocks {LogQueries.Show(first)} are not {failures} failures";
        return Dealt(q, hits) == failures ? null : $"the fixed blocks dealt {Dealt(q, hits)} wounds, not {failures}";
    }

    /// <summary>
    /// Combat Possession on another unit of the caster's army: the picks within the text (friendly, up to two, 12"), and that unit's next action move,
    /// the scripted Advance, allows 6 + 2 = 8".
    /// </summary>
    static string? CombatPossessionAof3(LogQueries q)
    {
        const string spell = "Combat Possession";
        if (LogQueries.Each(SpellGames.Casts(q, spell).Where(c => c.Passed), $"{spell} cast", c => PickedAof3(q, c, friendly: true, 2, 12)) is { } bad) return bad;
        var casters = SpellGames.Casts(q, spell).Select(c => c.Unit).ToHashSet();
        if (FirstGrant(q, spell, g => !casters.Contains(g.UnitId)) is not var (at, grant)) return $"{spell} never granted to a unit other than its caster's";
        var ask = q.Asks.FirstOrDefault(a => a.Seq > at.Seq && a.Ask.Question == "move" && a.Ask.Legal is MoveRegion r
            && r.ModelIds.All(m => q.UnitOf(m) == grant.UnitId) && a.Frame?.Sequence is "advance" or "rush" or "charge");
        if (ask is null) return "the unit never moved by an action after the grant";
        if (ask.Frame!.Sequence != "advance") return $"the unit's next move was a {ask.Frame.Sequence}, not the scripted Advance";
        var allowance = ((MoveRegion)ask.Ask.Legal).Allowance;
        return Math.Abs(allowance - 8) < 0.001 ? null : $"Advance allowance {allowance}\", expected 8\"";
    }
}
