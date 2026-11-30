using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Modules;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests;

public class ContentFoldersTests
{
    const string Prefix360 = "Tabletop.Rules.Opr.Content.grimdark-future-3.6.";

    [Fact]
    public void The_3_5_1_set_hash_is_pinned() =>
        Assert.Equal("sha256:c43d9fb4898fbe174847a458a77b167e6bd561b1f8cff1634654d899eefa457b",
            PropertiesJson.Hash(PropertiesSeeder.EmbeddedDocuments(GameModules.Shipped.ContentAssemblies).Single(d => d.GameRules == RuleSets.Gf351.Id)));

    [Fact]
    public void The_3_6_set_hash_is_pinned() =>
        Assert.Equal("sha256:5482cf1008c974a046e359e8f9c8ca3c3ef8bcd1ef7b50e769f6da969158c5fd",
            PropertiesJson.Hash(PropertiesSeeder.EmbeddedDocuments(GameModules.Shipped.ContentAssemblies).Single(d => d.GameRules == RuleSets.Gf360.Id)));

    [Fact]
    public void The_aof_3_6_set_hash_is_pinned() =>
        Assert.Equal("sha256:87c1eb72976b4f197ef3bcba69cadb43b6933c13d0b4c7b99583df9d39c00cea",
            PropertiesJson.Hash(PropertiesSeeder.EmbeddedDocuments(GameModules.Shipped.ContentAssemblies).Single(d => d.GameRules == RuleSets.Aof36.Id)));

    [Fact]
    public void Three_rule_sets_are_embedded_each_in_its_folder()
    {
        var docs = PropertiesSeeder.EmbeddedDocuments(GameModules.Shipped.ContentAssemblies);
        Assert.Equal([RuleSets.Aof36.Id, RuleSets.Gf351.Id, RuleSets.Gf360.Id], docs.Select(d => d.GameRules).Order(StringComparer.Ordinal));
        Assert.Equal("Grimdark Future v3.5.1", docs.Single(d => d.GameRules == RuleSets.Gf351.Id).Name);
        Assert.Equal("Grimdark Future v3.6.0", docs.Single(d => d.GameRules == RuleSets.Gf360.Id).Name);
        Assert.Equal("Age of Fantasy v3.6.1", docs.Single(d => d.GameRules == RuleSets.Aof36.Id).Name);
        Assert.Equal(["grimdark-future-3.5.1", "grimdark-future-3.6", "age-of-fantasy-3.6"], new[] { GfEdition.V351.ContentFolder, GfEdition.V360.ContentFolder, GfEdition.Aof36.ContentFolder });
        Assert.Equal(RuleSets.Aof36.Id, PropertiesSeeder.EmbeddedPart(GameModules.Shipped.ContentAssemblies, "age-of-fantasy-3.6", PropertiesSeeder.GeneratedPartName)!.GameRules);
        Assert.Equal(RuleSets.Gf351.Id, PropertiesSeeder.EmbeddedPart(GameModules.Shipped.ContentAssemblies, "grimdark-future-3.5.1", PropertiesSeeder.GeneratedPartName)!.GameRules);
        Assert.Equal(RuleSets.Gf360.Id, PropertiesSeeder.EmbeddedPart(GameModules.Shipped.ContentAssemblies, "grimdark-future-3.6", PropertiesSeeder.GeneratedPartName)!.GameRules);
        Assert.Null(PropertiesSeeder.EmbeddedPart(GameModules.Shipped.ContentAssemblies, "grimdark-future-3.6", "no-such.part.json"));
    }

    [Fact]
    public void Resources_are_named_by_folder_and_file()
    {
        var names = typeof(OprModule).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("Tabletop.Rules.Opr.Content.")).ToList();
        foreach (var folder in new[] { "grimdark-future-3.5.1", "grimdark-future-3.6", "age-of-fantasy-3.6" })
        {
            foreach (var file in new[] { "core.properties.json", "army-rules.part.json", "relic-wargear.part.json", "army-book-rules.part.json" })
                Assert.Contains($"Tabletop.Rules.Opr.Content.{folder}.{file}", names);
            Assert.Equal(folder switch { "grimdark-future-3.6" => 49, "age-of-fantasy-3.6" => 41, _ => 48 }, names.Count(n => n.StartsWith($"Tabletop.Rules.Opr.Content.{folder}.army-books.") && n.EndsWith(".book.json")));
        }
    }

    [Fact]
    public void Every_3_6_file_names_the_3_6_id()
    {
        var asm = typeof(OprModule).Assembly;
        string Read(string n) { using var s = asm.GetManifestResourceStream(n)!; using var r = new StreamReader(s); return r.ReadToEnd(); }
        var names = asm.GetManifestResourceNames().Where(n => n.StartsWith(Prefix360)).ToList();
        Assert.Equal(53, names.Count);
        Assert.All(names, n => Assert.Equal(RuleSets.Gf360.Id,
            n.EndsWith(".book.json") ? PropertiesJson.ParseBook(Read(n)).GameRules : PropertiesJson.Parse(Read(n)).GameRules));
    }

    [Fact]
    public void Every_aof_file_names_the_aof_id_and_its_books_are_3_6()
    {
        var asm = typeof(OprModule).Assembly;
        string Read(string n) { using var s = asm.GetManifestResourceStream(n)!; using var r = new StreamReader(s); return r.ReadToEnd(); }
        var names = asm.GetManifestResourceNames().Where(n => n.StartsWith("Tabletop.Rules.Opr.Content.age-of-fantasy-3.6.")).ToList();
        Assert.Equal(45, names.Count);
        Assert.All(names.Where(n => !n.EndsWith(".book.json")), n => Assert.Equal(RuleSets.Aof36.Id, PropertiesJson.Parse(Read(n)).GameRules));
        Assert.All(names.Where(n => n.EndsWith(".book.json")).Select(n => PropertiesJson.ParseBook(Read(n))), b =>
        {
            Assert.Equal(RuleSets.Aof36.Id, b.GameRules);
            Assert.StartsWith("3.6", b.Version);
        });
    }

    [Fact]
    public void The_3_6_books_are_3_6_0()
    {
        var asm = typeof(OprModule).Assembly;
        var books = asm.GetManifestResourceNames().Where(n => n.StartsWith(Prefix360) && n.EndsWith(".book.json"))
            .Select(n => { using var st = asm.GetManifestResourceStream(n)!; using var r = new StreamReader(st); return PropertiesJson.ParseBook(r.ReadToEnd()); }).ToList();
        Assert.Equal(49, books.Count);
        Assert.All(books, b => Assert.StartsWith("3.6", b.Version));
    }
}
