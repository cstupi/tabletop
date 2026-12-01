using System.Reflection;
using Tabletop.Content;
using Tabletop.Sim.Scenarios;
using Tabletop.Sim.Suite;

namespace Tabletop.Sim.Tests.Suite;

/// <summary>
/// The repeated AoF spell games (SuiteCatalog.SpellsAof.Repeated.cs) and the AoF tables' one set of check helpers (SuiteCatalog.SpellsAof.Checks.cs,
/// SuiteCatalog.SpellsAof.Grants.cs, the 3.6 helpers taking the spell's name).
/// </summary>
public class SpellGamesRepeatedTests
{
    [Fact]
    public void Each_repeated_AoF_game_is_one_spell_of_its_book_cast_by_every_unit_with_one_exact_check_on_it()
    {
        var set = ScenarioCompiler.CorePropertiesOf(RuleSets.Aof36.Id);
        Assert.Equal(20, SuiteCatalog.RepeatedSpellGamesAof.Distinct().Count());
        Assert.All(SuiteCatalog.RepeatedSpellGamesAof, name =>
        {
            var game = Assert.Single(SuiteCatalog.All, g => g.Name == name + "@aof-3.6");
            Assert.Equal(RuleSets.Aof36.Id, game.Edition);
            Assert.Empty(game.Covers);
            var spell = Assert.Single(Assert.Single(game.Checks, c => c.Entries is not null).Entries!);
            var book = set.Books[SuiteCatalog.BookOf(game.Group)];
            Assert.Contains(spell, set.SpellsOf(book.Uid).Select(e => e.Name));
            Assert.True(game.Scenario.Armies[0].Units >= 6);
        });
    }

    /// <summary>The helpers the four tables copied are gone: the shared set and the 3.6 helpers, which take the spell's name, replace them.</summary>
    [Fact]
    public void No_AoF_table_keeps_a_copy_of_a_shared_helper()
    {
        var members = typeof(SuiteCatalog).GetMembers(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Concat(typeof(SuiteCatalog).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)).Select(m => m.Name).ToHashSet();
        string[] removed = ["TokensAof1", "CombatPossessionAof3", "FatiguedAof2", "HeldAof3", "HeldGrantsAof2", "FixedBlockAof3", "ScourgeAof2", "ScourgeMoraleAof2"];
        Assert.Empty(removed.Where(members.Contains));
        Assert.Empty(members.Where(n => !n.StartsWith("SpellTablesAof", StringComparison.Ordinal)).Where(n => n.EndsWith("Aof1", StringComparison.Ordinal) || n.EndsWith("Aof4", StringComparison.Ordinal)));
        Assert.Contains("HitsCoreAof", members);
        Assert.Contains("GrantsWrittenAof", members);
    }
}
