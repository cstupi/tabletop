using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// Age of Fantasy 3.6 spell table 1: Eternal Wardens, Giant Tribes War Disciples, Halflings, Havoc Dwarves, Orcs, Sky-City Dwarves, Saurians, Change
/// Disciples, Daemons of Lust and Giant Tribes Plague Disciples, one exact check per spell (SuiteCatalog.SpellsAof1.Checks.cs), each quoting its AoF text.
/// </summary>
public static partial class SuiteCatalog
{
    /// <summary>Age of Fantasy 3.6 spell table 1 of four (ten books each), keyed by the AoF book uid; SpellTablesAof merges the four.</summary>
    static class SpellTablesAof1
    {
        const string Wardens = "Eternal Wardens", WarGiants = "Giant Tribes War Disciples", Halflings = "Halflings", Havoc = "Havoc Dwarves", Orcs = "Orcs",
            SkyCity = "Sky-City Dwarves", Saurians = "Saurians", Change = "Change Disciples", Lust = "Daemons of Lust", PlagueGiants = "Giant Tribes Plague Disciples";

        static string T(int j) => SpellGames.UnitName(SpellGames.TargetArmy, j);

        /// <summary>A once-grant spell's targets: the caster's unit, then the next two of its army (the count takes the first ones), the same every round.</summary>
        static IReadOnlyList<string> Own(string caster)
        {
            var next = SpellTables.NextUnit(caster)[0];
            return [caster, next, SpellTables.NextUnit(next)[0]];
        }

        /// <summary>An enemy once-grant's targets: target units 1, 2 and 3 in order, the first in reach first, the same every round.</summary>
        static IReadOnlyList<string> Enemies(string _) => [T(1), T(2), T(3)];

        static Dictionary<string, Func<string, IReadOnlyList<string>>> To(params (string Spell, Func<string, IReadOnlyList<string>> Targets)[] targets) =>
            targets.ToDictionary(t => t.Spell, t => t.Targets);

