using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// 3.6 batch R: the Grimdark Future rules that print the texts Age of Fantasy does ("the closest valid target", "as long as during this round this unit
/// hasn't activated yet or activated but didn't move during its activation", re-rolls of 4-6), one army:3.6:&lt;book uid&gt; game or more per entry through
/// the AoF batches' builders (ClosestGame, StillShot, StillCharged, RerollingAofC) and quotes, which name the rule's AoF twin where the names differ.
/// </summary>
public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {
        /// <summary>The game under the rule set whose book it is.</summary>
        static TestGame Under((string Uid, string Army) book, TestGame game) => BooksAof.ByUid.ContainsKey(book.Uid) ? game.InAof() : game.In36();

        public static IReadOnlyList<TestGame> Army36R =>
        [
            .. Closest(Books36.OrcMarauders, "Ferocious", ClosestFix.Hits, FerociousText, EnhancedFerociousText, Effect.ExtraHits),
            .. Closest(Books36.BlessedSisters, "Devout", ClosestFix.Hits, FerociousText, EnhancedFerociousText.Replace("Ferocious", "Devout"), Effect.ExtraHits),
            .. Closest(Books36.HavocBrothers, "Havocbound", ClosestFix.Hits, HavocboundText, EnhancedHavocboundText, Effect.Ap),
            .. Closest(Books36.WarDisciples, "Warbound", ClosestFix.HitsAndBlocks, WarboundText, EnhancedWarboundText, Effect.ExtraWounds),
            .. Closest(Books36.InfectedColonies, "Infected", ClosestFix.HitsAndBlocks, WarboundText, EnhancedWarboundText.Replace("Warbound", "Infected"), Effect.ExtraWounds),
            .. Closest(Books36.DaoUnion, "Targeting Visor", ClosestFix.Hits, BuccaneerText, EnhancedBuccaneerText.Replace("Buccaneer", "Targeting Visor"), Effect.ExtraHits, onCharge: false),
            // Each activation picks one effect: +1 to hit while it shoots (rounds 1 and 2), AP(+1) while it charges (rounds 3 and 4).
            ClosestGame(Books36.MachineCults, "machine-cults-versatile-warrior", ["Versatile Warrior"], ClosestFix.Hits,
                Acts("Versatile Warrior", VersatileWarriorText, Effect.HitPlusOne, Effect.Ap), picks: "Versatile Warrior"),
            ClosestGame(Books36.WatchBrothers, "watch-brothers-watchborn", ["Watchborn"], ClosestFix.Hits,
                Acts("Watchborn", VersatileWarriorText, Effect.HitPlusOne, Effect.Ap), picks: "Watchborn"),
            ClosestGame(Books36.WatchBrothers, "watch-brothers-enhanced-watchborn", ["Watchborn", "Enhanced Watchborn"], ClosestFix.Hits,
                Acts("Enhanced Watchborn", EnhancedVinciTechText.Replace("Vinci Tech", "Watchborn"), Effect.HitPlusOne, Effect.Ap, always: true), picks: "Enhanced Watchborn"),

            StillShot(Books36.DwarfGuilds, "dwarf-guilds-guarded", ["Guarded"], [R(1, "Guarded")],
                StillB.Modifier("Guarded", "Guarded", "Guarded", "defense", 1, GuardedAof, false), Hitting(Books36.DwarfGuilds.Army)),
            StillShot(Books36.DwarfGuilds, "dwarf-guilds-sturdy", ["Sturdy"], [R(1, "Sturdy")],
                StillB.Modifier("Sturdy", "Sturdy", "Sturdy", "defense", 1, GuardedAof, false), Hitting(Books36.DwarfGuilds.Army)),
            StillShot(Books36.DwarfGuilds, "dwarf-guilds-enhanced-sturdy", ["Enhanced Sturdy"], [R(1, "Sturdy"), R(1, "Enhanced Sturdy")],
                StillB.Modifier("Sturdy", "Enhanced Sturdy", "Enhanced Sturdy", "defense", 1, EnhancedSturdyAof, true, replaced: "Sturdy"), Hitting(Books36.DwarfGuilds.Army)),
            .. Steadied(Books36.HumanDefenseForce, "Hold the Line"),
            .. Steadied(Books36.AlienHives, "Hive Bond"),
            Fog(Books36.ChangeDisciples, "change-disciples-screened", "Screened"),
            Fog(Books36.ChangeDisciples, "change-disciples-changebound", "Changebound"),
            StillCharged(Books36.ChangeDisciples, "change-disciples-changebound-charged", ["Changebound"], [R(1, "Changebound")],
                StillB.Modifier("Changebound", "Changebound", "Changebound", "hit", -1, ScreenedAof + " (charging)", false, kind: StillB.Kind.Melee), blade: 1,
                dice: Struck(Books36.ChangeDisciples.Army)),
            EnhancedFog(Books36.ChangeDisciples, "change-disciples-enhanced-changebound", "Changebound"),
            Fog(Books36.MachineCults, "machine-cults-machine-fog", "Machine-Fog"),
            EnhancedFog(Books36.MachineCults, "machine-cults-enhanced-machine-fog", "Machine-Fog"),
            .. Shrouded(Books36.DarkBrothers, "Darkborn"),
            .. Shrouded(Books36.VoidspaceStalkers, "Shadowborn"),
            Veiled(Books36.OrcMarauders, "orc-marauders-ranged-shrouding", "Ranged Shrouding", RangedShroudingAof),
            VeiledCharge(Books36.MachineCults, "machine-cults-melee-shrouding", "Melee Shrouding", MeleeShroudingAof),
            // The defender's team answers each attack's choose_effect, +1 to Defense and -1 to hit in turn.
            StillShot(Books36.PlagueDisciples, "plague-disciples-versatile-defense", ["Versatile Defense"], [R(1, "Versatile Defense")],
                StillB.Versatile("Versatile Defense", VersatileDefenseAof), Hitting(Books36.PlagueDisciples.Army),
                more: s => { for (var i = 0; i < 40; i++) s.At("choose_effect", i, new Chosen(i % 2 == 0 ? "Versatile Defense: +1 to Defense" : "Versatile Defense: -1 to hit")); }),
            StillShot(Books36.KnightBrothers, "knight-brothers-knightborn", ["Knightborn"], [R(1, "Knightborn")],
                StillB.Ignores("Knightborn", "Knightborn", "Knightborn", 6, AngelicBlessingAof + " (shooting)", false), Hitting(Books36.KnightBrothers.Army, blocks: true)),
            StillShot(Books36.KnightBrothers, "knight-brothers-enhanced-knightborn", ["Enhanced Knightborn"], [R(1, "Knightborn"), R(1, "Enhanced Knightborn")],
                StillB.Ignores("Knightborn", "Enhanced Knightborn", "Enhanced Knightborn", 6, EnhancedAngelicBlessingAof.Replace("Angelic Blessing", "Knightborn"), true, replaced: "Knightborn"),
                Hitting(Books36.KnightBrothers.Army, blocks: true)),

            RerollingAofC(Books36.AlienHives, "alien-hives-fragment", "Fragment", FragmentText, shaken: false),
            RerollingAofC(Books36.DaemonsOfLust, "daemons-of-lust-obliterate", "Obliterate", ObliterateText, shaken: false),
            RerollingAofC(Books36.RebelGuerrillas, "rebel-guerrillas-reap", "Reap", ReapText, shaken: true),
        ];

        /// <summary>The rule and its Enhanced form, each on the closest-target layout.</summary>
        static IEnumerable<TestGame> Closest((string Uid, string Army) book, string rule, ClosestFix fix, string quote, string enhancedQuote, Effect effect, bool onCharge = true)
        {
            var enhanced = "Enhanced " + rule;
            yield return ClosestGame(book, $"{Slug(book.Army)}-{Slug(rule)}", [rule], fix, Acts(rule, quote, effect, effect, onCharge: onCharge));
            yield return ClosestGame(book, $"{Slug(book.Army)}-{Slug(enhanced)}", [rule, enhanced], fix, Acts(enhanced, enhancedQuote, effect, effect, always: true, onCharge: onCharge));
        }

        /// <summary>+1 to morale tests while the unit has not moved, and always from the Enhanced form.</summary>
        static IEnumerable<TestGame> Steadied((string Uid, string Army) book, string rule)
        {
            var enhanced = "Enhanced " + rule;
            yield return StillShot(book, $"{Slug(book.Army)}-{Slug(rule)}", [rule], [R(1, rule)],
                StillB.Morale(rule, rule, rule, HoldTheLineAof, false), Testing(book.Army), tough: 12, enemyAttacks: 6);
            yield return StillShot(book, $"{Slug(book.Army)}-{Slug(enhanced)}", [enhanced], [R(1, rule), R(1, enhanced)],
                StillB.Morale(rule, enhanced, enhanced, EnhancedHoldTheLineAof.Replace("Hold the Line", rule), true, replaced: rule), Testing(book.Army), tough: 12, enemyAttacks: 6);
        }

        /// <summary>-4"/-2" range while the unit has not moved, and always from the Enhanced form, shot and charged.</summary>
        static IEnumerable<TestGame> Shrouded((string Uid, string Army) book, string rule)
        {
            var name = $"{Slug(book.Army)}-{Slug(rule)}"; var enhanced = $"{Slug(book.Army)}-{Slug("Enhanced " + rule)}";
            yield return Veiled(book, name + "-shot", rule, ShadowbornAof);
            yield return VeiledCharge(book, name, rule, ShadowbornAof);
            yield return EnhancedVeiled(book, enhanced + "-shot", rule);
            yield return EnhancedVeiledCharge(book, enhanced, rule);
        }
    }
}
