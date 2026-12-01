using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// The checks of Age of Fantasy 3.6 spell table 2 (SpellTablesAof2): one per spell, each quoting the spell's AoF text and, for a rule its hits
/// carry or its grant acts by, that rule's text (a core rule by its AoF page). A grant whose rule acts only when the holder attacks, or in a state
/// the spell game never reaches (Shaken, terrain, over 9"), is checked by the grant each cast writes, as 3.6's Triangulation Bots is.
/// </summary>
public static partial class SuiteCatalog
{
    public const string ProtectionOfTheHuntressCheckAof2 = "grant_property (Protection of the Huntress: \"Pick one friendly unit within 12\\\", which gets Fortified once (next time the effect would apply).\")";
    public const string SearingGazeCheckAof2 = "add_hit, grant_property Bane (Searing Gaze: \"Pick one enemy unit within 6\\\", which takes 3 hits with Bane.\"; AoF p.13 Bane: \"Ignores Regeneration, and when attacking, the target must re-roll unmodified Defense results of 6.\")";
    public const string CurseOfTheHuntressCheckAof2 = "grant_property (Curse of the Huntress: \"Pick up to two enemy units within 18\\\" in line of sight, which friendly units gets Surge on their weapons against once (next time the effect would apply).\")";
    public const string WrathOfTheHuntressCheckAof2 = "add_hit, grant_property AP (Wrath of the Huntress: \"Pick one enemy unit within 12\\\" in line of sight, which takes 4 hits with AP(2).\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\")";
    public const string GreatHuntCheckAof2 = "grant_property (Great Hunt: \"Pick up to three friendly units within 18\\\", which get Enhanced Vale Oath once (next time the effect would apply).\")";
    public const string CleansingLightCheckAof2 = "add_hit, grant_property AP, Obliterate (Cleansing Light: \"Pick one enemy model within 24\\\" in line of sight, which takes 3 hits with AP(3) and Obliterate. This effect is resolved as if the target was a unit of [1].\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\"; Obliterate: \"Ignores Regeneration, and when attacking units where most models have Tough(3) or higher, the target must re-roll successful unmodified Defense results of 4-6.\")";
    public const string AuraOfHeroismCheckAof2 = "modify_roll (Aura of Heroism: \"Pick one friendly unit within 12\\\", which gets +1 to Morale Test rolls once (next time the effect would apply).\")";
    public const string SpiritLeechCheckAof2 = "add_hit, grant_property AP (Spirit Leech: \"Pick one enemy model within 18\\\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\")";
    public const string MagicTargetingCheckAof2 = "modify_roll (Magic Targeting: \"Pick up to two enemy units within 18\\\" in line of sight, which friendly units get +1 to hit rolls in melee against once (next time the effect would apply).\")";
    public const string FireBallCheckAof2 = "add_hit rolled, grant_property Surge (Fire Ball: \"Pick one enemy unit within 12\\\" in line of sight, which takes 4 hits with Surge. Roll as many dice as hits to see if \\\"on rolls of 6\\\" effects trigger.\"; AoF p.15 Surge: \"For each unmodified result of 6 to hit, this weapon deals 1 extra hit\")";
    public const string ElementalFormCheckAof2 = "grant_property (Elemental Form: \"Pick up to three friendly units within 18\\\", which get AP(+1) on its weapons in melee once (next time the effect would apply).\")";
    public const string BloodHexCheckAof2 = "add_hit (Blood Hex: \"Pick one enemy unit within 18\\\" in line of sight, which takes 9 hits.\")";
    public const string DarkIsleSpiritCheckAof2 = "grant_property (Dark Isle Spirit: \"Pick one friendly unit within 12\\\", which gets Enhanced Harassing once (next time the effect would apply).\")";
    public const string BlackBoltCheckAof2 = "add_hit, grant_property AP, Deadly (Black Bolt: \"Pick one enemy unit within 6\\\", which takes 1 hit with AP(2) and Deadly(3).\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\"; AoF p.14 Deadly(X): \"Assign each wound to one model, and multiply it by X.\")";
    public const string WorldOfPainCheckAof2 = "grant_property (World of Pain: \"Pick up to two enemy units within 18\\\" in line of sight, which friendly units gets Rapid Charge against once (next time the effect would apply).\")";
    public const string StormWaveCheckAof2 = "add_hit, grant_property Blast (Storm Wave: \"Pick one enemy unit within 18\\\" in line of sight, which takes 2 hits with Blast(3).\"; AoF p.13 Blast(X): \"after resolving other special rules, each hit is multiplied by X, where X is up to as many hits as models in the target unit.\")";
    public const string HealingWindsCheckAof2 = "grant_property (Healing Winds: \"Pick up to three friendly units within 18\\\", which get Regeneration once (next time the effect would apply).\")";
    public const string BladeStormCheckAof2 = "add_hit, grant_property Lacerate (Blade Storm: \"Pick one enemy unit within 24\\\" in line of sight, which takes 6 hits with Lacerate.\"; Lacerate: \"When attacking, the target must re-roll unmodified Defense results of 6.\")";
    public const string SearingHeatCheckAof2 = "take_test, set_condition (Searing Heat: \"Pick one enemy unit within 18\\\" in line of sight, which must take a morale test. If failed, it becomes Fatigued.\"; AoF p.10: \"If the test is failed, the unit is Shaken.\")";
    public const string LavaBoltsCheckAof2 = "add_hit, grant_property AP (Lava Bolts: \"Pick one enemy model within 18\\\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\")";
    public const string AuricFuryCheckAof2 = "grant_property (Auric Fury: \"Pick up to two friendly units within 12\\\", which get Hit & Run Fighter once (next time the effect would apply).\")";
    public const string SuffocatingAshesCheckAof2 = "add_hit (Suffocating Ashes: \"Pick up to two enemy units within 9\\\", which take 4 hits each.\")";
    public const string SeismicShiftCheckAof2 = "grant_property (Seismic Shift: \"Pick up to three friendly units within 18\\\", which get Grounded Protection once (next time the effect would apply).\")";
    public const string FireStormCheckAof2 = "add_hit, grant_property Demolish (Fire Storm: \"Pick one enemy unit within 24\\\" in line of sight, which takes 6 hits with Demolish.\"; Demolish: \"Ignores Cover, and when attacking units with most models within 1\\\" of terrain, this weapon gets AP(+1).\")";
    public const string CombatEcstasyCheckAof2 = "grant_property (Combat Ecstasy: \"Pick one enemy unit within 18\\\" in line of sight, which friendly units gets Quick Shot against once (next time the effect would apply).\")";
    public const string TotalSeizureCheckAof2 = "add_hit, grant_property AP (Total Seizure: \"Pick one enemy model within 18\\\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\")";
    public const string LustBoonCheckAof2 = "grant_property Enhanced Lustbound (Lust Boon: \"Pick up to two friendly units within 12\\\", which get Enhanced Lustbound once (next time the effect would apply).\"; Enhanced Lustbound: \"If this model has Lustbound, it moves +2\\\" on Advance and +4\\\" on Rush/Charge from Lustbound (instead of only +1\\\" and +2\\\").\"; Lustbound: \"Moves +1\\\" when using Advance, and +2\\\" when using Rush/Charge.\")";
    public const string BeautifulPainCheckAof2 = "add_hit, grant_property Obliterate (Beautiful Pain: \"Pick one enemy unit within 12\\\" in line of sight, which takes 4 hits with Obliterate.\"; Obliterate: \"Ignores Regeneration, and when attacking units where most models have Tough(3) or higher, the target must re-roll successful unmodified Defense results of 4-6.\")";
    public const string BlissfulDanceCheckAof2 = "grant_property (Blissful Dance: \"Pick up to three friendly units within 18\\\", which get Melee Evasion once (next time the effect would apply).\")";
    public const string OverpoweringLashCheckAof2 = "add_hit, grant_property Shred (Overpowering Lash: \"Pick one enemy unit within 18\\\" in line of sight, which takes 6 hits with Shred.\"; AoF p.15 Shred: \"For each unmodified result of 1 to block hits, this weapon deals 1 extra wound.\")";
    public const string DarkestAbyssCheckAof2 = "modify_roll (Darkest Abyss: \"Pick one enemy unit within 18\\\" in line of sight, which gets -1 to hit rolls when attacking once (next time the effect would apply).\")";
    public const string SeaStormCheckAof2 = "add_hit, grant_property Blast, Reap (Sea Storm: \"Pick one enemy unit within 18\\\" in line of sight, which takes 1 hit with Blast(3) and Reap.\"; AoF p.13 Blast(X): \"after resolving other special rules, each hit is multiplied by X, where X is up to as many hits as models in the target unit.\"; Reap: \"When attacking units that are Shaken or Fatigued, the target must re-roll successful unmodified Defense results of 4-6.\")";
    public const string PowerWaveCheckAof2 = "grant_property Enhanced Wave-Step (Power Wave: \"Pick up to two friendly units within 12\\\", which get Enhanced Wave-Step once (next time the effect would apply).\"; Enhanced Wave-Step: \"If this model has Wave-Step, it may move by up to 2D3\\\" from Wave-Step (instead of only D3\\\").\")";
    public const string CrushingPressureCheckAof2 = "add_hit, grant_property AP (Crushing Pressure: \"Pick up to two enemy units within 6\\\", which take 4 hits with AP(2) each.\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\")";
    public const string HighTideCheckAof2 = "grant_property (High Tide: \"Pick up to three friendly units within 18\\\", which get Stealth once (next time the effect would apply).\")";
    public const string ErodeSoulCheckAof2 = "add_hit, grant_property AP (Erode Soul: \"Pick one enemy model within 24\\\" in line of sight, which takes 3 hits with AP(4). This effect is resolved as if the target was a unit of [1].\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\")";
    public const string SpiritWindCheckAof2 = "grant_property (Spirit Wind: \"Pick one friendly unit within 12\\\", which gets Rapid Rush once (next time the effect would apply).\")";
    public const string BlazingStarlightCheckAof2 = "add_hit, grant_property Demolish (Blazing Starlight: \"Pick one enemy model within 18\\\" in line of sight, which takes 2 hits with Demolish. This effect is resolved as if the target was a unit of [1].\"; Demolish: \"Ignores Cover, and when attacking units with most models within 1\\\" of terrain, this weapon gets AP(+1).\")";
    public const string AncestralGuidanceCheckAof2 = "grant_property (Ancestral Guidance: \"Pick up to two enemy units within 18\\\" in line of sight, which friendly units Indirect on their weapons against once (next time the effect would apply).\")";
    public const string AstralStormCheckAof2 = "add_hit rolled, grant_property Surge (Astral Storm: \"Pick one enemy unit within 12\\\" in line of sight, which takes 4 hits with Surge. Roll as many dice as hits to see if \\\"on rolls of 6\\\" effects trigger.\"; AoF p.15 Surge: \"For each unmodified result of 6 to hit, this weapon deals 1 extra hit\")";
    public const string JadeClawsCheckAof2 = "grant_property (Jade Claws: \"Pick up to three friendly units within 18\\\", which get Enhanced Royal Warrior once (next time the effect would apply).\")";
    public const string DragonFireCheckAof2 = "add_hit (Dragon Fire: \"Pick one enemy unit within 18\\\" in line of sight, which takes 9 hits.\")";
    public const string CursedStrideCheckAof2 = "count_as_terrain (Cursed Stride: \"Pick one enemy unit within 18\\\" in line of sight, which counts as being in Dangerous Terrain once (next time the effect would apply).\"; AoF p.12: \"or activates in it, then the entire unit must take a Dangerous Terrain Test. To take a Dangerous Terrain Test, roll as many dice as the number of wounds it would take to fully destroy the unit\")";
    public const string ImpalingSpikeCheckAof2 = "add_hit, grant_property AP (Impaling Spike: \"Pick one enemy model within 18\\\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\")";
    public const string DarkShieldingCheckAof2 = "grant_property (Dark Shielding: \"Pick up to two friendly units within 12\\\", which get Fortified once (next time the effect would apply).\")";
    public const string ThornFieldCheckAof2 = "add_hit, grant_property Scourge (Thorn Field: \"Pick one enemy unit within 12\\\" in line of sight, which takes 4 hits with Scourge.\"; Scourge: \"For each unmodified result of 1 to block hits, enemies count as having taken 2 extra wounds when checking who won melee, or if shooting wounds would trigger Morale Tests.\")";
    public const string HavocBoostCheckAof2 = "grant_property (Havoc Boost: \"Pick up to three friendly units within 18\\\", which get Enhanced Havocbound once (next time the effect would apply).\")";
    public const string BarbedChainsCheckAof2 = "add_hit (Barbed Chains: \"Pick one enemy unit within 24\\\" in line of sight, which takes 6 hits.\")";
    public const string TerrifyingFuryCheckAof2 = "take_test, set_condition (Terrifying Fury: \"Pick one enemy unit within 18\\\" in line of sight, which must take a morale test. If failed, it becomes Fatigued.\"; AoF p.10: \"If the test is failed, the unit is Shaken.\")";
    public const string BrutalMassacreCheckAof2 = "add_hit, grant_property AP, Purge (Brutal Massacre: \"Pick one enemy unit within 6\\\", which takes 3 hits with AP(1) and Purge.\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\"; Purge: \"When attacking units that are Shaken or Fatigued, this weapon gets AP(+2).\")";
    public const string FieryProtectionCheckAof2 = "grant_property (Fiery Protection: \"Pick up to two friendly units within 12\\\", which get Melee Evasion once (next time the effect would apply).\")";
    public const string HeadtakerStrikeCheckAof2 = "add_hit, grant_property AP (Headtaker Strike: \"Pick up to two enemy units within 6\\\", which take 4 hits with AP(2) each.\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\")";
    public const string WarBoonCheckAof2 = "grant_property (War Boon: \"Pick up to three friendly units within 18\\\", which get Enhanced Warbound once (next time the effect would apply).\")";
    public const string FlameOfDestructionCheckAof2 = "add_hit, grant_property Blast (Flame of Destruction: \"Pick one enemy unit within 24\\\" in line of sight, which takes 3 hits with Blast(3).\"; AoF p.13 Blast(X): \"after resolving other special rules, each hit is multiplied by X, where X is up to as many hits as models in the target unit.\")";
    public const string RuneOfSpiteCheckAof2 = "modify_stat (Rune of Spite: \"Pick one enemy unit within 18\\\" in line of sight, which moves -2\\\" when using Advance actions and -4\\\" when using Rush/Charge actions once (next time the effect would apply).\")";
    public const string RuneOfBreakingCheckAof2 = "add_hit, grant_property AP (Rune of Breaking: \"Pick one enemy model within 18\\\" in line of sight, which takes 2 hits with AP(1). This effect is resolved as if the target was a unit of [1].\"; AoF p.13 AP(X): \"Targets get -X to Defense rolls when blocking hits from weapons with this special rule.\")";
    public const string RuneOfProtectionCheckAof2 = "grant_property Enhanced Sturdy (Rune of Protection: \"Pick up to two friendly units within 12\\\", which get Enhanced Sturdy once (next time the effect would apply).\"; Enhanced Sturdy: \"If most models in this unit have Sturdy, they always get +1 to Defense rolls from Sturdy (instead of only as long as they haven't activated and moved during their activation).\"; Sturdy: \"If most models in this unit have this rule, as long as they haven't activated and moved during their activation this round, they get +1 to Defense rolls.\")";
    public const string RuneOfSmitingCheckAof2 = "add_hit, grant_property Blast (Rune of Smiting: \"Pick one enemy unit within 18\\\" in line of sight, which takes 2 hits with Blast(3).\"; AoF p.13 Blast(X): \"after resolving other special rules, each hit is multiplied by X, where X is up to as many hits as models in the target unit.\")";
    public const string RuneOfBattleCheckAof2 = "grant_property (Rune of Battle: \"Pick up to three friendly units within 18\\\", which get Rapid Charge once (next time the effect would apply).\")";
    public const string RuneOfCleavingCheckAof2 = "add_hit, grant_property Scourge (Rune of Cleaving: \"Pick one enemy unit within 18\\\" in line of sight, which takes 6 hits with Scourge.\"; Scourge: \"For each unmodified result of 1 to block hits, enemies count as having taken 2 extra wounds when checking who won melee, or if shooting wounds would trigger Morale Tests.\"; AoF p.10: \"takes wounds that leave it with half or less of its starting size\")";

