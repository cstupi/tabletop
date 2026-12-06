using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {
        /// <summary>
        /// Batch B's games and log reading (army-books spec → B): the rule side's unit 1, one model, holds the rule; its unit 2, one model, holds
        /// nothing and stands out of every opponent's reach. Two opponent units of one model shoot (or charge) unit 1 on each of their activations
        /// over three rounds, and the script orders the rule side's activations: in rounds one and three unit 2 holds first and unit 1 holds second,
        /// in round two unit 1 advances first, 3" sideways (Sidestep). The rule side goes first in round one (the roll-off) and finishes first each
        /// round, so it goes first every round (p.7), and the occasions fall before unit 1's activation in round one, after its Hold, after its
        /// Advance in round two, and before its activation in round three. Each occasion is classed from the log (the unit's recorded action and its
        /// models' moves since), never from the condition the engine writes.
        /// </summary>
        private static class StillB
        {
            internal enum Stand { Before, AfterStill, AfterMove }

            /// <summary>The occasions every game must show: round one before the activation and after the Hold, round two after the Advance, round three before.</summary>
            static readonly (int Round, Stand Stand)[] Needed = [(1, Stand.Before), (1, Stand.AfterStill), (2, Stand.AfterMove), (3, Stand.Before)];

            static string Show((int Round, Stand Stand) c) => c.Stand switch
            {
                Stand.Before => $"round {c.Round} before its activation",
                Stand.AfterStill => $"round {c.Round} after its activation without a move",
                _ => $"round {c.Round} after its activation and move",
            };

            /// <summary>
            /// Unit 1 at y 29.26, 22" edge to edge in front of opponent unit 1 (y 6, 32mm bases) and about 22.8" from opponent unit 2, 6" to the side;
            /// after its sideways Advance to x 13 about 22.2" from both. Opponent unit 3, where a game has it, stands about 19" from unit 1 wherever it is.
            /// Units 2 and 3 stand over 24" from every opponent.
            /// </summary>
            internal static readonly IReadOnlyDictionary<int, Point2> Shot = new Dictionary<int, Point2> { [1] = new(10, 29.26), [2] = new(32, 34), [3] = new(26, 34) },
                ShotEnemy = new Dictionary<int, Point2> { [1] = new(10, 6), [2] = new(16, 6), [3] = new(11.5, 9.06) };

            /// <summary>The anchors of the first units.</summary>
            internal static IReadOnlyDictionary<int, Point2> Units(IReadOnlyDictionary<int, Point2> anchors, int units) =>
                anchors.Where(kv => kv.Key <= units).ToDictionary(kv => kv.Key, kv => kv.Value);

            /// <summary>On a 26" table: unit 1 at y 18, opponent unit 1 6.24" in front of it, opponent unit 2 about 8.3" off: both within a charge of 10"; unit 2 far off.</summary>
            internal static readonly IReadOnlyDictionary<int, Point2> Charged = new Dictionary<int, Point2> { [1] = new(10, 18), [2] = new(32, 25) },
                ChargedEnemy = new Dictionary<int, Point2> { [1] = new(10, 10.5), [2] = new(16, 10.5) };

            /// <summary>Unit 1's moves (its round-two Advance, none other) are scripted 3" straight along x (sideways), or with back along y (away from
            /// the opponents, clear of a melee's contact), well inside its reach.</summary>
            internal static Action<ScriptBuilder> Sidestep(string army, bool back = false) => s => s.Match("move", (ask, p) =>
                ask.Legal is MoveRegion { ContactWith: null, Containment: null } m && m.ModelIds.All(id => AskPicks.UnitNameOf(p, id) == $"{army} unit 1" && p.Models[id].Location is OnTable)
                    ? new Destinations([.. m.ModelIds.Select(id => p.Models[id].Location is OnTable { Placement: var at }
                        ? new ModelRelocation(id, p.Models[id].Location, new OnTable(at with { Position = back ? at.Position with { Y = at.Position.Y + 3 } : at.Position with { X = at.Position.X + 3 } }))
                        : throw new InvalidOperationException())])
                    : null);

            /// <summary>The rule side's activations: in rounds one and three unit 2 holds, then unit 1 holds, then unit 3; in round two unit 1 advances first.</summary>
            internal static Action<ScriptBuilder> Order(string army, bool back = false) => s => Sidestep(army, back)(s.Match(AskQuestions.Activate, (ask, p) => p.Scheduler.Round == 2
                ? AskPicks.Activate(ask, $"{army} unit 1", "Advance") ?? AskPicks.Activate(ask, $"{army} unit 2", "Hold") ?? AskPicks.Activate(ask, $"{army} unit 3", "Hold")
                : AskPicks.Activate(ask, $"{army} unit 2", "Hold") ?? AskPicks.Activate(ask, $"{army} unit 1", "Hold") ?? AskPicks.Activate(ask, $"{army} unit 3", "Hold")));

            /// <summary>Each opponent unit's hit rolls, one per round, fixed to the faces; with Target, the defense rolls of its attacks at that unit to the block faces.</summary>
            internal static IEnumerable<DiceFix> Volleys(string target, int[] hits, int[]? blocks, int rounds = 3) =>
                [.. Enumerable.Range(0, rounds).SelectMany(k => new[] { 1, 2 }.Select(u => new DiceFix("hit", k, hits, new RollKey(Actor: $"Opponents unit {u}")))),
                 .. blocks is null ? [] : Enumerable.Range(0, rounds * 2).Select(k => new DiceFix("defense", k, blocks, new RollKey(Target: target)))];

            /// <summary>The unit holding the entry in the army definition.</summary>
            static Guid Holder(LogQueries log, string entry) =>
                log.Final.Units.Values.Single(u => u.Definition.Models.Any(m => m.Properties.Any(p => p.Name == entry))).Id;

            /// <summary>Where the holder stood at seq in that round: before its activation, after one with no move of its models during it, or after one that moved them.</summary>
            static (int Round, Stand Stand) StandOf(LogQueries log, Guid holder, int round, long seq)
            {
                var act = log.Activations.LastOrDefault(a => a.Unit == holder && a.Round == round && a.Seq < seq);
                if (act is null) return (round, Stand.Before);
                // "during their activation": the holder's own activation runs until the next one is recorded; a move after it (a melee's close-in) does not count.
                var end = Math.Min(seq, log.Activations.FirstOrDefault(a => a.Seq > act.Seq)?.Seq ?? long.MaxValue);
                var moved = log.Moves.Any(m => m.Seq >= act.Seq && m.Seq < end && log.Final.Models[m.Move.ModelId].UnitId == holder && Relocated(m.Move));
                return (round, moved ? Stand.AfterMove : Stand.AfterStill);
            }

            static bool Relocated(ModelRelocation m) => m is { From: OnTable a, To: OnTable b }
                ? a.Placement.Position.Horizontal.DistanceTo(b.Placement.Position.Horizontal) > 1e-6
                : m.From is not OnTable && m.To is OnTable;

            /// <summary>
            /// An exact check over the holder's occasions: each is judged by whether the rule acts on it (always with Enhanced, else unless the holder
            /// activated and moved this round), and each of the four needed occasions must be among them.
            /// </summary>
            internal static GameCheck Standing(string holderEntry, string entry, string quote, bool always,
                Func<SuiteGameRun, LogQueries, Guid, IEnumerable<(int Round, long Seq, Func<bool, string?> Verdict)>> occasions,
                Func<SuiteGameRun, LogQueries, Guid, IEnumerable<string>>? more = null) =>
                GameCheck.Each($"{entry}: {quote}", run =>
                {
                    var log = LogQueries.Of(run);
                    var holder = Holder(log, holderEntry);
                    var judged = occasions(run, log, holder).Select(o => (Class: StandOf(log, holder, o.Round, o.Seq), o.Verdict)).ToList();
                    var missing = Needed.Where(n => !judged.Any(j => j.Class == n)).Select(n => $"no occasion {Show(n)}");
                    var failed = judged.Select(j => (j.Class, Reason: j.Verdict(always || j.Class.Stand != Stand.AfterMove)))
                        .Where(j => j.Reason is not null).GroupBy(j => $"{Show(j.Class)}: {j.Reason}").Select(g => $"{g.Count()} occasions {g.Key}");
                    return [.. missing, .. failed, .. more?.Invoke(run, log, holder) ?? []];
                }, [entry]);

            internal enum Kind { Shooting, Melee, Spell }

            /// <summary>The attack frame a step ran under, when it is an attack at the unit of that kind: an attack-sequence made shooting or in a melee,
            /// or a spell's hits (spell-hits). ArmyGames has its own LoggedStep and LoggedFrame, so LogQueries' are named in full.</summary>
            static Tabletop.Sim.Suite.LoggedFrame? AttackAt(Tabletop.Sim.Suite.LoggedStep s, Guid holder, Kind kind) =>
                (kind == Kind.Spell ? s.Frame.Nearest("spell-hits") : s.Frame.Nearest("attack-sequence")) is { } a && a.Context.TargetUnitIds.Contains(holder)
                && kind switch { Kind.Melee => a.Nearest("melee") is not null, Kind.Shooting => a.Nearest("shooting") is not null, _ => true } ? a : null;

            /// <summary>A shooting's or strike's pooled deal-wounds at the holder (owner ruling 2026-12-05), of the kind.</summary>
            static bool PooledAt(Tabletop.Sim.Suite.LoggedFrame deal, Guid holder, Kind kind) =>
                deal.Sequence == "deal-wounds" && deal.Context.TargetUnitIds.Contains(holder)
                && deal.Parent?.Sequence == kind switch { Kind.Melee => "melee", Kind.Shooting => "shooting", _ => "-" };

            /// <summary>A modify_roll on the rolls of attacks at the holder: when it acts, each such roll of the kind carries the source once at the amount; else none does. The base never acts beside its Enhanced rule.</summary>
            internal static GameCheck Modifier(string holderEntry, string entry, string source, string roll, int amount, string quote, bool always, string? replaced = null, Kind kind = Kind.Shooting) =>
                Standing(holderEntry, entry, $"{quote}: {roll} {amount:+0;-0}", always, (_, log, holder) =>
                    from r in log.Rolls(roll)
                    where AttackAt(r.Step, holder, kind) is not null
                    let mine = r.Roll.Modifiers.Where(m => m.Source == source).ToList()
                    let base_ = replaced is null ? 0 : r.Roll.Modifiers.Count(m => m.Source == replaced)
                    select (r.Frame.Round, r.Step.Seq, (Func<bool, string?>)(acts =>
                        base_ > 0 ? $"{replaced} acted beside {entry}"
                        : acts ? mine is [{ } m] && m.Amount == amount ? null : $"{roll} roll under [{string.Join(",", mine.Select(m => m.Amount))}] from {source}"
                        : mine.Count == 0 ? null : $"{roll} roll under {source}")));

            /// <summary>Hold the Line: each morale test of the holder carries the source once at +1 when the rule acts, else not.</summary>
            internal static GameCheck Morale(string holderEntry, string entry, string source, string quote, bool always, string? replaced = null) =>
                Standing(holderEntry, entry, $"{quote}: morale +1", always, (_, log, holder) =>
                    from r in log.Rolls("morale")
                    where r.Frame.Nearest("morale-test") is { } t && t.Context.ActorUnitId == holder
                    let mine = r.Roll.Modifiers.Where(m => m.Source == source).ToList()
                    let base_ = replaced is null ? 0 : r.Roll.Modifiers.Count(m => m.Source == replaced)
                    select (r.Frame.Round, r.Step.Seq, (Func<bool, string?>)(acts =>
                        base_ > 0 ? $"{replaced} acted beside {entry}"
                        : acts ? mine is [{ Amount: 1 }] ? null : $"morale under [{string.Join(",", mine.Select(m => m.Amount))}] from {source}"
                        : mine.Count == 0 ? null : $"morale under {source}")));

            /// <summary>
            /// Versatile Defense: on each shooting attack at the holder, when the rule acts its choose_effect Ask is asked and the effect picked is on
            /// the attack's rolls (+1 on its defense rolls, or -1 on its hit rolls); else nothing is asked and neither modifier is on them. Each effect
            /// is picked at least once.
            /// </summary>
            internal static GameCheck Versatile(string entry, string quote) =>
                Standing(entry, entry, quote, false, (_, log, holder) =>
                    from a in log.FramesOf("attack-sequence")
                    where a.Context.TargetUnitIds.Contains(holder) && a.Nearest("shooting") is not null
                    let steps = log.StepsUnder(a).ToList()
                    let hit = steps.FirstOrDefault(s => s.Name == "roll-to-hit")
                    where hit is not null
                    let asked = log.AsksOf("choose_effect").Where(x => x.Ask.Prompt.StartsWith(entry + ":", StringComparison.Ordinal)
                        && x.Frame == a).ToList()
                    let hits = steps.SelectMany(s => s.Rolls("hit")).Where(r => r.Roll.Modifiers.Any(m => m.Source == entry)).ToList()
                    let blocks = steps.SelectMany(s => s.Rolls("defense")).Where(r => r.Roll.Modifiers.Any(m => m.Source == entry)).ToList()
                    let picked = asked.LastOrDefault()?.ChosenOption?.Id
                    select (a.Round, hit.Seq, (Func<bool, string?>)(acts =>
                        !acts ? asked.Count > 0 ? "asked to pick an effect" : hits.Count + blocks.Count > 0 ? "an attack roll under it" : null
                        : picked is null ? "no effect picked"
                        : picked.EndsWith("+1 to Defense", StringComparison.Ordinal) ? hits.Count == 0 && blocks.All(r => r.Roll.Modifiers.Single(m => m.Source == entry).Amount == 1)
                            && steps.SelectMany(s => s.Rolls("defense")).All(blocks.Contains) ? null : $"+1 to Defense picked, on {hits.Count} hit and {blocks.Count} of {steps.SelectMany(s => s.Rolls("defense")).Count()} defense rolls"
                        : blocks.Count == 0 && hits.Count > 0 && hits.All(r => r.Roll.Modifiers.Single(m => m.Source == entry).Amount == -1) ? null : $"-1 to hit picked, on {hits.Count} hit and {blocks.Count} defense rolls")),
                    (_, log, _) => new[] { "+1 to Defense", "-1 to hit" }.Where(e => !log.AsksOf("choose_effect").Any(x => x.ChosenOption?.Id.EndsWith(e, StringComparison.Ordinal) == true))
                        .Select(e => $"no attack picked {e}"));

            /// <summary>
            /// Angelic Blessing: each deal-wounds of an attack of the kind at the holder (shooting, or a spell's hits) rolls, when the rule acts, one
            /// die per wound the block dealt at the threshold, each ignored on that number or more; else no die.
            /// </summary>
            internal static GameCheck Ignores(string holderEntry, string entry, string roll, int threshold, string quote, bool always, string? replaced = null,
                Kind kind = Kind.Shooting) =>
                Standing(holderEntry, entry, $"{quote}: {threshold}+", always, (_, log, holder) =>
                    from frame in log.Frames
                    let assign = frame.Steps.FirstOrDefault(s => s.Name == "assign")
                    where assign is not null && frame.Parent is not null && (AttackAt(assign, holder, kind) is not null || PooledAt(frame, holder, kind))
                    let blocks = frame.Sequence == "deal-wounds" ? log.BlocksOf(frame) : [.. frame.Parent.Steps.Where(s => s.Name == "roll-to-block" && s.Seq < assign.Seq).TakeLast(1)]
                    let incoming = blocks.Sum(block => block.Rolls("defense").Sum(r => r.Dice.Count(d => !d.Success)) + block.Value("extra_wounds"))
                    where incoming > 0
                    let rolls = frame.Steps.Where(s => s.Name == "assign").SelectMany(s => s.Rolls(roll)).ToList()
                    let others = replaced is null ? 0 : frame.Steps.Sum(s => s.Rolls(replaced).Count())
                    let dice = rolls.SelectMany(r => r.Dice).ToList()
                    select (frame.Round, assign.Seq, (Func<bool, string?>)(acts =>
                        others > 0 ? $"{replaced} rolled beside {entry}"
                        : !acts ? rolls.Count == 0 ? null : $"{dice.Count} dice rolled to ignore"
                        : rolls.Any(r => r.Roll.Threshold != threshold) ? $"threshold {string.Join(",", rolls.Select(r => r.Roll.Threshold))}"
                        : dice.Count != incoming ? $"{dice.Count} dice for {incoming} wounds"
                        : dice.FirstOrDefault(d => d.Success != d.Raw >= threshold) is { } d ? $"{d.Raw} {(d.Success ? "ignored" : "not ignored")}"
                        : null)));

            /// <summary>
            /// A shooting range cut: each activation of an opponent standing between the cut range and the gun's range from the holder (edge to edge)
            /// is an occasion: when the rule acts the shooter makes no attack at it, and when it does not, it does. Each activation of an opponent
            /// within the cut range, but over the gun's range less twice the cut, is an occasion too: it shoots the holder whether the rule acts or not,
            /// so a cut of more than the rule's (or two cuts at once) fails, and the rule fires. A game needs an occasion of that kind each round.
            /// </summary>
            internal static GameCheck Range(string holderEntry, string entry, int gun, int cut, string quote, bool always) =>
                Standing(holderEntry, entry, $"{quote} ({gun}\" guns: not shot from over {gun - cut}\" while it acts, shot from over {gun - 2 * cut}\" within it)", always, (run, log, holder) =>
                    from act in log.Activations
                    where log.UnitName(act.Unit).StartsWith("Opponents unit ", StringComparison.Ordinal)
                    let next = log.Activations.FirstOrDefault(x => x.Seq > act.Seq)?.Seq ?? long.MaxValue
                    let shots = log.FramesOf("attack-sequence").Count(f => f.Seq > act.Seq && f.Seq < next && f.Context.ActorUnitId == act.Unit
                        && f.Context.TargetUnitIds.Contains(holder) && f.Nearest("shooting") is not null)
                    let apart = Apart(run, log, act.Seq, act.Unit, holder)
                    where apart > gun - 2 * cut && apart <= gun
                    select (act.Round, act.Seq, (Func<bool, string?>)(acts =>
                        apart <= gun - cut ? shots > 0 ? null : $"not shot from {apart:0.##}\", within the cut range"
                        : acts ? shots == 0 ? null : $"shot from {apart:0.##}\""
                        : shots > 0 ? null : $"not shot from {apart:0.##}\"")),
                    (run, log, holder) => Enumerable.Range(1, 3).Where(round => !log.Activations.Any(a => a.Round == round
                            && log.UnitName(a.Unit).StartsWith("Opponents unit ", StringComparison.Ordinal)
                            && Apart(run, log, a.Seq, a.Unit, holder) is var d && d > gun - 2 * cut && d <= gun - cut))
                        .Select(round => $"no opponent within the cut range in round {round}"));

            /// <summary>A charge cut: each charge at the holder allows the charge's 12" less the cut when the rule acts, else 12".</summary>
            internal static GameCheck Charge(string holderEntry, string entry, int cut, string quote, bool always) =>
                Standing(holderEntry, entry, $"{quote}: charge {12 - cut}\"", always, (_, log, holder) =>
                    from f in log.FramesOf("charge")
                    let target = f.Steps.FirstOrDefault(s => s.Name == "charge-target")?.Step.Answer as SelectedPieces
                    where target is { PieceIds: [var t, ..] } && t == holder
                    let move = log.AsksOf("move").FirstOrDefault(a => a.Frame == f)
                    where move is not null
                    select (f.Round, move.Seq, (Func<bool, string?>)(acts =>
                        move.Ask.Legal is MoveRegion m && m.Allowance == (acts ? 12 - cut : 12) ? null : $"charge allowed {(move.Ask.Legal as MoveRegion)?.Allowance}\"")));

            /// <summary>p.5 base to base: the nearest pair of the two units' models on the table before seq.</summary>
            static double Apart(SuiteGameRun run, LogQueries log, long seq, Guid a, Guid b)
            {
                var at = log.LocationsBefore(seq).Where(kv => kv.Value is OnTable).ToDictionary(kv => kv.Key, kv => ((OnTable)kv.Value).Placement);
                PlacedModel Body(Guid m) => new(new ModelBody(run.Final.Models[m].Slot.Base, run.Final.Models[m].Slot.Height), at[m]);
                return (from m in at.Keys where log.UnitOf(m) == a from n in at.Keys where log.UnitOf(n) == b select Distance.EdgeToEdge(Body(m), Body(n)))
                    .DefaultIfEmpty(double.PositiveInfinity).Min();
            }
        }
    }
}
