using Tabletop.Content;
using Tabletop.Rules.Opr;

namespace Tabletop.ArmyBooks.Tests;

/// <summary>A spell whose generation names a rule its printed text lacks is written text-only and listed in the report; the run goes on. The Age of Fantasy 3.6 spells
/// whose generation gives no attack type on a Mark (Curse of the Huntress, Ancestral Guidance) or names AP(1) for the text's AP(+1) (Elemental Form) are translated.</summary>
public class UntranslatableSpellTests
{
    static string Fixtures => Path.Combine(AppContext.BaseDirectory, "Fixtures", "untranslated");

    [Fact]
    public void The_AoF_marks_and_AP_plus_N_spells_are_played()
    {
        var core = OprModule.Part(RuleSets.Aof36.Id, "core.properties.json")!;
        var hand = OprModule.Part(RuleSets.Aof36.Id, "army-rules.part.json")!;

        var g = Generation.Run(Fixtures, core, hand, RuleSets.Aof36.Id);

        Assert.Empty(g.Problems);
        var spells = g.Books.SelectMany(b => b.Spells).ToList();
        Assert.Equal(["Ancestral Guidance", "Curse of the Huntress", "Elemental Form", "Elemental Form"], spells.Select(s => s.Name).Order(StringComparer.Ordinal));
        Assert.All(spells, s => Assert.True(s.Played != false && s.Effects.Count == 1));
        Assert.DoesNotContain(g.Notes, n => n.Contains("text-only spells (untranslated)"));
    }

    [Fact]
    public void A_generation_naming_a_rule_the_text_lacks_is_text_only()
    {
        var b = ArmyForgeJson.ReadBook(File.ReadAllText(Path.Combine(Fixtures, "books", "jZ02AVPLx_S48Mnb.json")));
        var spell = b.Spells.Single();
        var odd = spell with { Effect = spell.Effect.Replace("AP(+1)", "AP(+2)") };
        Assert.Equal("generation names AP(1); the text does not", SpellTranslator.Untranslated(odd));
        var entry = SpellTranslator.Translate(b, odd);
        Assert.Equal((false, 0), (entry.Played, entry.Effects.Count));
        Assert.Null(SpellTranslator.Untranslated(spell));
    }
}