    /// <summary>One target's share of a resolved cast: its spell-hits frame, the hit step and the block rolls of its resolve-hits.</summary>
    sealed record HitCaseAof2(SpellCast Cast, LoggedFrame Hits, LoggedStep Hit, IReadOnlyList<LoggedRoll> Blocks);

    static IReadOnlyList<HitCaseAof2> HitCasesAof2(LogQueries q, string spell) =>
        [.. SpellGames.Casts(q, spell).Where(c => c.Passed).SelectMany(c => q.Children(c.Frame).Where(f => f.Sequence == "spell-hits").Select(h =>
            new HitCaseAof2(c, h, h.Steps.Single(s => s.Name == "hit"),
                [.. q.Children(h).Where(r => r.Sequence == "resolve-hits").SelectMany(r => r.Steps).Where(s => s.Name == "roll-to-block").SelectMany(s => s.Rolls("defense"))])))];

    /// <summary>The block dice of a case that failed, as they stand (the deal steps read them so).</summary>
    static int FailedAof2(HitCaseAof2 h) => h.Blocks.Sum(r => r.Dice.Count(d => !d.Success));

    /// <summary>The deal-wounds assign steps under a case.</summary>
    static IEnumerable<LoggedStep> AssignsAof2(LogQueries q, HitCaseAof2 h) =>
        q.Descendants(h.Hits).Where(f => f.Sequence == "deal-wounds").SelectMany(f => f.Steps).Where(s => s.Name == "assign");

