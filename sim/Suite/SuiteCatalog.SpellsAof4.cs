using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// Age of Fantasy 3.6 spell table 4: Ghostly Undead, Goblins, Vampiric Undead, Wood Elves, Mummified Undead, Ratmen, Plague Disciples, Daemons of
/// Plague, Daemons of Change and Lust Disciples, one exact check per spell (SuiteCatalog.SpellsAof4.Checks.cs), each quoting its AoF text.
/// </summary>
public static partial class SuiteCatalog
{
    /// <summary>Age of Fantasy 3.6 spell table 4 of four (ten books each), keyed by the AoF book uid; SpellTablesAof merges the four.</summary>
    static class SpellTablesAof4
    {
        const string Ghostly = "Ghostly Undead", Goblins = "Goblins", Vampiric = "Vampiric Undead", WoodElves = "Wood Elves", Mummified = "Mummified Undead",
            Ratmen = "Ratmen", Plague = "Plague Disciples", PlagueDaemons = "Daemons of Plague", Change = "Daemons of Change", Lust = "Lust Disciples";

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

        /// <summary>The Plague books' game: Aura of Pestilence at target unit 1, Rot Wave at unit 2, Plague Malediction at unit 3 (SpellTablesAof4.Dice).</summary>
        static SpellSetup PlagueSetup => new(Bonus: 6, TargetTough: 2,
            Targets: To(("Aura of Pestilence", _ => [T(1)]), ("Rot Wave", _ => [T(2)]), ("Plague Malediction", _ => [T(3)]), ("Blessed Virus", Own), ("Plague Boon", Own)));