        // Each book's casting order puts unit k on its k-th spell (SpellGames.CastingOrder); the books' units stand at x = 3, 9 … 33 on y = 13, the
        // target units' rows round x = 6, 18 and 30 on y = 10. A once-grant spell aims the same units every round and its caster passes its second
        // cast, so the second cast meets targets already holding the first's grant.
        public static readonly Dictionary<string, SpellSetup> Setups = new(StringComparer.Ordinal)
        {
            // Thunder Clap (18") from unit 1 at x 3: target unit 1 (about 4") in rounds 1, 3 and 4, unit 2 (about 15") in round 2 (the default rotation),
            // so its hits come from both sides of 9".
            ["-MrGWaleoZR7pxIn"] = new(Bonus: 6, First: ["Thunder Clap"],
                Targets: To(("Warding Cloud", Own), ("Shock Attack", Enemies), ("Star Strike", Own))),
            // Terrifying Fury from unit 1 at target unit 1 in round 1 (its test fixed to fail: Shaken and Fatigued), then Brutal Massacre from unit 2,
            // whose 6" reaches target unit 1 alone.
            ["05ICj2EFntjZAPD9"] = new(Bonus: 6, Targets: To(("Fiery Protection", Own), ("War Boon", Own))),
            // Giant Shadow, then Nightmare Spirit, at target unit 1 in round 1: Tough(2) models, so Nightmare Spirit's four fixed failed blocks leave 1 of 3
            // and its Morale Test (fixed to pass) meets the -1. Cleansing Spirit (unit 3) then meets target unit 1 at half or less; in round 2 Nightmare
            // Spirit's two fixed failures destroy it, so Cleansing Spirit falls to target unit 2, untouched: over half, and Blast meets 3 models. Dark Forest
            // Spirit's one fixed failure ×3 outruns a Tough(2) model.
            ["0EXXlzFwAk3q1n5e"] = new(Bonus: 6, First: ["Giant Shadow", "Nightmare Spirit"], TargetTough: 2,
                Targets: To(("Giant Shadow", _ => [T(1)]), ("Nightmare Spirit", _ => [T(1)]), ("Cleansing Spirit", _ => [T(1), T(2)]),
                    ("Shortling Courage", Own), ("Luck of the Ancients", Own))),
            // Tough(2) targets: Rune of Lightning's three fixed failed blocks on one model kill it with a wound to spare.
            ["8siLk9I6-H8lk78b"] = new(Bonus: 6, TargetTough: 2,
                Targets: To(("Rune of Cracking", Enemies), ("Rune of Piercing", Own), ("Rune of Ashes", Own))),
            // Godly Smash (12") from unit 2 at x 9: target unit 1 (about 4") and, in round 2, unit 2 (about 8"). The targets' Sturdy with Enhanced Sturdy
            // always gives +1 to Defense, a positive modifier for Pierce to ignore.
            ["AQSDPFVL1DiNNnSU"] = new(Bonus: 6, First: ["Evil Gaze", "Godly Smash"], TargetRules: [new(0, "Sturdy"), new(0, "Enhanced Sturdy")],
                Targets: To(("Evil Gaze", Own), ("Magic Fists", Enemies), ("Way-Clan Chant", Own))),
            // Caster(2) targets hold 2 spell tokens a model for Aether-Cloud Rune to take. Aether Shock (unit 2) and Thunder Shock (unit 6) at target unit 2
            // of Tough(2) models, Lightning Shock (unit 5, 6") reaching target unit 3 alone: Aether Shock's round-1 blocks are three 6s (3 of 3 models left),
            // Thunder Shock's two failed 1s deal 2 wounds and 2 from Shred (1 of 3 left), so Aether Shock's round-2 cast meets the unit at half or less.
            ["AcDXPPXmWrgHChlS"] = new(Bonus: 6, First: ["Aether-Cloud Rune", "Aether Shock", "Wind Rune", "Tinkering Rune"], TargetRules: [new(0, "Caster", 2)], TargetTough: 2,
                Targets: To(("Aether Shock", _ => [T(2)]), ("Thunder Shock", _ => [T(2)]), ("Wind Rune", Own), ("Tinkering Rune", Own))),
            // Defense 3+ targets: Puncture's line.
            ["BubhE1kUpgYbqZvW"] = new(Bonus: 6, TargetDefense: 3,
                Targets: To(("Fateful Guidance", Own), ("Poison Mist", Enemies), ("Primordial Roar", Own))),
            // Caster(2) targets for Shifting Form; Breath of Change on its caster's own unit every round.
            ["CNOmkR5Q2C7Dc4Nm"] = new(Bonus: 6, TargetRules: [new(0, "Caster", 2)],
                Targets: To(("Breath of Change", caster => [caster]), ("Change Boon", Own))),
            ["CuyCCyZTIHo5rc0Z"] = new(Bonus: 6, Targets: To(("Combat Ecstasy", Enemies), ("Lust Boon", Own), ("Blissful Dance", Own))),
            // Aura of Pestilence at target unit 1, which Rushes after unit 1's activation.
            // Rapid Putrefaction (unit 2) at target unit 1 of Tough(1) models: its round-1 blocks fixed to 6s (3 of 3 left), Rot Wave's (unit 4) to two
            // failures (1 of 3 left, its Morale Test fixed to pass), so Rapid Putrefaction's round-2 cast meets the unit at half or less. Plague
            // Malediction's three fixed failures outrun its Tough(1) model.
            ["EiBIYQlLB0-9V8W8"] = new(Bonus: 6, TargetTough: 1,
                Targets: To(("Aura of Pestilence", _ => [T(1)]), ("Rapid Putrefaction (Giant Tribes Plague Disciples)", Enemies), ("Rot Wave", _ => [T(1)]),
                    ("Blessed Virus", Own), ("Plague Boon", Own))),
        };

        // Declared before Dice: static initializers run in textual order.
        static readonly IReadOnlyList<DiceFix> SpellMorale =
            [new DiceFix("morale", 0, [1], new RollKey(Action: "spell")), new DiceFix("morale", 1, [6], new RollKey(Action: "spell"))];