    /// <summary>The wounds a case's blocks dealt before any multiplier or Regeneration: the largest wounds_total its assign steps wrote (0 when none did).</summary>
    static int WoundsTotalAof2(LogQueries q, HitCaseAof2 h) => AssignsAof2(q, h).Select(s => s.Value("wounds_total")).DefaultIfEmpty(0).Max();

    /// <summary>
    /// A spell of fixed hits: each resolved cast makes one spell-hits per target (one for a model target), each scoring the text's hits with no hit
    /// die rolled, blocked by hits × min(Blast X, the target's living models) dice (× 1 at a model target), every block at the text's AP (when
    /// given), its deal-wounds counting one wound per failed block plus perOne per failed unmodified 1 (Shred); at a model target every wound
    /// lands on the picked model. The rule check runs on every case; each of needs names a case at least one must be.
    /// </summary>
    static string? HitsAof2(LogQueries q, string spell, int hits, int? ap = 0, int blast = 0, bool model = false, int perOne = 0,
        Func<LogQueries, HitCaseAof2, string?>? rule = null, (Func<HitCaseAof2, bool> Is, string What)[]? needs = null)
    {
        var casts = SpellGames.Casts(q, spell).Where(c => c.Passed).ToList();
        var shares = LogQueries.Each(casts, $"{spell} cast", c =>
        {
            var frames = q.Children(c.Frame).Count(f => f.Sequence == "spell-hits");
            var targets = model ? 1 : c.Targets.Count;
            return frames == targets ? null : $"{frames} spell-hits for {targets} targets";
        });
        if (shares is not null) return shares;
        var cases = HitCasesAof2(q, spell);
        var failure = LogQueries.Each(cases, $"{spell} target", h =>
        {
            if (h.Hit.AllRolls.Count > 0) return "hit dice rolled; the text rolls none";
            if (h.Hit.Value("hits") != hits) return $"hits {h.Hit.Value("hits")}, not {hits}";
            var size = model ? 1 : q.Living(h.Hits.Context.TargetUnitIds[0], h.Hit.Seq);
            var expected = hits * (blast > 0 ? Math.Min(blast, size) : 1);
            var blocks = h.Blocks.Sum(r => r.Dice.Count);
            if (blocks != expected) return $"{blocks} blocks for {hits} hits at {size} models";
            if (ap is { } x && h.Blocks.FirstOrDefault(r => ApOfAof2(r) != -x) is { } off) return $"a block not at AP({x}): {LogQueries.Show(off)}";
            var now = h.Blocks.SelectMany(r => r.Dice).ToList();
            var wounds = now.Count(d => !d.Success) + perOne * now.Count(d => !d.Success && d.Raw == 1);
            if (WoundsTotalAof2(q, h) != wounds) return $"{WoundsTotalAof2(q, h)} wounds from blocks [{string.Join(" ", now.Select(d => d.Raw))}], not {wounds}";
            if (model)
            {
                var hurt = q.StepsUnder(h.Hits).SelectMany(s => s.Step.Changes).OfType<WoundsSet>().Select(w => w.ModelId).Distinct().ToList();
                if (hurt.Any(m => !h.Cast.Targets.Contains(m))) return $"wounds on {string.Join(", ", hurt.Select(q.ModelName))}, not only the picked model";
            }
            return rule?.Invoke(q, h);
        });
        return failure ?? (needs ?? []).Where(n => !cases.Any(n.Is)).Select(n => $"no {spell} target {n.What}").FirstOrDefault();
    }

