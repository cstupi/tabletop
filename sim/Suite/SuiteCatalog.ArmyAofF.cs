using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    /// <summary>
    /// AoF army batch F (army-books spec → F, new rows in the existing grammar): one army:aof-3.6:&lt;book uid&gt; game per rule on an AoF book that prints
    /// it, each check quoting the book's text. The weapon grants "in melee" and "when shooting" play ApproachF, where the rule side shoots as it closes
    /// and then charges, so each check reads both kinds of attack.
    /// </summary>
    private static partial class ArmyGames
    {
        const string BaneInMeleeF = "\"This model gets Bane on its weapons in melee.\"";
        const string BraceInMeleeF = "\"This model gets Brace(1) on its weapons in melee.\"";
        const string TakedownWhenShootingF = "\"This model gets Takedown on its weapons when shooting.\"";
        const string PiercingFighterF = "\"This model gets AP(+1) on its weapons in melee.\"";
        const string GreatSergeantF = "\"This model gets AP(+2) when attacking.\"";
        const string GreatBannerF = "\"Once per activation, before attacking, pick one friendly unit within 12\", which gets +1 to Morale Test rolls triggered by shooting/melee once (next time the effect would apply).\"";
        const string GreatMusicianF = "\"Once per activation, before attacking, pick one friendly unit within 12\", which moves +1\" when using move actions once (next time the effect would apply).\"";
        const string DefenseBuffF = "\"Once per activation, before attacking, pick one friendly unit within 12\", which gets +1 to Defense rolls once (next time the effect would apply).\"";
        const string PiercingFightingMarkF = "\"Once per activation, before attacking, pick one enemy unit within 18\" in line of sight, which friendly units gets AP(+1) on their weapons in melee against once (next time the effect would apply).\"";
        const string PredatorFighterF = "\"For each unmodified roll of 6 to hit in melee, this model may roll +1 attack with that weapon. This rule doesn’t apply to newly generated attacks.\"";
        const string GroundedProtectionF = "\"If a unit where most models have this rule has most of them within 1\" of terrain, when they take wounds roll one die per wound, and on a 5+ it is ignored.\"";
        const string BaneAofF = "AoF p.13 Bane, \"when attacking, the target must re-roll unmodified Defense results of 6\"";
        const string BraceAofF = "AoF p.13 Brace(X), \"Enemies charging this unit get -X total Impact rolls, unless this unit is Fatigued.\"";
        const string TakedownAofF = "AoF p.15 Takedown, \"This model may pick any model in the target unit as its individual target for this weapon's attacks\"";

        public static IReadOnlyList<TestGame> ArmyAofF =>
        [
            // Bane, AP(+1), Takedown and Predator's extra attacks: the rule side Advances and shoots twice, then charges (ApproachF).
            ApproachF(BooksAof.Halflings, "halflings-bane-in-melee", "Bane in Melee",
                [Rerolls("Bane in Melee", By("Bane in Melee", when: When.Charging), [6], successOnly: false, $"{BaneInMeleeF}: {BaneAofF} (in melee)"),
                 NoReroll("Bane in Melee", By("Bane in Melee", when: When.Shooting), $"{BaneInMeleeF} (shooting)")]),
            ApproachF(BooksAof.Goblins, "goblins-piercing-fighter", "Piercing Fighter",
                [ApGrant("Piercing Fighter", By("Piercing Fighter", when: When.Charging), 1, $"{PiercingFighterF} (in melee)"),
                 NoAp("Piercing Fighter", By("Piercing Fighter", when: When.Shooting), $"{PiercingFighterF} (shooting)")]),
            // Model 1 alone carries the rule: its Rifle's attacks pick a model, the other models' Rifles and every melee attack do not.
            ApproachF(BooksAof.Saurians, "saurians-takedown-when-shooting", "Takedown when Shooting",
                [TakedownPicksF("Takedown when Shooting", $"{TakedownWhenShootingF}: {TakedownAofF}")], everyModel: false,
                more: s => s.Match("takedown_target", (ask, _) => ask.Legal is PieceSelection p && p.Eligible.Count > 0 ? new SelectedPieces([p.Eligible[0]]) : null)),
            ApproachF(BooksAof.DarkElves, "dark-elves-predator-fighter", "Predator Fighter",
                [ExtraAttacks("Predator Fighter", By("Predator Fighter", when: When.Charging), [6], $"{PredatorFighterF} (in melee)"),
                 NoExtraAttacksF("Predator Fighter", By("Predator Fighter", when: When.Shooting), $"{PredatorFighterF} (shooting)")],
                more: s => s.Match("extra_attacks", (ask, _) => AskPicks.Yes(ask))),

            // Three Tough(12) models carrying Brace in Melee hold; two one-model Opponents units with Impact(3) charge them in turn in round 1. The first
            // charge rolls 3 Impact dice less 1; the unit strikes back and is Fatigued when the second charges, which rolls all 3.
            Game(BooksAof.EternalWardens, "eternal-wardens-brace-in-melee", Play.Charged, ["Brace in Melee"], [R(1, "Brace in Melee"), R(1, "Tough", 12)], [],
                [RollCount("Brace in Melee", "Impact", BracedF, "at a unit not Fatigued", $"{BraceInMeleeF}: {BraceAofF} (Impact(3) against Brace(1): 2 dice)"),
                 RollCount("Brace in Melee", "Impact", BracedF, "at a Fatigued unit", $"{BraceInMeleeF}: {BraceAofF} (charged again that round, Fatigued: 3 dice)")],
                units: 1, enemyUnits: 2, enemyModels: 1, enemy: [R(1, "Impact", 3), R(2, "Impact", 3)], enemyBlade: 2, rounds: 1,
                anchors: new Dictionary<int, Point2> { [1] = new(14, 15) }, enemyAnchors: new Dictionary<int, Point2> { [1] = new(6, 6), [2] = new(22, 6) }).InAof(),

            // The Great Sergeant fires its own Sergeant Rifle (first hit die fixed to 6), the other models their Rifles.
            Game(BooksAof.Ogres, "ogres-great-sergeant", Play.Shoots, ["Great Sergeant"], [], [new("hit", 0, [6], new RollKey(Weapon: "Sergeant Rifle"))],
                [ApGrant("Great Sergeant", Firing(By("Great Sergeant", when: When.Shooting), "Sergeant Rifle"), 2, $"{GreatSergeantF} (the Great Sergeant's Sergeant Rifle)"),
                 NoAp("Great Sergeant", Firing(By("Great Sergeant", when: When.Shooting), "Rifle"), $"{GreatSergeantF} (the other models' Rifles)")],
                carriers: [new ScenarioModel(1, 1, [R(1, "Great Sergeant")], Weapons: [new("Sergeant Rifle", new Dictionary<string, string> { ["Range"] = "60\"", ["Attacks"] = "4" }, []), Blade(1)])],
                units: 1).InAof(),

            // One Tough(6) model picks itself, then is shot by Opponents unit 1 (three hits, three wounds: half, a morale test) and unit 2 (one more wound:
            // a second test) before its next activation. Both tests are fixed to pass.
            Game(BooksAof.Ogres, "ogres-great-banner", Play.Shot, ["Great Banner"], [],
                [FixM("hit", "Opponents unit 1", 6, 6, 6), FixM("defense", "Opponents unit 1", 1, 1, 1), FixM("hit", "Opponents unit 2", 6, 1, 1),
                 FixM("defense", "Opponents unit 2", 1), FixM("morale", "Ogres unit 1", 6), new DiceFix("morale", 1, [6], new RollKey(Actor: "Ogres unit 1"))],
                [NextOnlyF("Great Banner", "morale", 1, GreatBannerF), Spent("Great Banner", "\"Great Banner\"")],
                models: 1, carriers: [new ScenarioModel(1, 1, [R(1, "Great Banner"), R(1, "Tough", 6)])], units: 1, enemyUnits: 2, enemyModels: 1, enemyAttacks: 3, rounds: 1, anchors: StandF, enemyAnchors: ShootersF,
                more: s => { UsePicks(BooksAof.Ogres.Army, 1, "Great Banner")(s); OpponentsInOrderF(s); }).InAof(),
            // Unit 1's carrier Advances first (the enemy deploys over 22" off, beyond a charge) and picks unit 2 (scripted), deployed 4" beside it, which
            // then Rushes.
            Pick(BooksAof.Ogres, "ogres-great-musician", Play.Moves, "Great Musician",
                [GrantedAllowance("Great Musician", GreatMusicianF, ("advance", 7), ("rush", 13), ("charge", 13))], units: 2, buffUnit: 2,
                length: 36, anchors: new Dictionary<int, Point2> { [1] = new(8, 34), [2] = new(16, 34) },
                more: s => s.Match("rule_target", (ask, p) => ask.Prompt.StartsWith("Great Musician:", StringComparison.Ordinal) ? AskPicks.Pieces(ask, p, "Ogres unit 2") : null)).InAof(),
            // The carrier picks its own Tough(12) unit; Opponents unit 1 shoots it under the pick, unit 2 after it is spent; each one's first two hit dice
            // are fixed to 6.
            Game(BooksAof.HumanEmpire, "human-empire-defense-buff", Play.Shot, ["Defense Buff"], [R(1, "Tough", 12)],
                [FixM("hit", "Opponents unit 1", 6, 6), FixM("hit", "Opponents unit 2", 6, 6)],
                [Once("Defense Buff", $"{DefenseBuffF}: defense +1", a => a.Blocks.SelectMany(b => b.Rolls("defense")).ToList() is { Count: > 0 } rolls
                     ? rolls.All(r => r.Modifiers.Any(m => m.Source == "Defense Buff" && m.Amount == 1)) : null),
                 Spent("Defense Buff", "\"Defense Buff\"")],
                carriers: [new ScenarioModel(1, 1, [R(1, "Defense Buff")])], units: 1, enemyUnits: 2, anchors: StandF, enemyAnchors: ShootersF,
                more: s => { UsePicks(BooksAof.HumanEmpire.Army, 1, "Defense Buff")(s); OpponentsInOrderF(s); }).InAof(),
            // Unit 1 marks the one enemy unit (five Tough(12) models, which last, deployed within charge reach) and charges it; unit 2 charges it unmarked.
            Game(BooksAof.Goblins, "goblins-piercing-fighting-mark", Play.Charges, ["Piercing Fighting Mark"], [], [],
                [Once("Piercing Fighting Mark", $"{PiercingFightingMarkF}: AP(1)", a => a.Blocks.SelectMany(b => b.Rolls("defense")).ToList() is { Count: > 0 } rolls
                     ? rolls.Any(r => r.Modifiers.Any(m => m.Source == "AP" && m.Amount == -1)) : null),
                 Spent("Piercing Fighting Mark", "\"Piercing Fighting Mark\"")],
                carriers: BladesP("Piercing Fighting Mark"), units: 2, enemyUnits: 1, enemyModels: 5, enemy: [R(1, "Tough", 12)], length: 26,
                anchors: new Dictionary<int, Point2> { [1] = new(10, 15), [2] = new(20, 15) }, enemyAnchors: new Dictionary<int, Point2> { [1] = new(14, 7) },
                more: UsePicks(BooksAof.Goblins.Army, 1, "Piercing Fighting Mark")).InAof(),

            // Unit 1 stands in a cover area, unit 2 in the open 15" away; each Opponents unit shoots one of them, its hits fixed to 6 and the blocks to 1.
            Game(BooksAof.VolcanicDwarves, "volcanic-dwarves-grounded-protection", Play.Shot, ["Grounded Protection"],
                [R(1, "Grounded Protection"), R(2, "Grounded Protection"), R(1, "Tough", 3), R(2, "Tough", 3)],
                [FixM("hit", "Opponents unit 1", 6, 6, 6), FixM("defense", "Opponents unit 1", 1, 1, 1), FixM("hit", "Opponents unit 2", 6, 6, 6), FixM("defense", "Opponents unit 2", 1, 1, 1)],
                [IgnoreWounds("Grounded Protection", 5, $"{GroundedProtectionF} (within 1\" of terrain)"),
                 NoIgnoreRollF("Grounded Protection", "Volcanic Dwarves unit 2", $"{GroundedProtectionF} (in the open)")],
                units: 2, enemyUnits: 2, enemyModels: 1, enemyAttacks: 3, rounds: 2, board: CoverUnderUnitOneF,
                anchors: new Dictionary<int, Point2> { [1] = new(4, 30), [2] = new(26, 30) },
                more: s => s.Match("declare_targets", (ask, p) => AskPicks.Aimed(ask, p, shooter => shooter == "Opponents unit 1" ? "Volcanic Dwarves unit 1" : "Volcanic Dwarves unit 2"))).InAof(),
        ];

        /// <summary>
        /// A weapon grant's game: three Tough(12) models of the rule side, each with a twelve-attack Rifle and a twelve-attack Blade, the rule on every
        /// model (or, with everyModel false, on model 1 alone), close on one holding Opponents unit of five Tough(12) models deployed about 20" away: two
        /// Advances that shoot (72 hit dice), then a charge in round 3 and again in round 4 (72 hit dice), so the faces each check reads come up.
        /// </summary>
        static TestGame ApproachF((string Uid, string Army) book, string name, string entry, IReadOnlyList<GameCheck> checks, bool everyModel = true,
            Action<ScriptBuilder>? more = null) =>
            Game(book, name, Play.Charges, [entry], [R(1, "Tough", 12)], [], checks,
                carriers: [.. Enumerable.Range(1, 3).Select(m => new ScenarioModel(1, m, everyModel || m == 1 ? [R(1, entry)] : [], Weapons: [Gun(12, []), Blade(12)]))],
                units: 1, enemyUnits: 1, enemyModels: 5, enemy: [R(1, "Tough", 12)], length: 36, more: more,
                anchors: new Dictionary<int, Point2> { [1] = new(18, 28) }, enemyAnchors: new Dictionary<int, Point2> { [1] = new(18, 6) }).InAof();

        /// <summary>The rule side's one unit in the middle of its zone, and two Opponents units apart on theirs, each with a clear line to it.</summary>
        static IReadOnlyDictionary<int, Point2> StandF => new Dictionary<int, Point2> { [1] = new(17, 30) };
        static IReadOnlyDictionary<int, Point2> ShootersF => new Dictionary<int, Point2> { [1] = new(6, 6), [2] = new(28, 6) };

        /// <summary>The Opponents' units activate in order, unit 1 first, whenever one may.</summary>
        static void OpponentsInOrderF(ScriptBuilder s) =>
            s.Match(AskQuestions.Activate, (ask, _) => Enumerable.Range(1, 2).Select(k => AskPicks.Activate(ask, $"Opponents unit {k}", "Hold")).FirstOrDefault(a => a is not null));

        /// <summary>A cover area about the first army's unit 1 anchored at (4, 30), its models within it; unit 2 at x 26 stands 10" clear of it.</summary>
        static ScenarioBuilder CoverUnderUnitOneF(ScenarioBuilder b) => b
            .Terrain("ruin", new Point3(8, 30, 0), volumes:
                [new Volume(VolumeKind.Area, Footprint.Rect(14, 8), new Point2(0, 0), new Yaw(0), 0, 1, TerrainDeclarations.Cover, null)]);

        /// <summary>
        /// "This model gets Takedown on its weapons when shooting": every shooting attack of a weapon a carrier fires opens a takedown_target Ask, no
        /// attack of another model's weapon and no melee attack opens one, and a picked model takes every wound of its attack; the log holds a
        /// shooting and a melee attack of the carrier's weapons.
        /// </summary>
        static GameCheck TakedownPicksF(string entry, string quote) =>
            Exact(entry, quote, (run, log) =>
            {
                var carried = run.Final.Units.Values.SelectMany(u => u.Definition.Models).Where(m => m.Properties.Any(p => p.Name == entry))
                    .SelectMany(m => m.Weapons).Select(w => w.Id).ToHashSet();
                var verdicts = new List<string?>();
                var (shot, struck) = (false, false);
                foreach (var a in log.Attacks.Where(a => Holds(run, a.Attacker, entry) && a.Hit is not null))
                {
                    var mine = a.Weapons.Any(carried.Contains);
                    var ask = log.Asks.FirstOrDefault(x => x.Ask.Question == "takedown_target" && x.Frame?.FrameId == a.Frame.FrameId);
                    shot |= mine && a.Shooting;
                    struck |= mine && !a.Shooting;
                    if (mine && a.Shooting != (ask is not null))
                    {
                        verdicts.Add($"{(a.Shooting ? "shooting" : "melee")} with the carrier's weapon: {(ask is null ? "no" : "a")} takedown pick");
                        continue;
                    }
                    if (!mine && ask is not null) { verdicts.Add("another model's weapon: a takedown pick"); continue; }
                    if (ask?.Answers.FirstOrDefault()?.Answer is SelectedPieces { PieceIds: [var picked] })
                    {
                        var wounded = log.Steps.Where(s => s.Ancestors.Any(x => x.FrameId == a.Frame.FrameId)).SelectMany(s => s.Step.Changes).OfType<WoundsSet>()
                            .Select(w => w.ModelId).Distinct().ToList();
                        verdicts.Add(wounded.All(m => m == picked) ? null : "wounds on a model other than the one picked");
                    }
                    else verdicts.Add(null);
                }
                if (!shot) verdicts.Add("no shooting attack with the carrier's weapon");
                if (!struck) verdicts.Add("no melee attack with the carrier's weapon");
                return verdicts;
            });

        /// <summary>A melee-only add_hit idle when shooting: no attack of the occasion adds dice or asks extra_attacks, and at least one rolled an unmodified 6 to hit.</summary>
        static GameCheck NoExtraAttacksF(string entry, Occasion occasion, string quote) =>
            Exact(entry, $"{quote}: no extra attacks", (run, log) =>
            {
                var attacks = Of(run, log, occasion).Where(a => a.HitRolls("hit").Any()).ToList();
                var verdicts = attacks.Select(a =>
                    a.HitRolls("hit").Count() > 1 ? "added attacks"
                    : log.Asks.Any(x => x.Ask.Question == "extra_attacks" && x.Frame?.FrameId == a.Frame.FrameId) ? "an extra_attacks Ask" : null).ToList();
                if (!attacks.Any(a => Count(a.HitRolls("hit").Take(1), [6]) > 0)) verdicts.Add("no unmodified 6 to hit came up");
                return verdicts;
            });

        /// <summary>
        /// "Once (next time the effect would apply)" on a unit's own rolls: the first roll of the kind a unit makes after a grant of the entry reaches it carries
        /// the entry's modifier at the stated size, and its next roll of that kind, with no new grant between, carries none; the log holds both.
        /// </summary>
        static GameCheck NextOnlyF(string entry, string roll, int amount, string quote) =>
            Exact(entry, $"{quote}: the next {roll} roll {amount:+0;-0}, the one after +0", (_, log) =>
            {
                var (armed, spent) = (new HashSet<Guid>(), new HashSet<Guid>());
                var verdicts = new List<string?>();
                var after = 0;
                foreach (var s in log.Steps)
                {
                    foreach (var r in s.Rolls(roll))
                    {
                        if (s.Frame.Context.ActorUnitId is not { } unit) continue;
                        var mine = r.Modifiers.Where(m => m.Source == entry).Select(m => m.Amount).ToList();
                        if (armed.Remove(unit))
                        {
                            spent.Add(unit);
                            verdicts.Add(mine is [var x] && x == amount ? null : $"the {roll} roll under the grant carried [{string.Join(",", mine)}]");
                        }
                        else if (spent.Remove(unit))
                        {
                            after++;
                            verdicts.Add(mine.Count == 0 ? null : $"the {roll} roll after the one under the grant carried [{string.Join(",", mine)}]");
                        }
                    }
                    foreach (var g in s.Step.Changes.OfType<GrantAdded>().Where(g => g.Grant.EntryName == entry)) { armed.Add(g.UnitId); spent.Remove(g.UnitId); }
                }
                if (verdicts.Count == 0) verdicts.Add($"no {roll} roll under the grant");
                else if (after == 0) verdicts.Add($"no {roll} roll after the one under the grant");
                return verdicts;
            });

        /// <summary>A wound-ignoring rule idle where its condition fails: no assign step under an attack at the named unit rolls the entry; at least one ran.</summary>
        static GameCheck NoIgnoreRollF(string entry, string unit, string quote) =>
            Exact(entry, $"{quote}: no roll", (run, log) =>
                from s in log.Steps
                where s.Step.Step == "assign" && (s.Nearest(AttackSequence) is not null || s.Ancestors.FirstOrDefault()?.Sequence is ShootingSequence or MeleeSequence) && s.Frame.Context.TargetUnitIds is [var t, ..] && run.Final.Units[t].Definition.Name == unit
                select s.Rolls(entry).Any() ? $"{entry} rolled {Faces(s.Rolls(entry).SelectMany(r => r.Dice))}" : null);

        /// <summary>
        /// Brace in Melee's Brace(1) on Impact: an impact step in a melee whose defender carries the entry rolls the charger's Impact(X) dice over its
        /// models on the table less 1, unless the defender is Fatigued (or Shaken, counting as Fatigued).
        /// </summary>
        static (int Dice, string Case)? BracedF(SuiteGameRun run, LogQueries q, Tabletop.Sim.Suite.LoggedStep s)
        {
            if (s.Name != "impact" || s.Frame.Sequence != MeleeSequence || s.Frame.Context.ActorUnitId is not { } charger || s.Frame.Context.TargetUnitIds is not [var defender, ..]
                || !Holds(run, defender, "Brace in Melee")) return null;
            var at = q.LocationsBefore(s.Seq);
            var impact = run.Final.Units[charger].Definition.Models.Where(m => at[m.Id] is not OnShelf)
                .Sum(m => m.Properties.FirstOrDefault(p => p.Name == "Impact")?.Parameter ?? 0);
            var fatigued = q.HasCondition(defender, "fatigued", s.Seq) || q.HasCondition(defender, "shaken", s.Seq);
            return fatigued ? (impact, "at a Fatigued unit") : (Math.Max(0, impact - 1), "at a unit not Fatigued");
        }
    }
}
