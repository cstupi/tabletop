using Tabletop.Content;

namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    /// <summary>The kept AoF army games (ArmyGames.KeptAof): each 3.6 army game's name and the AoF book it replays on.</summary>
    public static IReadOnlyList<(string Name, string Uid)> KeptAofRows => ArmyGames.KeptAofRows;

    /// <summary>The AoF name of a kept game: its 3.6 name, but where that leaves no room for @aof-3.6 (ArmyGames.RenameAof).</summary>
    public static string KeptAofName(string name) => ArmyGames.RenameAofRows.GetValueOrDefault(name) ?? name;

    /// <summary>The kept AoF games whose check names quote the 3.6 text with AoF's replacements (ArmyGames.RequoteAof), by game name.</summary>
    public static IReadOnlyDictionary<string, (string Old, string New)[]> RequoteAofRows => ArmyGames.RequoteAofRows;

    /// <summary>
    /// The army:aof-3.6:&lt;uid&gt; games for the AoF hand part's entries whose text is the Grimdark Future 3.6 text (army-books spec → The hand part
    /// becomes AoF's own: kept word for word) and for D's rules (wording only, rows kept). A kept rule's 3.6 game plays again under AoF 3.6.1 on an
    /// AoF book that prints it (BooksAof), its exact checks as they are or, for D, quoting the AoF text (RequoteAof). The re-authored and new rules
    /// have their games in SuiteCatalog.ArmyAof&lt;batch&gt;.cs.
    /// </summary>
    private static partial class ArmyGames
    {
        /// <summary>The 3.6 army games whose covered rules the AoF hand part keeps word for word, each with the AoF book it plays on.</summary>
        static readonly (string Name, string Uid)[] KeptAof =
        [
            ("dao-union-counter-in-melee-aura", BooksAof.DaemonsOfLust.Uid), ("change-disciples-spell-resistance", BooksAof.Beastmen.Uid),
            ("war-disciples-purge", BooksAof.DaemonsOfWar.Uid), ("dao-union-puncture", BooksAof.DuchiesOfVinci.Uid),
            ("machine-cults-demolish", BooksAof.DragonEmpire.Uid), ("high-elf-fleets-fracture", BooksAof.HighElves.Uid),
            ("dao-union-slayer", BooksAof.ChivalrousKingdoms.Uid), ("blessed-sisters-piercing-marksman", BooksAof.HavocDwarves.Uid),
            ("plague-disciples-enhanced-plaguebound", BooksAof.DaemonsOfPlague.Uid), ("robot-legions-spawn-objectives", BooksAof.DaemonsOfLust.Uid),
            ("ratmen-clans-reinforcement-36", BooksAof.Ratmen.Uid), ("ratmen-clans-hazardous-blast", BooksAof.Goblins.Uid),
            ("saurian-starhost-primal", BooksAof.Saurians.Uid), ("soul-snatcher-cults-quick-shot", BooksAof.DaemonsOfLust.Uid),
            ("high-elf-fleets-unwieldy", BooksAof.Dwarves.Uid), ("human-defense-force-rapid-advance", BooksAof.DuchiesOfVinci.Uid),
            ("plague-disciples-rapid-rush", BooksAof.ChivalrousKingdoms.Uid), ("pattern-debuff-defense", BooksAof.Ratmen.Uid),
            ("dao-union-good-shot", BooksAof.DuchiesOfVinci.Uid), ("alien-hives-precise", BooksAof.DragonEmpire.Uid),
            ("alien-hives-rapid-charge", BooksAof.DaemonsOfWar.Uid), ("dwarf-guilds-swift", BooksAof.Dwarves.Uid),
            ("blessed-sisters-fast-aura", BooksAof.VampiricUndead.Uid), ("orc-marauders-precision-charge-aura", BooksAof.Dwarves.Uid),
            ("eternal-dynasty-precision-fighter-aura", BooksAof.Halflings.Uid), ("human-inquisition-precision-shooter-aura", BooksAof.Beastmen.Uid),
            ("alien-hives-rapid-charge-aura", BooksAof.DaemonsOfWar.Uid), ("blessed-sisters-precision-shooter-buff", BooksAof.HumanEmpire.Uid),
            ("wormhole-daemons-of-plague-precision-attacks-buff", BooksAof.DaemonsOfPlague.Uid),
            ("blessed-sisters-precision-fighter-buff", BooksAof.ChangeDisciples.Uid), ("soul-snatcher-cults-precision-shooting-mark", BooksAof.HighElves.Uid),
            ("dark-elf-raiders-precision-fighting-mark", BooksAof.HumanEmpire.Uid), ("alien-hives-precision-debuff", BooksAof.DeepSeaElves.Uid),
            ("robot-legions-casting-buff", BooksAof.VampiricUndead.Uid), ("orc-marauders-mend", BooksAof.DuchiesOfVinci.Uid),
            ("robot-legions-repel-ambushers", BooksAof.Beastmen.Uid), ("battle-brothers-re-deployment", BooksAof.DragonEmpire.Uid),
            ("elven-jesters-ambush-re-deployment", BooksAof.DeepSeaElves.Uid), ("human-inquisition-surprise-attack", BooksAof.Goblins.Uid),
            ("human-defense-force-coordinate", BooksAof.HumanEmpire.Uid), ("titan-lords-delayed-action", BooksAof.GiantTribes.Uid),
            ("goblin-reclaimers-instinctive", BooksAof.Goblins.Uid), ("infected-colonies-deathstrike", BooksAof.KingdomOfAngels.Uid),
            ("blood-prime-brothers-retaliate", BooksAof.DaemonsOfLust.Uid), ("high-elf-fleets-caster-group", BooksAof.Goblins.Uid),
            ("wormhole-daemons-of-change-spell-accumulator", BooksAof.DaemonsOfChange.Uid), ("blessed-sisters-spell-conduit", BooksAof.DragonEmpire.Uid),
            ("robot-legions-reanimation", BooksAof.VampiricUndead.Uid), ("saurian-starhosts-defense", BooksAof.Beastmen.Uid), ("ratmen-clans-ignores-cover", BooksAof.Ratmen.Uid), ("daemons-of-change-ignores-regeneration", BooksAof.DaemonsOfChange.Uid),
            ("saurian-starhost-heavy-impact", BooksAof.ChangeDisciples.Uid), ("dark-elf-raiders-agile", BooksAof.DaemonsOfLust.Uid),
            ("jackals-morale-debuff", BooksAof.Beastmen.Uid), ("daemons-of-plague-difficult-terrain-debuff", BooksAof.DaemonsOfPlague.Uid),
            ("wormhole-daemons-of-war-fatigue-debuff", BooksAof.DaemonsOfWar.Uid), ("robot-legions-infiltrate", BooksAof.Dwarves.Uid),
            ("infected-colonies-no-retreat", BooksAof.GhostlyUndead.Uid), ("saurian-starhosts-teleport", BooksAof.Halflings.Uid),
            ("battle-brothers-bravery-aura", BooksAof.Ogres.Uid), ("rebel-guerrillas-bravery-buff", BooksAof.ChivalrousKingdoms.Uid),
            ("rebel-guerrillas-extended-buff-range", BooksAof.HumanEmpire.Uid), ("machine-cults-crossing-strike", BooksAof.DragonEmpire.Uid),
            ("jackals-crossing-attack", BooksAof.GhostlyUndead.Uid), ("ratmen-clans-piercing-charge", BooksAof.Beastmen.Uid),
            ("voidspace-stalkers-counter-in-melee", BooksAof.DaemonsOfLust.Uid), ("war-disciples-dangerous-terrain-debuff", BooksAof.ChangeDisciples.Uid),
            ("ratmen-clans-unique-hero", BooksAof.Beastmen.Uid), ("daemons-of-change-bounding", BooksAof.DaemonsOfChange.Uid),
            ("ratmen-clans-ravage", BooksAof.Beastmen.Uid), ("dark-elf-raiders-regenerative-strength", BooksAof.DarkElves.Uid),
            ("ratmen-clans-vanguard", BooksAof.ChangeDisciples.Uid), ("high-elf-fleets-highborn", BooksAof.HighElves.Uid),
            ("high-elf-fleets-highborn-charge", BooksAof.HighElves.Uid), ("lust-disciples-lustbound", BooksAof.DaemonsOfLust.Uid),
            ("plague-disciples-plaguebound", BooksAof.DaemonsOfPlague.Uid), ("saurian-starhosts-enhanced-primal", BooksAof.Saurians.Uid),
            ("goblin-reclaimers-enhanced-mischievous", BooksAof.Goblins.Uid), ("lust-disciples-enhanced-lustbound", BooksAof.DaemonsOfLust.Uid),
            ("ratmen-clans-enhanced-scurry", BooksAof.Ratmen.Uid), ("dark-elf-raiders-enhanced-harassing", BooksAof.DarkElves.Uid),
            ("high-elf-fleets-enhanced-highborn", BooksAof.HighElves.Uid), ("high-elf-fleets-enhanced-highborn-charge", BooksAof.HighElves.Uid),
            ("saurian-starhosts-bane-mark", BooksAof.GhostlyUndead.Uid), ("battle-brothers-bane-in-melee-aura", BooksAof.DeepSeaElves.Uid),
            ("change-disciples-bane", BooksAof.ChangeDisciples.Uid), ("battle-brothers-bane-when-shooting-aura", BooksAof.EternalWardens.Uid),
            ("human-inquisition-hit-and-run", BooksAof.DaemonsOfLust.Uid), ("daemons-of-lust-hit-and-run-fighter", BooksAof.DaemonsOfLust.Uid),
            ("infected-colonies-hit-and-run-shooter", BooksAof.Saurians.Uid), ("blessed-sisters-increased-shooting-range", BooksAof.Ratmen.Uid),
            ("alien-hives-increased-shooting-range-aura", BooksAof.HavocDwarves.Uid), ("eternal-dynasty-increased-shooting-range-mark", BooksAof.DuchiesOfVinci.Uid),
            ("dark-elf-raiders-lacerate", BooksAof.ChangeDisciples.Uid), ("blood-prime-brothers-melee-slayer", BooksAof.Beastmen.Uid),
            ("orc-marauders-piercing-fighter-aura", BooksAof.DaemonsOfWar.Uid), ("dark-elf-raiders-piercing-frenzy", BooksAof.DarkElves.Uid),
            ("daemons-of-war-piercing-shooter-aura", BooksAof.DaemonsOfWar.Uid), ("high-elf-fleets-piercing-spotter", BooksAof.DuchiesOfVinci.Uid),
            ("dwarf-guilds-precision-frenzy", BooksAof.Dwarves.Uid), ("infected-colonies-precision-growth", BooksAof.ChivalrousKingdoms.Uid),
            ("dao-union-precision-spotter", BooksAof.DuchiesOfVinci.Uid), ("robot-legions-rending-in-melee", BooksAof.DaemonsOfPlague.Uid),
            ("rebel-guerrillas-rending-in-melee-aura", BooksAof.DaemonsOfPlague.Uid), ("machine-cults-rending-when-shooting-aura", BooksAof.Halflings.Uid),
            ("custodian-brothers-shred-mark", BooksAof.Saurians.Uid), ("blessed-sisters-shred-in-melee-aura", BooksAof.HighElves.Uid),
            ("custodian-brothers-shred-when-shooting-aura", BooksAof.ChangeDisciples.Uid), ("infected-colonies-thrust-in-melee-aura", BooksAof.Goblins.Uid),
            ("custodian-brothers-unstoppable-in-melee", BooksAof.DaemonsOfChange.Uid),
            ("custodian-brothers-unstoppable-in-melee-aura", BooksAof.DaemonsOfChange.Uid),
            ("robot-legions-unstoppable-when-shooting-aura", BooksAof.DaemonsOfLust.Uid), ("dao-union-ranged-slayer", BooksAof.ChivalrousKingdoms.Uid),
            ("custodian-brothers-piercing-target", BooksAof.EternalWardens.Uid), ("blessed-sisters-precision-target", BooksAof.Saurians.Uid),
            ("ratmen-clans-takedown-strike", BooksAof.DarkElves.Uid), ("daemons-of-change-indirect-when-shooting-aura", BooksAof.DaemonsOfChange.Uid),
            ("daemons-of-war-defensive-frenzy", BooksAof.DaemonsOfWar.Uid), ("custodian-brothers-disintegrate", BooksAof.Beastmen.Uid),
            ("saurian-starhosts-evasive", BooksAof.OssifiedUndead.Uid), ("human-defense-force-fortified", BooksAof.ChivalrousKingdoms.Uid),
            ("soul-snatcher-cults-grounded-defense", BooksAof.VolcanicDwarves.Uid), ("dark-elf-raiders-harassing", BooksAof.DarkElves.Uid),
            ("war-disciples-melee-evasion", BooksAof.Beastmen.Uid), ("human-inquisition-protected", BooksAof.DaemonsOfPlague.Uid),
            ("robot-legions-protection-feat", BooksAof.Saurians.Uid), ("ratmen-clans-scurry", BooksAof.Ratmen.Uid),
            ("jackals-shatter", BooksAof.KingdomOfAngels.Uid), ("jackals-shielded", BooksAof.DaemonsOfWar.Uid), ("dwarf-guilds-speed-debuff", BooksAof.Dwarves.Uid),
            ("orc-marauders-speed-feat", BooksAof.Orcs.Uid), ("war-disciples-steadfast", BooksAof.ChangeDisciples.Uid),
            ("high-elf-fleets-unwieldy-debuff", BooksAof.Ogres.Uid), ("eternal-dynasty-vengeance", BooksAof.DragonEmpire.Uid),
            ("battle-brothers-versatile-reach", BooksAof.SkyCityDwarves.Uid), ("daemons-of-plague-fortified-growth", BooksAof.DaemonsOfPlague.Uid),
            ("daemons-of-change-split", BooksAof.DaemonsOfChange.Uid), ("jackals-dodge", BooksAof.DarkElves.Uid),
            ("robot-legions-imprecise", BooksAof.ShadowStalkers.Uid), ("orc-marauders-precision-charge", BooksAof.Dwarves.Uid),
            ("alien-hives-predator", BooksAof.DragonEmpire.Uid), ("saurian-starhosts-predator-charging", BooksAof.DragonEmpire.Uid),
            ("orc-marauders-rending-mark", BooksAof.Orcs.Uid), ("battle-brothers-unstoppable-mark", BooksAof.EternalWardens.Uid),
            ("robot-legions-indirect-mark", BooksAof.DragonEmpire.Uid), ("orc-marauders-enhanced-ferocious-aura", BooksAof.Orcs.Uid),
            ("knight-prime-brothers-pierce-far", BooksAof.MummifiedUndead.Uid), ("knight-prime-brothers-pierce-near", BooksAof.MummifiedUndead.Uid),
            ("battle-brothers-smash", BooksAof.EternalWardens.Uid), ("eternal-dynasty-destructive", BooksAof.ShadowStalkers.Uid),
            ("daemons-of-plague-decimate", BooksAof.DaemonsOfPlague.Uid), ("havoc-brothers-scourge-melee", BooksAof.ChangeDisciples.Uid),
            ("change-disciples-scourge-morale", BooksAof.ChangeDisciples.Uid), ("human-inquisition-piercing-tag", BooksAof.HighElves.Uid),
            ("jackals-precision-tag", BooksAof.Beastmen.Uid), ("daemons-of-plague-ravage-aura", BooksAof.DaemonsOfPlague.Uid),
            ("human-inquisition-spell-drain", BooksAof.Beastmen.Uid), ("ratmen-clans-quick-throw", BooksAof.DragonEmpire.Uid),
            ("saurian-starhosts-bane-mark-regeneration", BooksAof.GhostlyUndead.Uid), ("wolf-brothers-unstoppable-mark-both", BooksAof.EternalWardens.Uid),
            ("alien-hives-predator-asks", BooksAof.DragonEmpire.Uid), ("jackals-mind-control", BooksAof.Beastmen.Uid),
            ("change-disciples-unpredictable", BooksAof.ChangeDisciples.Uid), ("elven-jesters-unpredictable", BooksAof.Beastmen.Uid),
            ("battle-brothers-versatile-expert", BooksAof.ChangeDisciples.Uid), ("knight-brothers-versatile-expert-ap", BooksAof.ChangeDisciples.Uid),
        ];

        /// <summary>The kept games whose rule AoF words otherwise (D): the 3.6 text's fragments and AoF's, applied to the check names.</summary>
        static readonly IReadOnlyDictionary<string, (string Old, string New)[]> RequoteAof = new Dictionary<string, (string Old, string New)[]>(StringComparer.Ordinal)
        {
            ["jackals-mind-control"] = [(MindControl36, MindControlAof)],
            ["change-disciples-unpredictable"] = [(Unpredictable36, UnpredictableAof)],
            ["elven-jesters-unpredictable"] = [(Unpredictable36, UnpredictableAof)],
            ["battle-brothers-versatile-expert"] = [(VersatileExpert36, VersatileExpertAof)],
            ["knight-brothers-versatile-expert-ap"] = [(VersatileExpert36, VersatileExpertAof)],
        };

        const string MindControl36 = "Units may only be moved once per round", MindControlAof = "Each unit may only be moved once per round";
        const string Unpredictable36 = "on a 1-3 they get AP(+1), and", UnpredictableAof = "on a 1-3 they get AP(+1) on their weapons, and";
        const string VersatileExpert36 = "either get AP(+1) when attacking, or get +1 to hit rolls when attacking",
            VersatileExpertAof = "either get AP(+1) on their weapons, or get +1 to hit rolls";

        /// <summary>The kept games whose 3.6 name with @aof-3.6 would pass the 56 characters a socket run's game name allows, by 3.6 name.</summary>
        static readonly IReadOnlyDictionary<string, string> RenameAof = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["wormhole-daemons-of-plague-precision-attacks-buff"] = "daemons-of-plague-precision-attacks-buff",
        };

        public static IReadOnlyDictionary<string, string> RenameAofRows => RenameAof;
        public static IReadOnlyList<(string Name, string Uid)> KeptAofRows => KeptAof;
        public static IReadOnlyDictionary<string, (string Old, string New)[]> RequoteAofRows => RequoteAof;

        /// <summary>A 3.6 army game under AoF 3.6.1 on an AoF book: its group and its first army's book are the AoF book's; scenario, dice and checks stay.</summary>
        static TestGame KeptOnAof((string Name, string Uid) kept)
        {
            var game = Army360.Value[kept.Name];
            if (!BooksAof.ByUid.ContainsKey(kept.Uid)) throw new InvalidOperationException($"'{kept.Name}': no AoF book {kept.Uid}");
            var requote = RequoteAof.GetValueOrDefault(kept.Name) ?? [];
            var name = KeptAofName(kept.Name);
            return game with
            {
                Name = name, Group = ArmyGroup(RuleSets.Aof36.Id, kept.Uid), Edition = RuleSets.Aof36.Id,
                Checks = [.. game.Checks.Select(c => Requoted(c, requote))],
                Scenario = game.Scenario with { Name = name, Armies = [game.Scenario.Armies[0] with { ArmyBook = kept.Uid }, .. game.Scenario.Armies.Skip(1)] },
            };
        }

        /// <summary>The check with each fragment of its name replaced.</summary>
        static GameCheck Requoted(GameCheck check, IReadOnlyList<(string Old, string New)> requote) =>
            check with { Name = requote.Aggregate(check.Name, (n, r) => n.Replace(r.Old, r.New, StringComparison.Ordinal)) };

        /// <summary>The 3.6 army games, the source of the kept ones, by name: built once, on first use (the lists are rebuilding properties, and a
        /// static field's initializer would run in no fixed order against the other partial files' fields).</summary>
        static readonly Lazy<IReadOnlyDictionary<string, TestGame>> Army360 = new(() => new[] { Army36, Army36A, Army36B, Army36C, Army36F, Army36G, Army36H,
            Army36H2, Army36I, Army36J, Army36K, Army36L, Army36M, Army36N, Army36P }.SelectMany(l => l).ToDictionary(g => g.Name, StringComparer.Ordinal));

        public static IReadOnlyList<TestGame> ArmyAof => [.. KeptAof.Select(KeptOnAof), .. SplitAof, .. PatternsAof];

        /// <summary>
        /// The 3.6 game goblin-reclaimers-mischief plays Mischievous and Unpredictable Shooter on one book, and no AoF book prints both (Mischievous:
        /// Goblins alone): each plays on its own here, on a book that prints it, Unpredictable Shooter quoting the AoF text (D).
        /// </summary>
        static IReadOnlyList<TestGame> SplitAof =>
        [
            Game(BooksAof.Goblins, "goblins-mischievous", Play.Shoots, ["Mischievous"], [R(1, "Mischievous"), R(2, "Mischievous")], [],
                [Rerolls("Mischievous", By("Mischievous", "Enhanced Mischievous"), [6], successOnly: false, SixesRerolled)]).InAof(),
            Game(BooksAof.DragonEmpire, "dragon-empire-unpredictable-shooter", Play.Shoots, ["Unpredictable Shooter"],
                [R(1, "Unpredictable Shooter"), R(2, "Unpredictable Shooter")], [],
                [Requoted(Unpredictable("Unpredictable Shooter"), [(Unpredictable36, UnpredictableAof)])]).InAof(),
            // Armor: Army Forge prints it as Defense now (the kept saurian-starhosts-defense), so no AoF book carries Armor; the entry stays for armies
            // imported before, played here on a book that printed it.
            Game(BooksAof.Beastmen, "beastmen-armor", Play.Shot, ["Armor"], [R(1, "Armor", 3)], [], [DefenseAt("Armor", 3, "\"Counts as having Defense X+.\" (X 3)")]).InAof(),
        ];
    }
}
