using Tabletop.Protocol;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

/// <summary>
/// Age of Fantasy 3.6 spell table 3: Kingdom of Angels, Beastmen, War Disciples, Duchies of Vinci, Ossified Undead, High Elves, Giant Tribes Change
/// Disciples, Shadow Stalkers, Human Empire and Ogres. One exact check per spell, each quoting the spell's AoF text (`spells[].effect`) and the text of
/// the rule its hits carry; the checks' helpers are in SuiteCatalog.SpellsAof3.Checks.cs.
/// </summary>
public static partial class SuiteCatalog
{
    /// <summary>Age of Fantasy 3.6 spell table 3 of four (ten books each), keyed by the AoF book uid; SpellTablesAof merges the four.</summary>
    static class SpellTablesAof3
    {
        public static readonly Dictionary<string, SpellSetup> Setups = new(StringComparer.Ordinal)
        {
            // Hunting Roar (unit 1) at target unit 1 in round 1, then Destructive Flame (unit 2, within 18" of target unit 1): Tough(3) targets, so its
            // fixed six failed blocks kill two of target unit 1's three models and the Morale Test that follows (AoF p.10: "half or less") is the
            // test Hunting Roar's -1 acts on. Tough(3) keeps Disintegrate acting ("Tough(3) or higher").
            [BooksAof.Beastmen.Uid] = new(First: ["Hunting Roar", "Destructive Flame"], TargetTough: 3),
            // Great Trampling's Fragment acts on "Defense 4+ to Defense 6+": the targets are at Defense 5+, so a raw 4 is a failed block it leaves alone.
            [BooksAof.Ogres.Uid] = new(TargetDefense: 5),
            // Explosive Concoction's Puncture acts on "Defense 2+ to Defense 3+": the targets are at Defense 3+.
            [BooksAof.DuchiesOfVinci.Uid] = new(TargetDefense: 3),
            // Shifting Form at targets that are Caster(2), so each target model holds 2 tokens from round 1. Breath of Change on its caster's own unit
            // every round, so a recast meets a unit still holding the first.
            [BooksAof.GiantTribesChangeDisciples.Uid] = new(TargetRules: [new ScenarioRule(0, "Caster", 2)],
                Targets: new Dictionary<string, Func<string, IReadOnlyList<string>>> { ["Breath of Change"] = caster => [caster] }),
            // Single-model Tough(8) targets, so Destructive's "more than half of their ... Tough value" is a wound count. Maze Vines first (unit 1, the
            // lane nearest target unit 1) at target unit 1, which no other spell is aimed at before Maze Vines' round-2 cast: Spectral Light (unit 3) at target
            // unit 2, then 3, and Chill of Death (unit 6) at target unit 3, then 2. Combat Possession (unit 4) on the next unit of the book's army, which moves next by Advance.
            [BooksAof.ShadowStalkers.Uid] = new(First: ["Maze Vines", "Dream Haunter", "Spectral Light"], TargetModels: 1, TargetTough: 8,
                Targets: new Dictionary<string, Func<string, IReadOnlyList<string>>>
                {
                    ["Combat Possession"] = SpellTables.NextUnit,
                    ["Maze Vines"] = _ => [.. new[] { 1, 2, 3 }.Select(j => SpellGames.UnitName(SpellGames.TargetArmy, j))],
                    ["Spectral Light"] = _ => [.. new[] { 2, 3 }.Select(j => SpellGames.UnitName(SpellGames.TargetArmy, j))],
                    ["Chill of Death"] = _ => [.. new[] { 3, 2 }.Select(j => SpellGames.UnitName(SpellGames.TargetArmy, j))],
                }),
        };

        // Declared before Dice: static initializers run in textual order. A spell's morale tests (action "spell"): the first fails and the second passes.
        static readonly IReadOnlyList<DiceFix> SpellMoraleAof3 =
            [new DiceFix("morale", 0, [1], new RollKey(Action: "spell")), new DiceFix("morale", 1, [6], new RollKey(Action: "spell"))];

        /// <summary>
        /// The first block roll of a plain-hits spell's caster (PlainAof3), set to faces whose 1s are its failures: every other face a 6, which blocks at
        /// any AP the spell prints against Defense 4+ (3+ for Duchies of Vinci; at Ogres' 5+ an unmodified 6 always counts as a success, AoF p.5).
        /// </summary>
        static DiceFix FirstBlocks(string army, int unit, params int[] faces) => new("defense", 0, faces, new RollKey(Actor: SpellGames.UnitName(army, unit)));

