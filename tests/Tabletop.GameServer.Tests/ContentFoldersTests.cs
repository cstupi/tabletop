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
        Assert.Equal(3, docs.Count);
        Assert.Equal(["Grimdark Future v3.5.1", "Grimdark Future v3.6.1", "Age of Fantasy v3.6.1"],
            new[] { RuleSets.Gf351, RuleSets.Gf360, RuleSets.Aof36 }.Select(r => docs.Single(d => d.GameRules == r.Id).Name));
        Assert.All(RuleSets.All, r => Assert.Equal(r.Id, OprModule.Part(r.Id, PropertiesSeeder.GeneratedPartName)!.GameRules));
        Assert.Null(OprModule.Part(RuleSets.Gf360.Id, "no-such.part.json"));
    }

    /// <summary>Each folder's file and book counts.</summary>
    static readonly Dictionary<string, (int Files, int Books)> Counts = new()
    {
        [RuleSets.Gf351Id] = (52, 48), [RuleSets.Gf360Id] = (53, 49), [RuleSets.Aof36Id] = (45, 41),
    };

    public static TheoryData<string> Table => [.. GrimdarkFutureRules.All.Select(r => r.Id)];

    /// <summary>A folder holds core, the three parts and its books, every file naming its rule set and every book of its edition (a 3.5 book may
    /// carry no version).</summary>
    [Theory]
    [MemberData(nameof(Table))]
    public void A_folder_holds_its_rule_sets_files(string ruleSet)
    {
        var rules = GrimdarkFutureRules.Of(ruleSet);
        var asm = typeof(OprModule).Assembly;
        string Read(string n) { using var s = asm.GetManifestResourceStream(n)!; using var r = new StreamReader(s); return r.ReadToEnd(); }
        var prefix = $"Tabletop.Rules.Opr.Content.{rules.ContentFolder}.";
        var names = asm.GetManifestResourceNames().Where(n => n.StartsWith(prefix)).ToList();
        Assert.Equal(Counts[ruleSet].Files, names.Count);
        foreach (var file in new[] { "core.properties.json", "army-rules.part.json", "relic-wargear.part.json", "army-book-rules.part.json" })
            Assert.Contains(prefix + file, names);
        var books = names.Where(n => n.StartsWith(prefix + "army-books.") && n.EndsWith(".book.json")).Select(n => PropertiesJson.ParseBook(Read(n))).ToList();
        Assert.Equal(Counts[ruleSet].Books, books.Count);
        Assert.All(books, b => Assert.Equal(ruleSet, b.GameRules));
        Assert.All(books, b =>
        {
            if (b.Version is null) Assert.Equal(RuleSets.Gf351Id, ruleSet);
            else Assert.StartsWith(rules.RuleSet.Edition, b.Version);
        });
        Assert.All(names.Where(n => !n.EndsWith(".book.json")), n => Assert.Equal(ruleSet, PropertiesJson.Parse(Read(n)).GameRules));
    }

    [Fact]
    public void Every_table_row_has_its_counts() => Assert.Equal(Counts.Keys.Order(), GrimdarkFutureRules.All.Select(r => r.Id).Order());
}
