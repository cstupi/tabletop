using Tabletop.ArmyBooks;
using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.Rules.Opr;

var repo = new DirectoryInfo(AppContext.BaseDirectory);
while (repo is not null && !File.Exists(Path.Combine(repo.FullName, "Tabletop.sln"))) repo = repo.Parent;
if (repo is null) { Console.Error.WriteLine("run from inside the repository"); return 2; }
string Arg(string name, string fallback) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault() ?? fallback;
// The dump lives in the main checkout's .superpowers, which a git worktree does not have: find it from the working directory, as DotEnv finds .env.
static string? FindDump()
{
    for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d is not null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, ".superpowers", "armyforge"))) return Path.Combine(d.FullName, ".superpowers", "armyforge");
    return null;
}
var isFetch = args.FirstOrDefault() == "fetch";
var dumpArg = Arg(isFetch ? "--to" : "--from", "");
var dumpDir = dumpArg != "" ? dumpArg : FindDump() ?? (isFetch ? Path.Combine(repo.FullName, ".superpowers", "armyforge") : null);
if (dumpDir is null) { Console.Error.WriteLine("no .superpowers/armyforge found above the working directory; run `army-books fetch` or pass --from DIR"); return 2; }
var dump = Path.GetFullPath(dumpDir);
var ruleSetId = Arg("--rule-set", RuleSets.Default.Id);
if (RuleSets.Find(ruleSetId) is not { } ruleSet) { Console.Error.WriteLine($"unknown rule set '{ruleSetId}'; one of {string.Join(", ", RuleSets.All.Select(r => r.Id))}"); return 2; }
var system = RuleSets.SystemOf(ruleSet);
if (system.ArmyForge is not { } armyForge) { Console.Error.WriteLine($"{system.Name} has no Army Forge source"); return 2; }
// Dumps live per game system and edition: <armyforge>/<game system>/<edition>/.
var dir = Path.Combine(dump, system.Id, ruleSet.Edition);

switch (args.FirstOrDefault())
{
    case "fetch":
    {
        // The only code path that calls Army Forge. Never run by a test.
        using var http = new HttpClient { BaseAddress = new Uri("https://army-forge.onepagerules.com") };
        var indexJson = await http.GetStringAsync($"/api/army-books?filters=official&gameSystemSlug={armyForge.Slug}");
        var index = ArmyForgeJson.ReadIndex(indexJson);
        var edition = ArmyForgeJson.EditionOf(index);
        if (edition != ruleSet.Edition) { Console.Error.WriteLine($"refusing: Army Forge serves {system.Name} {edition}; rule set {ruleSet.Id} is {ruleSet.Edition}"); return 1; }
        if (File.Exists(Path.Combine(dir, "index.json")))
        {
            var held = ArmyForgeJson.EditionOf(ArmyForgeJson.ReadIndex(File.ReadAllText(Path.Combine(dir, "index.json"))));
            if (held != edition) { Console.Error.WriteLine($"refusing: {dir} holds edition {held}, Army Forge serves {edition}"); return 1; }
        }
        var rulesOnly = args.Contains("--rules-only");     // leaves the index and books as they are
        Directory.CreateDirectory(Path.Combine(dir, "books"));
        if (!rulesOnly) await File.WriteAllTextAsync(Path.Combine(dir, "index.json"), indexJson);
        foreach (var e in rulesOnly ? [] : index)
            await File.WriteAllTextAsync(Path.Combine(dir, "books", e.Uid + ".json"), await http.GetStringAsync($"/api/army-books/{e.Uid}?gameSystem={armyForge.Id}"));
        // The common rules describe names no book does (Grimdark Future 3.6: Brace and Parry).
        await File.WriteAllTextAsync(Path.Combine(dir, "common-rules.json"), await http.GetStringAsync($"/api/rules/common/{armyForge.Id}"));
        Console.WriteLine(rulesOnly ? $"fetched the common rules into {dir}" : $"fetched {index.Count} books and the common rules into {dir}");
        return 0;
    }
    case "generate":
    {
        var content = Path.Combine(repo.FullName, "server", "rules", "opr", "Content", GfEdition.Of(ruleSet.Id).ContentFolder);
        var core = PropertiesJson.Parse(File.ReadAllText(Path.Combine(content, "core.properties.json")));
        var hand = PropertiesJson.Parse(File.ReadAllText(Path.Combine(content, "army-rules.part.json")));
        Generated g;
        try { g = Generation.Run(dir, core, hand, ruleSet.Id); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            Console.Error.WriteLine($"dump file missing under {dir}: {ex.Message}");
            return 2;
        }
        var (built, rules, report, reserveUnits, problems, notes) = g;
        if (problems.Count > 0) { foreach (var p in problems) Console.Error.WriteLine(p); return 1; }
        BookWriter.Write(built, Arg("--out", Path.Combine(content, "army-books")));
        var rulesPath = Arg("--rules", Path.Combine(content, "army-book-rules.part.json"));
        File.WriteAllText(rulesPath, RuleWriter.Serialize(rules!));
        var unitsPath = Arg("--units", Path.Combine(repo.FullName, "server", "management", "Content", "Armies", ReserveUnits.FileName(ruleSet.Id)));
        File.WriteAllText(unitsPath, reserveUnits);
        Console.WriteLine($"wrote {unitsPath}");
        Console.WriteLine($"wrote {built.Count} books, {built.SelectMany(b => b.Spells).Select(s => s.Name).Distinct().Count()} spells");
        Console.WriteLine($"wrote {rulesPath}: {report!.Generated} generated, {rules!.Entries.Count - report.Generated} text-only");
        foreach (var (group, count) in report.Groups) Console.WriteLine($"  {group}: {count}");
        if (report.NoDescription.Count > 0) Console.WriteLine($"  no description: {string.Join(", ", report.NoDescription)}");
        foreach (var n in notes) Console.WriteLine($"  {n}");
        return 0;
    }
    default:
        Console.Error.WriteLine("usage: army-books fetch [--rule-set ID] [--to DIR] [--rules-only] | generate [--rule-set ID] [--from DIR] [--out DIR] [--rules FILE] [--units FILE]");
        return 2;
}
