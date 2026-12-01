namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    /// <summary>
    /// Age of Fantasy 3.6 spell table 2 of four (ten books each), keyed by the AoF book uid; SpellTablesAof merges the four. Books: Chivalrous
    /// Kingdoms, Giant Tribes, Dark Elves, Volcanic Dwarves, Giant Tribes Lust Disciples, Deep-Sea Elves, Dragon Empire, Havoc Warriors, Daemons of
    /// War, Dwarves. Each book's units cast its spells in the book's order (unit k the k-th spell) unless First reorders it; the checks are in
    /// SuiteCatalog.SpellsAof2.Checks.cs. Each book keys one hit spell's first blocks to fail, so its wounds are counted on a known roll.
    /// </summary>
    static class SpellTablesAof2
    {
        const string Chivalrous = "FF4UemWHh60T1VRq", GiantTribes = "HjmV6_v6dmBmEdy7", DarkElves = "IKT625BeGZtF67EA", VolcanicDwarves = "Ir5XtqTM8JS3YEAJ",
            LustDisciples = "KAmoZbLcBoqrt6ZS", DeepSeaElves = "L1zCkfmeAongLj1X", DragonEmpire = "Lo39Hss3bevFj44V", HavocWarriors = "PGxKcq4R571OtwqD",
            DaemonsOfWar = "Q59-nh6A1AhRBrLR", Dwarves = "RJDq2ZD7wjlAcUVB";

        static Func<string, IReadOnlyList<string>> TargetUnit(int j) => _ => [SpellGames.UnitName(SpellGames.TargetArmy, j)];

        public static readonly Dictionary<string, SpellSetup> Setups = new(StringComparer.Ordinal)
        {
            // Targets with Regeneration: Bane (Searing Gaze) and Obliterate (Cleansing Light, Beautiful Pain) ignore it, Wrath of the Huntress's and
            // Total Seizure's wounds roll it.
            [Chivalrous] = new(TargetRules: [new(0, "Regeneration")]),
            [LustDisciples] = new(Rules: [new(0, "Lustbound")], TargetRules: [new(0, "Regeneration")]),
            // Order: Crushing Pressure (unit 1, always at target unit 1), Sea Storm (unit 2), Darkest Abyss (unit 3, always at target unit 3, which
            // Advances and shoots), Power Wave, High Tide, Erode Soul. Single-wound targets: Crushing Pressure's keyed blocks take target unit 1 to
            // one model of three, its keyed Morale Test fails (AoF p.10), and Sea Storm meets it Shaken in round 1 (a Shaken unit can only be idle, so the
            // script activates the other targets first); Sea Storm's round 2 cast meets target unit 2, untouched. Every unit of the book's army has
            // Wave-Step, which Power Wave's grant boosts.
            [DeepSeaElves] = new(First: ["Crushing Pressure", "Sea Storm"], TargetTough: 1, Rules: [new(0, "Wave-Step")],
                BlueAction: j => j == 3 ? "Advance" : "Rush",
                Targets: new Dictionary<string, Func<string, IReadOnlyList<string>>> { ["Crushing Pressure"] = TargetUnit(1), ["Darkest Abyss"] = TargetUnit(3) }),
            // Rune of Protection (unit 1) on its own unit from round 1, then Rune of Cleaving (unit 2) at five single-wound models a unit, as 3.6's Smiting Rune
            // game, at Defense 2+ so the units last and keep shooting. Every unit of the book's army has Sturdy, which Rune of Protection's grant enhances;
            // every spare token on the roll, so no unit has tokens left for a second try at another spell (a try the script does not name);
            // the targets Advance and shoot every round, target unit 2 at unit 1 (Aim): target unit 1 activates before it whichever side starts a round, so
            // unit 1 has Advanced and cast before target unit 2 shoots it, and it blocks holding the grant after moving. Units 1 and 3 shoot units 5 and 6.
            [Dwarves] = new(Bonus: 6, First: ["Rune of Protection", "Rune of Cleaving"], TargetModels: 5, TargetTough: 1, TargetDefense: 2, Rules: [new(0, "Sturdy")], BlueAction: _ => "Advance",
                Aim: shooter => shooter == SpellGames.UnitName(SpellGames.TargetArmy, 2) ? "Dwarves unit 1" : shooter == SpellGames.UnitName(SpellGames.TargetArmy, 1) ? "Dwarves unit 5" : "Dwarves unit 6"),
            // Black Bolt ("within 6"", unit 2) reaches target unit 1 alone, of Tough(2) models: its keyed failed block's 3 wounds kill a model with one to spare.
            // Blade Storm's re-rolled 6 is held by its repeated game (SuiteCatalog.SpellsAof.Repeated.cs).
            [DarkElves] = new(TargetToughOf: j => j == 1 ? 2 : 6),
            // Terrifying Fury (unit 1) and Brutal Massacre ("within 6"", unit 2) always at target unit 1. Every spare token on the roll, so no unit has tokens
            // left for a second try at another spell (a try the script does not name), and the spell tests are Terrifying Fury's alone.
            [DaemonsOfWar] = new(Bonus: 6, Targets: new Dictionary<string, Func<string, IReadOnlyList<string>>> { ["Terrifying Fury"] = TargetUnit(1), ["Brutal Massacre"] = TargetUnit(1) }),
        };

        static DiceFix Cast(string army, int unit, int ordinal) => new("casting", ordinal, [6], new RollKey(Actor: SpellGames.UnitName(army, unit)));

        /// <summary>Unit k's first block roll (its first cast's first target's) set to the faces, no more faces than the roll has dice.</summary>
        static DiceFix Block(string army, int unit, params int[] faces) => new("defense", 0, faces, new RollKey(Actor: SpellGames.UnitName(army, unit)));

        /// <summary>A spell's morale tests (action "spell"): the first and the second set to the faces; its caster passes its second cast too.</summary>
        static IReadOnlyList<DiceFix> MoraleBothAof2(string army, int caster, int first, int second) =>
            [new DiceFix("morale", 0, [first], new RollKey(Action: "spell")), new DiceFix("morale", 1, [second], new RollKey(Action: "spell")), Cast(army, caster, 1)];

        public static readonly Dictionary<string, IReadOnlyList<DiceFix>> Dice = new(StringComparer.Ordinal)
        {
            // Searing Gaze (unit 2), Wrath of the Huntress (unit 4) and Cleansing Light (unit 6) fail their first blocks.
            [Chivalrous] = [Block("Chivalrous Kingdoms", 2, 1, 1, 6), Block("Chivalrous Kingdoms", 4, 1, 1, 6, 6), Block("Chivalrous Kingdoms", 6, 1, 6, 6)],
            // Fire Ball's caster (unit 4) rolls a natural 6 on its first hit die, which Surge turns into an extra hit; Blood Hex (unit 6) fails blocks.
            [GiantTribes] = [new DiceFix("hit", 0, [6], new RollKey(Actor: "Giant Tribes unit 4")), Block("Giant Tribes", 6, 1, 1, 6)],
            // Black Bolt's first block (unit 2's first cast, one hit) fails; Blade Storm's caster (unit 6) passes every cast.
            [DarkElves] = [Block("Dark Elves", 2, 1), Cast("Dark Elves", 6, 1), Cast("Dark Elves", 6, 2), Cast("Dark Elves", 6, 3)],
            // Searing Heat (unit 1): the first test fails, the second passes. Suffocating Ashes (unit 4) fails blocks.
            [VolcanicDwarves] = [.. MoraleBothAof2("Volcanic Dwarves", 1, 1, 6), Block("Volcanic Dwarves", 4, 1, 1, 6)],
            // Total Seizure (unit 2), Beautiful Pain (unit 4) and Overpowering Lash (unit 6) fail their first blocks, Overpowering Lash's on two 1s.
            [LustDisciples] = [Block("Giant Tribes Lust Disciples", 2, 1, 1), Block("Giant Tribes Lust Disciples", 4, 1, 1, 6, 6),
                Block("Giant Tribes Lust Disciples", 6, 1, 1, 6, 6, 6, 6)],
            // Crushing Pressure's first blocks (unit 1, at target unit 1) two failures: two of its three models fall; its Morale Test fails. Sea Storm
            // (unit 2) passes its round 2 cast.
            [DeepSeaElves] = [Block("Deep-Sea Elves", 1, 1, 1, 6, 6), new DiceFix("morale", 0, [1], new RollKey(Actor: "Targets unit 1")), Cast("Deep-Sea Elves", 2, 1)],
            // Astral Storm's caster (unit 4) rolls a natural 6 on its first hit die; Dragon Fire (unit 6) fails blocks.
            [DragonEmpire] = [new DiceFix("hit", 0, [6], new RollKey(Actor: "Dragon Empire unit 4")), Block("Dragon Empire", 6, 1, 1, 6)],
            // Thorn Field's first blocks (unit 4) one 1 and three 6s; Barbed Chains (unit 6) fails blocks.
            [HavocWarriors] = [Block("Havoc Warriors", 4, 1, 6, 6, 6), Block("Havoc Warriors", 6, 1, 1, 6)],
            // Terrifying Fury (unit 1) passes its round 1 test on target unit 1, where Brutal Massacre (unit 2) meets it neither Shaken nor Fatigued;
            // its round 2 cast fails the test there, so Brutal Massacre's round 2 cast meets it Fatigued (AoF p.9 consequence). Headtaker Strike (unit
            // 4) fails blocks.
            [DaemonsOfWar] = [.. MoraleBothAof2("Daemons of War", 1, 6, 1), Cast("Daemons of War", 2, 1), Block("Daemons of War", 4, 1, 1, 6, 6)],
            // Rune of Cleaving's first blocks (unit 2) one 1 and five 6s: one wound leaves 4 of 5 models, the 1's 2 counted wounds leave 2, so the
            // target takes a Morale Test. Rune of Protection's caster (unit 1) passes its round 2 cast.
            [Dwarves] = [Block("Dwarves", 2, 1, 6, 6, 6, 6, 6), Cast("Dwarves", 1, 1)],
        };

        static (Func<HitCaseAof, bool>, string) Failed => (h => FailedAof(h) > 0, "failed a block");
        static (Func<HitCaseAof, bool>, string) KillsWithWoundsToSpare(LogQueries q) => (h => KilledWithSpareAof2(q, h), "killed a model with Deadly's wounds to spare");
        static (Func<HitCaseAof, bool>, string) KeyedOne => (h => h.Blocks.Any(r => r.Edited && r.Dice.Any(d => d.Raw == 1)), "with a keyed 1 to block");
        static (Func<HitCaseAof, bool>, string) Regenerated(LogQueries q) => (h => RegeneratedAof2(q, h), "rolled Regeneration against its wounds");
        static (Func<HitCaseAof, bool>, string) Affected(LogQueries q) => (h => ShakenOrFatiguedAof(q, h), "Shaken or Fatigued");
        static (Func<HitCaseAof, bool>, string) Unaffected(LogQueries q) => (h => !ShakenOrFatiguedAof(q, h), "neither Shaken nor Fatigued");

        public static readonly Dictionary<string, IReadOnlyList<GameCheck>> Checks = new(StringComparer.Ordinal)
        {
            [Chivalrous] =
            [
                Exact(ProtectionOfTheHuntressCheckAof2, ["Protection of the Huntress"], q => GrantOnceAof2(q, "Protection of the Huntress", friendly: true, most: 1)),
                Exact(SearingGazeCheckAof2, ["Searing Gaze"], q => HitsAof2(q, "Searing Gaze", 3, rules: [BaneAof], extra: NoRegenerationAof2, needs: [Failed])),
                Exact(CurseOfTheHuntressCheckAof2, ["Curse of the Huntress"], q => GrantOnceAof2(q, "Curse of the Huntress", friendly: false, most: 2)),
                Exact(WrathOfTheHuntressCheckAof2, ["Wrath of the Huntress"], q => HitsAof2(q, "Wrath of the Huntress", 4, ap: 2, needs: [Failed, Regenerated(q)])),
                Exact(GreatHuntCheckAof2, ["Great Hunt"], q => GrantOnceAof2(q, "Great Hunt", friendly: true, most: 3)),
                Exact(CleansingLightCheckAof2, ["Cleansing Light"], q => HitsAof2(q, "Cleansing Light", 3, ap: 3, model: true, rules: [ObliterateAof], extra: NoRegenerationAof2, needs: [Failed])),
            ],
            [GiantTribes] =
            [
                Exact(AuraOfHeroismCheckAof2, ["Aura of Heroism (Giant Tribes)"], q => GrantOnceAof2(q, "Aura of Heroism (Giant Tribes)", friendly: true, most: 1)),
                Exact(SpiritLeechCheckAof2, ["Spirit Leech"], q => HitsAof2(q, "Spirit Leech", 2, ap: 1, model: true)),
                Exact(MagicTargetingCheckAof2, ["Magic Targeting"], q => GrantOnceAof2(q, "Magic Targeting", friendly: false, most: 2)),
                Exact(FireBallCheckAof2, ["Fire Ball (Giant Tribes)"], q => RolledHits(q, "Fire Ball (Giant Tribes)", 4, 0)),
                Exact(ElementalFormCheckAof2, ["Elemental Form"], q => GrantOnceAof2(q, "Elemental Form", friendly: true, most: 3)),
                Exact(BloodHexCheckAof2, ["Blood Hex"], q => HitsAof2(q, "Blood Hex", 9, needs: [Failed])),
            ],
            [DarkElves] =
            [
                Exact(DarkIsleSpiritCheckAof2, ["Dark Isle Spirit"], q => GrantOnceAof2(q, "Dark Isle Spirit", friendly: true, most: 1)),
                Exact(BlackBoltCheckAof2, ["Black Bolt"], q => HitsAof2(q, "Black Bolt", 1, ap: 2, rules: [DeadlyAof(kills: false)], extra: DeadlyAof2, needs: [Failed, KillsWithWoundsToSpare(q)])),
                Exact(WorldOfPainCheckAof2, ["World of Pain"], q => GrantOnceAof2(q, "World of Pain", friendly: false, most: 2)),
                Exact(StormWaveCheckAof2, ["Storm Wave"], q => HitsAof2(q, "Storm Wave", 2, rules: [BlastAof2])),
                Exact(HealingWindsCheckAof2, ["Healing Winds"], q => GrantOnceAof2(q, "Healing Winds", friendly: true, most: 3)),
                Exact(BladeStormCheckAof2, ["Blade Storm"], q => HitsAof2(q, "Blade Storm", 6, rules: [LacerateAof])),
            ],
            [VolcanicDwarves] =
            [
                Exact(SearingHeatCheckAof2, ["Searing Heat"], q => TerrifyingFury(q, "Searing Heat")),
                Exact(LavaBoltsCheckAof2, ["Lava Bolts"], q => HitsAof2(q, "Lava Bolts", 2, ap: 1, model: true)),
                Exact(AuricFuryCheckAof2, ["Auric Fury"], q => GrantOnceAof2(q, "Auric Fury", friendly: true, most: 2)),
                Exact(SuffocatingAshesCheckAof2, ["Suffocating Ashes"], q => HitsAof2(q, "Suffocating Ashes", 4, needs: [Failed])),
                Exact(SeismicShiftCheckAof2, ["Seismic Shift"], q => GrantOnceAof2(q, "Seismic Shift", friendly: true, most: 3)),
                // No terrain on the table: Demolish's AP(+1) never applies.
                Exact(FireStormCheckAof2, ["Fire Storm"], q => HitsAof2(q, "Fire Storm", 6)),
            ],
            [LustDisciples] =
            [
                Exact(CombatEcstasyCheckAof2, ["Combat Ecstasy"], q => GrantOnceAof2(q, "Combat Ecstasy", friendly: false, most: 1)),
                Exact(TotalSeizureCheckAof2, ["Total Seizure"], q => HitsAof2(q, "Total Seizure", 2, ap: 1, model: true, needs: [Failed, Regenerated(q)])),
                Exact(LustBoonCheckAof2, ["Lust Boon"], LustBoonAof2),
                Exact(BeautifulPainCheckAof2, ["Beautiful Pain"], q => HitsAof2(q, "Beautiful Pain", 4, rules: [ObliterateAof], extra: NoRegenerationAof2, needs: [Failed])),
                Exact(BlissfulDanceCheckAof2, ["Blissful Dance"], q => GrantOnceAof2(q, "Blissful Dance", friendly: true, most: 3)),
                Exact(OverpoweringLashCheckAof2, ["Overpowering Lash"], q => HitsAof2(q, "Overpowering Lash", 6, rules: [ShredAof], needs: [KeyedOne])),
            ],
            [DeepSeaElves] =
            [
                Exact(DarkestAbyssCheckAof2, ["Darkest Abyss"], DarkestAbyssAof2),
                Exact(SeaStormCheckAof2, ["Sea Storm"], q => HitsAof2(q, "Sea Storm", 1, rules: [BlastAof2, ReapAof with { Need = [] }], needs: [Affected(q), Unaffected(q)])),
                Exact(PowerWaveCheckAof2, ["Power Wave"], q => GrantOnceAof2(q, "Power Wave", friendly: true, most: 2) ?? BoostedMove(q, "Power Wave", "Wave-Step")),
                Exact(CrushingPressureCheckAof2, ["Crushing Pressure"], q => HitsAof2(q, "Crushing Pressure", 4, ap: 2, needs: [Failed])),
                Exact(HighTideCheckAof2, ["High Tide"], q => GrantOnceAof2(q, "High Tide", friendly: true, most: 3)),
                Exact(ErodeSoulCheckAof2, ["Erode Soul"], q => HitsAof2(q, "Erode Soul", 3, ap: 4, model: true)),
            ],
            [DragonEmpire] =
            [
                Exact(SpiritWindCheckAof2, ["Spirit Wind"], q => GrantOnceAof2(q, "Spirit Wind", friendly: true, most: 1)),
                Exact(BlazingStarlightCheckAof2, ["Blazing Starlight"], q => HitsAof2(q, "Blazing Starlight", 2, model: true)),
                Exact(AncestralGuidanceCheckAof2, ["Ancestral Guidance"], q => GrantOnceAof2(q, "Ancestral Guidance", friendly: false, most: 2)),
                Exact(AstralStormCheckAof2, ["Astral Storm"], q => RolledHits(q, "Astral Storm", 4, 0)),
                Exact(JadeClawsCheckAof2, ["Jade Claws"], q => GrantOnceAof2(q, "Jade Claws", friendly: true, most: 3)),
                Exact(DragonFireCheckAof2, ["Dragon Fire"], q => HitsAof2(q, "Dragon Fire", 9, needs: [Failed])),
            ],
            [HavocWarriors] =
            [
                Exact(CursedStrideCheckAof2, ["Cursed Stride"], CursedStride36),
                Exact(ImpalingSpikeCheckAof2, ["Impaling Spike"], q => HitsAof2(q, "Impaling Spike", 2, ap: 1, model: true)),
                Exact(DarkShieldingCheckAof2, ["Dark Shielding"], q => GrantOnceAof2(q, "Dark Shielding", friendly: true, most: 2)),
                Exact(ThornFieldCheckAof2, ["Thorn Field"], q => HitsAof2(q, "Thorn Field", 4, extra: (_, h) => ScourgeCounts(h.Blocks.Select(r => r.Step), "Thorn Field"), needs: [KeyedOne])),
                Exact(HavocBoostCheckAof2, ["Havoc Boost"], q => GrantOnceAof2(q, "Havoc Boost", friendly: true, most: 3)),
                Exact(BarbedChainsCheckAof2, ["Barbed Chains"], q => HitsAof2(q, "Barbed Chains", 6, needs: [Failed])),
            ],
            [DaemonsOfWar] =
            [
                Exact(TerrifyingFuryCheckAof2, ["Terrifying Fury"], q => TerrifyingFury(q, "Terrifying Fury")),
                Exact(BrutalMassacreCheckAof2, ["Brutal Massacre"], q => HitsAof2(q, "Brutal Massacre", 3, ap: 1, rules: [PurgeAof], needs: [Affected(q), Unaffected(q)])),
                Exact(FieryProtectionCheckAof2, ["Fiery Protection"], q => GrantOnceAof2(q, "Fiery Protection", friendly: true, most: 2)),
                Exact(HeadtakerStrikeCheckAof2, ["Headtaker Strike"], q => HitsAof2(q, "Headtaker Strike", 4, ap: 2, needs: [Failed])),
                Exact(WarBoonCheckAof2, ["War Boon"], q => GrantOnceAof2(q, "War Boon", friendly: true, most: 3)),
                Exact(FlameOfDestructionCheckAof2, ["Flame of Destruction"], q => HitsAof2(q, "Flame of Destruction", 3, rules: [BlastAof2])),
            ],
            [Dwarves] =
            [
                Exact(RuneOfSpiteCheckAof2, ["Rune of Spite"], RuneOfSpiteAof2),
                Exact(RuneOfBreakingCheckAof2, ["Rune of Breaking"], q => HitsAof2(q, "Rune of Breaking", 2, ap: 1, model: true)),
                Exact(RuneOfProtectionCheckAof2, ["Rune of Protection"], RuneOfProtectionAof2),
                Exact(RuneOfSmitingCheckAof2, ["Rune of Smiting"], q => HitsAof2(q, "Rune of Smiting", 2, rules: [BlastAof2])),
                Exact(RuneOfBattleCheckAof2, ["Rune of Battle"], q => GrantOnceAof2(q, "Rune of Battle", friendly: true, most: 3)),
                Exact(RuneOfCleavingCheckAof2, ["Rune of Cleaving"], q => HitsAof2(q, "Rune of Cleaving", 6, extra: (_, h) => ScourgeCounts(h.Blocks.Select(r => r.Step), "Rune of Cleaving"), needs: [KeyedOne, Failed]) ?? ScourgeMorale(q, "Rune of Cleaving")),
            ],
        };
    }
}
