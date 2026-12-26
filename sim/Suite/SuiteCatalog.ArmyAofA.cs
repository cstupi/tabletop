using Tabletop.Content;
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
        /// The army:aof-3.6 games of batch A (army-books spec → A, "the closest valid target"): Ferocious, Havocbound, Warbound, Versatile Warrior,
        /// Lucky, Buccaneer, Destroyer, Vinci Tech and their Enhanced forms, one game each on a book that prints the rule (ClosestGame).
        /// </summary>
        public static IReadOnlyList<TestGame> ArmyAofA =>
        [
            ClosestGame(BooksAof.Orcs, "orcs-ferocious-closest", ["Ferocious"], ClosestFix.Hits,
                Acts("Ferocious", FerociousText, Effect.ExtraHits, Effect.ExtraHits)),
            ClosestGame(BooksAof.Orcs, "orcs-enhanced-ferocious-closest", ["Ferocious", "Enhanced Ferocious"], ClosestFix.Hits,
                Acts("Enhanced Ferocious", EnhancedFerociousText, Effect.ExtraHits, Effect.ExtraHits, always: true)),
            ClosestGame(BooksAof.Halflings, "halflings-lucky-closest", ["Lucky"], ClosestFix.Hits,
                Acts("Lucky", LuckyText, Effect.ExtraHits, Effect.ExtraHits)),
            ClosestGame(BooksAof.Halflings, "halflings-enhanced-lucky-closest", ["Lucky", "Enhanced Lucky"], ClosestFix.Hits,
                Acts("Enhanced Lucky", EnhancedLuckyText, Effect.ExtraHits, Effect.ExtraHits, always: true)),
            ClosestGame(BooksAof.SkyCityDwarves, "sky-city-dwarves-buccaneer-closest", ["Buccaneer"], ClosestFix.Hits,
                Acts("Buccaneer", BuccaneerText, Effect.ExtraHits, Effect.ExtraHits, onCharge: false)),
            ClosestGame(BooksAof.SkyCityDwarves, "sky-city-dwarves-enhanced-buccaneer-closest", ["Buccaneer", "Enhanced Buccaneer"], ClosestFix.Hits,
                Acts("Enhanced Buccaneer", EnhancedBuccaneerText, Effect.ExtraHits, Effect.ExtraHits, always: true, onCharge: false)),
            ClosestGame(BooksAof.HavocWarriors, "havoc-warriors-havocbound-closest", ["Havocbound"], ClosestFix.Hits,
                Acts("Havocbound", HavocboundText, Effect.Ap, Effect.Ap)),
            ClosestGame(BooksAof.HavocWarriors, "havoc-warriors-enhanced-havocbound-closest", ["Havocbound", "Enhanced Havocbound"], ClosestFix.Hits,
                Acts("Enhanced Havocbound", EnhancedHavocboundText, Effect.Ap, Effect.Ap, always: true)),
            ClosestGame(BooksAof.WarDisciples, "war-disciples-warbound-closest", ["Warbound"], ClosestFix.HitsAndBlocks,
                Acts("Warbound", WarboundText, Effect.ExtraWounds, Effect.ExtraWounds)),
            ClosestGame(BooksAof.WarDisciples, "war-disciples-enhanced-warbound-closest", ["Warbound", "Enhanced Warbound"], ClosestFix.HitsAndBlocks,
                Acts("Enhanced Warbound", EnhancedWarboundText, Effect.ExtraWounds, Effect.ExtraWounds, always: true)),
            ClosestGame(BooksAof.Ogres, "ogres-destroyer-closest", ["Destroyer"], ClosestFix.HitsAndBlocks,
                Acts("Destroyer", DestroyerText, Effect.ExtraWounds, Effect.ExtraWounds)),
            ClosestGame(BooksAof.Ogres, "ogres-enhanced-destroyer-closest", ["Destroyer", "Enhanced Destroyer"], ClosestFix.HitsAndBlocks,
                Acts("Enhanced Destroyer", EnhancedDestroyerText, Effect.ExtraWounds, Effect.ExtraWounds, always: true)),
            // Each activation picks one effect: +1 to hit while it shoots (rounds 1 and 2), AP(+1) while it charges (rounds 3 and 4).
            ClosestGame(BooksAof.ChivalrousKingdoms, "chivalrous-kingdoms-versatile-warrior-closest", ["Versatile Warrior"], ClosestFix.Hits,
                Acts("Versatile Warrior", VersatileWarriorText, Effect.HitPlusOne, Effect.Ap), picks: "Versatile Warrior"),
            ClosestGame(BooksAof.DuchiesOfVinci, "duchies-of-vinci-vinci-tech-closest", ["Vinci Tech"], ClosestFix.Hits,
                Acts("Vinci Tech", VinciTechText, Effect.HitPlusOne, Effect.Ap), picks: "Vinci Tech"),
            ClosestGame(BooksAof.DuchiesOfVinci, "duchies-of-vinci-enhanced-vinci-tech-closest", ["Vinci Tech", "Enhanced Vinci Tech"], ClosestFix.Hits,
                Acts("Enhanced Vinci Tech", EnhancedVinciTechText, Effect.HitPlusOne, Effect.Ap, always: true), picks: "Enhanced Vinci Tech"),
        ];

        const string FerociousText = "\"When this model shoots/charges the closest valid target, unmodified result of 6 to hit deal 1 extra hit (only the original hit counts as a 6 for special rules).\"";
        const string LuckyText = FerociousText;
        const string BuccaneerText = "\"When this model shoots the closest valid target, unmodified result of 6 to hit deal 1 extra hit (only the original hit counts as a 6 for special rules).\"";
        const string HavocboundText = "\"When this model shoots/charges the closest valid target, its weapons get AP(+1).\"";
        const string WarboundText = "\"When this model shoots/charges the closest valid target, unmodified results of 1 to block hits from weapons deal 1 extra wound.\"";
        const string DestroyerText = WarboundText;
        const string VersatileWarriorText = "\"When this unit is activated, pick one effect: until the end of the activation, when shooting/charging the closest valid target, all models with this rule in it either get AP(+1) on their weapons or get +1 to hit rolls.\"";
        const string VinciTechText = VersatileWarriorText;
        const string EnhancedFerociousText = "\"If this model has Ferocious, the target always takes hits on unmodified hit results of 6 from Ferocious (instead of only when shooting/charging the closest valid target).\"";
        const string EnhancedLuckyText = "\"If this model has Lucky, the target always takes hits on unmodified hit results of 6 from Lucky (instead of only when shooting/charging the closest valid target).\"";
        const string EnhancedBuccaneerText = "\"If this model has Buccaneer, the target always takes hits on unmodified hit results of 6 from Buccaneer (instead of only when shooting the closest valid target).\"";
        const string EnhancedHavocboundText = "\"If this model has Havocbound, it always gets AP(+1) from Havocbound (instead of only when shooting/charging the closest valid target).\"";
        const string EnhancedWarboundText = "\"If this model has Warbound, enemies always take wounds on unmodified results of 1 to block from Warbound (instead of only when shooting/charging the closest valid target).\"";
        const string EnhancedDestroyerText = "\"If this model has Destroyer, enemies always take wounds on unmodified results of 1 to block from Destroyer (instead of only when shooting/charging the closest valid target).\"";
        const string EnhancedVinciTechText = "\"If this model has Vinci Tech, it always gets either AP(+1) or +1 to hit rolls from Vinci Tech (instead of only when shooting/charging the closest valid target).\"";

        /// <summary>The opponents' units: the closest (5.24" from the rule's unit, straight below it) and the farther (7.24", below and to the right).</summary>
        const string NearUnit = "Opponents unit 1", FarUnit = "Opponents unit 2";

        /// <summary>Which of the rule unit's rolls the game fixes: its first hit die at a 6 on each attack, and with HitsAndBlocks the first defense die
        /// against each attack at a 1.</summary>
        enum ClosestFix { Hits, HitsAndBlocks }

        /// <summary>What the rule does to an attack it acts on: extra hits on 6s to hit, extra wounds on 1s to block, AP(+1), or +1 to hit.</summary>
        enum Effect { ExtraHits, ExtraWounds, Ap, HitPlusOne }

        /// <summary>
        /// The closest-target layout. The rule's unit (three models in a row from (14, 17.5)) stands 5.24" from the opponents' unit 1 (a row from
        /// (14, 11)) and 7.24" from their unit 2 (a row from (23, 11)), both inside its 24" Rifle's range and 12" charge. Round 1 it holds and shoots
        /// unit 2, round 2 unit 1; round 3 it charges unit 1, round 4 unit 2, which it stands 4" or more from after round 3's melee while unit 1 is
        /// within 2". The opponents are Immobile and Tough(9) with blades and pass every strike back, so nothing moves but the charger and no unit
        /// falls or is beaten in melee. Its first hit die of every attack is fixed at 6 and, with HitsAndBlocks, the first defense die against it at 1
        /// (keyed by the rule unit, the target and the action, Hold or Charge).
        /// </summary>
        static TestGame ClosestGame((string Uid, string Army) book, string name, IReadOnlyList<string> rules, ClosestFix fix, GameCheck check, string? picks = null)
        {
            var unit = $"{book.Army} unit 1";
            var script = AnswerScript.Build()
                .Match(AskQuestions.Activate, (ask, p) => AskPicks.Activate(ask, unit, p.Scheduler.Round <= 2 ? "Hold" : "Charge")
                    ?? AskPicks.Activate(ask, NearUnit, "Hold") ?? AskPicks.Activate(ask, FarUnit, "Hold"))
                .Match("shoot_or_not", (ask, _) => AskPicks.Option(ask, c => c.Id == "shoot"))
                .Match("declare_targets", (ask, p) => AskPicks.ShooterOf(ask, p) == unit ? AskPicks.AllAt(ask, p, p.Scheduler.Round == 1 ? FarUnit : NearUnit) : null)
                .Match("charge_target", (ask, p) => AskPicks.Pieces(ask, p, p.Scheduler.Round == 3 ? NearUnit : FarUnit))
                .Match("strike_back", (ask, _) => AskPicks.Option(ask, c => c.Id == "pass"));
            if (picks is not null)
                script
                    .Match(AskQuestions.React, (ask, _) => AskPicks.Option(ask, c => c.Id.StartsWith(picks + "|", StringComparison.Ordinal)))
                    .Match("choose_effect", (ask, p) => ask.Prompt.StartsWith(picks + ":", StringComparison.Ordinal)
                        ? AskPicks.Option(ask, c => c.Id.EndsWith(p.Scheduler.Round <= 2 ? "+1 to hit" : "AP(+1)", StringComparison.Ordinal)) : null);
            var scenario = new ScenarioBuilder(name, 1).Table(36, 26).RoundCap(4).Seeking(Closing).Scripted(script.Build())
                .Army(book.Army, 1, 3, modelRules: [.. rules.Select(r => R(1, r))], armyBook: book.Uid,
                    weapons: [Gun(2, [], 24), Blade(2)], anchors: new Dictionary<int, Point2> { [1] = new(14, 17.5) })
                .Army("Opponents", 2, 3, modelRules: [R(1, "Tough", 9), R(2, "Tough", 9), R(1, "Immobile"), R(2, "Immobile")], weapons: [Blade(1)],
                    anchors: new Dictionary<int, Point2> { [1] = new(14, 11), [2] = new(23, 11) })
                .Build();
            IReadOnlyList<DiceFix> dice =
            [
                RollOff,
                .. new[] { NearUnit, FarUnit }.SelectMany(target => new[] { "Hold", "Charge" }.SelectMany(action => fix == ClosestFix.Hits
                    ? new[] { new DiceFix("hit", 0, [6], new RollKey(unit, target, Action: action)) }
                    : [new DiceFix("hit", 0, [6], new RollKey(unit, target, Action: action)), new DiceFix("defense", 0, [1], new RollKey(unit, target, Action: action))])),
            ];
            var game = Under(book, new TestGame(name, ArmyGroup(RuleSets.Gf351.Id, book.Uid), scenario, [rules[^1]], dice, [check]));
            // roll-to-block lists a wound rule in Applied off the faces as rolled, before the fix sets its 1: the rule acts through the face map
            // deal-wounds reads (extra_wounds_<roll>_1), which stands in for Fired.In.
            return fix == ClosestFix.HitsAndBlocks
                ? game with { Evidence = new Dictionary<string, Func<IReadOnlyList<GameEvent>, bool>> { [rules[^1]] = OneAddsAWound } }
                : game;
        }

        /// <summary>Some roll-to-block maps a defense 1 to an extra wound.</summary>
        static bool OneAddsAWound(IReadOnlyList<GameEvent> log) =>
            log.Any(e => e.Payload is StepCompleted { Step: "roll-to-block" } s
                && (s.Values ?? new Dictionary<string, int>()).Any(kv => kv.Key.StartsWith("extra_wounds_", StringComparison.Ordinal) && kv.Key.EndsWith("_1", StringComparison.Ordinal) && kv.Value > 0));

        /// <summary>
        /// "The closest valid target": every attack of the rule's unit, shooting and in a melee it charged into, is an occasion, chosen by its target's
        /// name, never by Applied. Against the closest (NearUnit) the effect is the text's on each; against the farther none; always, both get it; a
        /// rule that does not act charging (Buccaneer: "shoots") gives none on a charge. Each of the four (shooting or charging, closest or farther)
        /// has an occasion. A rule that reads the closest target has each target Ask (declare_targets, charge_target) of its unit list the closest
        /// unit alone as Closest.
        /// </summary>
        static GameCheck Acts(string entry, string quote, Effect shot, Effect charged, bool always = false, bool onCharge = true) =>
            Exact(entry, $"{quote} (closest: {NearUnit}; farther: {FarUnit})", (run, log) =>
            {
                string? NameOf(Guid? id) => id is { } u && run.Final.Units.TryGetValue(u, out var unit) ? unit.Definition.Name : null;
                var verdicts = new List<string?>();
                var seen = new HashSet<(bool Shooting, string Target)>();
                foreach (var a in Of(run, log, By(entry)).Where(a => a.Shooting || a.Charging))
                {
                    if (NameOf(a.Target) is not ({ } target and (NearUnit or FarUnit))) continue;
                    seen.Add((a.Shooting, target));
                    var acts = (a.Shooting || onCharge) && (always || target == NearUnit);
                    var at = $"{(a.Shooting ? "shooting" : "charging")} {target}";
                    verdicts.AddRange(Verdicts(a, a.Shooting ? shot : charged, acts, entry).Select(v => v is null ? null : $"{at}: {v}"));
                }
                foreach (var shooting in new[] { true, false })
                    foreach (var target in new[] { NearUnit, FarUnit })
                        if (!seen.Contains((shooting, target))) verdicts.Add($"no {(shooting ? "shooting" : "charging")} attack at {target}");
                if (!always)
                {
                    var near = run.Final.Units.Values.Single(u => u.Definition.Name == NearUnit).Id;
                    foreach (var ask in log.Asks.Where(x => x.Ask.Question is "declare_targets" or "charge_target" && Holds(run, x.Frame?.Context.ActorUnitId, entry)))
                    {
                        var closest = ask.Ask.Legal switch { Assignment s => s.Closest, PieceSelection p => p.Closest, _ => null };
                        verdicts.Add(closest is [var only] && only == near ? null
                            : $"{ask.Ask.Question} listed Closest [{string.Join(", ", (closest ?? []).Select(id => NameOf(id) ?? id.ToString()))}], expected {NearUnit}");
                    }
                }
                return verdicts;
            });

        /// <summary>The attack's verdicts for the effect, acting or not: extra hits equal its successful unmodified 6s to hit (none when idle), extra
        /// wounds its failed unmodified 1s to block, every defense roll under AP(1) (none), every hit roll +1 from the entry (none). Each needs the
        /// face or roll it reads to be there.</summary>
        static IEnumerable<string?> Verdicts(LoggedAttack a, Effect effect, bool acts, string entry)
        {
            switch (effect)
            {
                case Effect.ExtraHits:
                    var sixes = Count(a.HitDice, [6]);
                    yield return a.Hit is null || sixes == 0 ? "no unmodified 6 to hit"
                        : a.Scored("extra_hits") == (acts ? sixes : 0) ? null : $"{a.Scored("extra_hits")} extra hits from {Faces(a.HitDice)}, expected {(acts ? sixes : 0)}";
                    break;
                case Effect.ExtraWounds:
                    // roll-to-block maps each face to the wounds it adds (extra_wounds_<roll>_<face>), which deal-wounds reads off the dice as they
                    // stand after the fix; its extra_wounds total is of the faces as rolled.
                    var all = a.Blocks.SelectMany(s => s.Rolls("defense").SelectMany(s.Now)).ToList();
                    if (!all.Any(d => d.Raw == 1)) { yield return $"no unmodified 1 to block in {Faces(all)}"; break; }
                    foreach (var s in a.Blocks)
                    {
                        var rolled = s.Rolls("defense").SelectMany(r => r.Dice).ToList();
                        var ones = rolled.Count(d => d.Raw == 1 && !d.Success);
                        yield return s.Value("extra_wounds") == (acts ? ones : 0) ? null : $"{s.Value("extra_wounds")} extra wounds from {Faces(rolled)} as rolled, expected {(acts ? ones : 0)}";
                        foreach (var (r, i) in s.Rolls("defense").Select((r, i) => (r, i)))
                            yield return s.Value($"extra_wounds_{i}_1") == (acts ? 1 : 0) ? null : $"a 1 to block adds {s.Value($"extra_wounds_{i}_1")} wounds, expected {(acts ? 1 : 0)}";
                    }
                    break;
                case Effect.Ap:
                    var blocks = a.Blocks.Where(s => s.Rolls("defense").Any()).ToList();
                    if (blocks.Count == 0) { yield return "no roll to block"; break; }
                    foreach (var s in blocks)
                    {
                        var aps = s.Rolls("defense").SelectMany(r => r.Modifiers).Where(m => m.Source == "AP" && m.Amount != 0).Select(m => m.Amount).ToList();
                        yield return (acts ? aps.Count > 0 && aps.All(x => x == -1) : aps.Count == 0) ? null : $"defense under AP [{string.Join(",", aps)}], expected {(acts ? "AP(1)" : "none")}";
                    }
                    break;
                case Effect.HitPlusOne:
                    var rolls = a.HitRolls("hit").ToList();
                    if (rolls.Count == 0) { yield return "no roll to hit"; break; }
                    foreach (var r in rolls)
                    {
                        var plus = r.Modifiers.Where(m => m.Source == entry).Select(m => m.Amount).ToList();
                        yield return (acts ? plus is [1] : plus.Count == 0) ? null : $"hit roll {entry} modifiers [{string.Join(",", plus)}], expected {(acts ? "+1" : "none")}";
                    }
                    break;
            }
        }
    }
}
