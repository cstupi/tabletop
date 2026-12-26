using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// 3.6 army games, batch I: the Enhanced variants of the *born/*bound and kindred rules. Each holder carries the base rule and its Enhanced rule;
/// the Enhanced rule suppresses the base and plays the stronger value (a check that counts the effect fails if both act), and where the base
/// keeps its own 6 (the extra attacks, the forced re-rolls) the check reads the 5-6 of both together.
/// </summary>
public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {
        private static partial class Born36
        {
            static string Name((string Uid, string Army) book, string entry) => $"{Slug(book.Army)}-{Slug(entry)}";

            /// <summary>The base and its Enhanced rule on every model of the units.</summary>
            static IReadOnlyList<Tabletop.Sim.Scenarios.ScenarioRule> Both(int units, string baseRule) => Each(units, baseRule, "Enhanced " + baseRule);

            /// <summary>Extra attacks on successful unmodified 5-6: the base's 6 and the Enhanced rule's 5.</summary>
            static TestGame Attacks((string Uid, string Army) book, string baseRule) =>
                Game(book, Name(book, "Enhanced " + baseRule), Play.Shoots, ["Enhanced " + baseRule], Both(2, baseRule), [],
                    [ExtraAttacks("Enhanced " + baseRule, By("Enhanced " + baseRule), [5, 6], $"\"it gets extra attacks on successful unmodified hit results of 5-6 from {baseRule} (instead of only on 6)\"")]).In36();

            /// <summary>Forced re-rolls of successful unmodified 5-6 to block: the base's 6 and the Enhanced rule's 5.</summary>
            static TestGame Rerolled((string Uid, string Army) book, string baseRule) =>
                Game(book, Name(book, "Enhanced " + baseRule), Play.Shoots, ["Enhanced " + baseRule], Both(2, baseRule), [],
                    [Rerolls("Enhanced " + baseRule, By("Enhanced " + baseRule), [5, 6], successOnly: true,
                        $"\"enemies taking hits from it must re-roll successful unmodified Defense results of 5-6 from {baseRule}\"")]).In36();

            /// <summary>+2" Advance, +4" Rush and Charge: 8", 16", 16".</summary>
            static TestGame Faster((string Uid, string Army) book, string baseRule) =>
                Game(book, Name(book, "Enhanced " + baseRule), Play.Moves, ["Enhanced " + baseRule], Both(4, baseRule), [],
                    [Allowance("Enhanced " + baseRule, null, $"\"it moves +2\" on Advance and +4\" on Rush/Charge from {baseRule}\"", ("advance", 8), ("rush", 16), ("charge", 16))]).In36();

            internal static IReadOnlyList<TestGame> Enhanced =>
            [
                Attacks(Books36.BloodBrothers, "Bloodborn"), Attacks(Books36.EternalDynasty, "Clan Warrior"), Attacks(Books36.SaurianStarhosts, "Primal"),
                Rerolled(Books36.GoblinReclaimers, "Mischievous"), Rerolled(Books36.Jackals, "Scrapper"),
                Faster(Books36.LustDisciples, "Lustbound"), Faster(Books36.RatmenClans, "Scurry"),
                // Opponents unit 1 fires an AP(3) Rifle, unit 2 an AP(1) Carbine. Against AP(1) Guardian's "to a min. of AP(0)" holds: AP(-1)
                // would be +1 to the defense roll. The two units deploy side by side, so neither hides the other's models; each gun's first hit and
                // block is one 6, and the rule's unit is Tough(12), so it stands until both have shot it.
                Game(Books36.CustodianBrothers, "custodian-brothers-enhanced-guardian", Play.Shot, ["Enhanced Guardian"], [R(1, "Guardian"), R(1, "Enhanced Guardian"), R(1, "Tough", 12)],
                    [.. new[] { "Rifle", "Carbine" }.SelectMany(w => new[] { new DiceFix("hit", 0, [6], new RollKey(Weapon: w)), new DiceFix("defense", 0, [6], new RollKey(Weapon: w)) })],
                    [ApGrant("Enhanced Guardian", Firing(On("Enhanced Guardian"), "Rifle"), 1, "\"hits they take count as having AP(-2) from Guardian (instead of only AP(-1))\" (against AP(3))"),
                     ApGrant("Enhanced Guardian", Firing(On("Enhanced Guardian"), "Carbine"), 0, "\"hits they take count as having AP(-2) from Guardian (instead of only AP(-1))\", Guardian's \"to a min. of AP(0)\" (against AP(1))")],
                    enemyWeapon: [R(0, "AP", 3)],
                    enemyCarriers: CarbineUnit(2, 1), enemyAnchors: new Dictionary<int, Tabletop.Geometry.Point2> { [1] = new(6, 6), [2] = new(24, 6) }).In36(),
                Game(Books36.DarkElfRaiders, "dark-elf-raiders-enhanced-harassing", Play.Shoots, ["Enhanced Harassing"], Both(2, "Harassing"), [],
                    [Reposition("Enhanced Harassing", 6, "\"they may move by up to 6\" from Harassing (instead of only 3\")\"")], holdByImmobile: false).In36(),
                Game(Books36.HighElfFleets, "high-elf-fleets-enhanced-highborn", Play.Shoots, ["Enhanced Highborn"], Both(2, "Highborn"), [],
                    [RangeBonus("Enhanced Highborn", By("Enhanced Highborn", when: When.Shooting), 12, 8, "\"it gets +8\"/+4\" range when shooting/charging from Highborn\" (shooting)")],
                    gunRange: 12, length: 26, anchors: Apart, enemyAnchors: Apart22Enemy).In36(),
                Game(Books36.HighElfFleets, "high-elf-fleets-enhanced-highborn-charge", Play.Charges, ["Enhanced Highborn"], Both(4, "Highborn"), [],
                    [Allowance("Enhanced Highborn", null, "\"it gets +8\"/+4\" range when shooting/charging from Highborn\" (charging)", ("charge", 16))]).In36(),
                Also(Carried(Books36.RobotLegions, "robot-legions-enhanced-self-repair", "Enhanced Self-Repair", [R(1, "Self-Repair"), R(1, "Enhanced Self-Repair")],
                    IgnoreWounds("Enhanced Self-Repair", 5, "\"they ignore wounds on rolls of 5-6 from Self-Repair\"")),
                    BaseReplaced("Enhanced Self-Repair", "Self-Repair", "\"from Self-Repair (instead of only on 6+)\"")).In36(),
            ];
        }
    }
}
