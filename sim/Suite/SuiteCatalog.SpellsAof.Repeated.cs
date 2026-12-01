using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// The repeated AoF spell games, in the 3.6 shape (Repeated36): one spell cast by every unit of its book's army, each caster aimed at one target unit
/// (Aimed), every cast keyed to pass. They hold a rule whose acting die is a face as rolled (a forced re-roll is decided inside roll-to-block on the
/// dice as first rolled, before a DiceFix lands): enough dice that the face is missing in under one run in a million, the check requiring it (Need),
/// and the rule's absence where its condition is not met (a target of another Defense or Tough, TargetDefenseOf/TargetToughOf; a block from at or
/// under half the range; a unit at half or less). Each covers nothing: its check reports against the spell.
/// </summary>
public static partial class SuiteCatalog
{
    public const string ThunderClapNameAof = "spells-eternal-wardens-smash", SpiritVinesNameAof = "spells-wood-elves-smash",
        CleansingSpiritNameAof = "spells-halflings-decimate", PutrefactionNameAof = "spells-plague-disciples-decimate",
        PutrefactionDaemonsNameAof = "spells-daemons-of-plague-decimate", SkyBlazeNameAof = "spells-change-disciples-lacerate",
        BladeStormNameAof = "spells-dark-elves-lacerate", SearingGazeNameAof = "spells-chivalrous-kingdoms-bane", StingingSpiderNameAof = "spells-goblins-bane",
        BoneStrikeNameAof = "spells-orcs-bane", SerpentEggNameAof = "spells-saurians-bane", BeautifulPainNameAof = "spells-daemons-of-lust-obliterate",
        CleansingLightNameAof = "spells-chivalrous-kingdoms-obliterate", CursedStrikeNameAof = "spells-vampiric-undead-fragment",
        GreatTramplingNameAof = "spells-ogres-fragment", ReapingTerrorNameAof = "spells-ghostly-undead-reap", SeaStormNameAof = "spells-deep-sea-elves-reap",
        ExplosiveConcoctionNameAof = "spells-duchies-of-vinci-puncture", PiranhaSwarmNameAof = "spells-saurians-puncture",
        AncestralWrathNameAof = "spells-beastmen-disintegrate";

    /// <summary>The AoF spell games that are no book's game: each casts one spell from every unit (SpellGamesTests leaves them out of the per-book checks).</summary>
    public static readonly IReadOnlyList<string> RepeatedSpellGamesAof =
    [
        ThunderClapNameAof, SpiritVinesNameAof, CleansingSpiritNameAof, PutrefactionNameAof, PutrefactionDaemonsNameAof, SkyBlazeNameAof, BladeStormNameAof,
        SearingGazeNameAof, StingingSpiderNameAof, BoneStrikeNameAof, SerpentEggNameAof, BeautifulPainNameAof, CleansingLightNameAof, CursedStrikeNameAof,
        GreatTramplingNameAof, ReapingTerrorNameAof, SeaStormNameAof, ExplosiveConcoctionNameAof, PiranhaSwarmNameAof, AncestralWrathNameAof,
    ];

    /// <summary>The rule with further cases the game must show.</summary>
    static WeaponRuleAof Needing(WeaponRuleAof rule, params (string What, Func<LogQueries, HitCaseAof, bool> Seen)[] more) => rule with { Need = [.. rule.Need, .. more] };

    static bool SixAof(Die d) => d.Raw == 6;
    static bool SuccessfulFourToSixAof(Die d) => d.Success && d.Raw >= 4;

    static WeaponRuleAof DisintegrateAof => new("Disintegrate", "Ignores Regeneration, and when attacking units where most models have Tough(3) or higher, this weapon gets AP(+2).")
    {
        ExtraAp = (q, c, _) => MostToughThreeAof(q, c.Target) ? 2 : 0,
        Need = [("at a unit where most models have Tough(3) or higher", (q, c) => MostToughThreeAof(q, c.Target)), ("at a unit where they do not", (q, c) => !MostToughThreeAof(q, c.Target))],
    };

    static WeaponRuleAof SixRolledAof(WeaponRuleAof rule) => Needing(rule, ("with a 6 rolled to block", (_, c) => RolledAof(c, SixAof)));

