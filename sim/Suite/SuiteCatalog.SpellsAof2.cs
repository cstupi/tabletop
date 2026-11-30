namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    /// <summary>
    /// Age of Fantasy 3.6 spell table 2 of four (ten books each), keyed by the AoF book uid; SpellTablesAof merges the four. Books: Chivalrous
    /// Kingdoms, Giant Tribes, Dark Elves, Volcanic Dwarves, Giant Tribes Lust Disciples, Deep-Sea Elves, Dragon Empire, Havoc Warriors, Daemons of
    /// War, Dwarves. Each book's units cast its spells in the book's order (unit k the k-th spell); the checks are in SuiteCatalog.SpellsAof2.Checks.cs.
    /// </summary>
    static class SpellTablesAof2
    {
        const string Chivalrous = "FF4UemWHh60T1VRq", GiantTribes = "HjmV6_v6dmBmEdy7", DarkElves = "IKT625BeGZtF67EA", VolcanicDwarves = "Ir5XtqTM8JS3YEAJ",
            LustDisciples = "KAmoZbLcBoqrt6ZS", DeepSeaElves = "L1zCkfmeAongLj1X", DragonEmpire = "Lo39Hss3bevFj44V", HavocWarriors = "PGxKcq4R571OtwqD",
            DaemonsOfWar = "Q59-nh6A1AhRBrLR", Dwarves = "RJDq2ZD7wjlAcUVB";

        public static readonly Dictionary<string, SpellSetup> Setups = new(StringComparer.Ordinal)
        {
            // Targets with Regeneration: Bane (Searing Gaze) and Obliterate (Cleansing Light) ignore it.
            [Chivalrous] = new(TargetRules: [new(0, "Regeneration")]),
            [LustDisciples] = new(Rules: [new(0, "Lustbound")], TargetRules: [new(0, "Regeneration")]),
            // Darkest Abyss (unit 1) always at target unit 1, which Advances and shoots, so Sea Storm (unit 2) meets it neither Shaken nor Fatigued in
            // round 1. Target unit 2 charges, Fatigued once it has attacked in the round (AoF p.9), and Sea Storm meets it in round 2, after its charge
            // when that charge reached (the policy's charge move does not always). Every unit of the book's army has Wave-Step, which Power Wave's grant
            // boosts.
            [DeepSeaElves] = new(Rules: [new(0, "Wave-Step")], BlueAction: j => j switch { 1 => "Advance", 2 => "Charge", _ => "Rush" },
                Targets: new Dictionary<string, Func<string, IReadOnlyList<string>>> { ["Darkest Abyss"] = _ => [SpellGames.UnitName(SpellGames.TargetArmy, 1)] }),
            // Every unit of the book's army has Sturdy, which Rune of Protection's grant enhances; the targets Advance and shoot every round.
            [Dwarves] = new(Rules: [new(0, "Sturdy")], BlueAction: _ => "Advance"),
            // Brutal Massacre ("within 6"", unit 2) always at target unit 1, whose first Terrifying Fury test (unit 1, round 1) fails (Dice).
            [DaemonsOfWar] = new(Targets: new Dictionary<string, Func<string, IReadOnlyList<string>>> { ["Brutal Massacre"] = _ => [SpellGames.UnitName(SpellGames.TargetArmy, 1)] }),
        };

        static DiceFix Cast(string army, int unit, int ordinal) => new("casting", ordinal, [6], new RollKey(Actor: SpellGames.UnitName(army, unit)));

        /// <summary>A spell's morale tests (action "spell"): the first fails, the second passes; its caster passes its second cast too.</summary>
        static IReadOnlyList<DiceFix> MoraleBothAof2(string army, int caster) =>
            [new DiceFix("morale", 0, [1], new RollKey(Action: "spell")), new DiceFix("morale", 1, [6], new RollKey(Action: "spell")), Cast(army, caster, 1)];

        public static readonly Dictionary<string, IReadOnlyList<DiceFix>> Dice = new(StringComparer.Ordinal)
        {
            // Fire Ball's caster (unit 4) rolls a natural 6 on its first hit die, which Surge turns into an extra hit.
            [GiantTribes] = [new DiceFix("hit", 0, [6], new RollKey(Actor: "Giant Tribes unit 4"))],
            // Black Bolt's first block (unit 2's first cast, one hit) fails; Blade Storm's caster (unit 6) passes every cast.
            [DarkElves] = [new DiceFix("defense", 0, [1], new RollKey(Actor: "Dark Elves unit 2")), Cast("Dark Elves", 6, 1), Cast("Dark Elves", 6, 2), Cast("Dark Elves", 6, 3)],
            [VolcanicDwarves] = MoraleBothAof2("Volcanic Dwarves", 1),
            // Overpowering Lash's caster (unit 6) passes every cast.
            [LustDisciples] = [Cast("Giant Tribes Lust Disciples", 6, 1), Cast("Giant Tribes Lust Disciples", 6, 2), Cast("Giant Tribes Lust Disciples", 6, 3)],
            // Sea Storm's caster (unit 2) passes its round 2 cast: the targets, done activating first in round 1, lead round 2, so target unit 2 has
            // charged before unit 2 casts at it.
            [DeepSeaElves] = [Cast("Deep-Sea Elves", 2, 1)],
            [DragonEmpire] = [new DiceFix("hit", 0, [6], new RollKey(Actor: "Dragon Empire unit 4"))],
            // Thorn Field's caster (unit 4) passes every cast.
            [HavocWarriors] = [Cast("Havoc Warriors", 4, 1), Cast("Havoc Warriors", 4, 2), Cast("Havoc Warriors", 4, 3)],
            // Terrifying Fury (unit 1) fails its round 1 test on target unit 1, which is Fatigued for the rest of the round, so Brutal Massacre (unit 2)
            // meets it Fatigued that round; Terrifying Fury's round 2 test, on target unit 2, passes. Brutal Massacre passes its round 2 cast, which meets
            // target unit 1 neither Shaken nor Fatigued once its idle activation has ended Shaken (AoF p.10), when that activation came first.
            [DaemonsOfWar] = [.. MoraleBothAof2("Daemons of War", 1), Cast("Daemons of War", 2, 1)],
            // Rune of Protection's caster (unit 3) and Rune of Cleaving's (unit 6) pass every cast.
            [Dwarves] = [Cast("Dwarves", 3, 1), Cast("Dwarves", 3, 2), Cast("Dwarves", 3, 3), Cast("Dwarves", 6, 1), Cast("Dwarves", 6, 2), Cast("Dwarves", 6, 3)],
        };

        static (Func<HitCaseAof2, bool>, string) Failed => (h => FailedAof2(h) > 0, "failed a block");
        static (Func<HitCaseAof2, bool>, string) Rolled(int face) => (h => h.Blocks.Any(r => r.Roll.Dice.Any(d => d.Raw == face)), $"rolled a {face} to block");

        public static readonly Dictionary<string, IReadOnlyList<GameCheck>> Checks = new(StringComparer.Ordinal)
        {
            [Chivalrous] =
            [
                Exact(ProtectionOfTheHuntressCheckAof2, ["Protection of the Huntress"], q => GrantOnceAof2(q, "Protection of the Huntress", friendly: true, most: 1)),
                Exact(SearingGazeCheckAof2, ["Searing Gaze"], q => HitsAof2(q, "Searing Gaze", 3, rule: BaneAof2, need: Failed)),
                Exact(CurseOfTheHuntressCheckAof2, ["Curse of the Huntress"], q => GrantOnceAof2(q, "Curse of the Huntress", friendly: false, most: 2)),
                Exact(WrathOfTheHuntressCheckAof2, ["Wrath of the Huntress"], q => HitsAof2(q, "Wrath of the Huntress", 4, ap: 2)),
                Exact(GreatHuntCheckAof2, ["Great Hunt"], q => GrantOnceAof2(q, "Great Hunt", friendly: true, most: 3)),
                Exact(CleansingLightCheckAof2, ["Cleansing Light"], q => HitsAof2(q, "Cleansing Light", 3, ap: 3, model: true, rule: ObliterateAof2, need: Failed)),
            ],
            [GiantTribes] =
            [
                Exact(AuraOfHeroismCheckAof2, ["Aura of Heroism (Giant Tribes)"], q => GrantOnceAof2(q, "Aura of Heroism (Giant Tribes)", friendly: true, most: 1)),
                Exact(SpiritLeechCheckAof2, ["Spirit Leech"], q => HitsAof2(q, "Spirit Leech", 2, ap: 1, model: true)),
                Exact(MagicTargetingCheckAof2, ["Magic Targeting"], q => GrantOnceAof2(q, "Magic Targeting", friendly: false, most: 2)),
                Exact(FireBallCheckAof2, ["Fire Ball (Giant Tribes)"], q => RolledHits(q, "Fire Ball (Giant Tribes)", 4, 0)),
                Exact(ElementalFormCheckAof2, ["Elemental Form"], q => GrantOnceAof2(q, "Elemental Form", friendly: true, most: 3)),
                Exact(BloodHexCheckAof2, ["Blood Hex"], q => HitsAof2(q, "Blood Hex", 9)),
            ],
            [DarkElves] =
            [
                Exact(DarkIsleSpiritCheckAof2, ["Dark Isle Spirit"], q => GrantOnceAof2(q, "Dark Isle Spirit", friendly: true, most: 1)),
                Exact(BlackBoltCheckAof2, ["Black Bolt"], q => HitsAof2(q, "Black Bolt", 1, ap: 2, rule: DeadlyAof2, need: Failed)),
                Exact(WorldOfPainCheckAof2, ["World of Pain"], q => GrantOnceAof2(q, "World of Pain", friendly: false, most: 2)),
                Exact(StormWaveCheckAof2, ["Storm Wave"], q => HitsAof2(q, "Storm Wave", 2, blast: 3)),
                Exact(HealingWindsCheckAof2, ["Healing Winds"], q => GrantOnceAof2(q, "Healing Winds", friendly: true, most: 3)),
                Exact(BladeStormCheckAof2, ["Blade Storm"], q => HitsAof2(q, "Blade Storm", 6, rule: (_, h) => RerollsAof2(h, Six), need: Rolled(6))),
            ],
            [VolcanicDwarves] =
            [
                Exact(SearingHeatCheckAof2, ["Searing Heat"], q => FatiguedAof2(q, "Searing Heat")),
                Exact(LavaBoltsCheckAof2, ["Lava Bolts"], q => HitsAof2(q, "Lava Bolts", 2, ap: 1, model: true)),
                Exact(AuricFuryCheckAof2, ["Auric Fury"], q => GrantOnceAof2(q, "Auric Fury", friendly: true, most: 2)),
                Exact(SuffocatingAshesCheckAof2, ["Suffocating Ashes"], q => HitsAof2(q, "Suffocating Ashes", 4)),
                Exact(SeismicShiftCheckAof2, ["Seismic Shift"], q => GrantOnceAof2(q, "Seismic Shift", friendly: true, most: 3)),
                // No terrain on the table: Demolish's AP(+1) never applies.
                Exact(FireStormCheckAof2, ["Fire Storm"], q => HitsAof2(q, "Fire Storm", 6)),
            ],
            [LustDisciples] =
            [
                Exact(CombatEcstasyCheckAof2, ["Combat Ecstasy"], q => GrantOnceAof2(q, "Combat Ecstasy", friendly: false, most: 1)),
                Exact(TotalSeizureCheckAof2, ["Total Seizure"], q => HitsAof2(q, "Total Seizure", 2, ap: 1, model: true)),
                Exact(LustBoonCheckAof2, ["Lust Boon"], LustBoonAof2),
                Exact(BeautifulPainCheckAof2, ["Beautiful Pain"], q => HitsAof2(q, "Beautiful Pain", 4, rule: ObliterateAof2, need: Failed)),
                Exact(BlissfulDanceCheckAof2, ["Blissful Dance"], q => GrantOnceAof2(q, "Blissful Dance", friendly: true, most: 3)),
                Exact(OverpoweringLashCheckAof2, ["Overpowering Lash"], q => HitsAof2(q, "Overpowering Lash", 6, rule: ShredAof2, need: Rolled(1))),
            ],
            [DeepSeaElves] =
            [
                Exact(DarkestAbyssCheckAof2, ["Darkest Abyss"], DarkestAbyssAof2),
                Exact(SeaStormCheckAof2, ["Sea Storm"], q => HitsAof2(q, "Sea Storm", 1, blast: 3, rule: ReapAof2, need: (h => !ShakenOrFatiguedAof2(q, h), "neither Shaken nor Fatigued"))),
                Exact(PowerWaveCheckAof2, ["Power Wave"], q => GrantOnceAof2(q, "Power Wave", friendly: true, most: 2) ?? BoostedMove(q, "Power Wave", "Wave-Step")),
                Exact(CrushingPressureCheckAof2, ["Crushing Pressure"], q => HitsAof2(q, "Crushing Pressure", 4, ap: 2)),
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
                Exact(DragonFireCheckAof2, ["Dragon Fire"], q => HitsAof2(q, "Dragon Fire", 9)),
            ],
            [HavocWarriors] =
            [
                Exact(CursedStrideCheckAof2, ["Cursed Stride"], CursedStride36),
                Exact(ImpalingSpikeCheckAof2, ["Impaling Spike"], q => HitsAof2(q, "Impaling Spike", 2, ap: 1, model: true)),
                Exact(DarkShieldingCheckAof2, ["Dark Shielding"], q => GrantOnceAof2(q, "Dark Shielding", friendly: true, most: 2)),
                Exact(ThornFieldCheckAof2, ["Thorn Field"], q => HitsAof2(q, "Thorn Field", 4, rule: ScourgeAof2, need: Rolled(1))),
                Exact(HavocBoostCheckAof2, ["Havoc Boost"], q => GrantOnceAof2(q, "Havoc Boost", friendly: true, most: 3)),
                Exact(BarbedChainsCheckAof2, ["Barbed Chains"], q => HitsAof2(q, "Barbed Chains", 6)),
            ],
            [DaemonsOfWar] =
            [
                Exact(TerrifyingFuryCheckAof2, ["Terrifying Fury"], q => FatiguedAof2(q, "Terrifying Fury")),
                Exact(BrutalMassacreCheckAof2, ["Brutal Massacre"], q => HitsAof2(q, "Brutal Massacre", 3, ap: null, rule: PurgeAof2, need: (h => ShakenOrFatiguedAof2(q, h), "Shaken or Fatigued"))),
                Exact(FieryProtectionCheckAof2, ["Fiery Protection"], q => GrantOnceAof2(q, "Fiery Protection", friendly: true, most: 2)),
                Exact(HeadtakerStrikeCheckAof2, ["Headtaker Strike"], q => HitsAof2(q, "Headtaker Strike", 4, ap: 2)),
                Exact(WarBoonCheckAof2, ["War Boon"], q => GrantOnceAof2(q, "War Boon", friendly: true, most: 3)),
                Exact(FlameOfDestructionCheckAof2, ["Flame of Destruction"], q => HitsAof2(q, "Flame of Destruction", 3, blast: 3)),
            ],
            [Dwarves] =
            [
                Exact(RuneOfSpiteCheckAof2, ["Rune of Spite"], RuneOfSpiteAof2),
                Exact(RuneOfBreakingCheckAof2, ["Rune of Breaking"], q => HitsAof2(q, "Rune of Breaking", 2, ap: 1, model: true)),
                Exact(RuneOfProtectionCheckAof2, ["Rune of Protection"], RuneOfProtectionAof2),
                Exact(RuneOfSmitingCheckAof2, ["Rune of Smiting"], q => HitsAof2(q, "Rune of Smiting", 2, blast: 3)),
                Exact(RuneOfBattleCheckAof2, ["Rune of Battle"], q => GrantOnceAof2(q, "Rune of Battle", friendly: true, most: 3)),
                Exact(RuneOfCleavingCheckAof2, ["Rune of Cleaving"], q => HitsAof2(q, "Rune of Cleaving", 6, rule: ScourgeAof2, need: Rolled(1))),
            ],
        };
    }
}