    static int ApOfAof2(LoggedRoll block) => block.Roll.Modifiers.Where(m => m.Source == "AP").Sum(m => m.Amount);

    /// <summary>A case's wounds rolled no Regeneration die.</summary>
    static string? NoRegenerationAof2(LogQueries q, HitCaseAof2 h) =>
        q.StepsUnder(h.Hits).Any(s => s.Rolls("Regeneration").Any()) ? "a Regeneration roll against its wounds" : null;

    /// <summary>A case whose blocks failed rolled Regeneration against its wounds: the control of a rule that ignores it.</summary>
    static bool RegeneratedAof2(LogQueries q, HitCaseAof2 h) => FailedAof2(h) > 0 && q.StepsUnder(h.Hits).Any(s => s.Rolls("Regeneration").Any());

    /// <summary>Each block re-rolled exactly the dice that, as first rolled, the rule names, and no other.</summary>
    static string? RerollsAof2(HitCaseAof2 h, Func<Die, bool> rerolled) => h.Blocks.Select(r =>
    {
        var expected = r.Roll.Dice.Select((d, i) => (d, i)).Where(p => rerolled(p.d)).Select(p => p.i).ToList();
        var actual = r.Rerolls.SelectMany(x => x.Replaced).Select(x => x.Index).Order().ToList();
        return expected.SequenceEqual(actual) ? null
            : $"re-rolled [{string.Join(",", actual)}] of [{string.Join(" ", r.Roll.Dice.Select(d => $"{d.Raw}/{d.Modified}"))}], not [{string.Join(",", expected)}]";
    }).FirstOrDefault(f => f is not null);