        // Each book's casting order puts unit k on its k-th spell (SpellGames.CastingOrder); the books' units stand at x = 3, 9 … 33 on y = 13, the
        // target units' rows round x = 6, 18 and 30 on y = 10. A once-grant spell aims the same units every round and its caster passes its second
        // cast, so the second cast meets targets already holding the first's grant. Rounds 2 to 4 go to the target army first (it finishes first), so
        // units 4 to 6 act one after another after every target unit.
        public static readonly Dictionary<string, SpellSetup> Setups = new(StringComparer.Ordinal)
        {
            // Eat Soul (unit 5) then Reaping Terror (unit 6) at target unit 3 of two Tough(6) models: Eat Soul's fixed round-2 blocks kill one, its
            // Morale Test fails, and Reaping Terror meets the unit Shaken; in round 1 it meets it neither Shaken nor Fatigued.
            ["mdT4HVzHUmxGevc_"] = new(Bonus: 6, TargetModels: 2,
                First: ["Ethereal Warding", "Irresistible Grief", "Dread Shriek", "Vicious Spirits", "Eat Soul", "Reaping Terror"],
                Targets: To(("Ethereal Warding", Own), ("Irresistible Grief", Enemies), ("Vicious Spirits", Own), ("Eat Soul", _ => [T(3)]), ("Reaping Terror", _ => [T(3)]))),
            // The target units Advance and shoot their AP(1) rifles, target unit 1 always at unit 1, which casts Wolf Resiliance on itself every round:
            // a block of target unit 1's shooting after the cast is under the grant, and spends it.
            ["q9BQlBp583ZuuOnQ"] = new(Bonus: 6, BlueAction: _ => "Advance", Aim: shooter => shooter == T(1) ? SpellGames.UnitName(Goblins, 1) : null,
                Targets: To(("Wolf Resiliance", caster => [caster]), ("Bat Thirst", Enemies), ("Spider Might", Own))),
            // Seductive Invocation (unit 5) at target unit 3, which no 6" spell aims at, so its move takes no target from Cursed Strike or Deadly Gaze.
            // Tough(2) targets: Deadly Gaze's one fixed failed block (3 wounds) kills a model with a wound to spare.
            ["qABIfXYbYxmA75yL"] = new(Bonus: 6, TargetTough: 2,
                First: ["Cursed Strike", "Dance of Death", "Deadly Gaze", "Vigorous Return", "Seductive Invocation", "Spectral Wind"],
                Targets: To(("Dance of Death", Own), ("Vigorous Return", Own), ("Seductive Invocation", _ => [T(3)]))),
            // Spirit Vines (18") from unit 1 at x 3 by the default rotation: target unit 1 (about 3") in rounds 1, 3 and 4, unit 2 (about 14") in round 2,
            // so its hits come from both sides of 9".
            ["qtuyeoRfXKlNflK0"] = new(Bonus: 6, First: ["Spirit Vines"],
                Targets: To(("Hunter's Strike", Enemies), ("Tree-Bark Growth", Own), ("Natural Harmony", Own))),
            // Tomb Queen's Vengeance (12") from unit 2 at x 9: target unit 1 (about 3") in round 1, unit 2 (about 8") in round 2. The targets' Sturdy with
            // Enhanced Sturdy always gives +1 to Defense, a positive modifier for Pierce to ignore. Desert Storm at target unit 3, which nothing else hits;
            // Rapid Desiccation at unit 2's Tough(2) models, its three fixed failed blocks killing one with a wound to spare.
            ["t-sIke2snonFSL6Q"] = new(Bonus: 6, TargetTough: 2, TargetRules: [new(0, "Sturdy"), new(0, "Enhanced Sturdy")],
                First: ["Storm of Skulls", "Tomb Queen's Vengeance", "Desert Storm"],
                Targets: To(("Desert Storm", _ => [T(3)]), ("Tomb Queen's Guidance", Own), ("Cursed Arrows", Own), ("Rapid Desiccation", _ => [T(2)]))),
            // Cracking Bell-Chime first, at target units 1 and 2, which Lightning Blast (unit 3) and Heavenly Strike (unit 4) hit next. Every unit of the
            // book's army has Scurry, which Magic Skitter-Step's grant boosts on its next Advance.
            ["tOWt5fgqK2nfpoBN"] = new(Bonus: 6, First: ["Cracking Bell-Chime"], Rules: [new(0, "Scurry")],
                Targets: To(("Cracking Bell-Chime", Enemies), ("God-Mother's Frenzy", Own), ("Magic Skitter-Step", Own))),
            // Rot Wave's fixed round-1 blocks kill two of target unit 2's three Tough(2) models, so Rapid Putrefaction (unit 2) meets unit 1 whole in
            // round 1 and unit 2 at a third in round 2 (the default rotation).
            ["upWNWC9UIXtQP2o_"] = PlagueSetup,
            ["vJuokTQpJWj3_MrJ"] = PlagueSetup,
            // Caster(2) targets for Shifting Form; Breath of Change on its caster's own unit every round.
            ["yxVDySKYQYRhdEgA"] = new(Bonus: 6, TargetRules: [new(0, "Caster", 2)], Targets: To(("Breath of Change", caster => [caster]), ("Change Boon", Own))),
            // Every unit of the book's army has Lustbound, which Lust Boon's grant boosts on its next Advance.
            ["zZ3RNHVtFJIZqzzN"] = new(Bonus: 6, Rules: [new(0, "Lustbound")], Targets: To(("Combat Ecstasy", Enemies), ("Lust Boon", Own), ("Blissful Dance", Own))),
        };

        // Declared before Dice: static initializers run in textual order.
        static readonly IReadOnlyList<DiceFix> SpellMorale =
            [new DiceFix("morale", 0, [1], new RollKey(Action: "spell")), new DiceFix("morale", 1, [6], new RollKey(Action: "spell"))];