        public static readonly Dictionary<string, IReadOnlyList<DiceFix>> Dice = new(StringComparer.Ordinal)
        {
            // Thunder Strike (unit 2), Angelic Storm (unit 4), Lightning Bolt (unit 6).
            [BooksAof.KingdomOfAngels.Uid] = [FirstBlocks("Kingdom of Angels", 2, 1, 6), FirstBlocks("Kingdom of Angels", 4, 1, 1, 6, 6),
                FirstBlocks("Kingdom of Angels", 6, 1, 1, 6, 6, 6, 6)],
            // Flock Attack's caster (unit 5) rolls a 6 on its first hit die, which Surge turns into an extra hit. Destructive Flame (unit 2): six failures.
            [BooksAof.Beastmen.Uid] = [new DiceFix("hit", 0, [6], new RollKey(Actor: "Beastmen unit 5")), FirstBlocks("Beastmen", 2, 1, 1, 1, 1, 1, 1, 6, 6, 6)],
            // Terrifying Fury (unit 1): round 1's test fails, leaving target unit 1 Shaken and Fatigued for Brutal Massacre (unit 2, at target unit 1
            // within 6"), and its second cast passes, so round 2's test meets target unit 2 and passes. Headtaker Strike (unit 4).
            [BooksAof.WarDisciples.Uid] = [.. SpellMoraleAof3, new DiceFix("casting", 1, [6], new RollKey(Actor: "War Disciples unit 1")),
                FirstBlocks("War Disciples", 4, 1, 1, 6, 6)],
            // Neurotoxin Gas's caster (unit 6): a 1 on its first block die, for Shred's extra wound. Explosive Concoction (unit 2), Choking Fog (unit 4).
            [BooksAof.DuchiesOfVinci.Uid] = [new DiceFix("defense", 0, [1], new RollKey(Actor: "Duchies of Vinci unit 6")), FirstBlocks("Duchies of Vinci", 2, 1, 6, 6),
                FirstBlocks("Duchies of Vinci", 4, 1, 1, 6, 6)],
            // Shattering Blast (unit 6), Magic Arrows (unit 6) and Fire Ball (unit 4): a 6 on the first hit die, for Shatter's and Fracture's AP.
            // Bone Breaker (unit 4), High Tempest (unit 4), Blood Hex (unit 6).
            [BooksAof.OssifiedUndead.Uid] = [new DiceFix("hit", 0, [6], new RollKey(Actor: "Ossified Undead unit 6")), FirstBlocks("Ossified Undead", 4, 1, 1, 6, 6)],
            [BooksAof.HighElves.Uid] = [new DiceFix("hit", 0, [6], new RollKey(Actor: "High Elves unit 6")), FirstBlocks("High Elves", 4, 1, 1, 6, 6)],
            [BooksAof.HumanEmpire.Uid] = [new DiceFix("hit", 0, [6], new RollKey(Actor: "Human Empire unit 4")), FirstBlocks("Human Empire", 6, 1, 1, 1, 6, 6, 6, 6, 6, 6)],
            // Power Bolt (unit 4), Mutating Inferno (unit 6).
            [BooksAof.GiantTribesChangeDisciples.Uid] = [FirstBlocks("Giant Tribes Change Disciples", 4, 1, 1, 6, 6), FirstBlocks("Giant Tribes Change Disciples", 6, 1, 6, 6)],
            // Maze Vines (unit 1): its first block four 1s, so target unit 1 (Tough(8)) is left with 4 wounds, at half, and its second cast passes, so a
            // block at half or less follows; the Morale Test those wounds bring on target unit 1 (AoF p.10: "half or less") passes, so it is not Routed
            // before that block. Spectral Light (unit 3): its one block fails, so Deadly(3) multiplies a wound. Chill of Death (unit 6).
            [BooksAof.ShadowStalkers.Uid] = [FirstBlocks("Shadow Stalkers", 1, 1, 1, 1, 1), new DiceFix("casting", 1, [6], new RollKey(Actor: "Shadow Stalkers unit 1")),
                new DiceFix("morale", 0, [6], new RollKey(Actor: "Targets unit 1")),
                new DiceFix("defense", 0, [1], new RollKey(Actor: "Shadow Stalkers unit 3")), FirstBlocks("Shadow Stalkers", 6, 1, 1, 1, 6, 6, 6, 6, 6, 6)],
            // Ice Maw (unit 6).
            [BooksAof.Ogres.Uid] = [FirstBlocks("Ogres", 6, 1, 1, 6, 6, 6, 6)],
        };