    static bool SixAof2(Die d) => d.Raw == 6;
    static bool SuccessfulFourToSixAof2(Die d) => d.Raw >= 4 && d.Success;

    /// <summary>Whether the case's target unit was Shaken or Fatigued as its blocks were rolled.</summary>
    static bool ShakenOrFatiguedAof2(LogQueries q, HitCaseAof2 h)
    {
        var target = h.Hits.Context.TargetUnitIds[0];
        var at = h.Blocks.FirstOrDefault()?.Step.Seq ?? h.Hit.Seq;
        return q.HasCondition(target, "shaken", at) || q.HasCondition(target, "fatigued", at);
    }

    /// <summary>Bane: no Regeneration die against its wounds, and every block re-rolls exactly its unmodified 6s.</summary>
    static string? BaneAof2(LogQueries q, HitCaseAof2 h) => NoRegenerationAof2(q, h) ?? RerollsAof2(h, SixAof2);

    /// <summary>Obliterate at Tough(6) targets: no Regeneration die against its wounds, and every block re-rolls exactly its successful unmodified 4-6.</summary>
    static string? ObliterateAof2(LogQueries q, HitCaseAof2 h) => NoRegenerationAof2(q, h) ?? RerollsAof2(h, SuccessfulFourToSixAof2);

    /// <summary>Deadly(3): a failed block puts its wounds on one model, three each, as many as that model has left.</summary>
    static string? DeadlyAof2(LogQueries q, HitCaseAof2 h)
    {
        var failed = FailedAof2(h);
        if (failed == 0) return null;
        var sets = q.StepsUnder(h.Hits).SelectMany(s => s.Step.Changes.OfType<WoundsSet>().Select(w => (s.Seq, w))).ToList();
        var models = sets.Select(x => x.w.ModelId).Distinct().ToList();
        if (models.Count != 1) return $"{failed} failed blocks put wounds on {models.Count} models";
        var before = q.WoundsOn(models[0], sets[0].Seq);
        var after = sets[^1].w.Wounds;
        return after - before == Math.Min(3 * failed, 6 - before) ? null : $"{failed} failed blocks took the model from {before} to {after} wounds";
    }

