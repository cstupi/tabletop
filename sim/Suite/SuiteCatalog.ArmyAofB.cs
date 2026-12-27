using Tabletop.Sim.Answers;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {
        const string GuardedAof = "\"If most models in this unit have this rule, they get +1 to Defense rolls, as long as during this round this unit hasn't activated yet or activated but didn't move during its activation.\"";
        const string HoldTheLineAof = "\"If most models in this unit have this rule, they get +1 to Morale Test rolls, as long as during this round this unit hasn't activated yet or activated but didn't move during its activation.\"";
        const string ScreenedAof = "\"If most models in this unit have this rule, enemy units shooting/charging them get -1 to hit rolls, as long as during this round this unit hasn't activated yet or activated but didn't move during its activation\"";
        const string ShadowbornAof = "\"If most models in this unit have this rule, when they are targeted by an enemy unit for shooting/charging, that unit gets -4\"/-2\" range to a min. of 6\", as long as during this round this unit hasn't activated yet or activated but didn't move during its activation.\"";
        const string WildVeilAof = ShadowbornAof;
        const string RangedShroudingAof = "\"If most models in this unit have this rule, when they are targeted by an enemy unit for shooting, that unit gets -4\" range to a min. of 6\", as long as during this round this unit hasn't activated yet or activated but didn't move during its activation.\"";
        const string MeleeShroudingAof = "\"If most models in this unit have this rule, when they are targeted by an enemy unit for charging, that unit gets -2\" range to a min. of 6\", as long as during this round this unit hasn't activated yet or activated but didn't move during its activation.\"";
        const string VersatileDefenseAof = "\"When a unit where most models have this rule is attacked, pick one effect: the unit either gets +1 to Defense rolls, or enemy units get -1 to hit rolls against it, as long as during this round this unit hasn't activated yet or activated but didn't move during its activation. Note that you may pick a different effect each time the unit is attacked.\"";
        const string AngelicBlessingAof = "\"When a unit where most models have this rule takes wounds, roll one die for each. If the wound was from a spell, then it is ignored on a 2+. If the wound was not from a spell, then it is ignored on a 6+ instead, as long as during this round this unit hasn't activated yet or activated but didn't move during its activation.\"";
        const string EnhancedSturdyAof = "\"If most models in this unit have Sturdy, they always get +1 to Defense rolls from Sturdy (instead of only as long as this unit hasn't activated yet or activated but didn't move during its activation).\"";
        const string EnhancedHoldTheLineAof = "\"If most models in this unit have Hold the Line, they always get +1 to Morale Test rolls from Hold the Line (instead of only as long as this unit hasn't activated yet or activated but didn't move during its activation).\"";
        const string EnhancedFogAof = "\"If most models in this unit have {0}, enemies attacking them always get -1 to hit rolls from {0} (instead of only as long as this unit hasn't activated yet or activated but didn't move during its activation).\"";
        const string EnhancedAngelicBlessingAof = "\"If most models in this unit have Angelic Blessing, they always ignore shooting/charging wounds on rolls of 6+ from Angelic Blessing (instead of only as long as this unit hasn't activated yet or activated but didn't move during its activation).\"";
        const string EnhancedVeilAof = "\"If most models in this unit have {0}, enemy units shooting/charging it always get -4\"/-2\" range when targeting it from {0} (instead of only as long as this unit hasn't activated yet or activated but didn't move during its activation).\"";

        /// <summary>
        /// Batch B's layout (StillB): unit 1, one Tough model holding the rules, is shot by two one-model opponent units over three rounds; the
        /// opponents aim at it whenever it is a legal target. Near: a third unit a side, the opponents' within the range cut of unit 1 (StillB.Range).
        /// </summary>
        static TestGame StillShot((string Uid, string Army) book, string name, IReadOnlyList<string> covers, IReadOnlyList<ScenarioRule> rules, GameCheck check,
            IReadOnlyList<DiceFix>? dice = null, int tough = 30, int enemyAttacks = 2, int enemyRange = 60, Action<ScriptBuilder>? more = null, bool near = false,
            IReadOnlyDictionary<int, Tabletop.Geometry.Point2>? anchors = null, IReadOnlyDictionary<int, Tabletop.Geometry.Point2>? enemyAnchors = null,
            string? enemyBook = null, IReadOnlyList<ScenarioModel>? enemyCarriers = null) =>
            Under(book, Aiming(Game(book, name, Play.Shot, covers, [.. rules, R(1, "Tough", tough)], dice ?? [], [check], models: 1, units: near ? 3 : 2, enemyUnits: near ? 3 : 2, enemyModels: 1,
                enemyAttacks: enemyAttacks, enemyRange: enemyRange, rounds: 3, anchors: anchors ?? StillB.Units(StillB.Shot, near ? 3 : 2),
                enemyAnchors: enemyAnchors ?? StillB.Units(StillB.ShotEnemy, near ? 3 : 2), enemyBook: enemyBook, enemyCarriers: enemyCarriers, holdByImmobile: false,
                more: s => { StillB.Order(book.Army)(s); more?.Invoke(s); }), 1, $"{book.Army} unit 1"));

        /// <summary>
        /// The layout charged: the opponents, within 10" of unit 1, charge it on each activation with blades of no attacks, and unit 1 never strikes
        /// back, so no melee is lost and no unit is Shaken; unit 1's Advance steps 3" back out of the melee. With a blade of attacks, the dice fixes
        /// (Struck) make each charge wound unit 1 once and its morale test pass.
        /// </summary>
        static TestGame StillCharged((string Uid, string Army) book, string name, IReadOnlyList<string> covers, IReadOnlyList<ScenarioRule> rules, GameCheck check,
            int blade = 0, IReadOnlyList<DiceFix>? dice = null)
        {
            var holder = $"{book.Army} unit 1";
            var game = Game(book, name, Play.Charged, covers, [.. rules, R(1, "Tough", 30)], dice ?? [], [check], models: 1, units: 2, enemyUnits: 2, enemyModels: 1,
                enemy: [R(1, "Tough", 30), R(2, "Tough", 30)], enemyBlade: blade, rounds: 3, length: 26, anchors: StillB.Charged, enemyAnchors: StillB.ChargedEnemy,
                holdByImmobile: false,
                more: s =>
                {
                    StillB.Order(book.Army, back: true)(s);
                    s.Match("charge_target", (ask, p) => AskPicks.Pieces(ask, p, holder));
                    s.Match("strike_back", (ask, _) => AskPicks.Option(ask, c => c.Id == "pass"));
                });
            var script = game.Scenario.Script;
            var kept = script.Answers.Where(kv => kv.Key.Question != "strike_back").ToDictionary(kv => kv.Key, kv => kv.Value);
            return Under(book, game with { Scenario = game.Scenario with { Script = new AnswerScript(kept) { Matches = script.Matches } } });
        }

        /// <summary>Each opponent's hits, every round, fixed at 6, so every occasion has dice to read.</summary>
        static IReadOnlyList<DiceFix> Hitting(string army, bool blocks = false) =>
            [.. StillB.Volleys($"{army} unit 1", [6, 6], blocks ? [1, 1] : null)];

        /// <summary>Hold the Line's occasions are morale tests: opponent unit 1's first volley deals six wounds to Tough(12) (half, p.10), every later one a
        /// single wound, and each test is fixed to pass so the unit is never Shaken.</summary>
        static IReadOnlyList<DiceFix> Testing(string army) =>
        [
            new("hit", 0, [6, 6, 6, 6, 6, 6], new RollKey(Actor: "Opponents unit 1")),
            .. new[] { (1, 1), (1, 2), (2, 0), (2, 1), (2, 2) }.Select(x => new DiceFix("hit", x.Item2, [6, 1, 1, 1, 1, 1], new RollKey(Actor: $"Opponents unit {x.Item1}"))),
            new("defense", 0, [1, 1, 1, 1, 1, 1], new RollKey(Target: $"{army} unit 1")),
            .. Enumerable.Range(1, 5).Select(k => new DiceFix("defense", k, [1], new RollKey(Target: $"{army} unit 1"))),
            .. Enumerable.Range(0, 6).Select(k => new DiceFix("morale", k, [6], new RollKey(Actor: $"{army} unit 1"))),
        ];

        /// <summary>Each opponent's one melee hit per round at 6, unit 1's block of it at 1 (one wound, the melee lost), and unit 1's six morale tests at 6.</summary>
        static IReadOnlyList<DiceFix> Struck(string army) =>
        [
            .. Enumerable.Range(0, 3).SelectMany(k => new[] { 1, 2 }.Select(u => new DiceFix("hit", k, [6], new RollKey(Actor: $"Opponents unit {u}")))),
            .. Enumerable.Range(0, 6).Select(k => new DiceFix("defense", k, [1], new RollKey(Target: $"{army} unit 1"))),
            .. Enumerable.Range(0, 6).Select(k => new DiceFix("morale", k, [6], new RollKey(Actor: $"{army} unit 1"))),
        ];

        /// <summary>
        /// Angelic Blessing's spell wounds: each opponent unit is a Caster(2) of the Plague Disciples book and casts Rot Wave (cost 2: "Pick one enemy
        /// unit within 18" in line of sight, which takes 4 hits.") at unit 1 on each activation, the casting die fixed at 6 and unit 1's four blocks
        /// at 1. Their guns reach 1", so no wound is from shooting. Unit 1 at y 25.5, about 13-14.5" from both casters wherever it stands.
        /// </summary>
        static TestGame Spelled(string name, string entry, GameCheck check, IReadOnlyList<ScenarioRule> rules)
        {
            var book = BooksAof.KingdomOfAngels;
            var holder = $"{book.Army} unit 1";
            return StillShot(book, name, [entry], rules, check,
                [.. Enumerable.Range(0, 3).SelectMany(k => new[] { 1, 2 }.Select(u => new DiceFix("casting", k, [6], new RollKey(Actor: $"Opponents unit {u}")))),
                 .. Enumerable.Range(0, 6).Select(k => new DiceFix("defense", k, [1, 1, 1, 1], new RollKey(Target: holder)))],
                enemyRange: 1, enemyBook: BooksAof.PlagueDisciples.Uid,
                enemyCarriers: [new ScenarioModel(1, 1, [R(1, "Caster", 2)]), new ScenarioModel(2, 1, [R(2, "Caster", 2)])],
                anchors: new Dictionary<int, Tabletop.Geometry.Point2> { [1] = new(10, 25.5), [2] = new(32, 34) },
                enemyAnchors: new Dictionary<int, Tabletop.Geometry.Point2> { [1] = new(10, 11), [2] = new(13, 11) },
                more: s =>
                {
                    Casts(s);
                    s.Match("cast", (ask, p) => AskPicks.Spell(ask, p, "Rot Wave"))
                        .Match("spell_targets", (ask, p) => AskPicks.Pieces(ask, p, holder))
                        .Match(Tabletop.Protocol.AskQuestions.SpendTokens, (_, _) => new Tabletop.Protocol.TokensSpent(new Dictionary<Guid, int>()));
                });
        }

        static TestGame Fog((string Uid, string Army) book, string name, string entry) =>
            StillShot(book, name, [entry], [R(1, entry)], StillB.Modifier(entry, entry, entry, "hit", -1, ScreenedAof, false));

        static TestGame EnhancedFog((string Uid, string Army) book, string name, string baseRule) =>
            StillShot(book, name, ["Enhanced " + baseRule], [R(1, baseRule), R(1, "Enhanced " + baseRule)],
                StillB.Modifier(baseRule, "Enhanced " + baseRule, "Enhanced " + baseRule, "hit", -1, string.Format(EnhancedFogAof, baseRule), true, replaced: baseRule));

        static TestGame Veiled((string Uid, string Army) book, string name, string entry, string quote) =>
            StillShot(book, name, [entry], [R(1, entry)], StillB.Range(entry, entry, 24, 4, quote, false), enemyRange: 24, near: true);

        static TestGame EnhancedVeiled((string Uid, string Army) book, string name, string baseRule) =>
            StillShot(book, name, ["Enhanced " + baseRule], [R(1, baseRule), R(1, "Enhanced " + baseRule)],
                StillB.Range(baseRule, "Enhanced " + baseRule, 24, 4, string.Format(EnhancedVeilAof, baseRule), true), enemyRange: 24, near: true);

        static TestGame VeiledCharge((string Uid, string Army) book, string name, string entry, string quote) =>
            StillCharged(book, name, [entry], [R(1, entry)], StillB.Charge(entry, entry, 2, quote, false));

        static TestGame EnhancedVeiledCharge((string Uid, string Army) book, string name, string baseRule) =>
            StillCharged(book, name, ["Enhanced " + baseRule], [R(1, baseRule), R(1, "Enhanced " + baseRule)],
                StillB.Charge(baseRule, "Enhanced " + baseRule, 2, string.Format(EnhancedVeilAof, baseRule), true));

        /// <summary>The army:aof-3.6 games of batch B (army-books spec → B, "haven't activated and moved"): Guarded, Sturdy, Hold the Line, Screened, Changebound, Empyrean Spirit, Shadowborn, Wild Veil, Ranged Shrouding, Melee Shrouding, Versatile Defense, Angelic Blessing and their Enhanced forms.</summary>
        public static IReadOnlyList<TestGame> ArmyAofB =>
        [
            StillShot(BooksAof.Dwarves, "dwarves-guarded", ["Guarded"], [R(1, "Guarded")],
                StillB.Modifier("Guarded", "Guarded", "Guarded", "defense", 1, GuardedAof, false), Hitting(BooksAof.Dwarves.Army)),
            StillShot(BooksAof.Dwarves, "dwarves-sturdy", ["Sturdy"], [R(1, "Sturdy")],
                StillB.Modifier("Sturdy", "Sturdy", "Sturdy", "defense", 1, GuardedAof, false), Hitting(BooksAof.Dwarves.Army)),
            StillShot(BooksAof.Dwarves, "dwarves-enhanced-sturdy", ["Enhanced Sturdy"], [R(1, "Sturdy"), R(1, "Enhanced Sturdy")],
                StillB.Modifier("Sturdy", "Enhanced Sturdy", "Enhanced Sturdy", "defense", 1, EnhancedSturdyAof, true, replaced: "Sturdy"), Hitting(BooksAof.Dwarves.Army)),
            StillShot(BooksAof.HumanEmpire, "human-empire-hold-the-line", ["Hold the Line"], [R(1, "Hold the Line")],
                StillB.Morale("Hold the Line", "Hold the Line", "Hold the Line", HoldTheLineAof, false), Testing(BooksAof.HumanEmpire.Army), tough: 12, enemyAttacks: 6),
            StillShot(BooksAof.HumanEmpire, "human-empire-enhanced-hold-the-line", ["Enhanced Hold the Line"], [R(1, "Hold the Line"), R(1, "Enhanced Hold the Line")],
                StillB.Morale("Hold the Line", "Enhanced Hold the Line", "Enhanced Hold the Line", EnhancedHoldTheLineAof, true, replaced: "Hold the Line"),
                Testing(BooksAof.HumanEmpire.Army), tough: 12, enemyAttacks: 6),
            Fog(BooksAof.ChangeDisciples, "change-disciples-screened", "Screened"),
            StillCharged(BooksAof.ChangeDisciples, "change-disciples-screened-charged", ["Screened"], [R(1, "Screened")],
                StillB.Modifier("Screened", "Screened", "Screened", "hit", -1, ScreenedAof + " (charging)", false, kind: StillB.Kind.Melee), blade: 1,
                dice: Struck(BooksAof.ChangeDisciples.Army)),
            Fog(BooksAof.ChangeDisciples, "change-disciples-changebound", "Changebound"),
            EnhancedFog(BooksAof.ChangeDisciples, "change-disciples-enhanced-changebound", "Changebound"),
            Fog(BooksAof.GhostlyUndead, "ghostly-undead-empyrean-spirit", "Empyrean Spirit"),
            EnhancedFog(BooksAof.GhostlyUndead, "ghostly-undead-enhanced-empyrean-spirit", "Empyrean Spirit"),
            Veiled(BooksAof.ShadowStalkers, "shadow-stalkers-shadowborn", "Shadowborn", ShadowbornAof),
            VeiledCharge(BooksAof.ShadowStalkers, "shadow-stalkers-shadowborn-charge", "Shadowborn", ShadowbornAof),
            EnhancedVeiled(BooksAof.ShadowStalkers, "shadow-stalkers-enhanced-shadowborn", "Shadowborn"),
            EnhancedVeiledCharge(BooksAof.ShadowStalkers, "shadow-stalkers-enhanced-shadowborn-charge", "Shadowborn"),
            Veiled(BooksAof.WoodElves, "wood-elves-wild-veil", "Wild Veil", WildVeilAof),
            VeiledCharge(BooksAof.WoodElves, "wood-elves-wild-veil-charge", "Wild Veil", WildVeilAof),
            EnhancedVeiled(BooksAof.WoodElves, "wood-elves-enhanced-wild-veil", "Wild Veil"),
            EnhancedVeiledCharge(BooksAof.WoodElves, "wood-elves-enhanced-wild-veil-charge", "Wild Veil"),
            Veiled(BooksAof.ChangeDisciples, "change-disciples-ranged-shrouding", "Ranged Shrouding", RangedShroudingAof),
            VeiledCharge(BooksAof.HavocDwarves, "havoc-dwarves-melee-shrouding", "Melee Shrouding", MeleeShroudingAof),
            // The defender's team answers each attack's choose_effect, +1 to Defense and -1 to hit in turn.
            StillShot(BooksAof.HavocDwarves, "havoc-dwarves-versatile-defense", ["Versatile Defense"], [R(1, "Versatile Defense")],
                StillB.Versatile("Versatile Defense", VersatileDefenseAof), Hitting(BooksAof.HavocDwarves.Army),
                more: s => { for (var i = 0; i < 40; i++) s.At("choose_effect", i, new Tabletop.Protocol.Chosen(i % 2 == 0 ? "Versatile Defense: +1 to Defense" : "Versatile Defense: -1 to hit")); }),
            StillShot(BooksAof.KingdomOfAngels, "kingdom-of-angels-angelic-blessing", ["Angelic Blessing"], [R(1, "Angelic Blessing")],
                StillB.Ignores("Angelic Blessing", "Angelic Blessing", "Angelic Blessing", 6, AngelicBlessingAof + " (shooting)", false), Hitting(BooksAof.KingdomOfAngels.Army, blocks: true)),
            Spelled("kingdom-of-angels-angelic-blessing-spell", "Angelic Blessing",
                StillB.Ignores("Angelic Blessing", "Angelic Blessing", "Angelic Blessing", 2, AngelicBlessingAof + " (Rot Wave)", true, kind: StillB.Kind.Spell),
                [R(1, "Angelic Blessing")]),
            Spelled("kingdom-of-angels-enhanced-blessing-spell", "Enhanced Angelic Blessing",
                StillB.Ignores("Angelic Blessing", "Enhanced Angelic Blessing", "Enhanced Angelic Blessing", 2,
                    EnhancedAngelicBlessingAof + ", with Angelic Blessing's \"If the wound was from a spell, then it is ignored on a 2+.\" (Rot Wave)", true,
                    replaced: "Angelic Blessing", kind: StillB.Kind.Spell),
                [R(1, "Angelic Blessing"), R(1, "Enhanced Angelic Blessing")]),
            StillShot(BooksAof.KingdomOfAngels, "kingdom-of-angels-enhanced-angelic-blessing", ["Enhanced Angelic Blessing"], [R(1, "Angelic Blessing"), R(1, "Enhanced Angelic Blessing")],
                StillB.Ignores("Angelic Blessing", "Enhanced Angelic Blessing", "Enhanced Angelic Blessing", 6, EnhancedAngelicBlessingAof, true, replaced: "Angelic Blessing"),
                Hitting(BooksAof.KingdomOfAngels.Army, blocks: true)),
        ];
    }
}
