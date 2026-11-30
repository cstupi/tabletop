using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

/// <summary>
/// The special games under Age of Fantasy 3.6.1 alone (.InAof(), named &lt;name&gt;@aof-3.6), each check quoting the AoF rulebook: the core entries AoF
/// adds to the Grimdark Future 3.6 core (Command Groups p.13, Brace p.13, Parry p.14; built with the army checks) and the gunline, whose 3.6 game gives
/// a unit Bad Shot, which no AoF book prints.
/// </summary>
public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {
        const string SergeantAof = "AoF p.13 Sergeant: \"This model gets AP(+1) on its weapons when attacking.\"";
        const string MusicianAof = "AoF p.13 Musician: \"This model and its unit move by +1” when taking move actions.\"";
        const string BannerAof = "AoF p.13 Banner: \"This model and its unit get +1 to Morale Test rolls triggered by shooting/melee.\"";
        const string BraceAof = "AoF p.13 Brace(X): \"Enemies charging this unit get -X total Impact rolls, unless this unit is Fatigued.\"";
        const string ParryAof = "AoF p.14 Parry(X): \"When this unit takes hits in melee, roll X dice per model with this rule in it, up to as many dice as hits taken. For each 6+ one hit is ignored (defender picks which).\"";

        public static IReadOnlyList<TestGame> SpecialAof => [CommandGroupAof(), BraceAndParryAof()];

        /// <summary>
        /// Sergeant, Musician, Banner. Command unit 1 is six models: a Sergeant (its own Sergeant Rifle), a Musician and a Banner, each Tough(3), and three
        /// plain models, which Tough's "removed last" puts first to fall. It Advances and shoots Opponents unit 1 in round 1, Rushes in round 2 and Charges Opponents
        /// unit 1 (five Tough(6) models on Defense 2+, holding 27" away) in round 3. Opponents unit 2, one model holding about 36" away with a Limited
        /// three-attack gun, shoots it once: its hits are fixed to [6,6,6] and the blocks to [1,1,1], so three plain models fall, the unit is at half and
        /// tests morale (fixed 6, passed, so it moves on unshaken). The first hit die of the Sergeant Rifle and of the Rifles is fixed to 6, so each blocks.
        /// </summary>
        static TestGame CommandGroupAof()
        {
            const string name = "special-command-group", army = "Command";
            var script = AnswerScript.Build()
                .Match("shoot_or_not", (ask, _) => ask.Legal is Options o && o.Choices.Any(c => c.Id == "shoot") ? new Chosen("shoot") : null)
                .Match("strike_back", (_, _) => new Chosen("strike"))
                .Match("declare_targets", (ask, p) => AskPicks.AllAt(ask, p, "Opponents unit 1"))
                .Match(AskQuestions.Activate, (ask, p) => AskPicks.Activate(ask, $"{army} unit 1", p.Scheduler.Round switch { 1 => "Advance", 2 => "Rush", _ => "Charge" }))
                .Build();
            var scenario = new ScenarioBuilder(name, 1).Table(48, 36).RoundCap(3).Seeking(Closing).Scripted(script)
                .Army(army, 1, 6, weapons: [Gun(1, [], 30), Blade(1)], unitStats: Stats(4, 4),
                    models:
                    [
                        new ScenarioModel(1, 1, [R(1, "Sergeant"), R(1, "Tough", 3)], Weapons: [new("Sergeant Rifle", new Dictionary<string, string> { ["Range"] = "30\"", ["Attacks"] = "1" }, []), Blade(1)]),
                        new ScenarioModel(1, 2, [R(1, "Musician"), R(1, "Tough", 3)]),
                        new ScenarioModel(1, 3, [R(1, "Banner"), R(1, "Tough", 3)]),
                    ],
                    anchors: new Dictionary<int, Point2> { [1] = new(20, 33) })
                .Army("Opponents", 2, 5, modelRules: [R(1, "Immobile"), R(1, "Tough", 6), R(2, "Immobile"), R(2, "Tough", 6)], weapons: [Blade(1)], unitStats: Stats(4, 2),
                    sizes: new Dictionary<int, int> { [2] = 1 },
                    models: [new ScenarioModel(2, 1, Weapons: [Gun(3, [R(0, "Limited")]), Blade(1)])],
                    anchors: new Dictionary<int, Point2> { [1] = new(24, 6), [2] = new(44, 6) })
                .Build();
            return new TestGame(name, SpecialGroup, scenario, ["Sergeant", "Musician", "Banner"],
                [RollOff, new("hit", 0, [6, 6, 6], new RollKey(Actor: "Opponents unit 2")), new("defense", 0, [1, 1, 1], new RollKey(Actor: "Opponents unit 2")),
                 new("morale", 0, [6], new RollKey(Actor: $"{army} unit 1")), new("hit", 0, [6], new RollKey(Weapon: "Sergeant Rifle")),
                 new("hit", 0, [6], new RollKey(Actor: $"{army} unit 1", Weapon: "Rifle"))],
                [
                    ApGrant("Sergeant", Firing(By("Sergeant", when: When.Shooting), "Sergeant Rifle"), 1, SergeantAof + " (the Sergeant's Sergeant Rifle)"),
                    NoAp("Sergeant", Firing(By("Sergeant", when: When.Shooting), "Rifle"), SergeantAof + " (the other models' Rifles)"),
                    EveryAction(Allowance("Musician", null, MusicianAof, ("advance", 7), ("rush", 13), ("charge", 13)), "Musician", "advance", "rush", "charge"),
                    Modifier("Banner", "morale", 1, BannerAof),
                ]).InAof();
        }

        /// <summary>
        /// Brace, Parry. Three Tough(12) models whose Blades carry Brace(1) and Parry(1) hold; two one-model Opponents units with Impact(3) and a two-attack
        /// Blade charge them in turn in round 1. The first charge rolls 3 Impact dice less 1; the unit strikes back and is Fatigued when the second charges,
        /// which rolls all 3. The first charger's Impact dice are fixed to [2,2] and their Parry dice to [1,1]; its Blade hits to [6,6] and their Parry
        /// dice to [6,1]: 2 dice (two hits, under three models' one each), one hit ignored and one die to block.
        /// </summary>
        static TestGame BraceAndParryAof() =>
            (Game(BooksAof.Dwarves, "special-brace-and-parry", Play.Charged, ["Brace", "Parry"], [R(1, "Tough", 12)],
                [FixM("Impact", "Opponents unit 1", 2, 2), FixM("hit", "Opponents unit 1", 6, 6), FixM("Parry", "Opponents unit 1", 1, 1),
                 new DiceFix("Parry", 1, [6, 1], new RollKey(Actor: "Opponents unit 1"))],
                [RollCount("Brace", "Impact", BraceDice, "at a unit not Fatigued", BraceAof + " (Impact(3) against Brace(1): 2 dice)"),
                 RollCount("Brace", "Impact", BraceDice, "at a Fatigued unit", BraceAof + " (charged again that round, Fatigued: 3 dice)"),
                 Parried("Parry", ParryAof + " (Parry(1), three models, two hits: 2 dice)")],
                weapon: [R(0, "Brace", 1), R(0, "Parry", 1)], units: 1, enemyUnits: 2, enemyModels: 1, enemy: [R(1, "Impact", 3), R(2, "Impact", 3)], enemyBlade: 2,
                rounds: 1, anchors: new Dictionary<int, Point2> { [1] = new(14, 15) }, enemyAnchors: new Dictionary<int, Point2> { [1] = new(6, 6), [2] = new(22, 6) })
            with { Group = SpecialGroup }).InAof();

        /// <summary>The check, failing also for each action no unit holding the entry took (its sequence: advance, rush, charge).</summary>
        static GameCheck EveryAction(GameCheck check, string entry, params string[] actions) =>
            GameCheck.Each(check.Name, run =>
            {
                var log = ArmyLog.Of(run.EffectiveLog);
                return [.. check.FailuresOf(run), .. actions.Where(x => !log.Asks.Any(a => a.Ask.Question == "move" && a.Frame is { } f && f.Sequence == x
                    && Holds(run, f.Context.ActorUnitId, entry))).Select(x => $"no {x} by a unit holding {entry}")];
            }, check.Entries);
    }
}

static partial class SpecialGames
{
    /// <summary>
    /// The AoF games of the 3.6 special games SuiteCatalog.GrimdarkOnly keeps from a twin: the gunline without its Bad Shot unit, and the casting games
    /// (Caster, Fearless, Shred, Spell Amplifier) casting Spirit Wind, a Dragon Empire spell on a friendly unit within 12", where the 3.6 games cast the
    /// Human Defense Force's Shock Speed. Each check cites "AoF p.N"; the pages and the rules' text are 3.6.0's. The Command Groups, Brace and Parry games
    /// are SuiteCatalog's (they use the army checks).
    /// </summary>
    public static IEnumerable<TestGame> AllAof() =>
    [
        Gunline("AoF", relentless: 15, reliable: 15, unstoppable: false).InAof(),
        Command36("AoF", DragonEmpire, SpiritWind).InAof(),
        CastMidMove36("AoF", DragonEmpire, SpiritWind).InAof(),
        ShredAndAmplifier36("AoF", DragonEmpire, SpiritWind).InAof(),
    ];

    const string DragonEmpire = "Lo39Hss3bevFj44V", SpiritWind = "Spirit Wind";
}