    /// <summary>
    /// Scourge: every block step maps its count as 2 wounds for a die showing 1 and for no other face (`counted_&lt;roll&gt;_&lt;face&gt;_&lt;entry&gt;`), and
    /// counts 2 wounds per unmodified 1 as rolled (the step value; a keyed face acts from the steps after it, as the Morale Test shows).
    /// </summary>
    static string? ScourgeAof2(LogQueries q, HitCaseAof2 h) => h.Blocks.Select(r => r.Step).Distinct().Select(s =>
    {
        var map = (s.Step.Values ?? new Dictionary<string, int>()).Where(kv => kv.Key.StartsWith("counted_", StringComparison.Ordinal) && kv.Key != "counted_wounds")
            .Select(kv => $"{kv.Key}={kv.Value}").ToList();
        if (!map.SequenceEqual(["counted_0_1_Scourge=2"])) return $"counts [{string.Join(", ", map)}], not 2 for a 1";
        var ones = s.Step.Rolls.Where(r => r.Roll == "defense").Sum(r => r.Dice.Count(d => d.Raw == 1));
        return s.Value("counted_wounds") == 2 * ones ? null : $"counted {s.Value("counted_wounds")} for {ones} 1s";
    }).FirstOrDefault(f => f is not null);

    /// <summary>
    /// Scourge's Morale Test (AoF p.10: "takes wounds that leave it with half or less of its starting size"): the spell's first cast at five
    /// single-wound models, its blocks keyed to one 1 and the rest 6s, leaves 4 of 5 (over half), while the 1's 2 counted wounds leave 2 (half or
    /// less), so a Morale Test on the target follows the caster's activation, before the next one.
    /// </summary>
    static string? ScourgeMoraleAof2(LogQueries q, string spell)
    {
        var keyed = HitCasesAof2(q, spell).FirstOrDefault(h => h.Blocks.Any(r => r.Edited && r.Raw(1) == 1 && r.Raw(6) == r.Dice.Count - 1));
        if (keyed is null) return $"no {spell} block keyed to one 1 and the rest 6s";
        var target = keyed.Hits.Context.TargetUnitIds[0];
        var living = q.Living(target, keyed.Hits.Steps[^1].Seq + 1);
        if (living != 4) return $"the keyed blocks left {living} of 5 models, not 4";
        var root = keyed.Hits.Ancestors.Last();
        var next = q.Frames.FirstOrDefault(f => f.Parent is null && f.Seq > root.Seq && RootActions.Contains(f.Sequence))?.Seq ?? long.MaxValue;
        return q.FramesOf("morale-test").Any(f => f.Seq > keyed.Hits.Seq && f.Seq < next && f.Context.ActorUnitId == target)
            ? null : "no Morale Test on the target before the next activation";
    }

    /// <summary>Purge on AP(1) hits: every block at a Shaken or Fatigued target at AP(1) + AP(+2), every other at AP(1).</summary>
    static string? PurgeAof2(LogQueries q, HitCaseAof2 h)
    {
        var expected = ShakenOrFatiguedAof2(q, h) ? -3 : -1;
        return h.Blocks.FirstOrDefault(r => ApOfAof2(r) != expected) is { } off ? $"a block at AP sum {ApOfAof2(off)}, not {expected}: {LogQueries.Show(off)}" : null;
    }

    /// <summary>Reap: blocks at a Shaken or Fatigued target re-roll exactly their successful unmodified 4-6, at any other target none.</summary>
    static string? ReapAof2(LogQueries q, HitCaseAof2 h) => RerollsAof2(h, ShakenOrFatiguedAof2(q, h) ? SuccessfulFourToSixAof2 : _ => false);

    /// <summary>
    /// A once grant: each resolved cast picks one to `most` units of the side the text names, and writes `rows` grants (one per effect row) of the
    /// spell, each of one use, on each target not already holding it, none on a target that does (no spell stacks).
    /// </summary>
    static string? GrantOnceAof2(LogQueries q, string spell, bool friendly, int most, int rows = 1) => LogQueries.Each(
        SpellGames.Casts(q, spell).Where(c => c.Passed), $"{spell} cast", c =>
        {
            if (c.Targets.Count < 1 || c.Targets.Count > most) return $"{c.Targets.Count} targets, not 1 to {most}";
            foreach (var t in c.Targets)
            {
                var own = q.Final.Units[t].ParticipantId == q.Final.Units[c.Unit].ParticipantId;
                if (own != friendly) return $"{q.UnitName(t)} is {(own ? "friendly" : "an enemy")}";
                var held = Held(q, t, spell, c.Frame.Seq);
                var written = c.Grants.Where(g => g.UnitId == t && g.Grant.EntryName == spell).ToList();
                if (written.Count != (held ? 0 : rows)) return $"{written.Count} grants on {q.UnitName(t)}, which {(held ? "already held" : "did not hold")} it";
                if (written.Any(g => g.Grant.RemainingUses != 1)) return $"a grant on {q.UnitName(t)} of {written.First(g => g.Grant.RemainingUses != 1).Grant.RemainingUses} uses, not once";
            }
            return null;
        });