        public static readonly Dictionary<string, IReadOnlyList<DiceFix>> Dice = new(StringComparer.Ordinal)
        {
            // Dread Shriek's first hit die a 6. Eat Soul's round-1 blocks six 6s, its round-2 blocks six 1s (a model down: one of two left), and target
            // unit 3's Morale Test then fails.
            ["mdT4HVzHUmxGevc_"] = [PassAof4(Ghostly, 1, 1), PassAof4(Ghostly, 2, 1), PassAof4(Ghostly, 4, 1), PassAof4(Ghostly, 5, 1), PassAof4(Ghostly, 6, 1),
                HitDiceAof4(Ghostly, 3, 6), BlocksAof4(Ghostly, 5, 0, 6, 6, 6, 6, 6, 6), BlocksAof4(Ghostly, 5, 1, 1, 1, 1, 1, 1, 1),
                new DiceFix("morale", 0, [1], new RollKey(Actor: T(3)))],
            // Biting Bat's first block fails.
            ["q9BQlBp583ZuuOnQ"] = [PassAof4(Goblins, 1, 1), PassAof4(Goblins, 3, 1), PassAof4(Goblins, 5, 1), BlocksAof4(Goblins, 2, 0, 1)],
            // Seductive Invocation's first test fails and its second passes, its caster passing its second cast. Deadly Gaze's first blocks: a 1 and a 6.
            ["qABIfXYbYxmA75yL"] = [.. SpellMorale, PassAof4(Vampiric, 5, 1), PassAof4(Vampiric, 2, 1), PassAof4(Vampiric, 4, 1), BlocksAof4(Vampiric, 3, 0, 1, 6)],
            // Spirit Vines passes its round-2 cast.
            ["qtuyeoRfXKlNflK0"] = [PassAof4(WoodElves, 1, 1), PassAof4(WoodElves, 2, 1), PassAof4(WoodElves, 4, 1), PassAof4(WoodElves, 5, 1)],
            ["t-sIke2snonFSL6Q"] = [PassAof4(Mummified, 2, 1), PassAof4(Mummified, 4, 1), PassAof4(Mummified, 5, 1), BlocksAof4(Mummified, 6, 0, 1, 1, 1)],
            // Lightning Blast's first hit die a 1.
            ["tOWt5fgqK2nfpoBN"] = [PassAof4(Ratmen, 2, 1), PassAof4(Ratmen, 5, 1), HitDiceAof4(Ratmen, 3, 1)],
            // Rot Wave's first blocks: four failures; Rapid Putrefaction passes its second cast.
            ["upWNWC9UIXtQP2o_"] = [PassAof4(Plague, 2, 1), PassAof4(Plague, 3, 1), PassAof4(Plague, 5, 1), BlocksAof4(Plague, 4, 0, 1, 1, 1, 1)],
            ["vJuokTQpJWj3_MrJ"] = [PassAof4(PlagueDaemons, 2, 1), PassAof4(PlagueDaemons, 3, 1), PassAof4(PlagueDaemons, 5, 1), BlocksAof4(PlagueDaemons, 4, 0, 1, 1, 1, 1)],
            // Mutating Inferno's first blocks: a failed 1 and two 6s.
            ["yxVDySKYQYRhdEgA"] = [PassAof4(Change, 3, 1), PassAof4(Change, 5, 1), BlocksAof4(Change, 6, 0, 1, 6, 6)],
            // Beautiful Pain passes every cast: 16 Obliterate blocks. Overpowering Lash's first blocks hold a 1 and a 2 that fail.
            ["zZ3RNHVtFJIZqzzN"] = [PassAof4(Lust, 4, 1), PassAof4(Lust, 4, 2), PassAof4(Lust, 4, 3), PassAof4(Lust, 1, 1), PassAof4(Lust, 3, 1),
                PassAof4(Lust, 5, 1), BlocksAof4(Lust, 6, 0, 1, 2, 6, 6, 6, 6)],
        };

