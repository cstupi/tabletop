using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    /// <summary>The exact checks of batch G's games (SuiteCatalog.ArmyAofG.cs), each reading the effective log against the rule's literal.</summary>
    private static partial class ArmyGames
    {
        /// <summary>Traversal: every move step of the unit's Advance moved its model on a straight path that crosses the other unit's perimeter (the
        /// segment between two of its models' centres), and the server took it.</summary>
        static GameCheck ThroughUnit(string unit, string enemy) =>
            Exact("Traversal", $"{TraversalText} (an Advance straight through {enemy}'s row)", (run, _) =>
            {
                var log = LogQueries.Of(run);
                var (mover, other) = (log.UnitNamed(unit), log.UnitNamed(enemy));
                var verdicts = new List<string?>();
                foreach (var s in log.StepsOf("advance", "move").Where(s => s.Frame.Context.ActorUnitId == mover))
                    foreach (var mv in s.Step.Changes.OfType<ModelsMoved>().SelectMany(m => m.Moves))
                    {
                        var before = log.LocationsBefore(s.Seq);
                        if (before[mv.ModelId] is not OnTable from || mv.To is not OnTable to) continue;
                        var row = before.Where(kv => log.UnitOf(kv.Key) == other && kv.Value is OnTable).Select(kv => ((OnTable)kv.Value).Placement.Position.Horizontal).ToList();
                        var (a, b) = (from.Placement.Position.Horizontal, to.Placement.Position.Horizontal);
                        var crossed = row.SelectMany((p, i) => row.Skip(i + 1).Select(q => (p, q))).Any(pq => Crosses(a, b, pq.p, pq.q));
                        verdicts.Add(crossed ? null : $"the path ({a.X:0.##}, {a.Y:0.##}) to ({b.X:0.##}, {b.Y:0.##}) crossed no part of {enemy}");
                    }
                return verdicts;
            });

        /// <summary>Whether segments ab and cd cross (strictly).</summary>
        static bool Crosses(Point2 a, Point2 b, Point2 c, Point2 d)
        {
            static double Side(Point2 p, Point2 q, Point2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
            return Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0;
        }

        /// <summary>
        /// Ethereal: in each Advance of the unit, a taken placement is offered within 6" (its move Ask's allowance), moves the model no farther, and leaves
        /// the Advance 0": no move Ask after it allows more and the Advance moves the model no more. An Advance whose placement was passed goes on with
        /// 6" after the stop. Both occur.
        /// </summary>
        static GameCheck EtherealPlaced(string unit) =>
            Exact("Ethereal", $"{EtherealText} (placed within 6\", then an Advance of 0\"; passed, an Advance of 6\")", (run, _) =>
            {
                var log = LogQueries.Of(run);
                var id = log.UnitNamed(unit);
                var verdicts = new List<string?>();
                var (placedSeen, passedSeen) = (false, false);
                foreach (var f in log.FramesOf("advance").Where(f => f.Context.ActorUnitId == id))
                {
                    var moves = log.Asks.Where(a => a.Frame == f && a.Ask.Question == "move").ToList();
                    if (log.Descendants(f).FirstOrDefault(c => c.Sequence == "reposition" && c.Context.Action == "Ethereal") is { } placement)
                    {
                        placedSeen = true;
                        var offer = log.Asks.FirstOrDefault(a => a.Frame == placement && a.Ask.Question == "move");
                        verdicts.Add(offer?.Ask.Legal is MoveRegion { Allowance: 6 } ? null : $"the placement allowed {(offer?.Ask.Legal as MoveRegion)?.Allowance}\"");
                        foreach (var s in log.StepsUnder(placement))
                            foreach (var mv in s.Step.Changes.OfType<ModelsMoved>().SelectMany(m => m.Moves))
                                if (log.LocationsBefore(s.Seq)[mv.ModelId] is OnTable from && mv.To is OnTable to)
                                {
                                    var gap = Distance2(from.Placement.Position.Horizontal, to.Placement.Position.Horizontal);
                                    verdicts.Add(gap <= 6 + 1e-6 ? null : $"placed {gap:0.00}\" from its position");
                                }
                        verdicts.AddRange(moves.Where(a => a.Seq > placement.Seq).Select(a =>
                            a.Ask.Legal is MoveRegion { Allowance: 0 } ? null : $"after the placement the Advance allowed {(a.Ask.Legal as MoveRegion)?.Allowance}\""));
                        var later = log.Steps.Where(s => s.Frame == f && s.Name == "move" && s.Seq > placement.Seq)
                            .SelectMany(s => s.Step.Changes.OfType<ModelsMoved>()).SelectMany(m => m.Moves).Count();
                        verdicts.Add(later == 0 ? null : $"the Advance moved {later} models after the placement");
                    }
                    else
                    {
                        passedSeen = true;
                        verdicts.Add(moves is [_, var resumed, ..] && resumed.Ask.Legal is MoveRegion { Allowance: 6 } ? null
                            : $"passed, the Advance went on with {(moves.Skip(1).FirstOrDefault()?.Ask.Legal as MoveRegion)?.Allowance}\" ({moves.Count} move Asks)");
                    }
                }
                if (!placedSeen) verdicts.Add("no Advance took the placement");
                if (!passedSeen) verdicts.Add("no Advance passed the placement");
                return verdicts;
            });

        static double Distance2(Point2 a, Point2 b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        /// <summary>Grounded Speed: each Advance's first move Ask allows 8" (6" plus 2") to the unit activated beside the wood and 6" to the one in the open.</summary>
        static GameCheck AdvanceAllowance(string wooded, string open) =>
            Exact("Grounded Speed", $"{GroundedSpeedText} (Advance 8\" beside a wood, 6\" in the open)", (run, _) =>
            {
                var log = LogQueries.Of(run);
                var verdicts = new List<string?>();
                foreach (var (unit, inches) in new[] { (wooded, 8.0), (open, 6.0) })
                {
                    var id = log.UnitNamed(unit);
                    var firsts = log.FramesOf("advance").Where(f => f.Context.ActorUnitId == id)
                        .Select(f => log.Asks.FirstOrDefault(a => a.Frame == f && a.Ask.Question == "move")).ToList();
                    if (firsts.Count == 0) verdicts.Add($"{unit} never Advanced");
                    verdicts.AddRange(firsts.Select(a => a?.Ask.Legal is MoveRegion m && m.Allowance == inches ? null
                        : $"{unit}'s Advance allowed {(a?.Ask.Legal as MoveRegion)?.Allowance}\", expected {inches}\""));
                }
                return verdicts;
            });

        /// <summary>
        /// A Feat: the unit's team is asked `use_rule` for it once in the game and answers Yes; every attack of that shooting carries the effect (AP(1) on
        /// each block, or +1 on each hit roll from the entry) and every later attack none. Both occur.
        /// </summary>
        static GameCheck FeatOnce(string entry, string quote, Effect effect) =>
            Exact(entry, $"{quote} (Yes once: that attack, not the next)", (run, log) =>
            {
                var verdicts = new List<string?>();
                var asks = log.Asks.Where(a => a.Ask.Question == GfUseRule && a.Ask.Prompt == $"Use {entry}?").ToList();
                verdicts.Add(asks is [{ Yes: true }] ? null : $"use_rule asked {asks.Count} times, Yes {asks.Count(a => a.Yes)}");
                var used = asks.FirstOrDefault(a => a.Yes) is { } yes
                    ? yes.Ancestors.Prepend(yes.Frame).FirstOrDefault(f => f?.Sequence is ShootingSequence or MeleeSequence)?.FrameId : null;
                var (on, off) = (0, 0);
                foreach (var a in Of(run, log, By(entry)).Where(a => effect != Effect.Ap || Blocked(a)))
                {
                    var acts = used is not null && a.Hit?.Nearest(ShootingSequence, MeleeSequence)?.FrameId == used;
                    if (acts) on++; else off++;
                    verdicts.AddRange(Verdicts(a, effect, acts, entry).Select(v => v is null ? null : $"{(acts ? "the used attack" : "a later attack")}: {v}"));
                }
                if (on == 0) verdicts.Add("no attack under the Yes");
                if (off == 0) verdicts.Add("no attack after the use");
                return verdicts;
            });

        /// <summary>An attack that rolled to block: AP is read on its defense rolls (every hit missing leaves none).</summary>
        static bool Blocked(LoggedAttack a) => a.Blocks.Any(s => s.Rolls("defense").Any());

        /// <summary>
        /// Reckless Piercing: the unit rolls once (round one's Yes), threshold 2, the die standing at the fixed face. Won (2): its attacks after the roll
        /// in that round have AP(1), its later ones none. Failed (1): the attacks at it after the roll in that round have AP(1), later ones none.
        /// </summary>
        static GameCheck RecklessAp(string unit, bool won) =>
            Exact("Reckless Piercing", $"{RecklessPiercingText} ({(won ? "fixed 2: AP(+1) on its attacks this round" : "fixed 1: AP(+1) on attacks against it this round")})", (run, log) =>
            {
                var lq = LogQueries.Of(run);
                var id = lq.UnitNamed(unit);
                var verdicts = new List<string?>();
                var rolls = lq.Rolls("Reckless Piercing").Where(r => r.Frame.Context.ActorUnitId == id).ToList();
                if (rolls is not [var roll]) return [$"{rolls.Count} Reckless Piercing rolls, expected 1"];
                var face = won ? 2 : 1;
                verdicts.Add(roll.Dice is [{ Raw: var raw }] && raw == face && roll.Roll.Threshold == 2 ? null
                    : $"rolled {Faces(roll.Dice)} at threshold {roll.Roll.Threshold}, expected [{face}] at 2");
                var (on, off) = (0, 0);
                foreach (var a in Of(run, log, won ? By("Reckless Piercing") : On("Reckless Piercing")).Where(Blocked))
                {
                    var frame = lq.Frame(a.Frame.FrameId)!;
                    var acts = frame.Round == roll.Frame.Round && frame.Seq > roll.Step.Seq;
                    if (acts) on++; else off++;
                    verdicts.AddRange(Verdicts(a, Effect.Ap, acts, "Reckless Piercing").Select(v => v is null ? null : $"round {frame.Round}: {v}"));
                }
                if (on == 0) verdicts.Add("no attack in the round of the roll");
                if (off == 0) verdicts.Add("no attack in a later round");
                return verdicts;
            });

        /// <summary>
        /// Retreating Strike(X): each of the unit's strikes is a `rule-wounds` frame under a melee, after every attack there, rolling X dice per living model
        /// holding it, each 6+ a wound the target takes with no roll to block: the fixed dice's sixes, exactly.
        /// </summary>
        static GameCheck StrikeDice(string unit, int x, int sixes) =>
            Exact("Retreating Strike", $"{RetreatingStrikeText} (X {x}, three holders: {x * 3} dice after the melee; fixed 6, 6, 1, 1, 1, 1: {sixes} wounds unblocked)", (run, _) =>
            {
                var log = LogQueries.Of(run);
                var id = log.UnitNamed(unit);
                return from w in log.FramesOf("rule-wounds").Where(w => w.Context.ActorUnitId == id && Dealt(w.Start) is { Rule: "Retreating Strike" })
                       let roll = w.Steps.SelectMany(s => s.Rolls("Retreating Strike")).FirstOrDefault()
                       let melee = w.Nearest(MeleeSequence)
                       let target = w.Context.TargetUnitIds[0]
                       let end = log.StepsUnder(w).Select(s => s.Seq).DefaultIfEmpty(w.Seq).Max() + 1
                       let six = roll?.Dice.Count(d => d.Raw >= 6) ?? 0
                       select roll is null ? "no roll"
                           : melee is null ? "rolled outside a melee"
                           : log.FramesOf("attack-sequence").Any(a => a.Under(melee) && a.Seq > w.Seq) ? "rolled before an attack of the melee"
                           : roll.Dice.Count != x * log.Living(id, w.Seq) ? $"{roll.Dice.Count} dice for {log.Living(id, w.Seq)} holders"
                           : roll.Roll.Threshold != 6 ? $"threshold {roll.Roll.Threshold}"
                           : log.StepsUnder(w).Any(s => s.Name == "roll-to-block") ? "the wounds were blocked"
                           : six != sixes ? $"the dice stand at {Faces(roll.Dice)}, expected {sixes} sixes"
                           : log.WoundsTaken(target, w.Seq, end) != sixes ? $"{log.WoundsTaken(target, w.Seq, end)} wounds from {Faces(roll.Dice)}, expected {sixes}" : null;
            });

        /// <summary>"Once per round": in a round with two melees of the unit, one strike of its own.</summary>
        static GameCheck StrikeOncePerRound(string unit) =>
            Exact("Retreating Strike", $"{RetreatingStrikeText} (two melees in the round, one strike)", (run, _) =>
            {
                var log = LogQueries.Of(run);
                var id = log.UnitNamed(unit);
                return from g in log.FramesOf(MeleeSequence).Where(m => m.Context.ActorUnitId == id || m.Context.TargetUnitIds.Contains(id)).GroupBy(m => m.Round)
                       where g.Count() >= 2
                       let strikes = log.FramesOf("rule-wounds").Count(w => w.Round == g.Key && w.Context.ActorUnitId == id && Dealt(w.Start) is { Rule: "Retreating Strike" })
                       select strikes == 1 ? null : $"{strikes} strikes in round {g.Key}'s {g.Count()} melees";
            });

        /// <summary>
        /// Bloodthirsty Fighter: each melee attack of the unit's, not generated, whose blocks show raw 1s as they stand offers that many attacks once
        /// (`extra_attacks`), and the Yes generates one attack-sequence of that weapon at the same target with that many attacks; a generated attack
        /// offers none and generates none, whatever its blocks show. Both occur.
        /// </summary>
        static GameCheck ExtraAttacksTaken(string unit) =>
            Exact("Bloodthirsty Fighter", $"{BloodthirstyText} (blocks 1, 1, 5: two more attacks; theirs none)", (run, _) =>
            {
                var log = LogQueries.Of(run);
                var id = log.UnitNamed(unit);
                var verdicts = new List<string?>();
                var (offered, generatedSeen) = (false, false);
                foreach (var f in log.FramesOf(AttackSequence).Where(f => f.Context.ActorUnitId == id && f.Nearest(MeleeSequence) is not null))
                {
                    var generated = f.Steps.FirstOrDefault(s => s.Name == "determine-attacks")?.Value("generated") == 1;
                    var ones = log.StepsUnder(f).Where(s => s.Name == "roll-to-block" && s.Frame.Nearest(AttackSequence) == f).SelectMany(s => s.Rolls("defense")).Sum(r => r.Raw(1));
                    var asks = log.AsksOf(GfExtraAttacks).Where(a => a.Frame?.Nearest(AttackSequence) == f).ToList();
                    var children = log.Children(f).Where(c => c.Sequence == AttackSequence).ToList();
                    if (generated)
                    {
                        generatedSeen = true;
                        verdicts.Add(asks.Count == 0 && children.Count == 0 ? null : $"a generated attack with {ones} raw 1s offered {asks.Count} and generated {children.Count}");
                        continue;
                    }
                    if (ones == 0) { verdicts.Add(asks.Count == 0 && children.Count == 0 ? null : "no raw 1 to block, yet offered attacks"); continue; }
                    offered = true;
                    if (asks is not [var ask] || ask.ChosenOption?.Label != "Yes") { verdicts.Add($"{ones} raw 1s: {asks.Count} offers, none taken"); continue; }
                    verdicts.Add(children is [var child] && child.Context.ActorUnitId == id && child.Context.TargetUnitIds.SequenceEqual(f.Context.TargetUnitIds)
                        && child.Context.WeaponIds.SequenceEqual(f.Context.WeaponIds)
                        && child.Steps.FirstOrDefault(s => s.Name == "determine-attacks")?.Value("attacks") == ones
                        ? null : $"{ones} raw 1s taken: generated {children.Count} attack-sequences with {string.Join(",", children.Select(c => c.Steps.FirstOrDefault(s => s.Name == "determine-attacks")?.Value("attacks")))} attacks");
                }
                if (!offered) verdicts.Add("no melee attack showed a raw 1 to block");
                if (!generatedSeen) verdicts.Add("no generated attack");
                return verdicts;
            });
    }
}