        public static readonly Dictionary<string, IReadOnlyList<DiceFix>> Dice = new(StringComparer.Ordinal)
        {
            // Thunder Clap passes every cast; the once-grants pass their second; Lightning Bolt's first blocks hold a 1 and a 2 that fail.
            ["-MrGWaleoZR7pxIn"] = [PassAof1(Wardens, 1, 1), PassAof1(Wardens, 1, 2), PassAof1(Wardens, 1, 3), PassAof1(Wardens, 2, 1), PassAof1(Wardens, 3, 1),
                PassAof1(Wardens, 5, 1), BlocksAof1(Wardens, 6, 1, 2, 6, 6, 6, 6)],
            // Terrifying Fury's first test fails and its second passes (SpellMorale), its caster passing its second cast.
            ["05ICj2EFntjZAPD9"] = [.. SpellMorale, PassAof1(WarGiants, 1, 1), PassAof1(WarGiants, 3, 1), PassAof1(WarGiants, 5, 1)],
            // Nightmare Spirit's first blocks: four failures, its second two; target unit 1's first Morale Test a 6. Dark Forest Spirit's first blocks:
            // one failure.
            ["0EXXlzFwAk3q1n5e"] = [BlocksAof1(Halflings, 2, 1, 1, 1, 1, 6, 6, 6, 6, 6), BlocksAtAof1(Halflings, 2, 1, 1, 1, 6, 6, 6, 6, 6, 6, 6),
                PassAof1(Halflings, 2, 1), PassAof1(Halflings, 3, 1), MoraleAof1(1, 6), BlocksAof1(Halflings, 5, 1, 6),
                PassAof1(Halflings, 4, 1), PassAof1(Halflings, 6, 1)],
            ["8siLk9I6-H8lk78b"] = [BlocksAof1(Havoc, 6, 1, 1, 1), PassAof1(Havoc, 1, 1), PassAof1(Havoc, 3, 1), PassAof1(Havoc, 5, 1)],
            ["AQSDPFVL1DiNNnSU"] = [PassAof1(Orcs, 2, 1), PassAof1(Orcs, 1, 1), PassAof1(Orcs, 4, 1), PassAof1(Orcs, 5, 1)],
            // Aether Shock's first blocks: three 6s; Thunder Shock's: two failed 1s. The once-grants and Aether Shock pass their second casts.
            ["AcDXPPXmWrgHChlS"] = [BlocksAof1(SkyCity, 2, 6, 6, 6), BlocksAof1(SkyCity, 6, 1, 1, 6, 6, 6, 6), PassAof1(SkyCity, 2, 1), PassAof1(SkyCity, 3, 1),
                PassAof1(SkyCity, 4, 1)],
            // Serpent Egg passes every cast: 36 Bane blocks.
            ["BubhE1kUpgYbqZvW"] = [PassAof1(Saurians, 6, 1), PassAof1(Saurians, 6, 2), PassAof1(Saurians, 6, 3), PassAof1(Saurians, 1, 1),
                PassAof1(Saurians, 3, 1), PassAof1(Saurians, 5, 1), BlocksAof1(Saurians, 4, 1, 1, 1, 1)],
            ["CNOmkR5Q2C7Dc4Nm"] = [PassAof1(Change, 3, 1), PassAof1(Change, 5, 1)],
            // Beautiful Pain passes every cast: 16 Obliterate blocks.
            ["CuyCCyZTIHo5rc0Z"] = [PassAof1(Lust, 4, 1), PassAof1(Lust, 4, 2), PassAof1(Lust, 4, 3), PassAof1(Lust, 1, 1), PassAof1(Lust, 3, 1),
                PassAof1(Lust, 5, 1), BlocksAof1(Lust, 6, 1, 2, 6, 6, 6, 6)],
            // Rapid Putrefaction's first blocks: two 6s; Rot Wave's: two failures; target unit 1's first Morale Test a 6; Plague Malediction's first
            // blocks: three failures.
            ["EiBIYQlLB0-9V8W8"] = [BlocksAof1(PlagueGiants, 2, 6, 6), BlocksAof1(PlagueGiants, 4, 1, 1, 6, 6), MoraleAof1(1, 6), BlocksAof1(PlagueGiants, 6, 1, 1, 1),
                PassAof1(PlagueGiants, 2, 1), PassAof1(PlagueGiants, 3, 1), PassAof1(PlagueGiants, 5, 1)],
        };

