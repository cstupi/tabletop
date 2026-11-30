using System.Reflection;
using Microsoft.Extensions.Logging;

namespace Tabletop.Engine.Properties;

/// <summary>Authored content reaches the tables here: every *.properties.json embedded in the content assemblies is seeded once, by hash, when
/// the server starts, and its hash becomes its game rules' current set (CurrentProperties).</summary>
public sealed class PropertiesSeeder(IPropertiesStore store, ILogger<PropertiesSeeder> log, IReadOnlyList<Assembly> content, CurrentProperties? current = null)
{
    /// <summary>The part scripts/ArmyBooks generates into each edition's folder (army-book rules spec → Generator): template wrappers and
    /// text-only entries. Never edited by hand.</summary>
    public const string GeneratedPartName = "army-book-rules.part.json";

    /// <summary>One embedded `*.part.json` of one content folder by file name, parsed, from the first of the assemblies that embeds it; null when
    /// none embeds one of that name there.</summary>
    public static PropertySetDocument? EmbeddedPart(IEnumerable<Assembly> assemblies, string contentFolder, string fileName)
    {
        var suffix = $".Content.{contentFolder}.{fileName}";
        var found = assemblies.Select(a => (Asm: a, Name: a.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(suffix, StringComparison.Ordinal))))
            .FirstOrDefault(f => f.Name is not null);
        if (found.Name is not { } name) return null;
        using var s = found.Asm.GetManifestResourceStream(name)!;
        using var r = new StreamReader(s);
        return PropertiesJson.Parse(r.ReadToEnd());
    }

    /// <summary>One composed document per `*.properties.json` the assemblies embed (one per edition folder): that document, every `*.part.json`
    /// and every `*.book.json` of its game rules folded in (spell library spec → One set holds every book).</summary>
    public static IReadOnlyList<PropertySetDocument> EmbeddedDocuments(IEnumerable<Assembly> assemblies)
    {
        static string Read(Assembly asm, string n) { using var s = asm.GetManifestResourceStream(n)!; using var r = new StreamReader(s); return r.ReadToEnd(); }
        var names = assemblies.SelectMany(a => a.GetManifestResourceNames().Select(n => (Asm: a, Name: n)))
            .OrderBy(n => n.Name, StringComparer.Ordinal).ToList();
        var parts = names.Where(n => n.Name.EndsWith(".part.json")).Select(n => PropertiesJson.Parse(Read(n.Asm, n.Name))).ToList();
        var books = names.Where(n => n.Name.EndsWith(".book.json")).Select(n => PropertiesJson.ParseBook(Read(n.Asm, n.Name))).ToList();
        return names.Where(n => n.Name.EndsWith(".properties.json")).Select(n => Compose(PropertiesJson.Parse(Read(n.Asm, n.Name)), parts, books)).ToList();
    }

    /// <summary>
    /// Entries are unioned: an entry two sources carry is written once when their canonical forms are equal (a reprinted spell), and a
    /// refusal otherwise. Books are listed in uid order, each with its spells' names in its own order. Parts and books of another
    /// game rules are ignored.
    /// </summary>
    public static PropertySetDocument Compose(PropertySetDocument core, IEnumerable<PropertySetDocument> parts, IEnumerable<BookDocument> books)
    {
        var mine = books.Where(b => b.GameRules == core.GameRules).OrderBy(b => b.Uid, StringComparer.Ordinal).ToList();
        var entries = new Dictionary<string, EntryDocument>(StringComparer.Ordinal);
        void Add(EntryDocument e)
        {
            if (!entries.TryGetValue(e.Name, out var had)) { entries[e.Name] = e; return; }
            if (PropertiesJson.EntryCanonical(had) != PropertiesJson.EntryCanonical(e))
                throw new InvalidDataException($"two different entries are named '{e.Name}'");
        }
        foreach (var e in core.Entries) Add(e);
        foreach (var p in parts.Where(p => p.GameRules == core.GameRules)) foreach (var e in p.Entries) Add(e);
        foreach (var b in mine) foreach (var s in b.Spells) Add(s);
        return core with
        {
            Entries = entries.Values.ToList(),
            Books = [.. core.Books ?? [], .. mine.Select(b => new BookRecord(b.Uid, b.Name, b.Version, b.Spells.Select(s => s.Name).ToList()))],
        };
    }

    public async Task<IReadOnlyList<string>> SeedEmbeddedAsync(CancellationToken ct)
    {
        var hashes = new List<string>();
        foreach (var doc in EmbeddedDocuments(content))
        {
            var inserted = await store.SeedAsync(doc, ct);
            var hash = PropertiesJson.Hash(doc);
            log.LogInformation("Properties '{Name}' {Hash}: {What}", doc.Name, hash, inserted ? "seeded" : "already present");
            current?.Set(doc.GameRules, hash);
            hashes.Add(hash);
        }
        return hashes;
    }
}
