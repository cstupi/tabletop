using Tabletop.Protocol;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    /// <summary>
    /// Batch E (army-books spec → E, AoF names for rules already played): each AoF name takes the rows of the GF 3.6 entry that prints the same sentence, so
    /// each plays that entry's 3.6 game on an AoF book that prints the AoF name, its checks quoting the AoF text. Unmovable, Vale Oath and Enhanced Vale Oath
    /// rally with many Shaken units (RallyingAofE); Drakesworn's placement has its Evidence.
    /// </summary>
    private static partial class ArmyGames
    {
        const string RallyAofE = "\"If a unit where most models have this rule is Shaken at the beginning of the round, roll one die. On a 4+, it stops being Shaken.\"";
        const string WaveStepAofE = "\"When this unit is activated, you may move all models with this rule in it by up to D3\".\"";
        const string RoyalWarriorAofE = "\"For each unmodified roll of 6 to hit when attacking, this model may roll +1 attack with that weapon. This rule doesn’t apply to newly generated attacks.\"";
        const string RoyalLegionAofE = "\"This model gets +4\"/+2\" range when shooting/charging.\"";
        const string EnhancedRoyalLegionAofE = "\"If this model has Royal Legion, it gets +8\"/+4\" range when shooting/charging from Royal Legion (instead of only +4\"/+2\").\"";
        const string WardedAofE = "\"When units where most models have this rule take hits, those hits count as having AP(-1), to a min. of AP(0).\"";
        const string SurgeAofE = "Surge: \"For each unmodified result of 6 to hit, this weapon deals 1 extra hit (only the original hit counts as a 6 for special rules).\"";

        public static IReadOnlyList<TestGame> ArmyAofE =>
        [
            // Bestial, Enhanced Bestial: Mischievous's rows. A 6 always succeeds (p.5), so the base's re-rolls are its 6s.
            Game(BooksAof.Beastmen, "beastmen-bestial", Play.Shoots, ["Bestial"], [R(1, "Bestial"), R(2, "Bestial")], [],
                [Rerolls("Bestial", By("Bestial", "Enhanced Bestial"), [6], successOnly: false,
                    "\"When attacking, targets must re-roll unmodified Defense results of 6 when blocking hits from this model's weapons.\"")]).InAof(),
            Game(BooksAof.Beastmen, "beastmen-enhanced-bestial", Play.Shoots, ["Enhanced Bestial"], Each(2, "Bestial", "Enhanced Bestial"), [],
                [Rerolls("Enhanced Bestial", By("Enhanced Bestial"), [5, 6], successOnly: true,
                    "\"If this model has Bestial, enemies taking hits from it must re-roll successful unmodified Defense results of 5-6 from Bestial (instead of only results of 6).\"")]).InAof(),
            // Cursed Undead, Enhanced Cursed Undead: Protected's and Enhanced Plaguebound's rows.
            Carried36(BooksAof.VampiricUndead, "vampiric-undead-cursed-undead", "Cursed Undead",
                IgnoreWounds("Cursed Undead", 6, "\"When a unit where most models have this rule takes wounds, roll one die for each. On a 6+ it is ignored.\"")).InAof(),
            Also(Carried(BooksAof.VampiricUndead, "vampiric-undead-enhanced-cursed-undead", "Enhanced Cursed Undead", [R(1, "Cursed Undead"), R(1, "Enhanced Cursed Undead")],
                IgnoreWounds("Enhanced Cursed Undead", 5, "\"If most models in this unit have Cursed Undead, they ignore wounds on rolls of 5-6 from Cursed Undead (instead of only on 6+).\"")),
                BaseReplaced("Enhanced Cursed Undead", "Cursed Undead", "\"from Cursed Undead (instead of only on 6+)\"")).InAof(),
            // Ossified, Warden: Fortified's rows, against AP(1). Enhanced Ossified, Enhanced Warden: Enhanced Guardian's, against AP(3) and AP(1).
            Warded(BooksAof.OssifiedUndead, "Ossified"), Warded(BooksAof.EternalWardens, "Warden"),
            EnhancedWarded(BooksAof.OssifiedUndead, "Ossified"), EnhancedWarded(BooksAof.EternalWardens, "Warden"),
            // Royal Legion, Enhanced Royal Legion: Highborn's and Enhanced Highborn's rows, shooting (12" guns, Born36.Apart) and charging.
            Game(BooksAof.MummifiedUndead, "mummified-undead-royal-legion", Play.Shoots, ["Royal Legion"], Each(2, "Royal Legion"), [],
                [RangeBonus("Royal Legion", By("Royal Legion", when: When.Shooting), 12, 4, RoyalLegionAofE + " (shooting)")],
                gunRange: 12, length: 26, anchors: Born36.Apart, enemyAnchors: Born36.ApartEnemy).InAof(),
            Game(BooksAof.MummifiedUndead, "mummified-undead-royal-legion-charge", Play.Moves, ["Royal Legion"], Each(4, "Royal Legion"), [],
                [Allowance("Royal Legion", null, RoyalLegionAofE + " (charging; no other move)", ("advance", 6), ("rush", 12), ("charge", 14))]).InAof(),
            Game(BooksAof.MummifiedUndead, "mummified-undead-enhanced-royal-legion", Play.Shoots, ["Enhanced Royal Legion"], Each(2, "Royal Legion", "Enhanced Royal Legion"), [],
                [RangeBonus("Enhanced Royal Legion", By("Enhanced Royal Legion", when: When.Shooting), 12, 8, EnhancedRoyalLegionAofE + " (shooting)")],
                gunRange: 12, length: 26, anchors: Born36.Apart, enemyAnchors: Born36.Apart22Enemy).InAof(),
            Game(BooksAof.MummifiedUndead, "mummified-undead-enhanced-royal-legion-charge", Play.Charges, ["Enhanced Royal Legion"], Each(4, "Royal Legion", "Enhanced Royal Legion"), [],
                [Allowance("Enhanced Royal Legion", null, EnhancedRoyalLegionAofE + " (charging)", ("charge", 16))]).InAof(),
            // Royal Warrior, Enhanced Royal Warrior: Predator's and Enhanced Primal's rows.
            Game(BooksAof.DragonEmpire, "dragon-empire-royal-warrior", Play.Shoots, ["Royal Warrior"], [R(1, "Royal Warrior"), R(2, "Royal Warrior")], [],
                [ExtraAttacks("Royal Warrior", By("Royal Warrior", when: When.Shooting), [6], RoyalWarriorAofE + " (shooting)")]).InAof(),
            Game(BooksAof.DragonEmpire, "dragon-empire-enhanced-royal-warrior", Play.Shoots, ["Enhanced Royal Warrior"], Each(2, "Royal Warrior", "Enhanced Royal Warrior"), [],
                [ExtraAttacks("Enhanced Royal Warrior", By("Enhanced Royal Warrior"), [5, 6],
                    "\"If this model has Royal Warrior, it gets extra attacks on successful unmodified hit results of 5-6 from Royal Warrior (instead of only on 6).\"")]).InAof(),
            // Wave-Step, Enhanced Wave-Step: Rapid Blink's and Enhanced Rapid Blink's rows (GfMoves reads the entry's own dice).
            Pick(BooksAof.DeepSeaElves, "deep-sea-elves-wave-step", Play.Moves, "Wave-Step", [MovedWithinRoll("Wave-Step", 0, WaveStepAofE)], grants: false).InAof(),
            EnhancedMoveN(BooksAof.DeepSeaElves, "deep-sea-elves-enhanced-wave-step", "Wave-Step").InAof(),
            // Good Fighter: Precision Fighter's rows.
            Game(BooksAof.Halflings, "halflings-good-fighter", Play.Charges, ["Good Fighter"], All3("Good Fighter"), [],
                [GrantedModifier("Good Fighter", By("Good Fighter", when: When.Charging), "Good Fighter", "hit", 1, "\"This model gets +1 to hit rolls in melee.\"")]).InAof(),
            // Ignores Cover, Ignores Regeneration: Anti-Cover's and Anti-Regen's rows; the opponents stand in ruins, or carry Regeneration
            // (the first volley's first three hit dice 6s, so its block rolls the three fixed 1s).
            Game(BooksAof.Ratmen, "ratmen-ignores-cover", Play.Shoots, ["Ignores Cover"], [], [],
                [NoCover("Ignores Cover", With("Ignores Cover"), "\"This weapon ignores Cover.\"")], weapon: [R(0, "Ignores Cover")], units: 2, board: EnemyRuins).InAof(),
            Game(BooksAof.DaemonsOfChange, "daemons-of-change-ignores-regeneration", Play.Shoots, ["Ignores Regeneration"], [], [Fix("hit", 6, 6, 6), Fix("defense", 1, 1, 1)],
                [NoRoll("Ignores Regeneration", With("Ignores Regeneration"), "Regeneration", "\"This weapon ignores Regeneration.\"")],
                weapon: [R(0, "Ignores Regeneration")], units: 2, enemy: [R(1, "Tough", 3), R(2, "Tough", 3), R(1, "Regeneration"), R(2, "Regeneration")]).InAof(),
            // Surge Mark: Bane Mark's pick, granting Surge. The carrier's first hit roll (at the marked unit, the only one) is fixed to three 6s.
            AnchoredH(Pick(BooksAof.ChivalrousKingdoms, "chivalrous-kingdoms-surge-mark", Play.Shoots, "Surge Mark",
                [ExtraHits("Surge Mark", Granted("Surge Mark", onTarget: true), [6],
                    "\"pick one enemy unit within 18\" in line of sight, which friendly units gets Surge on their weapons when attacking against once\": " + SurgeAofE)],
                dice: [new DiceFix("hit", 0, [6, 6, 6], new RollKey(Actor: $"{BooksAof.ChivalrousKingdoms.Army} unit 1"))]), 15, 11).InAof(),
            // Unmovable, Vale Oath: Steadfast's rows (GfNames.RallyRules); Enhanced Vale Oath rallies on 3+.
            RallyingAofE(BooksAof.GiantTribes, "Unmovable", "Unmovable", 4, RallyAofE),
            RallyingAofE(BooksAof.ChivalrousKingdoms, "Vale Oath", "Vale Oath", 4, RallyAofE),
            RallyingAofE(BooksAof.ChivalrousKingdoms, "Enhanced Vale Oath", "Vale Oath", 3,
                "\"If most models in this unit have Vale Oath, they stops being Shaken on rolls of 3+ from Vale Oath (instead of only on 4+).\""),
            // Drakesworn: Fanatic's after-deploy placement (GfNames.IsAfterDeployPlacement).
            Batch3Game(BooksAof.VolcanicDwarves, "volcanic-dwarves-drakesworn", Play.Moves, "Drakesworn", [R(1, "Drakesworn")],
                PlacedClear("Drakesworn", BooksAof.VolcanicDwarves.Army), evidence: ("Drakesworn", PlacedAfterDeployAofE("Drakesworn")),
                units: 1, more: UsePicks(BooksAof.VolcanicDwarves.Army, 1, "Drakesworn")).InAof(),
        ];

        /// <summary>Fortified's game: the rule on two of the three Tough(12) models, shot with AP(1), every first hit a 6.</summary>
        static TestGame Warded((string Uid, string Army) book, string entry) =>
            Game(book, $"{Slug(book.Army)}-{Slug(entry)}", Play.Shot, [entry], [R(1, "Tough", 12)], [Fix("hit", 6, 6, 6)],
                [ApGrant(entry, On(entry, when: When.Shooting), 0, WardedAofE + " (against AP(1))")],
                units: 1, carriers: Most(1, entry), enemyUnits: 1, enemyWeapon: [R(0, "AP", 1)]).InAof();

        /// <summary>Enhanced Guardian's game: opponents unit 1 fires an AP(3) Rifle, unit 2 an AP(1) Carbine; against AP(1) the base's "to a min. of AP(0)" holds.
        /// The rule's unit is Tough(12), so it stands until both have shot it.</summary>
        static TestGame EnhancedWarded((string Uid, string Army) book, string baseRule)
        {
            var entry = "Enhanced " + baseRule;
            var quote = $"\"If most models in this unit have {baseRule}, hits they take count as having AP(-2) from {baseRule} (instead of only AP(-1)).\"";
            // Each gun's first hit and block one 6 (FloorDice's three faces miss a Carbine shooting with fewer models in range).
            IReadOnlyList<DiceFix> dice = [.. new[] { "Rifle", "Carbine" }.SelectMany(w => new[] { new DiceFix("hit", 0, [6], new RollKey(Weapon: w)), new DiceFix("defense", 0, [6], new RollKey(Weapon: w)) })];
            return Game(book, $"{Slug(book.Army)}-{Slug(entry)}", Play.Shot, [entry], [R(1, baseRule), R(1, entry), R(1, "Tough", 12)], dice,
                [ApGrant(entry, Firing(On(entry), "Rifle"), 1, quote + " (against AP(3))"),
                 ApGrant(entry, Firing(On(entry), "Carbine"), 0, quote + $", {baseRule}'s \"to a min. of AP(0)\" (against AP(1))")],
                enemyWeapon: [R(0, "AP", 3)], enemyCarriers: CarbineUnit(2, 1)).InAof();
        }

        /// <summary>Shaken units rallying at round one's start: one die each.</summary>
        const int RalliersAofE = 84;

        /// <summary>
        /// Round one alone: the rule's side is 84 one-model units, each holding the entry (and, for an Enhanced entry, the base it rallies by), all Shaken
        /// from the start, so round one's start rolls one rally die for each. The rally decides in the step that rolls its die, so a DiceFix would land after
        /// the decision: the 84 dice are the server's, and each of the threshold and the face below it is missing in (5/6)^84 = 2.2e-7 of games.
        /// </summary>
        static TestGame RallyingAofE((string Uid, string Army) book, string entry, string rallyBy, int threshold, string quote)
        {
            var units = Enumerable.Range(1, RalliersAofE).ToList();
            IReadOnlyList<ScenarioRule> rules = [.. units.SelectMany(u => entry == rallyBy ? [R(u, entry)] : new[] { R(u, rallyBy), R(u, entry) })];
            return Game(book, $"{Slug(book.Army)}-{Slug(entry)}", Play.Shoots, [entry], rules, [], [RalliesAofE(entry, rallyBy, threshold, quote)],
                models: 1, units: RalliersAofE, enemyUnits: 1, rounds: 1, conditions: [.. units.Select(u => (u, "shaken"))]).InAof();
        }

        /// <summary>
        /// Each rally die of the rule is one die at the threshold, and the unit stops being Shaken exactly when it scores; a die showing the threshold cleared
        /// its unit and one showing a face below kept it Shaken.
        /// </summary>
        static GameCheck RalliesAofE(string entry, string rallyBy, int threshold, string quote) =>
            GameCheck.Each($"{entry}: {quote}: rallies on {threshold}, not on {threshold - 1}", run =>
            {
                var rallies = (from s in ArmyLog.Of(run.EffectiveLog).Steps
                               where s.Frame.Sequence == "rally" && s.Frame.Context.Action == rallyBy && s.Rolls(rallyBy).Any()
                               let roll = s.Rolls(rallyBy).Single()
                               select (Roll: roll, Cleared: s.Step.Changes.OfType<ConditionSet>().Any(c => c.Condition == "shaken" && !c.Present))).ToList();
                var verdicts = rallies.Select(x => x.Roll.Dice.Count != 1 ? $"{x.Roll.Dice.Count} dice" : x.Roll.Threshold != threshold ? $"threshold {x.Roll.Threshold}"
                    : x.Cleared != (x.Roll.Dice[0].Raw >= threshold) ? $"rolled {x.Roll.Dice[0].Raw}, {(x.Cleared ? "cleared" : "kept")} Shaken" : null).ToList();
                IEnumerable<string?> seen =
                [
                    rallies.Any(x => x.Roll.Dice.Count == 1 && x.Roll.Dice[0].Raw == threshold && x.Cleared) ? null : $"no {threshold} rallied",
                    rallies.Any(x => x.Roll.Dice.Count == 1 && x.Roll.Dice[0].Raw == threshold - 1 && !x.Cleared) ? null : $"no {threshold - 1} kept Shaken",
                ];
                return [.. Reasons(verdicts), .. seen.OfType<string>()];
            }, [entry]);

        /// <summary>Drakesworn placed the unit: an Ask opened in its after-deploy window, and a reposition frame of the rule moved the unit's models on the table.</summary>
        static Evidence PlacedAfterDeployAofE(string entry) => log =>
        {
            var frames = new Dictionary<Guid, SequenceStarted>();
            var (asked, placed) = (false, false);
            foreach (var e in EventApplier.EffectiveLog(log))
                switch (e.Payload)
                {
                    case SequenceStarted s: frames[s.FrameId] = s; break;
                    case AskOpened o when o.Ask.FrameId is { } id && frames.TryGetValue(id, out var f) && f.Sequence == "after-deploy": asked = true; break;
                    case StepCompleted s when frames.TryGetValue(s.FrameId, out var f) && f.Sequence == "reposition" && f.Context.Action == entry
                        && s.Changes.OfType<ModelsMoved>().Any(m => m.Moves.Any(mv => mv.To is OnTable)):
                        placed = true; break;
                }
            return asked && placed;
        };
    }
}