        public static readonly Dictionary<string, IReadOnlyList<GameCheck>> Checks = new(StringComparer.Ordinal)
        {
            ["-MrGWaleoZR7pxIn"] =
            [
                GrantsAof1("Warding Cloud", "Warding Cloud", "Pick one friendly unit within 12\", which gets Enhanced Warden once (next time the effect would apply).", true, 1),
                HitsAof1("Thunder Clap", "Thunder Clap", "Pick one enemy unit within 18\" in line of sight, which takes 2 hits with AP(1) and Smash.", 2, 1, SmashAof1(18)),
                GrantsAof1("Shock Attack", "Shock Attack", "Pick up to two enemy units within 18\" in line of sight, which friendly units gets Unstoppable on their weapons when shooting against once (next time the effect would apply).", false, 2),
                HitsAof1("Heavy Storm", "Heavy Storm", "Pick up to two enemy units within 9\", which take 4 hits each.", 4, 0),
                GrantsAof1("Star Strike", "Star Strike", "Pick up to three friendly units within 18\", which get Unpredictable Fighter once (next time the effect would apply).", true, 3),
                HitsAof1("Lightning Bolt (Eternal Wardens)", "Lightning Bolt", "Pick one enemy unit within 18\" in line of sight, which takes 6 hits with Shred.", 6, 0, ShredAof1),
            ],
            ["05ICj2EFntjZAPD9"] =
            [
                Exact(FatiguedCheckAof1, ["Terrifying Fury"], TerrifyingFury),
                HitsAof1("Brutal Massacre", "Brutal Massacre", "Pick one enemy unit within 6\", which takes 3 hits with AP(1) and Purge.", 3, 1, PurgeAof1 with
                    { Need = [("at a Shaken or Fatigued unit", (q, c) => ShakenOrFatiguedAof1(q, c, c.Hit.Seq))] }),
                GrantsAof1("Fiery Protection", "Fiery Protection", "Pick up to two friendly units within 12\", which get Melee Evasion once (next time the effect would apply).", true, 2),
                HitsAof1("Headtaker Strike", "Headtaker Strike", "Pick up to two enemy units within 6\", which take 4 hits with AP(2) each.", 4, 2),
                GrantsAof1("War Boon", "War Boon", "Pick up to three friendly units within 18\", which get Enhanced Warbound once (next time the effect would apply).", true, 3),
                HitsAof1("Flame of Destruction", "Flame of Destruction", "Pick one enemy unit within 24\" in line of sight, which takes 3 hits with Blast(3).", 3, 0, BlastAof1),
            ],
            ["0EXXlzFwAk3q1n5e"] =
            [
                MoraleRollAof1("Giant Shadow", "Pick one enemy unit within 18\" in line of sight, which gets -1 to Morale Test rolls once (next time the effect would apply).", -1),
                HitsAof1("Cleansing Spirit", "Cleansing Spirit", "Pick one enemy unit within 18\" in line of sight, which takes 1 hit with Blast(3) and Decimate.", 1, 0, BlastAof1, DecimateAof1),
                GrantsAof1("Shortling Courage", "Shortling Courage", "Pick up to two friendly units within 12\", which get Fearless once (next time the effect would apply).", true, 2),
                HitsAof1("Dark Forest Spirit", "Dark Forest Spirit", "Pick one enemy unit within 6\", which takes 2 hits with AP(2) and Deadly(3).", 2, 2, DeadlyAof1),
                GrantsAof1("Luck of the Ancients", "Luck of the Ancients", "Pick up to three friendly units within 18\", which get Enhanced Lucky once (next time the effect would apply).", true, 3),
                HitsAof1("Nightmare Spirit", "Nightmare Spirit", "Pick one enemy unit within 18\" in line of sight, which takes 9 hits.", 9, 0),
            ],
            ["8siLk9I6-H8lk78b"] =
            [
                GrantsAof1("Rune of Cracking", "Rune of Cracking", "Pick one enemy unit within 18\" in line of sight, which friendly units gets Relentless against once (next time the effect would apply).", false, 1),
                HitsAof1("Rune of Insanity", "Rune of Insanity", "Pick one enemy unit within 18\" in line of sight, which takes 1 hit with Blast(3).", 1, 0, BlastAof1),
                GrantsAof1("Rune of Piercing", "Rune of Piercing", "Pick up to two friendly units within 12\", which get Piercing Marksman once (next time the effect would apply).", true, 2),
                HitsAof1("Rune of Darkness", "Rune of Darkness", "Pick one enemy unit within 12\" in line of sight, which takes 6 hits with Purge.", 6, 0, PurgeAof1 with
                    { Need = [("at a unit neither Shaken nor Fatigued", (q, c) => !ShakenOrFatiguedAof1(q, c, c.Hit.Seq))] }),
                GrantsAof1("Rune of Ashes", "Rune of Ashes", "Pick up to three friendly units within 18\", which get Enhanced Havocbound once (next time the effect would apply).", true, 3),
                HitsAof1("Rune of Lightning", "Rune of Lightning", "Pick one enemy model within 24\" in line of sight, which takes 3 hits with AP(4). This effect is resolved as if the target was a unit of [1].", 3, 4, UnitOfOneAof1),
            ],
            ["AQSDPFVL1DiNNnSU"] =
            [
                GrantsAof1("Evil Gaze", "Evil Gaze", "Pick one friendly unit within 12\", which gets Counter in Melee once (next time the effect would apply).", true, 1),
                HitsAof1("Bone Strike", "Bone Strike", "Pick one enemy unit within 6\", which takes 3 hits with Bane.", 3, 0, BaneAof1),
                GrantsAof1("Magic Fists", "Magic Fists", "Pick up to two enemy units within 18\" in line of sight, which friendly units gets Rending on their weapons in melee against once (next time the effect would apply).", false, 2),
                HitsAof1("Godly Smash", "Godly Smash", "Pick one enemy unit within 12\" in line of sight, which takes 4 hits with AP(1) and Pierce.", 4, 1, PierceAof1(12)),
                GrantsAof1("Way-Clan Chant", "Way-Clan Chant", "Pick up to three friendly units within 18\", which get Enhanced Ferocious once (next time the effect would apply).", true, 3),
                HitsAof1("Iron Burst", "Iron Burst", "Pick one enemy unit within 18\" in line of sight, which takes 6 hits with AP(2).", 6, 2),
            ],
            ["AcDXPPXmWrgHChlS"] =
            [
                TokensAof1("Aether-Cloud Rune", "Pick one enemy unit within 18\" in line of sight, which loses 2 spell tokens. Note that the target may not spend those spell tokens to prevent this effect."),
                HitsAof1("Aether Shock", "Aether Shock", "Pick one enemy unit within 12\" in line of sight, which takes 3 hits with Destructive.", 3, 0, DestructiveAof1 with
                    { Need = [("at more than half its models", OverHalfSizeAof1), ("at half its models or less", (q, c) => !OverHalfSizeAof1(q, c))] }),
                GrantsAof1("Wind Rune", "Wind Rune", "Pick up to two friendly units within 12\", which get Swift once (next time the effect would apply).", true, 2),
                HitsAof1("Lightning Shock", "Lightning Shock", "Pick up to two enemy units within 6\", which take 4 hits with AP(2) each.", 4, 2),
                GrantsAof1("Tinkering Rune", "Tinkering Rune", "Pick up to three friendly units within 18\", which get Enhanced Buccaneer once (next time the effect would apply).", true, 3),
                HitsAof1("Thunder Shock", "Thunder Shock", "Pick one enemy unit within 18\" in line of sight, which takes 6 hits with Shred.", 6, 0, ShredAof1),
            ],
            ["BubhE1kUpgYbqZvW"] =
            [
                GrantsAof1("Fateful Guidance", "Fateful Guidance", "Pick one friendly unit within 12\", which gets Steadfast once (next time the effect would apply).", true, 1),
                HitsAof1("Piranha Swarm", "Piranha Swarm", "Pick one enemy unit within 12\" in line of sight, which takes 2 hits with Puncture.", 2, 0, PunctureAof1),
                GrantsAof1("Poison Mist", "Poison Mist", "Pick up to two enemy units within 18\" in line of sight, which friendly units gets Shred on their weapons when attacking against once (next time the effect would apply).", false, 2),
                HitsAof1("Jaguar Pounce", "Jaguar Pounce", "Pick one enemy model within 18\" in line of sight, which takes 4 hits with AP(1). This effect is resolved as if the target was a unit of [1].", 4, 1),
                GrantsAof1("Primordial Roar", "Primordial Roar", "Pick up to three friendly units within 18\", which get Enhanced Primal once (next time the effect would apply).", true, 3),
                HitsAof1("Serpent Egg", "Serpent Egg", "Pick one enemy unit within 12\", which takes 9 hits with Bane.", 9, 0, BaneAof1),
            ],
            ["CNOmkR5Q2C7Dc4Nm"] =
            [
                Exact(RemoveTokensCheckAof1, ["Shifting Form"], ShiftingForm),
                HitsAof1("Sky Blaze", "Sky Blaze", "Pick one enemy unit within 12\" in line of sight, which takes 3 hits with Lacerate.", 3, 0, LacerateAof1),
                Exact(GrantCheckAof1, ["Breath of Change"], BreathOfChange),
                HitsAof1("Power Bolt", "Power Bolt", "Pick one enemy unit within 12\" in line of sight, which takes 4 hits with AP(2).", 4, 2),
                GrantsAof1("Change Boon", "Change Boon", "Pick up to three friendly units within 18\", which get Enhanced Changebound once (next time the effect would apply).", true, 3),
                HitsAof1("Mutating Inferno", "Mutating Inferno", "Pick up to two enemy units within 24\" in line of sight, which take 3 hits each.", 3, 0),
            ],
            ["CuyCCyZTIHo5rc0Z"] =
            [
                GrantsAof1("Combat Ecstasy", "Combat Ecstasy", "Pick one enemy unit within 18\" in line of sight, which friendly units gets Quick Shot against once (next time the effect would apply).", false, 1),
                HitsAof1("Total Seizure", "Total Seizure", "Pick one enemy model within 18\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].", 2, 1),
                GrantsAof1("Lust Boon", "Lust Boon", "Pick up to two friendly units within 12\", which get Enhanced Lustbound once (next time the effect would apply).", true, 2),
                HitsAof1("Beautiful Pain", "Beautiful Pain", "Pick one enemy unit within 12\" in line of sight, which takes 4 hits with Obliterate.", 4, 0, ObliterateAof1),
                GrantsAof1("Blissful Dance", "Blissful Dance", "Pick up to three friendly units within 18\", which get Melee Evasion once (next time the effect would apply).", true, 3),
                HitsAof1("Overpowering Lash", "Overpowering Lash", "Pick one enemy unit within 18\" in line of sight, which takes 6 hits with Shred.", 6, 0, ShredAof1),
            ],
            ["EiBIYQlLB0-9V8W8"] =
            [
                DifficultAof1("Aura of Pestilence", "Pick one enemy unit within 18\" in line of sight, which counts as being in Difficult Terrain once (next time the effect would apply)."),
                HitsAof1("Rapid Putrefaction (Giant Tribes Plague Disciples)", "Rapid Putrefaction", "Pick one enemy unit within 12\" in line of sight, which takes 2 hits with AP(1) and Decimate.", 2, 1, DecimateAof1),
                GrantsAof1("Blessed Virus", "Blessed Virus", "Pick up to two friendly units within 12\", which get Rapid Rush once (next time the effect would apply).", true, 2),
                HitsAof1("Rot Wave", "Rot Wave", "Pick one enemy unit within 18\" in line of sight, which takes 4 hits.", 4, 0),
                GrantsAof1("Plague Boon", "Plague Boon", "Pick up to three friendly units within 18\", which get Enhanced Plaguebound once (next time the effect would apply).", true, 3),
                HitsAof1("Plague Malediction", "Plague Malediction", "Pick one enemy model within 24\" in line of sight, which takes 3 hits with AP(4). This effect is resolved as if the target was a unit of [1].", 3, 4, UnitOfOneAof1),
            ],
        };
    }

    public const string FatiguedCheckAof1 = "take_test, set_condition (Terrifying Fury: \"Pick one enemy unit within 18\\\" in line of sight, which must take a morale test. If failed, it becomes Fatigued.\")";
    public const string RemoveTokensCheckAof1 = "remove_spell_tokens (Shifting Form: \"Pick one enemy unit within 18\\\" in line of sight, which loses 2 spell tokens. Note that the target may not spend those spell tokens to prevent this effect.\")";
    public const string GrantCheckAof1 = "grant_property (Breath of Change: \"Pick up to two friendly units within 12\\\", which get Bane when Shooting once (next time the effect would apply).\")";
}
