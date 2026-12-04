using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// The AoF spell tables' shared grant, roll-modifier and move checks and their dice keys (SpellTablesAof1, SpellTablesAof4 and the repeated AoF games),
/// each named by the spell's AoF text.
/// </summary>
public static partial class SuiteCatalog
{
    /// <summary>
    /// A once-grant spell (a granted rule, or a once modify_roll, written as a grant of the spell): each resolved cast picks 1 to `count` units of the
    /// side the text names, writes one grant of the spell (one use) on each target not holding one and none on a target that does, and on no other
    /// unit. When `both`, the game shows a fresh target and one already holding it (a grant its target spends at once, as Teleport's, leaves none held).
    /// </summary>
    static GameCheck GrantsAof(string entry, string text, bool friendly, int count, string kind = "grant_property", bool both = true) =>
        Exact($"{kind} ({entry}: \"{text}\")", [entry], q => GrantsWrittenAof(q, entry, friendly, count, both));

    /// <summary>GrantsAof's reading of the casts and the grants they wrote; null when it holds.</summary>
    static string? GrantsWrittenAof(LogQueries q, string entry, bool friendly, int count, bool both)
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
    /// A once modify_roll on Defense rolls: the casts' targets and grants as GrantsAof reads them (a block spends the grant, so no recast meets one held);
    /// every block step of a unit holding the spell's grant carries the spell's modifier of `amount` on each defense roll, every other carries none,
    /// and the attack that read it spends the grant; at least one block under it.
    /// </summary>
    static GameCheck DefenseRollAof(string entry, string text, int amount, bool friendly, int count) =>
        Exact($"modify_roll ({entry}: \"{text}\")", [entry], q =>
        {
            if (GrantsWrittenAof(q, entry, friendly, count, both: false) is { } cast) return cast;
            var blocks = q.Steps.Where(s => s.Name == "roll-to-block" && s.Rolls("defense").Any() && s.Frame.Context.TargetUnitIds.Count > 0)
                .Select(s => (Step: s, Unit: s.Frame.Context.TargetUnitIds[0], Held: Held(q, s.Frame.Context.TargetUnitIds[0], entry, s.Seq))).ToList();
            if (!blocks.Any(b => b.Held)) return $"no block by a unit holding {entry}";
            return LogQueries.Each(blocks, "block", b =>
            {
                var mods = b.Step.Rolls("defense").Select(r => r.Roll.Modifiers.Where(m => m.Source == entry).Sum(m => m.Amount)).ToList();
                if (mods.Any(m => m != (b.Held ? amount : 0))) return $"{entry} modifiers [{string.Join(",", mods)}] on a unit {(b.Held ? "holding" : "not holding")} it";
                if (!b.Held) return null;
                var attack = b.Step.Frame.Nearest("attack-sequence", "spell-hits", "rule-hits") ?? b.Step.Frame;
                var end = Math.Max(q.StepsUnder(attack).Max(s => s.Seq), q.GroupRelease(attack)?.Seq ?? 0) + 1;   // a weapon group's grant goes when its strike ends
                return Held(q, b.Unit, entry, end) ? $"{entry} still held after the attack that read it" : null;
            });
        });

    /// <summary>
    /// A once modify_roll on a target's Morale Test rolls: every morale roll of a unit holding the spell's grant carries the spell's modifier of `amount`, every
    /// other carries none, and the test that read it spends the grant; at least one roll under it.
    /// </summary>
    static GameCheck MoraleRollAof(string entry, string text, int amount) =>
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
    /// A once grant of an Enhanced move rule to units of the book's army, every model of which holds the base rule: the casts' targets and grants as
    /// GrantsAof reads them (the next Advance spends the grant, so no recast meets one held); each Advance of a book unit allows 6" + 2" while it holds
    /// the grant and 6" + 1" otherwise, and the Advance spends it; at least one Advance of each.
    /// </summary>
    static GameCheck BoostedAdvanceAof(string entry, string text, int count, string rule, string ruleText, string enhanced, string enhancedText) =>
        Exact($"grant_property {enhanced} ({entry}: \"{text}\"; {enhanced}: \"{enhancedText}\"; {rule}: \"{ruleText}\"; AoF p.7: \"Advance - Moves 6” and can shoot after moving.\")", [entry], q =>
        {
            if (GrantsWrittenAof(q, entry, friendly: true, count, both: false) is { } cast) return cast;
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
    /// that does not 12" (AoF p.7: "Rush - Moves 12” but can’t shoot."), and the move spends the grant; at least one Rush or Charge under it and one
    /// Rush without.
    /// </summary>
    static GameCheck DifficultAof(string entry, string text) =>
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
    static GameCheck MovedOnFailAof(string entry, string text, double inches) =>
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
    static DiceFix PassAof(string army, int k, int ordinal) => new("casting", ordinal, [6], new RollKey(Actor: SpellGames.UnitName(army, k)));

    /// <summary>Unit k's ordinal-th block roll (its resolved casts' targets' blocks, counted from zero) set to the faces, one per die.</summary>
    static DiceFix BlocksAof(string army, int k, int ordinal, params int[] faces) => new("defense", ordinal, faces, new RollKey(Actor: SpellGames.UnitName(army, k)));

    /// <summary>Unit k's first hit roll (a rolled spell's dice), its first dice set to the faces.</summary>
    static DiceFix HitDiceAof(string army, int k, params int[] faces) => new("hit", 0, faces, new RollKey(Actor: SpellGames.UnitName(army, k)));

    /// <summary>Target unit j's ordinal-th Morale Test die set to the face.</summary>
    static DiceFix MoraleAof(int j, int face, int ordinal = 0) => new("morale", ordinal, [face], new RollKey(Actor: SpellGames.UnitName(SpellGames.TargetArmy, j)));
}
