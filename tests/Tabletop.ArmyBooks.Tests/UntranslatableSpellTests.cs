using Tabletop.Content;
using Tabletop.Rules.Opr;

namespace Tabletop.ArmyBooks.Tests;

/// <summary>A spell whose generation the translator cannot read, or whose generation names a rule its printed text lacks, is written text-only
/// and listed in the report; the run goes on (Age of Fantasy 3.6: Curse of the Huntress, Elemental Form).</summary>
public class UntranslatableSpellTests
{
    [Fact]
    public void Untranslatable_spell_is_text_only()
    {
        var core = OprModule.Part(RuleSets.Gf360.Id, "core.properties.json")!;
        var hand = OprModule.Part(RuleSets.Gf360.Id, "army-rules.part.json")!;

        var g = Generation.Run(Path.Combine(AppContext.BaseDirectory, "Fixtures", "untranslated"), core, hand, RuleSets.Gf360.Id);

        Assert.Empty(g.Problems);
        var spells = g.Books.SelectMany(b => b.Spells).ToList();
        Assert.Equal(["Curse of the Huntress", "Elemental Form"], spells.Select(s => s.Name).Order(StringComparer.Ordinal));
        Assert.All(spells, s =>
        {
            Assert.Empty(s.Effects);
            Assert.False(s.Played);
        });
        Assert.Contains("text-only spells (untranslated): Chivalrous Kingdoms: Curse of the Huntress; Giant Tribes: Elemental Form", g.Notes);
    }
}