        /// <summary>The Plague books' checks; Rapid Putrefaction's entry, hits and AP are the book's own.</summary>
        static IReadOnlyList<GameCheck> PlagueChecks(string putrefaction, string text, int hits, int ap) =>
        [
            DifficultAof4("Aura of Pestilence", "Pick one enemy unit within 18\" in line of sight, which counts as being in Difficult Terrain once (next time the effect would apply)."),
            HitsAof4(putrefaction, "Rapid Putrefaction", text, hits, ap, DecimateAof4),
            GrantsAof4("Blessed Virus", "Pick up to two friendly units within 12\", which get Rapid Rush once (next time the effect would apply).", true, 2),
            HitsAof4("Rot Wave", "Rot Wave", "Pick one enemy unit within 18\" in line of sight, which takes 4 hits.", 4, 0),
            GrantsAof4("Plague Boon", "Pick up to three friendly units within 18\", which get Enhanced Plaguebound once (next time the effect would apply).", true, 3),
            HitsAof4("Plague Malediction", "Plague Malediction", "Pick one enemy model within 24\" in line of sight, which takes 3 hits with AP(4). This effect is resolved as if the target was a unit of [1].", 3, 4),
        ];

        public static readonly Dictionary<string, IReadOnlyList<GameCheck>> Checks = new(StringComparer.Ordinal)
        {
            ["mdT4HVzHUmxGevc_"] =
            [
                GrantsAof4("Ethereal Warding", "Pick one friendly unit within 12\", which gets Enhanced Empyrean Spirit once (next time the effect would apply).", true, 1),
                RolledHitsAof4("Reaping Terror", "Reaping Terror", "Pick one enemy unit within 6\", which takes 3 hits with AP(1) and Reap. Roll as many dice as hits to see if \"on rolls of 6\" effects trigger.", 3, 1, ReapAof4),
                GrantsAof4("Irresistible Grief", "Pick up to two enemy units within 18\" in line of sight, which friendly units gets Bane on their weapons when attacking against once (next time the effect would apply).", false, 2),
                RolledHitsAof4("Dread Shriek", "Dread Shriek", "Pick one enemy unit within 12\" in line of sight, which takes 4 hits with Surge. Roll as many dice as hits to see if \"on rolls of 6\" effects trigger.", 4, 0, SurgeAof4),
                GrantsAof4("Vicious Spirits", "Pick up to three friendly units within 18\", which get +1 to hit rolls in melee once (next time the effect would apply).", true, 3, "modify_roll"),
                HitsAof4("Eat Soul", "Eat Soul", "Pick one enemy unit within 24\" in line of sight, which takes 6 hits.", 6, 0),
            ],
            ["q9BQlBp583ZuuOnQ"] =
            [
                DefenseRollAof4("Wolf Resiliance", "Pick one friendly unit within 12\", which gets +1 to Defense rolls once (next time the effect would apply).", 1, friendly: true, count: 1),
                HitsAof4("Biting Bat", "Biting Bat", "Pick one enemy unit within 6\", which takes 1 hit with Deadly(3) and Hazardous.", 1, 0, DeadlyAof4(kills: false), HazardousAof4(rolled: false)),
                GrantsAof4("Bat Thirst", "Pick up to two enemy units within 18\" in line of sight, which friendly units gets Piercing Fighter against once (next time the effect would apply).", false, 2),
                HitsAof4("Stinging Spider", "Stinging Spider", "Pick one enemy unit within 6\", which takes 6 hits with Bane.", 6, 0, BaneAof4),
                GrantsAof4("Spider Might", "Pick up to three friendly units within 18\", which get Enhanced Mischievous once (next time the effect would apply).", true, 3),
                HitsAof4("Pouncing Wolf", "Pouncing Wolf", "Pick one enemy unit within 18\" in line of sight, which takes 6 hits with AP(2).", 6, 2),
            ],
            ["qABIfXYbYxmA75yL"] =
            [
                MovedOnFailAof4("Seductive Invocation", "Pick one enemy unit within 18\" in line of sight, which must take a Morale Test. If failed you may move it by up to 6\" in a straight line in any direction. Each unit may only be moved once per round in this way.", 6),
                HitsAof4("Cursed Strike", "Cursed Strike", "Pick one enemy unit within 6\", which takes 3 hits with Fragment.", 3, 0, FragmentAof4),
                GrantsAof4("Dance of Death", "Pick up to two friendly units within 12\", which get Teleport once (next time the effect would apply).", true, 2, both: false),
                HitsAof4("Deadly Gaze", "Deadly Gaze", "Pick one enemy unit within 6\", which takes 2 hits with AP(2) and Deadly(3).", 2, 2, DeadlyAof4(kills: true)),
                GrantsAof4("Vigorous Return", "Pick up to three friendly units within 18\", which get Enhanced Cursed Undead once (next time the effect would apply).", true, 3),
                HitsAof4("Spectral Wind", "Spectral Wind", "Pick one enemy unit within 18\" in line of sight, which takes 6 hits with AP(2).", 6, 2),
            ],
            ["qtuyeoRfXKlNflK0"] =
            [
                GrantsAof4("Hunter's Strike", "Pick one enemy unit within 18\" in line of sight, which friendly units gets Quick Shot against once (next time the effect would apply).", false, 1),
                HitsAof4("Tree Stomp", "Tree Stomp", "Pick one enemy model within 18\" in line of sight, which takes 1 hit with AP(4). This effect is resolved as if the target was a unit of [1].", 1, 4),
                GrantsAof4("Tree-Bark Growth", "Pick up to two friendly units within 12\", which get Grounded Defense once (next time the effect would apply).", true, 2),
                HitsAof4("Spirit Vines", "Spirit Vines", "Pick one enemy unit within 18\" in line of sight, which takes 4 hits with AP(1) and Smash.", 4, 1, SmashAof4(18)),
                GrantsAof4("Natural Harmony", "Pick up to three friendly units within 18\", which get Enhanced Wild Veil once (next time the effect would apply).", true, 3),
                HitsAof4("Insect Attack", "Insect Attack", "Pick one enemy unit within 24\" in line of sight, which takes 6 hits.", 6, 0),
            ],
            ["t-sIke2snonFSL6Q"] =
            [
                DifficultAof4("Desert Storm", "Pick one enemy unit within 18\" in line of sight, which counts as being in Difficult Terrain once (next time the effect would apply)."),
                HitsAof4("Storm of Skulls", "Storm of Skulls", "Pick one enemy unit within 18\" in line of sight, which takes 1 hit with Blast(3).", 1, 0, BlastAof4),
                GrantsAof4("Tomb Queen's Guidance", "Pick up to two friendly units within 12\", which get Enhanced Royal Legion once (next time the effect would apply).", true, 2),
                HitsAof4("Tomb Queen's Vengeance", "Tomb Queen's Vengeance", "Pick one enemy unit within 12\" in line of sight, which takes 4 hits with AP(1) and Pierce.", 4, 1, PierceAof4(12)),
                GrantsAof4("Cursed Arrows", "Pick up to three friendly units within 18\", which get Shred on its weapons when shooting once (next time the effect would apply).", true, 3),
                HitsAof4("Rapid Desiccation", "Rapid Desiccation", "Pick one enemy model within 24\" in line of sight, which takes 3 hits with AP(4). This effect is resolved as if the target was a unit of [1].", 3, 4, UnitOfOneAof4),
            ],
            ["tOWt5fgqK2nfpoBN"] =
            [
                GrantsAof4("God-Mother's Frenzy", "Pick one friendly unit within 12\", which gets Melee Slayer once (next time the effect would apply).", true, 1),
                RolledHitsAof4("Lightning Blast", "Lightning Blast", "Pick one enemy model within 18\" in line of sight, which takes 2 hits with Hazardous. Roll as many dice as hits to see if \"on rolls of 1\" effects trigger. This effect is resolved as if the target was a unit of [1].", 2, 0, HazardousAof4(rolled: true)),
                DefenseRollAof4("Cracking Bell-Chime", "Pick up to two enemy units within 18\" in line of sight, which get -1 to Defense rolls once (next time the effect would apply).", -1, friendly: false, count: 2),
                HitsAof4("Heavenly Strike", "Heavenly Strike", "Pick up to two enemy units within 6\", which take 4 hits with AP(2) each.", 4, 2),
                BoostedAdvanceAof4("Magic Skitter-Step", "Pick up to three friendly units within 18\", which get Enhanced Scurry once (next time the effect would apply).", 3,
                    "Scurry", "Moves +1\" when using Advance, and +2\" when using Rush/Charge.", "Enhanced Scurry",
                    "If this model has Scurry, it moves +2\" on Advance and +4\" on Rush/Charge from Scurry (instead of only +1\" and +2\")."),
                HitsAof4("Choking Censer-Fog", "Choking Censer-Fog", "Pick one enemy unit within 18\" in line of sight, which takes 9 hits.", 9, 0),
            ],
            ["upWNWC9UIXtQP2o_"] = PlagueChecks("Rapid Putrefaction (Giant Tribes Plague Disciples)", "Pick one enemy unit within 12\" in line of sight, which takes 2 hits with AP(1) and Decimate.", 2, 1),
            ["vJuokTQpJWj3_MrJ"] = PlagueChecks("Rapid Putrefaction (Daemons of Plague)", "Pick one enemy unit within 12\" in line of sight, which takes 3 hits with Decimate.", 3, 0),
            ["yxVDySKYQYRhdEgA"] =
            [
                Exact("remove_spell_tokens (Shifting Form: \"Pick one enemy unit within 18\\\" in line of sight, which loses 2 spell tokens. Note that the target may not spend those spell tokens to prevent this effect.\")", ["Shifting Form"], ShiftingForm),
                HitsAof4("Sky Blaze", "Sky Blaze", "Pick one enemy unit within 12\" in line of sight, which takes 3 hits with Lacerate.", 3, 0, LacerateAof4),
                Exact("grant_property (Breath of Change: \"Pick up to two friendly units within 12\\\", which get Bane when Shooting once (next time the effect would apply).\")", ["Breath of Change"], BreathOfChange),
                HitsAof4("Power Bolt", "Power Bolt", "Pick one enemy unit within 12\" in line of sight, which takes 4 hits with AP(2).", 4, 2),
                GrantsAof4("Change Boon", "Pick up to three friendly units within 18\", which get Enhanced Changebound once (next time the effect would apply).", true, 3),
                HitsAof4("Mutating Inferno", "Mutating Inferno", "Pick up to two enemy units within 24\" in line of sight, which take 3 hits each.", 3, 0),
            ],
            ["zZ3RNHVtFJIZqzzN"] =
            [
                GrantsAof4("Combat Ecstasy", "Pick one enemy unit within 18\" in line of sight, which friendly units gets Quick Shot against once (next time the effect would apply).", false, 1),
                HitsAof4("Total Seizure", "Total Seizure", "Pick one enemy model within 18\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].", 2, 1),
                BoostedAdvanceAof4("Lust Boon", "Pick up to two friendly units within 12\", which get Enhanced Lustbound once (next time the effect would apply).", 2,
                    "Lustbound", "Moves +1\" when using Advance, and +2\" when using Rush/Charge.", "Enhanced Lustbound",
                    "If this model has Lustbound, it moves +2\" on Advance and +4\" on Rush/Charge from Lustbound (instead of only +1\" and +2\")."),
                HitsAof4("Beautiful Pain", "Beautiful Pain", "Pick one enemy unit within 12\" in line of sight, which takes 4 hits with Obliterate.", 4, 0, ObliterateAof4),
                GrantsAof4("Blissful Dance", "Pick up to three friendly units within 18\", which get Melee Evasion once (next time the effect would apply).", true, 3),
                HitsAof4("Overpowering Lash", "Overpowering Lash", "Pick one enemy unit within 18\" in line of sight, which takes 6 hits with Shred.", 6, 0, ShredAof4),
            ],
        };
    }
}
