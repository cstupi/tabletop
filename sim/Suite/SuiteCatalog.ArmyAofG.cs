using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {
        /// <summary>
        /// The army:aof-3.6 games of batch G (army-books spec → G, engine reads): Traversal, Ethereal, Grounded Speed, Piercing Feat, Precision Feat,
        /// Reckless Piercing (won and failed), Retreating Strike, Bloodthirsty Fighter, one game each on a book that prints the rule. Checks in
        /// SuiteCatalog.ArmyAofG.Checks.cs.
        /// </summary>
        public static IReadOnlyList<TestGame> ArmyAofG =>
        [
            TraversalG(),
            EtherealG(),
            GroundedSpeedG(),
            FeatG(BooksAof.Ogres, "ogres-piercing-feat", "Piercing Feat", PiercingFeatText, Effect.Ap),
            FeatG(BooksAof.OssifiedUndead, "ossified-undead-precision-feat", "Precision Feat", PrecisionFeatText, Effect.HitPlusOne),
            RecklessG("daemons-of-war-reckless-piercing", won: true),
            RecklessG("daemons-of-war-reckless-piercing-failed", won: false),
            RetreatingStrikeG(),
            BloodthirstyG(),
        ];

        const string TraversalText = "\"May move through friendly and enemy units.\"";
        const string EtherealText = "\"Once per activation, before attacking, you may place this model anywhere fully within 6\" of its position. If you do, this model moves -6\" when using Advance, and -6\" when using Rush/Charge until the end of that activation.\"";
        const string GroundedSpeedText = "\"If most models in this unit are within 1\" of terrain when activated, this model may move +2\" on Advance, and +4\" on Rush/Charge during this activation.\"";
        const string PiercingFeatText = "\"Once per game, when this unit attacks, you may use this rule so that the weapons of all models with this rule in it get AP(+1).\"";
        const string PrecisionFeatText = "\"Once per game, when this unit attacks, you may use this rule so that all models with this rule in it get +1 to hit rolls.\"";
        const string RecklessPiercingText = "\"When a unit where most models have this rule is activated, you may roll one die. On a 2+ their weapons get AP(+1) when attacking until the end of the round, but on a 1 enemy units get AP(+1) on their weapons when attacking them instead.\"";
        const string RetreatingStrikeText = "\"Once per round, when this unit ends its move within 3\" of enemy units after being in melee, pick one of them and roll X dice for each model with this rule in this unit. For each 6+ the target takes one wound.\"";
        const string BloodthirstyText = "\"For each unmodified roll of 1 that enemies roll when blocking hits from this model's weapons in melee, this model may roll +1 attack with that weapon. This rule doesn’t apply to newly generated attacks.\"";

        /// <summary>The frame an Ask was asked in, as the projection's stack holds it: its sequence.</summary>
        static string? SequenceOf(Ask ask, Projection p) => p.Stack.FirstOrDefault(f => f.Id == ask.FrameId)?.Sequence;

        /// <summary>
        /// Round one alone. Goblins unit 1, one model with Traversal at (12.88, 14.4), Advances 6" straight down to (12.88, 8.4) through the row of
        /// Opponents unit 1 (three Immobile models from (12, 11.3), in a row along x; 24" table, the zones meeting at y 12): the path passes between its first two models and ends over 1"
        /// clear of them. The move is scripted; the server takes it.
        /// </summary>
        static TestGame TraversalG()
        {
            const string name = "goblins-traversal";
            var unit = $"{BooksAof.Goblins.Army} unit 1";
            var script = AnswerScript.Build()
                .Match(AskQuestions.Activate, (ask, _) => AskPicks.Activate(ask, unit, "Advance") ?? AskPicks.Activate(ask, Enemy1, "Hold"))
                .Match("move", (ask, p) => ask.Legal is MoveRegion r && Scripts36.UnitOf(p, r) == unit && SequenceOf(ask, p) == "advance"
                    ? new Destinations([Scripts36.MoveTo(p, r.ModelIds[0], new Point2(12.88, 8.4))]) : null);
            var scenario = new ScenarioBuilder(name, 1).Table(36, 24).RoundCap(1).Seeking(Closing).Scripted(script.Build())
                .Army(BooksAof.Goblins.Army, 1, 1, modelRules: [R(1, "Traversal")], armyBook: BooksAof.Goblins.Uid, weapons: [Blade(1)],
                    anchors: new Dictionary<int, Point2> { [1] = new(12.88, 14.4) })
                .Army("Opponents", 1, 3, modelRules: [R(1, "Immobile")], weapons: [Blade(1)], anchors: new Dictionary<int, Point2> { [1] = new(12, 11.3) })
                .Build();
            return new TestGame(name, ArmyGroup(RuleSets.Gf351.Id, BooksAof.Goblins.Uid), scenario, ["Traversal"], [RollOff],
                [ThroughUnit(unit, Enemy1)]).InAof();
        }

        /// <summary>
        /// Two rounds. Ghostly Undead unit 1, one model with Ethereal at (10, 18), Advances each round; its first move Ask is answered with a stop
        /// before moving, so the before-attacking window comes with the whole 6" left. Round one takes Ethereal and places the model 4" along x;
        /// round two passes it, and the Advance goes on. Opponents unit 1 holds (Immobile) at (26, 4).
        /// </summary>
        static TestGame EtherealG()
        {
            const string name = "ghostly-undead-ethereal";
            var unit = $"{BooksAof.GhostlyUndead.Army} unit 1";
            var asked = new Dictionary<Guid, int>();
            var script = AnswerScript.Build()
                .Match(AskQuestions.Activate, (ask, _) => AskPicks.Activate(ask, unit, "Advance") ?? AskPicks.Activate(ask, Enemy1, "Hold"))
                .Match(AskQuestions.React, (ask, p) => p.Scheduler.Round == 1
                    ? AskPicks.Option(ask, c => c.Id.StartsWith("Ethereal|", StringComparison.Ordinal)) ?? new Passed() : new Passed())
                .Match("move", (ask, p) =>
                {
                    if (ask.Legal is not MoveRegion r || Scripts36.UnitOf(p, r) != unit || ask.FrameId is not { } frame) return null;
                    if (SequenceOf(ask, p) == "reposition") return new Destinations([Scripts36.MoveBy(p, r.ModelIds[0], 4, 0)]);
                    if (SequenceOf(ask, p) != "advance") return null;
                    var n = asked[frame] = asked.GetValueOrDefault(frame) + 1;
                    return n == 1 && r.Stoppable ? new Destinations([], Continues: true) : null;
                });
            var scenario = new ScenarioBuilder(name, 1).Table(36, 26).RoundCap(2).Seeking(Closing).Scripted(script.Build())
                .Army(BooksAof.GhostlyUndead.Army, 1, 1, modelRules: [R(1, "Ethereal")], armyBook: BooksAof.GhostlyUndead.Uid, weapons: [Blade(1)],
                    anchors: new Dictionary<int, Point2> { [1] = new(10, 18) })
                .Army("Opponents", 1, 1, modelRules: [R(1, "Immobile")], weapons: [Blade(1)], anchors: new Dictionary<int, Point2> { [1] = new(26, 4) })
                .Build();
            return new TestGame(name, ArmyGroup(RuleSets.Gf351.Id, BooksAof.GhostlyUndead.Uid), scenario, ["Ethereal"], [RollOff],
                [EtherealPlaced(unit)]).InAof();
        }

        /// <summary>
        /// Round one alone. Volcanic Dwarves unit 1 (three models in a row from (6, 16)) stands with every base 0.5" from a wood (8" by 3", Cover and
        /// Difficult, its near edge along y 14.87); unit 2 (a row from (24, 16)) in the open. Both Advance; Opponents unit 1 holds (Immobile) at (16, 4).
        /// </summary>
        static TestGame GroundedSpeedG()
        {
            const string name = "volcanic-dwarves-grounded-speed";
            var (wooded, open) = ($"{BooksAof.VolcanicDwarves.Army} unit 1", $"{BooksAof.VolcanicDwarves.Army} unit 2");
            var script = AnswerScript.Build()
                .Match(AskQuestions.Activate, (ask, _) => AskPicks.Activate(ask, wooded, "Advance") ?? AskPicks.Activate(ask, open, "Advance") ?? AskPicks.Activate(ask, Enemy1, "Hold"));
            var wood = new Volume(VolumeKind.Area, Footprint.Rect(8, 3), new Point2(0, 0), new Yaw(0), 0, 3, TerrainDeclarations.Cover | TerrainDeclarations.Difficult, null);
            var scenario = new ScenarioBuilder(name, 1).Table(36, 26).RoundCap(1).Seeking(Closing).Scripted(script.Build())
                .Army(BooksAof.VolcanicDwarves.Army, 2, 3, modelRules: [R(1, "Grounded Speed"), R(2, "Grounded Speed")], armyBook: BooksAof.VolcanicDwarves.Uid,
                    weapons: [Blade(1)], anchors: new Dictionary<int, Point2> { [1] = new(6, 16), [2] = new(24, 16) })
                .Army("Opponents", 1, 1, modelRules: [R(1, "Immobile")], weapons: [Blade(1)], anchors: new Dictionary<int, Point2> { [1] = new(16, 4) })
                .Terrain("wood", new Point3(7.76, 13.37, 0), volumes: [wood])
                .Build();
            return new TestGame(name, ArmyGroup(RuleSets.Gf351.Id, BooksAof.VolcanicDwarves.Uid), scenario, ["Grounded Speed"], [RollOff],
                [AdvanceAllowance(wooded, open)]).InAof();
        }

        /// <summary>A Feat on every model of unit 1, holding and shooting two Immobile opponent units for two rounds; its team answers use_rule Yes.</summary>
        static TestGame FeatG((string Uid, string Army) book, string name, string entry, string quote, Effect effect) =>
            Game(book, name, Play.Shoots, [entry], [R(1, entry)], [], [FeatOnce(entry, quote, effect)], units: 1, rounds: 2,
                more: s => s.Match(GfUseRule, (ask, _) => AskPicks.Yes(ask))).InAof();

        /// <summary>
        /// Two rounds. Daemons of War unit 1 (three models with Reckless Piercing) holds; its team answers use_rule Yes in round one and No in round
        /// two, and the round-one die is fixed: 2 (won), the unit shooting the two holding opponent units; or 1 (failed), the unit (Tough(9), so it stands to round two) shot by them with six attacks a model.
        /// </summary>
        static TestGame RecklessG(string name, bool won)
        {
            var unit = $"{BooksAof.DaemonsOfWar.Army} unit 1";
            return Game(BooksAof.DaemonsOfWar, name, won ? Play.Shoots : Play.Shot, ["Reckless Piercing"], won ? [R(1, "Reckless Piercing")] : [R(1, "Reckless Piercing"), R(1, "Tough", 9)],
                [new DiceFix("Reckless Piercing", 0, [won ? 2 : 1], new RollKey(Actor: unit))], [RecklessAp(unit, won)], units: 1, rounds: 2, enemyAttacks: 6,
                more: s => s.Match(GfUseRule, (ask, p) => p.Scheduler.Round == 1 ? AskPicks.Yes(ask) : AskPicks.Labeled(ask, "No"))).InAof();
        }

        /// <summary>
        /// Round one alone. Dark Elves unit 1 (three Tough(12) models, each Retreating Strike(2), a row from (14, 13.5)) charges Opponents unit 1
        /// (three Immobile Tough(12) models, a row from (14, 11); 24" table); its team picks unit 1 for the strike, whose six dice are fixed at 6, 6, 1, 1, 1, 1. Opponents unit 2 (three Tough(12) models,
        /// a row from (24, 11)) then charges Dark Elves unit 1: its second melee of the round.
        /// </summary>
        static TestGame RetreatingStrikeG()
        {
            const string name = "dark-elves-retreating-strike";
            var unit = $"{BooksAof.DarkElves.Army} unit 1";
            var script = AnswerScript.Build()
                .Match(AskQuestions.Activate, (ask, _) => AskPicks.Activate(ask, unit, "Charge") ?? AskPicks.Activate(ask, unit, "Hold")
                    ?? AskPicks.Activate(ask, Enemy2, "Charge") ?? AskPicks.Activate(ask, Enemy2, "Hold") ?? AskPicks.Activate(ask, Enemy1, "Hold"))
                .Match("charge_target", (ask, p) => AskPicks.Pieces(ask, p, Enemy1) is { } first && p.Stack.LastOrDefault()?.Context.ActorUnitId is { } actor
                    && AskPicks.UnitNameOf(p, actor) == unit ? first : AskPicks.Pieces(ask, p, unit))
                .Match("strike_back", (ask, _) => AskPicks.Option(ask, c => c.Id == "strike"))
                .Match(GfRuleTarget, (ask, p) => ask.Prompt.StartsWith("Retreating Strike:", StringComparison.Ordinal)
                    ? AskPicks.Pieces(ask, p, Enemy1) ?? AskPicks.Pieces(ask, p, Enemy2) : null);
            var scenario = new ScenarioBuilder(name, 1).Table(36, 24).RoundCap(1).Seeking(Closing).Scripted(script.Build())
                .Army(BooksAof.DarkElves.Army, 1, 3, modelRules: [R(1, "Retreating Strike", 2), R(1, "Tough", 12)], armyBook: BooksAof.DarkElves.Uid,
                    weapons: [Blade(1)], anchors: new Dictionary<int, Point2> { [1] = new(14, 13.5) })
                .Army("Opponents", 2, 3, modelRules: [R(1, "Immobile"), R(1, "Tough", 12), R(2, "Tough", 12)], weapons: [Blade(1)],
                    anchors: new Dictionary<int, Point2> { [1] = new(14, 11), [2] = new(24, 11) })
                .Build();
            return new TestGame(name, ArmyGroup(RuleSets.Gf351.Id, BooksAof.DarkElves.Uid), scenario, ["Retreating Strike"],
                [RollOff, new DiceFix("Retreating Strike", 0, [6, 6, 1, 1, 1, 1], new RollKey(Actor: unit))], [StrikeDice(unit, 2, sixes: 2), StrikeOncePerRound(unit)]).InAof();
        }

        /// <summary>
        /// Round one alone. War Disciples unit 1, one Tough(6) model with Bloodthirsty Fighter and a three-attack blade at (14, 13.5), charges Opponents
        /// unit 1 (one Immobile Tough(12) model at (14, 11); 24" table); its team takes every extra_attacks offer. Its hits are fixed at 6, 6, 6 and the blocks
        /// at 1, 1, 5; the generated attacks' hits at 6, 6 and their blocks at 1, 1.
        /// </summary>
        static TestGame BloodthirstyG()
        {
            const string name = "war-disciples-bloodthirsty-fighter";
            var unit = $"{BooksAof.WarDisciples.Army} unit 1";
            var script = AnswerScript.Build()
                .Match(AskQuestions.Activate, (ask, _) => AskPicks.Activate(ask, unit, "Charge") ?? AskPicks.Activate(ask, unit, "Hold") ?? AskPicks.Activate(ask, Enemy1, "Hold"))
                .Match("charge_target", (ask, p) => AskPicks.Pieces(ask, p, Enemy1))
                .Match("strike_back", (ask, _) => AskPicks.Option(ask, c => c.Id == "strike"))
                .Match(GfExtraAttacks, (ask, _) => AskPicks.Yes(ask));
            var scenario = new ScenarioBuilder(name, 1).Table(36, 24).RoundCap(1).Seeking(Closing).Scripted(script.Build())
                .Army(BooksAof.WarDisciples.Army, 1, 1, modelRules: [R(1, "Bloodthirsty Fighter"), R(1, "Tough", 6)], armyBook: BooksAof.WarDisciples.Uid,
                    weapons: [Blade(3)], anchors: new Dictionary<int, Point2> { [1] = new(14, 13.5) })
                .Army("Opponents", 1, 1, modelRules: [R(1, "Immobile"), R(1, "Tough", 12)], weapons: [Blade(1)], anchors: new Dictionary<int, Point2> { [1] = new(14, 11) })
                .Build();
            var key = new RollKey(Actor: unit, Target: Enemy1);
            IReadOnlyList<DiceFix> dice =
            [
                RollOff,
                new("hit", 0, [6, 6, 6], key), new("defense", 0, [1, 1, 5], key),
                new("hit", 1, [6, 6], key), new("defense", 1, [1, 1], key),
            ];
            return new TestGame(name, ArmyGroup(RuleSets.Gf351.Id, BooksAof.WarDisciples.Uid), scenario, ["Bloodthirsty Fighter"], dice, [ExtraAttacksTaken(unit)]).InAof();
        }

        const string Enemy1 = "Opponents unit 1", Enemy2 = "Opponents unit 2";
        const string GfUseRule = "use_rule", GfRuleTarget = "rule_target", GfExtraAttacks = "extra_attacks";
    }
}
