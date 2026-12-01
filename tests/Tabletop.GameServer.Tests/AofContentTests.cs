using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests;

/// <summary>The finished Age of Fantasy set (army-books spec → A, B, F, G, Text-only): every entry and spell is played, and the rows that read GF's distance bands are gone.</summary>
public class AofContentTests
{
    static readonly string[] BandNames =
    [
        "Ferocious", "Lucky", "Buccaneer", "Havocbound", "Warbound", "Destroyer", "Versatile Warrior", "Vinci Tech",
        "Enhanced Ferocious", "Enhanced Lucky", "Enhanced Buccaneer", "Enhanced Havocbound", "Enhanced Warbound", "Enhanced Destroyer", "Enhanced Vinci Tech",
        "Guarded", "Sturdy", "Hold the Line", "Screened", "Changebound", "Empyrean Spirit", "Shadowborn", "Wild Veil", "Ranged Shrouding", "Melee Shrouding",
        "Versatile Defense", "Angelic Blessing", "Enhanced Sturdy", "Enhanced Hold the Line", "Enhanced Changebound", "Enhanced Empyrean Spirit",
        "Enhanced Angelic Blessing", "Enhanced Shadowborn", "Enhanced Wild Veil",
    ];

    static IEnumerable<EntryDocument> Spells()
    {
        var asm = typeof(OprModule).Assembly;
        var prefix = "Tabletop.Rules.Opr.Content.age-of-fantasy-3.6.army-books.";
        foreach (var n in asm.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(".book.json", StringComparison.Ordinal)))
        {
            using var s = asm.GetManifestResourceStream(n)!; using var r = new StreamReader(s);
            foreach (var spell in PropertiesJson.ParseBook(r.ReadToEnd()).Spells) yield return spell;
        }
    }

    [Fact]
    public void Every_AoF_entry_and_spell_is_played()
    {
        Assert.Empty(TestProperties.CoreDocumentAof.Entries.Where(e => e.Played == false).Select(e => e.Name));
        var spells = Spells().ToList();
        Assert.NotEmpty(spells);
        Assert.Empty(spells.Where(s => s.Played == false).Select(s => s.Name));
    }

    [Fact]
    public void No_AoF_row_reads_a_distance_band_the_book_dropped()
    {
        Assert.All(BandNames, n =>
        {
            var entry = TestProperties.CoreDocumentAof.Entries.Single(e => e.Name == n);
            Assert.DoesNotContain(entry.Effects, r => r.Conditions.Any(c => c.Kind == ConditionKind.Range && c.Comparison == Comparison.Gt && c.Number is 9 or 6));
        });
    }
}
