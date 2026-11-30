using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Modules;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests.Infrastructure;

public static class TestProperties
{
    /// <summary>The rulebook's pp. 13–15 alone, the hand-written core resource, for the tests that pin its thirty-three rules.</summary>
    public static PropertySetDocument RulebookDocument { get; } = PropertiesJson.Parse(ReadResource("Tabletop.Rules.Opr.Content.grimdark-future-3.5.1.core.properties.json"));
    /// <summary>The rulebook with its army-rules parts and no books: what WithSpells builds on, so a test spell never collides with a shipped book's.</summary>
    static PropertySetDocument SpellBaseDocument { get; } = PropertiesSeeder.Compose(RulebookDocument,
        typeof(OprModule).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("Tabletop.Rules.Opr.Content.grimdark-future-3.5.1.") && n.EndsWith(".part.json")).Select(n => PropertiesJson.Parse(ReadResource(n))), []);
    /// <summary>The shipped set: the composed document the server seeds (core, the army-rules part, every book).</summary>
    public static PropertySetDocument CoreDocument { get; } = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Gf351.Id);
    public static PropertySet Core { get; } = PropertiesJson.ToSet(CoreDocument, Guid.CreateVersion7);
    /// <summary>The shipped Grimdark Future 3.6.0 set, as CoreDocument and Core are the 3.5.1 one.</summary>
    public static PropertySetDocument CoreDocument36 { get; } = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Gf360.Id);
    public static PropertySet Core36 { get; } = PropertiesJson.ToSet(CoreDocument36, Guid.CreateVersion7);
    /// <summary>The shipped Age of Fantasy 3.6.1 set, as CoreDocument36 and Core36 are the Grimdark Future 3.6 one.</summary>
    public static PropertySetDocument CoreDocumentAof { get; } = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Aof36.Id);
    public static PropertySet CoreAof { get; } = PropertiesJson.ToSet(CoreDocumentAof, Guid.CreateVersion7);

    /// <summary>The book every test unit's slots name (Armies, TestArmies) and WithSpells lists its spells under. No shipped set lists it.
    /// WithSpells takes rule entries too; only the spell-kind ones go in the book.</summary>
    public const string TestBook = "test-book";

    public static PropertySet WithSpells(params EntryDocument[] spells) =>
        PropertiesJson.ToSet(SpellBaseDocument with
        {
            Name = "Core + test spells", Entries = [.. SpellBaseDocument.Entries, .. spells],
            Books = [.. SpellBaseDocument.Books ?? [], new BookRecord(TestBook, "Test Book", null, spells.Where(s => s.Kind == CatalogKind.Spell).Select(s => s.Name).ToList())],
        }, Guid.CreateVersion7);

    static string ReadResource(string name)
    {
        using var s = typeof(OprModule).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"{name} is not embedded");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}
