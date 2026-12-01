using Tabletop.Content;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

/// <summary>
/// The Age of Fantasy 3.6 spells group: a game per AoF book with a played spell (spells:aof-3.6:&lt;uid&gt;), generated from the AoF set's books by
/// SpellGames as the Grimdark Future groups are. The tables (SpellTablesAof) are four files of ten books each (SuiteCatalog.SpellsAof1.cs–SpellsAof4.cs),
/// one exact check per spell quoting its AoF text (army-books spec → How each entry is verified), on the shared helpers of SuiteCatalog.SpellsAof.Checks.cs and
/// SpellsAof.Grants.cs; the repeated games (SuiteCatalog.SpellsAof.Repeated.cs) hold the rules whose acting die is a face as rolled.
/// </summary>
public static partial class SuiteCatalog
{
    private static IEnumerable<TestGame> SpellsAof36()
    {
        var set = ScenarioCompiler.CorePropertiesOf(RuleSets.Aof36.Id);
        return SpellGames.Books(set).Select(book => SpellGames.Game(book, seed: 1, set, SpellTablesAof.Setups.GetValueOrDefault(book.Uid),
            SpellTablesAof.Dice.GetValueOrDefault(book.Uid), SpellTablesAof.Checks.GetValueOrDefault(book.Uid))).Concat(RepeatedAofGames(set));
    }

    /// <summary>The AoF per-book tables, keyed by the AoF book uid: the four partial tables merged (a book in two of them throws).</summary>
    static class SpellTablesAof
    {
        public static readonly IReadOnlyDictionary<string, SpellSetup> Setups =
            Merge(SpellTablesAof1.Setups, SpellTablesAof2.Setups, SpellTablesAof3.Setups, SpellTablesAof4.Setups);

        public static readonly IReadOnlyDictionary<string, IReadOnlyList<DiceFix>> Dice =
            Merge(SpellTablesAof1.Dice, SpellTablesAof2.Dice, SpellTablesAof3.Dice, SpellTablesAof4.Dice);

        public static readonly IReadOnlyDictionary<string, IReadOnlyList<GameCheck>> Checks =
            Merge(SpellTablesAof1.Checks, SpellTablesAof2.Checks, SpellTablesAof3.Checks, SpellTablesAof4.Checks);

        static IReadOnlyDictionary<string, T> Merge<T>(params IReadOnlyDictionary<string, T>[] tables) =>
            tables.SelectMany(t => t).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
    }
}