    /// <summary>The ids of the spell's grants a unit holds before a seq.</summary>
    static HashSet<Guid> HeldGrantsAof2(LogQueries q, Guid unit, string spell, long before)
    {
        var live = new HashSet<Guid>();
        foreach (var step in q.Steps.TakeWhile(s => s.Seq < before))
            foreach (var change in step.Step.Changes)
                if (change is GrantAdded a && a.UnitId == unit && a.Grant.EntryName == spell) live.Add(a.Grant.Id);
                else if (change is GrantRemoved r && r.UnitId == unit) live.Remove(r.GrantId);
        return live;
    }

    /// <summary>Whether every grant of the set is removed by a step of the frame.</summary>
    static bool SpentInAof2(LogQueries q, LoggedFrame frame, IReadOnlySet<Guid> grants) =>
        grants.All(g => q.StepsUnder(frame).SelectMany(s => s.Step.Changes).OfType<GrantRemoved>().Any(r => r.GrantId == g));

    /// <summary>A take_test spell whose failed test leaves the target Shaken and fatigued, a passed one neither; both outcomes.</summary>
    static string? FatiguedAof2(LogQueries q, string spell)
    {
        var tests = Tests(q, spell);
        return LogQueries.Each(tests, $"{spell} test", t =>
        {
            bool Sets(LoggedStep s, string condition) => s.Step.Changes.OfType<ConditionSet>().Any(c => c.Subject.Id == t.Target && c.Condition == condition && c.Present);
            var consequence = t.Frame.Steps.Single(s => s.Name == "consequence");
            return t.Failed && !(Sets(t.Test, "shaken") && Sets(consequence, "fatigued")) ? "a failed test did not leave the target Shaken and fatigued"
                : !t.Failed && Sets(consequence, "fatigued") ? "a passed test made the target fatigued" : null;
        }) ?? BothOutcomes(tests);
    }

    /// <summary>The first move Ask of each of the unit's action moves (advance, rush, charge) after a seq, with its frame.</summary>
    static LoggedAsk? NextActionMoveAof2(LogQueries q, Guid unit, long after) =>
        q.Asks.FirstOrDefault(a => a.Seq > after && a.Ask.Question == "move" && a.Ask.Legal is MoveRegion r && r.ModelIds.All(m => q.UnitOf(m) == unit)
            && a.Frame?.Sequence is "advance" or "rush" or "charge");

    /// <summary>
    /// Rune of Spite: each written grant's target moves next by an action whose first move allows its p.7 distance less 2" (Advance) or 4"
    /// (Rush, Charge), and that move spends the three grants; at least one such move.
    /// </summary>
    static string? RuneOfSpiteAof2(LogQueries q) => GrantOnceAof2(q, "Rune of Spite", friendly: false, most: 1, rows: 3) ?? LogQueries.Each(
        SpellGames.Casts(q, "Rune of Spite").Where(c => c.Passed && c.Grants.Count > 0)
            .Select(c => (Unit: c.Grants[0].UnitId, Grants: c.Grants.Select(g => g.Grant.Id).ToHashSet(), Ask: NextActionMoveAof2(q, c.Grants[0].UnitId, c.Frame.Seq)))
            .Where(x => x.Ask is not null),
        "action move after a Rune of Spite grant", x =>
        {
            var (base_, cut) = x.Ask!.Frame!.Sequence == "advance" ? (6, 2) : (12, 4);
            var allowance = ((MoveRegion)x.Ask.Ask.Legal).Allowance;
            if (Math.Abs(allowance - (base_ - cut)) > 0.001) return $"{x.Ask.Frame.Sequence} allows {allowance}\", not {base_ - cut}\"";
            return SpentInAof2(q, x.Ask.Frame, x.Grants) ? null : $"the {x.Ask.Frame.Sequence} did not spend the grants";
        });

