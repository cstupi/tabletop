using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Modules;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests;

/// <summary>The OPR content folders as embedded; the composed sets' hashes are pinned in GameModulesTests.</summary>
public class ContentFoldersTests
{
    [Fact]
    public void Each_rule_set_composes_one_document_and_reads_its_parts()
    {
        var docs = GameModules.Shipped.Documents;
        Assert.Equal(["Grimdark Future v3.5.1", "Grimdark Future v3.6.1", "Age of Fantasy v3.6.1"],
            new[] { RuleSets.Gf351, RuleSets.Gf360, RuleSets.Aof36 }.Select(r => docs.Single(d => d.GameRules == r.Id).Name));
        Assert.All(RuleSets.All, r => Assert.Equal(r.Id, OprModule.Part(r.Id, PropertiesSeeder.GeneratedPartName)!.GameRules));
        Assert.Null(OprModule.Part(RuleSets.Gf360.Id, "no-such.part.json"));
    }

    /// <summary>A folder holds core, the three parts and its books, every file naming its rule set and every versioned book of its edition.</summary>
    [Theory]
    [InlineData("grimdark-future-3.5.1", "grimdark-future", 52, 48)]
    [InlineData("grimdark-future-3.6", "grimdark-future-3.6", 53, 49)]
    [InlineData("age-of-fantasy-3.6", "age-of-fantasy-3.6", 45, 41)]
    public void A_folder_holds_its_rule_sets_files(string folder, string ruleSet, int files, int books)
    {
        var asm = typeof(OprModule).Assembly;
        string Read(string n) { using var s = asm.GetManifestResourceStream(n)!; using var r = new StreamReader(s); return r.ReadToEnd(); }
        var prefix = $"Tabletop.Rules.Opr.Content.{folder}.";
        var names = asm.GetManifestResourceNames().Where(n => n.StartsWith(prefix)).ToList();
        Assert.Equal(files, names.Count);
        foreach (var file in new[] { "core.properties.json", "army-rules.part.json", "relic-wargear.part.json", "army-book-rules.part.json" })
            Assert.Contains(prefix + file, names);
        var bookDocs = names.Where(n => n.StartsWith(prefix + "army-books.") && n.EndsWith(".book.json")).Select(n => PropertiesJson.ParseBook(Read(n))).ToList();
        Assert.Equal(books, bookDocs.Count);
        Assert.All(bookDocs, b => Assert.Equal(ruleSet, b.GameRules));
        Assert.All(bookDocs.Where(b => b.Version is not null), b => Assert.StartsWith(RuleSets.Of(ruleSet).Edition, b.Version));   // a 3.5 book may carry none
        Assert.All(names.Where(n => !n.EndsWith(".book.json")), n => Assert.Equal(ruleSet, PropertiesJson.Parse(Read(n)).GameRules));
    }
}
