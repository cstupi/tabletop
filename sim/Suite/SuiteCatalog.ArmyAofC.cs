using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {
        /// <summary>The army:aof-3.6 games of batch C (army-books spec → C, Defense re-rolls on 4-6): Fragment, Obliterate, Reap.</summary>
        public static IReadOnlyList<TestGame> ArmyAofC =>
        [
            RerollingAofC(BooksAof.Ogres, "ogres-fragment", "Fragment", FragmentText, shaken: false),
            // Both targets are Tough(3): "units where most models have Tough(3) or higher".
            RerollingAofC(BooksAof.ChivalrousKingdoms, "chivalrous-kingdoms-obliterate", "Obliterate", ObliterateText, shaken: false),
            RerollingAofC(BooksAof.DeepSeaElves, "deep-sea-elves-reap", "Reap", ReapText, shaken: true),
        ];

        const string FragmentText = "\"When attacking units where most models have Defense 4+ to Defense 6+, the target must re-roll successful unmodified Defense results of 4-6.\"";
        const string ObliterateText = "\"Ignores Regeneration, and when attacking units where most models have Tough(3) or higher, the target must re-roll successful unmodified Defense results of 4-6.\"";
        const string ReapText = "\"When attacking units that are Shaken or Fatigued, the target must re-roll successful unmodified Defense results of 4-6.\"";

        /// <summary>Attacks of each of the rule model's two guns, every hit die fixed to 6.</summary>
        const int HitsAofC = 50;

        /// <summary>
        /// Round one alone. The rule's one model shoots the opponents' one unit (five Tough(50) models, Defense 4+) with two guns carrying the rule, a Rifle and
        /// a Carbine with AP(1), fifty attacks each: a raw 4 succeeds against the Rifle and fails under the Carbine's AP(1). Each gun's hit roll is fixed to
        /// fifty 6s (keyed by weapon), so each block rolls fifty defense dice. The forced re-roll is decided inside roll-to-block on the faces as rolled,
        /// before a fix on the block could land, so the defense dice are the server's: fifty a gun bring up a raw 4, 5 and 6 whatever the seed. Reap's
        /// target starts Shaken (set before the first answer); the rule's side takes the first turn, so it shoots before the target's activation (where an
        /// idle Shaken unit stops being Shaken).
        /// </summary>
        static TestGame RerollingAofC((string Uid, string Army) book, string name, string entry, string quote, bool shaken)
        {
            ScenarioWeapon Gun(string gun, params ScenarioRule[] also) =>
                new(gun, new Dictionary<string, string> { ["Range"] = "60\"", ["Attacks"] = $"{HitsAofC}" }, [R(0, entry), .. also]);
            var sixes = Enumerable.Repeat(6, HitsAofC).ToArray();
            var game = Game(book, name, Play.Shoots, [entry], [],
                [new DiceFix("hit", 0, sixes, new RollKey(Weapon: "Rifle")), new DiceFix("hit", 0, sixes, new RollKey(Weapon: "Carbine"))],
                [Rerolls(entry, With(entry), [4, 5, 6], successOnly: true, quote), SeenAofC(entry, quote)],
                weapon: [R(0, entry)], models: 1, units: 1, carriers: [new ScenarioModel(1, 1, Weapons: [Gun("Rifle"), Gun("Carbine", R(0, "AP", 1)), Blade(1)])],
                enemy: [R(1, "Tough", 50)], enemyUnits: 1, rounds: 1);
            if (shaken)
            {
                var armies = game.Scenario.Armies;
                game = game with { Scenario = game.Scenario with { Armies = [armies[0], armies[1] with { Conditions = [(1, "shaken")] }] } };
            }
            return Under(book, game);
        }

        /// <summary>The rule's 4-6: among its blocks a successful raw 4, 5 and 6 are each re-rolled, and a raw 4 that failed (under AP(1)) is not.</summary>
        static GameCheck SeenAofC(string entry, string quote) =>
            GameCheck.Each($"{entry}: {quote}: a successful 4, 5 and 6 re-rolled, a failed 4 not", run =>
            {
                var dice = (from a in Of(run, ArmyLog.Of(run.EffectiveLog), With(entry))
                            from s in a.Blocks
                            from r in s.Rolls("defense")
                            let rerolled = s.Rerolls.Where(x => x.RollId == r.Id).SelectMany(x => x.Replaced).Select(x => x.Index).ToHashSet()
                            from d in r.Dice.Select((d, i) => (Die: d, Rerolled: rerolled.Contains(i)))
                            select d).ToList();
                IEnumerable<string?> reasons =
                [
                    .. new[] { 4, 5, 6 }.Select(f => dice.Any(d => d.Die.Raw == f && d.Die.Success && d.Rerolled) ? null : $"no successful {f} re-rolled"),
                    dice.Any(d => d.Die.Raw == 4 && !d.Die.Success && !d.Rerolled) ? null : "no failed 4 left standing",
                    dice.Any(d => d.Die.Raw == 4 && !d.Die.Success && d.Rerolled) ? "a failed 4 re-rolled" : null,
                ];
                return reasons.OfType<string>();
            }, [entry]);
    }
}