    /// <summary>
    /// Lust Boon on units with Lustbound: each first move of an Advance allows 6 + 2 = 8" while the unit holds the grant and 6 + 1 = 7" without,
    /// and an Advance begun holding it spends it; at least one of each.
    /// </summary>
    static string? LustBoonAof2(LogQueries q)
    {
        var grants = GrantOnceAof2(q, "Lust Boon", friendly: true, most: 2);
        if (grants is not null) return grants;
        var army = q.Final.Units[SpellGames.Casts(q, "Lust Boon")[0].Unit].ParticipantId;
        var moves = q.FramesOf("advance").Where(f => q.Final.Units[f.Context.ActorUnitId!.Value].ParticipantId == army)
            .Select(f => q.Asks.FirstOrDefault(a => a.Frame == f && a.Ask.Question == "move" && a.Ask.Legal is MoveRegion)).OfType<LoggedAsk>()
            .Select(a => (Ask: a, Held: HeldGrantsAof2(q, a.Frame!.Context.ActorUnitId!.Value, "Lust Boon", a.Seq))).ToList();
        if (!moves.Any(m => m.Held.Count > 0)) return "no Advance begun holding Lust Boon";
        if (!moves.Any(m => m.Held.Count == 0)) return "no Advance begun without Lust Boon";
        return LogQueries.Each(moves, "Advance", m =>
        {
            var allowance = ((MoveRegion)m.Ask.Ask.Legal).Allowance;
            var expected = m.Held.Count > 0 ? 8 : 7;
            if (Math.Abs(allowance - expected) > 0.001) return $"an Advance {(m.Held.Count > 0 ? "holding" : "without")} Lust Boon allows {allowance}\", not {expected}\"";
            return m.Held.Count == 0 || SpentInAof2(q, m.Ask.Frame!, m.Held) ? null : "an Advance begun holding Lust Boon did not spend it";
        });
    }

    /// <summary>
    /// Darkest Abyss: each written grant's target, at its next hit roll, rolls at -1 from the spell and spends the grant there; at least one.
    /// </summary>
    static string? DarkestAbyssAof2(LogQueries q) => GrantOnceAof2(q, "Darkest Abyss", friendly: false, most: 1) ?? LogQueries.Each(
        SpellGames.Casts(q, "Darkest Abyss").Where(c => c.Passed && c.Grants.Count > 0)
            .Select(c => (Grant: c.Grants[0], Hit: q.Steps.FirstOrDefault(s => s.Seq > c.Frame.Seq && s.Rolls("hit").Any() && s.Frame.Context.ActorUnitId == c.Grants[0].UnitId)))
            .Where(x => x.Hit is not null),
        "hit roll after a Darkest Abyss grant", x =>
        {
            var mods = x.Hit!.Rolls("hit").SelectMany(r => r.Roll.Modifiers).Where(m => m.Source == "Darkest Abyss").Select(m => m.Amount).ToList();
            if (mods.Count == 0 || mods.Any(m => m != -1)) return $"the next hit roll's Darkest Abyss modifiers: [{string.Join(", ", mods)}]";
            return q.SpentBy(x.Hit).OfType<GrantRemoved>().Any(r => r.GrantId == x.Grant.Grant.Id) ? null : "the attack that used the grant did not remove it";
        });

    /// <summary>
    /// Rune of Protection on units with Sturdy, which every activation Advances: each block they roll carries Enhanced Sturdy's +1 (and not Sturdy's)
    /// while the unit holds the grant, Sturdy's +1 while it has not activated and moved this round, else neither; a block holding the grant spends
    /// it; at least one block holding it. The targets shoot before most of the book's units activate (they finish activating first, so lead each later
    /// round), so a block holding the grant after its unit moved is not reached by construction; each one the seed brings is checked.
    /// </summary>
    static string? RuneOfProtectionAof2(LogQueries q)
    {
        var grants = GrantOnceAof2(q, "Rune of Protection", friendly: true, most: 2);
        if (grants is not null) return grants;
        var army = q.Final.Units[SpellGames.Casts(q, "Rune of Protection")[0].Unit].ParticipantId;
        var blocks = q.Rolls("defense").Where(r => r.Frame.Context.TargetUnitIds.FirstOrDefault() is var t && q.Final.Units.TryGetValue(t, out var u) && u.ParticipantId == army)
            .Select(r =>
            {
                var unit = r.Frame.Context.TargetUnitIds[0];
                return (Roll: r, Held: HeldGrantsAof2(q, unit, "Rune of Protection", r.Step.Seq), Moved: q.HasCondition(unit, "activated and moved this round", r.Step.Seq));
            }).ToList();
        if (!blocks.Any(b => b.Held.Count > 0)) return "no block by a unit holding Rune of Protection";
        return LogQueries.Each(blocks, "block by a Rune of Protection unit", b =>
        {
            var sturdy = b.Roll.Roll.Modifiers.Where(m => m.Source is "Sturdy" or "Enhanced Sturdy").Select(m => $"{m.Source} {m.Amount:+0;-0}").ToList();
            string[] expected = b.Held.Count > 0 ? ["Enhanced Sturdy +1"] : b.Moved ? [] : ["Sturdy +1"];
            if (!sturdy.SequenceEqual(expected))
                return $"a block {(b.Held.Count > 0 ? "holding" : "without")} the grant, {(b.Moved ? "after" : "before")} moving: [{string.Join(", ", sturdy)}]";
            return b.Held.Count == 0 || b.Held.All(g => q.SpentBy(b.Roll.Step).OfType<GrantRemoved>().Any(r => r.GrantId == g)) ? null : "a block holding the grant did not spend it";
        });
    }
}