    // Durable single-model targets at Defense 2+: no target falls to half in four rounds, and a 6 or a successful 4-6 is a face as rolled at any AP.
    static readonly Func<int, int> Durable = _ => 100;

    static IEnumerable<TestGame> RepeatedAofGames(Tabletop.Engine.Properties.PropertySet set)
    {
        // Smash (18", over 9"): twelve casters at x 1.5, 4.5 … 34.5; ten aimed at a target 10.5" to 16.5" across (over half: 80 dice, (5/6)^80 = 4.6e-7 for no 6),
        // units 4 and 9 at one 4.5" and 7.5" across (at or under).
        yield return RepeatedAof(set, "-MrGWaleoZR7pxIn", "Thunder Clap", ThunderClapNameAof,
            HitsAof("Thunder Clap", "Thunder Clap", "Pick one enemy unit within 18\" in line of sight, which takes 2 hits with AP(1) and Smash.", 2, 1,
                Needing(SmashAof(18), ("from over 9\" with a 6 rolled to block", (q, c) => OverHalfRange(q, c.Hits, 18) == true && RolledAof(c, SixAof)))),
            [2, 2, 2, 1, 3, 3, 1, 1, 2, 2, 2, 2], new SpellSetup(TargetModels: 1, TargetToughOf: Durable, TargetDefense: 2));
        // Eight casters at x 2.25 … 33.75; six aimed 11.25" to 15.75" across (96 dice over half: 2.5e-8), units 3 and 6 at 5.25" and 6.75".
        yield return RepeatedAof(set, "qtuyeoRfXKlNflK0", "Spirit Vines", SpiritVinesNameAof,
            HitsAof("Spirit Vines", "Spirit Vines", "Pick one enemy unit within 18\" in line of sight, which takes 4 hits with AP(1) and Smash.", 4, 1,
                Needing(SmashAof(18), ("from over 9\" with a 6 rolled to block", (q, c) => OverHalfRange(q, c.Hits, 18) == true && RolledAof(c, SixAof)))),
            [2, 2, 1, 3, 1, 2, 2, 2], new SpellSetup(TargetModels: 1, TargetToughOf: Durable, TargetDefense: 2));

        // Decimate: three-model targets; target unit 1 of Tough(1) models takes unit 1's first cast with its blocks keyed to two failures (1 of 3 left), and
        // unit 2's casts meet it at a third. Targets 2 and 3 (Tough(100)) stay whole: seven casters, 28 casts at them.
        static SpellSetup Decimating() => new(TargetToughOf: j => j == 1 ? 1 : 100, TargetDefenseOf: j => j == 1 ? 4 : 2);
        static WeaponRuleAof SixOverHalf() => Needing(DecimateAof, ("over half with a 6 rolled to block", (q, c) => OverHalfSizeAof(q, c) && RolledAof(c, SixAof)));
        // Cleansing Spirit: 3 blocks a cast at a whole unit (Blast(3)), 84 dice over half: 2.2e-7.
        yield return RepeatedAof(set, "0EXXlzFwAk3q1n5e", "Cleansing Spirit", CleansingSpiritNameAof,
            HitsAof("Cleansing Spirit", "Cleansing Spirit", "Pick one enemy unit within 18\" in line of sight, which takes 1 hit with Blast(3) and Decimate.", 1, 0, BlastAof, SixOverHalf()),
            [1, 1, 2, 2, 2, 3, 3, 3, 3], Decimating(), [BlocksAof("Halflings", 1, 0, 1, 1, 6)]);
        // Rapid Putrefaction (2 hits, AP(1)): twelve casters, ten at targets 2 and 3: 80 dice over half, 4.6e-7.
        yield return RepeatedAof(set, "upWNWC9UIXtQP2o_", "Rapid Putrefaction (Giant Tribes Plague Disciples)", PutrefactionNameAof,
            HitsAof("Rapid Putrefaction (Giant Tribes Plague Disciples)", "Rapid Putrefaction", "Pick one enemy unit within 12\" in line of sight, which takes 2 hits with AP(1) and Decimate.", 2, 1, SixOverHalf()),
            [1, 1, 2, 2, 2, 2, 2, 2, 3, 3, 3, 3], Decimating(), [BlocksAof("Plague Disciples", 1, 0, 1, 1)]);
        // Rapid Putrefaction (3 hits): nine casters, seven at targets 2 and 3: 84 dice over half, 2.2e-7.
        yield return RepeatedAof(set, "vJuokTQpJWj3_MrJ", "Rapid Putrefaction (Daemons of Plague)", PutrefactionDaemonsNameAof,
            HitsAof("Rapid Putrefaction (Daemons of Plague)", "Rapid Putrefaction", "Pick one enemy unit within 12\" in line of sight, which takes 3 hits with Decimate.", 3, 0, SixOverHalf()),
            [1, 1, 2, 2, 2, 3, 3, 3, 3], Decimating(), [BlocksAof("Daemons of Plague", 1, 0, 1, 1, 6)]);

        // Bane and Lacerate act on every block: each caster at its nearest target, 96 dice or more ((5/6)^96 = 2.5e-8).
        int[] eight = [1, 1, 1, 2, 2, 3, 3, 3], six = [1, 1, 2, 2, 3, 3];
        var durable = new SpellSetup(TargetModels: 1, TargetToughOf: Durable, TargetDefense: 2);
        yield return RepeatedAof(set, "CNOmkR5Q2C7Dc4Nm", "Sky Blaze", SkyBlazeNameAof,
            HitsAof("Sky Blaze", "Sky Blaze", "Pick one enemy unit within 12\" in line of sight, which takes 3 hits with Lacerate.", 3, 0, SixRolledAof(LacerateAof)), eight, durable);
        yield return RepeatedAof(set, "IKT625BeGZtF67EA", "Blade Storm", BladeStormNameAof,
            HitsAof("Blade Storm", "Blade Storm", "Pick one enemy unit within 24\" in line of sight, which takes 6 hits with Lacerate.", 6, 0, SixRolledAof(LacerateAof)), six, durable);
        yield return RepeatedAof(set, "FF4UemWHh60T1VRq", "Searing Gaze", SearingGazeNameAof,
            HitsAof("Searing Gaze", "Searing Gaze", "Pick one enemy unit within 6\", which takes 3 hits with Bane.", 3, 0, SixRolledAof(BaneAof)), eight, durable);
        yield return RepeatedAof(set, "q9BQlBp583ZuuOnQ", "Stinging Spider", StingingSpiderNameAof,
            HitsAof("Stinging Spider", "Stinging Spider", "Pick one enemy unit within 6\", which takes 6 hits with Bane.", 6, 0, SixRolledAof(BaneAof)), six, durable);
        yield return RepeatedAof(set, "AQSDPFVL1DiNNnSU", "Bone Strike", BoneStrikeNameAof,
            HitsAof("Bone Strike", "Bone Strike", "Pick one enemy unit within 6\", which takes 3 hits with Bane.", 3, 0, SixRolledAof(BaneAof)), eight, durable);
        yield return RepeatedAof(set, "BubhE1kUpgYbqZvW", "Serpent Egg", SerpentEggNameAof,
            HitsAof("Serpent Egg", "Serpent Egg", "Pick one enemy unit within 12\", which takes 9 hits with Bane.", 9, 0, SixRolledAof(BaneAof)), six, durable);

        // Obliterate's Tough(3) line: target unit 2 of Tough(2) models at Defense 2+, five models a unit so it lasts, units 1 and 3 Tough(100) at Defense 4+.
        // Beautiful Pain (4 hits): two casters at unit 2, 32 dice (no successful 4-6: (1/2)^32), four at units 1 and 3, 64 dice.
        yield return RepeatedAof(set, "CuyCCyZTIHo5rc0Z", "Beautiful Pain", BeautifulPainNameAof,
            HitsAof("Beautiful Pain", "Beautiful Pain", "Pick one enemy unit within 12\" in line of sight, which takes 4 hits with Obliterate.", 4, 0,
                Needing(ObliterateAof,
                    ("at a unit where most models have Tough(3) or higher, a successful 4-6 rolled", (q, c) => MostToughThreeAof(q, c.Target) && RolledAof(c, SuccessfulFourToSixAof)),
                    ("at a unit where they do not, a successful 4-6 rolled", (q, c) => !MostToughThreeAof(q, c.Target) && RolledAof(c, SuccessfulFourToSixAof)))),
            six, new SpellSetup(TargetModels: 5, TargetToughOf: j => j == 2 ? 2 : 100, TargetDefenseOf: j => j == 2 ? 2 : 4));
        // Cleansing Light (3 hits, AP(3), a model): at Defense 2+ a raw 5 or 6 blocks, 1 in 3; four casters at units 1 and 3, 48 dice ((2/3)^48 = 3.6e-9);
        // two at unit 2's Tough(2) models, a block there.
        yield return RepeatedAof(set, "FF4UemWHh60T1VRq", "Cleansing Light", CleansingLightNameAof,
            HitsAof("Cleansing Light", "Cleansing Light", "Pick one enemy model within 24\" in line of sight, which takes 3 hits with AP(3) and Obliterate. This effect is resolved as if the target was a unit of [1].", 3, 3,
                Needing(ObliterateAof,
                    ("at a unit where most models have Tough(3) or higher, a successful 4-6 rolled", (q, c) => MostToughThreeAof(q, c.Target) && RolledAof(c, SuccessfulFourToSixAof)),
                    ("at a unit where they do not", (q, c) => !MostToughThreeAof(q, c.Target)))),
            six, new SpellSetup(TargetToughOf: j => j == 2 ? 2 : 100, TargetDefense: 2));

        // Fragment's Defense line: single Tough(100) targets at Defense 4+, 3+ and 5+; a successful 4-6 is 1 in 2 at 4+ and 3+, 1 in 3 at 5+.
        static SpellSetup Fragmenting() => new(TargetModels: 1, TargetToughOf: Durable, TargetDefenseOf: j => j switch { 1 => 4, 2 => 3, _ => 5 });
        static WeaponRuleAof FragmentBoth() => Needing(FragmentAof,
            ("at Defense 4+ to 6+, a successful 4-6 rolled", (_, c) => c.Blocks.All(r => r.Roll.Threshold >= 4) && RolledAof(c, SuccessfulFourToSixAof)),
            ("at Defense 3+, a successful 4-6 rolled", (_, c) => c.Blocks.All(r => r.Roll.Threshold == 3) && RolledAof(c, SuccessfulFourToSixAof)));
        // Cursed Strike (3 hits): 24 dice at the Defense 3+ target ((1/2)^24 = 6e-8), 48 at the others.
        yield return RepeatedAof(set, "qABIfXYbYxmA75yL", "Cursed Strike", CursedStrikeNameAof,
            HitsAof("Cursed Strike", "Cursed Strike", "Pick one enemy unit within 6\", which takes 3 hits with Fragment.", 3, 0, FragmentBoth()), six, Fragmenting());
        yield return RepeatedAof(set, "lpRj9EBwROpO1um7", "Great Trampling", GreatTramplingNameAof,
            HitsAof("Great Trampling", "Great Trampling", "Pick one enemy unit within 12\" in line of sight, which takes 4 hits with Fragment.", 4, 0, FragmentBoth()), six, Fragmenting());

        // Reap: target unit 1 charges a caster at its activation, the first of each later round (the target army finishes first), and is Fatigued for the
        // rest of the round (AoF p.9); every caster within reach of it aims at it, the rest at units 2 and 3, which Rush. Defense 2+: a successful 4-6 is
        // 1 in 2 at AP(1) too. The casts are not keyed (a caster that lost a melee may stand Shaken for an activation).
        static SpellSetup Reaping() => new(TargetToughOf: Durable, TargetDefense: 2, BlueAction: j => j == 1 ? "Charge" : "Rush");
        static WeaponRuleAof ReapBoth() => Needing(ReapAof,
            ("at a Shaken or Fatigued unit, a successful 4-6 rolled", (q, c) => ShakenOrFatiguedAof(q, c) && RolledAof(c, SuccessfulFourToSixAof)),
            ("at a unit neither Shaken nor Fatigued, a successful 4-6 rolled", (q, c) => !ShakenOrFatiguedAof(q, c) && RolledAof(c, SuccessfulFourToSixAof)));
        // Reaping Terror (6", 3 rolled hits): sixteen casters at x 1.125, 3.375 … 34.875; the six at x 1.125 to 12.375 reach target unit 1, 18 casts in rounds
        // 2 to 4. A cast misses the face when it fails (1 in 6) or its 3 dice hold no successful 4-6 (1 in 8): 0.271 a cast, 0.271^18 = 6e-11, 3e-9 with three
        // casts lost to a Shaken caster.
        yield return RepeatedAof(set, "mdT4HVzHUmxGevc_", "Reaping Terror", ReapingTerrorNameAof,
            RolledHitsAof("Reaping Terror", "Reaping Terror", "Pick one enemy unit within 6\", which takes 3 hits with AP(1) and Reap. Roll as many dice as hits to see if \"on rolls of 6\" effects trigger.", 3, 1, ReapBoth()),
            [1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3], Reaping(), keyed: false);
        // Sea Storm (18", 1 hit, Blast(3)): six casters at target unit 1, 18 casts in rounds 2 to 4, 3 blocks each: 0.271^18 = 6e-11 as above.
        yield return RepeatedAof(set, "L1zCkfmeAongLj1X", "Sea Storm", SeaStormNameAof,
            HitsAof("Sea Storm", "Sea Storm", "Pick one enemy unit within 18\" in line of sight, which takes 1 hit with Blast(3) and Reap.", 1, 0, BlastAof, ReapBoth()),
            [1, 1, 1, 1, 1, 1, 2, 2, 2, 3, 3, 3], Reaping(), keyed: false);

        // Puncture's Defense line: single Tough(100) targets at Defense 3+, 4+ and 2+; a block at each.
        static SpellSetup Puncturing() => new(TargetModels: 1, TargetToughOf: Durable, TargetDefenseOf: j => j switch { 1 => 3, 2 => 4, _ => 2 });
        static WeaponRuleAof PunctureBoth() => Needing(PunctureAof,
            ("at Defense 2+ to 3+", (_, c) => c.Blocks.All(r => r.Roll.Threshold <= 3)), ("at Defense 4+", (_, c) => c.Blocks.All(r => r.Roll.Threshold >= 4)));
        yield return RepeatedAof(set, "VU1EFPa2uODffW8D", "Explosive Concoction", ExplosiveConcoctionNameAof,
            HitsAof("Explosive Concoction", "Explosive Concoction", "Pick one enemy unit within 6\", which takes 3 hits with Puncture.", 3, 0, PunctureBoth()), six, Puncturing());
        yield return RepeatedAof(set, "BubhE1kUpgYbqZvW", "Piranha Swarm", PiranhaSwarmNameAof,
            HitsAof("Piranha Swarm", "Piranha Swarm", "Pick one enemy unit within 12\" in line of sight, which takes 2 hits with Puncture.", 2, 0, PunctureBoth()), six, Puncturing());
        // Disintegrate's Tough line: target unit 2 of Tough(2) models, the others Tough(100).
        yield return RepeatedAof(set, "TciwNI3AOMXAM-dr", "Ancestral Wrath", AncestralWrathNameAof,
            HitsAof("Ancestral Wrath", "Ancestral Wrath", "Pick one enemy model within 24\" in line of sight, which takes 2 hits with Disintegrate. This effect is resolved as if the target was a unit of [1].", 2, 0, DisintegrateAof),
            six, new SpellSetup(TargetToughOf: j => j == 2 ? 2 : 100));
    }

    /// <summary>
    /// A book's spell game whose units all cast one spell, unit k at target unit aims[k - 1], every unit on its lane; keyed: every cast of the four
    /// rounds passes. Covers nothing: its check reports against the spell.
    /// </summary>
    static TestGame RepeatedAof(Tabletop.Engine.Properties.PropertySet set, string uid, string spell, string name, GameCheck check, int[] aims, SpellSetup setup,
        IReadOnlyList<DiceFix>? dice = null, bool keyed = true)
    {
        var book = set.Books[uid] with { Spells = [.. Enumerable.Repeat(spell, aims.Length)] };
        IReadOnlyList<DiceFix> passes = keyed ? [.. Enumerable.Range(1, aims.Length).SelectMany(k => Enumerable.Range(0, 4).Select(o => PassAof(book.Name, k, o)))] : [];
        var game = SpellGames.Game(book, seed: 1, set, setup with { Bonus = 6, Targets = Aimed(spell, aims) }, [.. passes, .. dice ?? []], [check], firstCastsPass: false);
        return (game with { Name = name, Scenario = game.Scenario with { Name = name }, Covers = [], Checks = [.. game.Checks.Where(c => c.Name != Checks.FiredAll().Name)] }).InAof();
    }
}