        public static readonly Dictionary<string, IReadOnlyList<GameCheck>> Checks = new(StringComparer.Ordinal)
        {
            [BooksAof.KingdomOfAngels.Uid] =
            [
                Exact("grant_property Flying (Heavenly Guidance: \"Pick one friendly unit within 12\\\", which gets Flying once (next time the effect would apply).\")",
                    ["Heavenly Guidance"], q => GrantedAof3(q, "Heavenly Guidance", friendly: true, 1, 12)),
                Exact("add_hit (Thunder Strike: \"Pick one enemy unit within 18\\\" in line of sight, which takes 2 hits.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Thunder Strike"], PlainAof3("Thunder Strike", 1, 18, 2, 0, "Kingdom of Angels unit 2", 1)),
                Exact("grant_property Slayer (Shock Energy: \"Pick up to two enemy units within 18\\\" in line of sight, which friendly units gets Slayer against once (next time the effect would apply).\")",
                    ["Shock Energy"], q => GrantedAof3(q, "Shock Energy", friendly: false, 2, 18)),
                Exact("add_hit AP (Angelic Storm: \"Pick up to two enemy units within 6\\\", which take 4 hits with AP(2) each.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Angelic Storm"], PlainAof3("Angelic Storm", 2, 6, 4, 2, "Kingdom of Angels unit 4", 2)),
                Exact("grant_property Enhanced Angelic Blessing (Star Blessing: \"Pick up to three friendly units within 18\\\", which get Enhanced Angelic Blessing once (next time the effect would apply).\")",
                    ["Star Blessing"], q => GrantedAof3(q, "Star Blessing", friendly: true, 3, 18)),
                Exact("add_hit AP, Shatter (Lightning Bolt: \"Pick one enemy unit within 18\\\" in line of sight, which takes 6 hits with AP(1) and Shatter.\"; Shatter: \"For each unmodified result of 6 to hit, those hits get AP(+3).\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Lightning Bolt (Kingdom of Angels)"], PlainAof3("Lightning Bolt (Kingdom of Angels)", 1, 18, 6, 1, "Kingdom of Angels unit 6", 2)),
            ],
            [BooksAof.Beastmen.Uid] =
            [
                Exact("modify_roll morale (Hunting Roar: \"Pick one enemy unit within 18\\\" in line of sight, which gets -1 to Morale Test rolls once (next time the effect would apply).\"; AoF p.10: \"At the end of an activation in which a unit takes wounds that leave it with half or less of its starting size\")",
                    ["Hunting Roar"], HuntingRoarAof3),
                Exact("add_hit Disintegrate on a model (Ancestral Wrath: \"Pick one enemy model within 24\\\" in line of sight, which takes 2 hits with Disintegrate. This effect is resolved as if the target was a unit of [1].\"; Disintegrate: \"when attacking units where most models have Tough(3) or higher, this weapon gets AP(+2).\")",
                    ["Ancestral Wrath"], q => ModelHitsAof3(q, "Ancestral Wrath", 24, 2, 2)),
                Exact("grant_property Enhanced Bestial (Surge of Power: \"Pick up to two friendly units within 12\\\", which get Enhanced Bestial once (next time the effect would apply).\")",
                    ["Surge of Power"], q => GrantedAof3(q, "Surge of Power", friendly: true, 2, 12)),
                Exact("add_hit rolled, Surge (Flock Attack: \"Pick one enemy unit within 12\\\" in line of sight, which takes 4 hits with Surge. Roll as many dice as hits to see if \\\"on rolls of 6\\\" effects trigger.\"; Surge: \"For each unmodified result of 6 to hit, this weapon deals 1 extra hit\")",
                    ["Flock Attack"], q => PicksAof3(q, "Flock Attack", friendly: false, 1, 12) ?? RolledHits(q, "Flock Attack", 4, 0)),
                Exact("grant_property Regeneration (Spirit Mantle: \"Pick up to three friendly units within 18\\\", which get Regeneration once (next time the effect would apply).\")",
                    ["Spirit Mantle"], q => GrantedAof3(q, "Spirit Mantle", friendly: true, 3, 18)),
                Exact("add_hit (Destructive Flame: \"Pick one enemy unit within 18\\\" in line of sight, which takes 9 hits.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Destructive Flame"], PlainAof3("Destructive Flame", 1, 18, 9, 0, "Beastmen unit 2", 6)),
            ],
            [BooksAof.WarDisciples.Uid] =
            [
                Exact("take_test, set_condition (Terrifying Fury: \"Pick one enemy unit within 18\\\" in line of sight, which must take a morale test. If failed, it becomes Fatigued.\"; AoF p.10: \"If the test is failed, the unit is Shaken.\")",
                    ["Terrifying Fury"], q => PicksAof3(q, "Terrifying Fury", friendly: false, 1, 18) ?? TerrifyingFury(q, "Terrifying Fury")),
                Exact("add_hit AP, Purge (Brutal Massacre: \"Pick one enemy unit within 6\\\", which takes 3 hits with AP(1) and Purge.\"; Purge: \"When attacking units that are Shaken or Fatigued, this weapon gets AP(+2).\")",
                    ["Brutal Massacre"], BrutalMassacreAof3),
                Exact("grant_property Melee Evasion (Fiery Protection: \"Pick up to two friendly units within 12\\\", which get Melee Evasion once (next time the effect would apply).\")",
                    ["Fiery Protection"], q => GrantedAof3(q, "Fiery Protection", friendly: true, 2, 12)),
                Exact("add_hit AP (Headtaker Strike: \"Pick up to two enemy units within 6\\\", which take 4 hits with AP(2) each.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Headtaker Strike"], PlainAof3("Headtaker Strike", 2, 6, 4, 2, "War Disciples unit 4", 2)),
                Exact("grant_property Enhanced Warbound (War Boon: \"Pick up to three friendly units within 18\\\", which get Enhanced Warbound once (next time the effect would apply).\")",
                    ["War Boon"], q => GrantedAof3(q, "War Boon", friendly: true, 3, 18)),
                Exact("add_hit Blast (Flame of Destruction: \"Pick one enemy unit within 24\\\" in line of sight, which takes 3 hits with Blast(3).\"; Blast: \"each hit is multiplied by X, where X is up to as many hits as models in the target unit.\")",
                    ["Flame of Destruction"], q => BlastAof3(q, "Flame of Destruction", 24, 3, 3)),
            ],
            [BooksAof.DuchiesOfVinci.Uid] =
            [
                Exact("modify_stat Range (Clearview Leaves: \"Pick one enemy unit within 18\\\" in line of sight, which friendly units get +6\\\" range on their weapons when shooting against once (next time the effect would apply).\")",
                    ["Clearview Leaves"], q => GrantedAof3(q, "Clearview Leaves", friendly: false, 1, 18)),
                Exact("add_hit Puncture (Explosive Concoction: \"Pick one enemy unit within 6\\\", which takes 3 hits with Puncture.\"; Puncture: \"when attacking units where most models have Defense 2+ to Defense 3+, this weapon gets AP(+2).\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Explosive Concoction"], PlainAof3("Explosive Concoction", 1, 6, 3, 2, "Duchies of Vinci unit 2", 1)),
                Exact("grant_property Steadfast (Mesmer Oils: \"Pick up to two friendly units within 12\\\", which get Steadfast once (next time the effect would apply).\")",
                    ["Mesmer Oils"], q => GrantedAof3(q, "Mesmer Oils", friendly: true, 2, 12)),
                Exact("add_hit (Choking Fog: \"Pick up to two enemy units within 9\\\", which take 4 hits each.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Choking Fog"], PlainAof3("Choking Fog", 2, 9, 4, 0, "Duchies of Vinci unit 4", 2)),
                Exact("grant_property Enhanced Vinci Tech (Fury Herbs: \"Pick up to three friendly units within 18\\\", which get Enhanced Vinci Tech once (next time the effect would apply).\")",
                    ["Fury Herbs"], q => GrantedAof3(q, "Fury Herbs", friendly: true, 3, 18)),
                Exact("add_hit Shred (Neurotoxin Gas: \"Pick one enemy unit within 18\\\" in line of sight, which takes 6 hits with Shred.\"; Shred: \"For each unmodified result of 1 to block hits, this weapon deals 1 extra wound.\")",
                    ["Neurotoxin Gas"], NeurotoxinGasAof3),
            ],
            [BooksAof.OssifiedUndead.Uid] =
            [
                Exact("grant_property Enhanced Ossified (Rapid Ossification: \"Pick one friendly unit within 12\\\", which gets Enhanced Ossified once (next time the effect would apply).\")",
                    ["Rapid Ossification"], q => GrantedAof3(q, "Rapid Ossification", friendly: true, 1, 12)),
                Exact("add_hit AP on a model (Deep Fracture: \"Pick one enemy model within 18\\\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].\")",
                    ["Deep Fracture"], q => ModelHitsAof3(q, "Deep Fracture", 18, 2, 1)),
                Exact("grant_property Furious (Soul Enslaver: \"Pick up to two enemy units within 18\\\" in line of sight, which friendly units gets Furious against once (next time the effect would apply).\")",
                    ["Soul Enslaver"], q => GrantedAof3(q, "Soul Enslaver", friendly: false, 2, 18)),
                Exact("add_hit (Bone Breaker: \"Pick one enemy unit within 18\\\" in line of sight, which takes 4 hits.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Bone Breaker"], PlainAof3("Bone Breaker", 1, 18, 4, 0, "Ossified Undead unit 4", 2)),
                Exact("grant_property Unstoppable (Drain Spirit: \"Pick up to three friendly units within 18\\\", which get Unstoppable on its weapons in melee once (next time the effect would apply).\")",
                    ["Drain Spirit"], q => GrantedAof3(q, "Drain Spirit", friendly: true, 3, 18)),
                Exact("add_hit rolled, Shatter (Shattering Blast: \"Pick one enemy unit within 18\\\" in line of sight, which takes 6 hits with AP(1) and Shatter. Roll as many dice as hits to see if \\\"on rolls of 6\\\" effects trigger.\"; Shatter: \"For each unmodified result of 6 to hit, those hits get AP(+3).\")",
                    ["Shattering Blast"], q => SixesApAof3(q, "Shattering Blast", 18, 6, 1, 3)),
            ],
            [BooksAof.HighElves.Uid] =
            [
                Exact("grant_property Enhanced Highborn (Path to Glory: \"Pick one friendly unit within 12\\\", which gets Enhanced Highborn once (next time the effect would apply).\")",
                    ["Path to Glory"], q => GrantedAof3(q, "Path to Glory", friendly: true, 1, 12)),
                Exact("add_hit Blast (Arcane Blast: \"Pick one enemy unit within 18\\\" in line of sight, which takes 1 hit with Blast(3).\"; Blast: \"each hit is multiplied by X, where X is up to as many hits as models in the target unit.\")",
                    ["Arcane Blast"], q => BlastAof3(q, "Arcane Blast", 18, 1, 3)),
                Exact("modify_roll hit (Eagle-Eyed Focus: \"Pick up to two enemy units within 18\\\" in line of sight, which friendly units get +1 to hit rolls when shooting against once (next time the effect would apply).\")",
                    ["Eagle-Eyed Focus"], q => GrantedAof3(q, "Eagle-Eyed Focus", friendly: false, 2, 18)),
                Exact("add_hit (High Tempest: \"Pick up to two enemy units within 9\\\", which take 4 hits each.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["High Tempest"], PlainAof3("High Tempest", 2, 9, 4, 0, "High Elves unit 4", 2)),
                Exact("grant_property Bane (Magical Surge: \"Pick up to three friendly units within 18\\\", which get Bane on its weapons in melee once (next time the effect would apply).\")",
                    ["Magical Surge"], q => GrantedAof3(q, "Magical Surge", friendly: true, 3, 18)),
                Exact("add_hit rolled, Fracture (Magic Arrows: \"Pick one enemy unit within 24\\\" in line of sight, which takes 6 hits with Fracture. Roll as many dice as hits to see if \\\"on rolls of 6\\\" effects trigger.\"; Fracture: \"For each unmodified result of 6 to hit, those hits get AP(+2).\")",
                    ["Magic Arrows"], q => SixesApAof3(q, "Magic Arrows", 24, 6, 0, 2)),
            ],
            [BooksAof.GiantTribesChangeDisciples.Uid] =
            [
                Exact("remove_spell_tokens (Shifting Form: \"Pick one enemy unit within 18\\\" in line of sight, which loses 2 spell tokens. Note that the target may not spend those spell tokens to prevent this effect.\")",
                    ["Shifting Form"], q => PicksAof3(q, "Shifting Form", friendly: false, 1, 18) ?? ShiftingForm(q, "Shifting Form")),
                // Lacerate's re-roll is decided on the blocks as first rolled, so no dice fix shows it: the check judges every block on the faces the
                // seed rolls, and the repeated game spells-change-disciples-lacerate holds a re-rolled 6 (SuiteCatalog.SpellsAof.Repeated.cs).
                Exact("add_hit Lacerate (Sky Blaze: \"Pick one enemy unit within 12\\\" in line of sight, which takes 3 hits with Lacerate.\"; Lacerate: \"When attacking, the target must re-roll unmodified Defense results of 6.\")",
                    ["Sky Blaze"], q => HitsAof3(q, "Sky Blaze", 1, 12, RerollsAof3(3, d => d.Raw == 6))),
                Exact("grant_property Bane when Shooting (Breath of Change: \"Pick up to two friendly units within 12\\\", which get Bane when Shooting once (next time the effect would apply).\"; AoF p.13: \"Effects from multiple instances of the same special rule or spell don’t stack\")",
                    ["Breath of Change"], q => PicksAof3(q, "Breath of Change", friendly: true, 2, 12) ?? BreathOfChange(q)),
                Exact("add_hit AP (Power Bolt: \"Pick one enemy unit within 12\\\" in line of sight, which takes 4 hits with AP(2).\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Power Bolt"], PlainAof3("Power Bolt", 1, 12, 4, 2, "Giant Tribes Change Disciples unit 4", 2)),
                Exact("grant_property Enhanced Changebound (Change Boon: \"Pick up to three friendly units within 18\\\", which get Enhanced Changebound once (next time the effect would apply).\")",
                    ["Change Boon"], q => GrantedAof3(q, "Change Boon", friendly: true, 3, 18)),
                Exact("add_hit (Mutating Inferno: \"Pick up to two enemy units within 24\\\" in line of sight, which take 3 hits each.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Mutating Inferno"], PlainAof3("Mutating Inferno", 2, 24, 3, 0, "Giant Tribes Change Disciples unit 6", 1)),
            ],
            [BooksAof.ShadowStalkers.Uid] =
            [
                Exact("grant_property Unpredictable Fighter (Dream Haunter: \"Pick one enemy unit within 18\\\" in line of sight, which friendly units gets Unpredictable Fighter against once (next time the effect would apply).\")",
                    ["Dream Haunter"], q => GrantedAof3(q, "Dream Haunter", friendly: false, 1, 18)),
                Exact("add_hit AP, Deadly (Spectral Light: \"Pick one enemy unit within 6\\\", which takes 1 hit with AP(2) and Deadly(3).\"; Deadly: \"Assign each wound to one model, and multiply it by X.\")",
                    ["Spectral Light"], SpectralLightAof3),
                Exact("modify_stat (Combat Possession: \"Pick up to two friendly units within 12\\\", which moves +2\\\" when using Advance actions and +4\\\" when using Rush/Charge actions once (next time the effect would apply).\"; AoF p.7: \"Advance - Moves 6”\")",
                    ["Combat Possession"], q => PicksAof3(q, "Combat Possession", friendly: true, 2, 12) ?? ShockSpeed(q, "Combat Possession")),
                Exact("add_hit Destructive (Maze Vines: \"Pick one enemy unit within 18\\\" in line of sight, which takes 4 hits with Destructive.\"; Destructive: \"When attacking units with more than half of their total size or Tough value (for single-model units), those hits get AP(+1).\")",
                    ["Maze Vines"], MazeVinesAof3),
                Exact("grant_property Enhanced Shadowborn (Labyrinthian Sparkle: \"Pick up to three friendly units within 18\\\", which get Enhanced Shadowborn once (next time the effect would apply).\")",
                    ["Labyrinthian Sparkle"], q => GrantedAof3(q, "Labyrinthian Sparkle", friendly: true, 3, 18)),
                Exact("add_hit (Chill of Death: \"Pick one enemy unit within 18\\\" in line of sight, which takes 9 hits.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Chill of Death"], PlainAof3("Chill of Death", 1, 18, 9, 0, "Shadow Stalkers unit 6", 3)),
            ],
            [BooksAof.HumanEmpire.Uid] =
            [
                Exact("grant_property Enhanced Hold the Line (Aura of Heroism: \"Pick one friendly unit within 12\\\", which gets Enhanced Hold the Line once (next time the effect would apply).\")",
                    ["Aura of Heroism (Human Empire)"], q => GrantedAof3(q, "Aura of Heroism (Human Empire)", friendly: true, 1, 12)),
                Exact("add_hit AP on a model (Spirit Leech: \"Pick one enemy model within 18\\\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].\")",
                    ["Spirit Leech"], q => ModelHitsAof3(q, "Spirit Leech", 18, 2, 1)),
                Exact("modify_roll hit (Magic Targeting: \"Pick up to two enemy units within 18\\\" in line of sight, which friendly units get +1 to hit rolls in melee against once (next time the effect would apply).\")",
                    ["Magic Targeting"], q => GrantedAof3(q, "Magic Targeting", friendly: false, 2, 18)),
                Exact("add_hit rolled, Fracture (Fire Ball: \"Pick one enemy unit within 18\\\" in line of sight, which takes 4 hits with Fracture. Roll as many dice as hits to see if \\\"on rolls of 6\\\" effects trigger.\"; Fracture: \"For each unmodified result of 6 to hit, those hits get AP(+2).\")",
                    ["Fire Ball (Human Empire)"], q => SixesApAof3(q, "Fire Ball (Human Empire)", 18, 4, 0, 2)),
                Exact("grant_property AP (Elemental Form: \"Pick up to three friendly units within 18\\\", which get AP(+1) on its weapons in melee once (next time the effect would apply).\")",
                    ["Elemental Form"], q => GrantedAof3(q, "Elemental Form", friendly: true, 3, 18)),
                Exact("add_hit (Blood Hex: \"Pick one enemy unit within 18\\\" in line of sight, which takes 9 hits.\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Blood Hex"], PlainAof3("Blood Hex", 1, 18, 9, 0, "Human Empire unit 6", 3)),
            ],
            [BooksAof.Ogres.Uid] =
            [
                Exact("grant_property Unwieldy (Crack Spirits: \"Pick one enemy unit within 18\\\" in line of sight, which gets Unwieldy on its weapons in melee once (next time the effect would apply).\")",
                    ["Crack Spirits"], q => GrantedAof3(q, "Crack Spirits", friendly: false, 1, 18)),
                Exact("add_hit AP on a model (Gobble Up: \"Pick one enemy model within 18\\\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].\")",
                    ["Gobble Up"], q => ModelHitsAof3(q, "Gobble Up", 18, 2, 1)),
                Exact("grant_property Spell Resistance (Battle Guts: \"Pick up to two friendly units within 12\\\", which get Spell Resistance once (next time the effect would apply).\")",
                    ["Battle Guts"], q => GrantedAof3(q, "Battle Guts", friendly: true, 2, 12)),
                Exact("add_hit Fragment (Great Trampling: \"Pick one enemy unit within 12\\\" in line of sight, which takes 4 hits with Fragment.\"; Fragment: \"When attacking units where most models have Defense 4+ to Defense 6+, the target must re-roll successful unmodified Defense results of 4-6.\")",
                    ["Great Trampling"], q => HitsAof3(q, "Great Trampling", 1, 12, RerollsAof3(4, d => d.Raw >= 4 && d.Success))),
                Exact("grant_property Enhanced Destroyer (Gorging Feast: \"Pick up to three friendly units within 18\\\", which get Enhanced Destroyer once (next time the effect would apply).\")",
                    ["Gorging Feast"], q => GrantedAof3(q, "Gorging Feast", friendly: true, 3, 18)),
                Exact("add_hit AP (Ice Maw: \"Pick one enemy unit within 18\\\" in line of sight, which takes 6 hits with AP(2).\"; AoF p.8: \"all failed rolls cause one wound each to the target\")",
                    ["Ice Maw"], PlainAof3("Ice Maw", 1, 18, 6, 2, "Ogres unit 6", 2)),
            ],
        };
    }
}
