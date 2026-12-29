using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tabletop.Ai.Armies;
using Tabletop.Content;
using Tabletop.Management.Content.Armies;

namespace Tabletop.Management.Tests;

/// <summary>The AI's army is what an import of its Army Forge list makes, so it plays as a player's own copy of that list would.
/// So are the armies the simulator matches it against (sim/Computer/Armies/). TABLETOP_WRITE_AI_ARMY=1 writes the files from the lists instead of comparing.</summary>
public partial class ComputerArmyTests
{
    static string Root([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));

    [GeneratedRegex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}")] private static partial Regex Id();

    /// <summary>Ids by order of appearance: two imports of one list differ in nothing else.</summary>
    static string Shape(Army army)
    {
        var seen = new Dictionary<string, int>();
        return Id().Replace(ContentJson.Serialize(army), m => { if (!seen.TryGetValue(m.Value, out var n)) seen[m.Value] = n = seen.Count; return $"id{n}"; });
    }

    /// <summary>The rule levels the database holds, read from the documents it is seeded from.</summary>
    static Dictionary<string, PropertyLevel> Catalog(string rules = RuleSets.Gf360Id)
    {
        var levels = new Dictionary<string, PropertyLevel>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root(), $"server/rules/opr/Content/{rules}"), "*.json", SearchOption.AllDirectories))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("entries", out var entries)) continue;
            foreach (var e in entries.EnumerateArray())
                if (e.TryGetProperty("kind", out var k) && k.GetString() is "unit" or "model") levels[e.GetProperty("name").GetString()!] = k.GetString() == "model" ? PropertyLevel.Model : PropertyLevel.Unit;
        }
        return levels;
    }

    [Theory]
    [InlineData("battle-brothers", "Battle Brothers"), InlineData("orc-marauders", "Orc Marauders"), InlineData("dark-elf-raiders", "Dark Elf Raiders")]
    [InlineData("alien-hives", "Alien Hives"), InlineData("robot-legions", "Robot Legions")]
    [InlineData("human-empire", "Human Empire", RuleSets.Aof36Id), InlineData("orcs", "Orcs", RuleSets.Aof36Id), InlineData("chivalrous-kingdoms", "Chivalrous Kingdoms", RuleSets.Aof36Id)]
    [InlineData("shadow-stalkers", "Shadow Stalkers", RuleSets.Aof36Id), InlineData("dwarves", "Dwarves", RuleSets.Aof36Id)]
    [InlineData("battle-brothers", "Battle Brothers", RuleSets.Gf360Id, 2000), InlineData("orc-marauders", "Orc Marauders", RuleSets.Gf360Id, 2000)]
    [InlineData("dark-elf-raiders", "Dark Elf Raiders", RuleSets.Gf360Id, 2000), InlineData("alien-hives", "Alien Hives", RuleSets.Gf360Id, 2000)]
    [InlineData("robot-legions", "Robot Legions", RuleSets.Gf360Id, 2000)]
    [InlineData("human-empire", "Human Empire", RuleSets.Aof36Id, 1500), InlineData("orcs", "Orcs", RuleSets.Aof36Id, 1500)]
    [InlineData("chivalrous-kingdoms", "Chivalrous Kingdoms", RuleSets.Aof36Id, 1500), InlineData("shadow-stalkers", "Shadow Stalkers", RuleSets.Aof36Id, 1500)]
    [InlineData("dwarves", "Dwarves", RuleSets.Aof36Id, 1500)]
    public void A_shipped_army_is_the_import_of_its_list(string file, string name, string rules = RuleSets.Gf360Id, int? size = null)
    {
        if (size is not null) file = $"{file}-{size}";
        var catalog = Catalog(rules);
        Assert.Equal(PropertyLevel.Model, catalog["Tough"]);
        var list = ArmyForgeClient.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"ai-{file}.json")));
        var imported = ArmyForgeImport.ToArmy(list, "ai", catalog, RuleSets.Of(rules));
        if (Environment.GetEnvironmentVariable("TABLETOP_WRITE_AI_ARMY") == "1")
        {
            File.WriteAllText(Path.Combine(Root(), $"ai/Armies/{file}.json"), JsonSerializer.Serialize(imported, new JsonSerializerOptions(ContentJson.Options) { WriteIndented = true }) + "\n");
            return;
        }
        Assert.Equal(Shape(imported), Shape(ComputerArmies.For(rules, name, size)));
    }

    [Theory]
    [InlineData("prsajf5ot936qznk")]
    [InlineData("z65fgu0l29i4lnlu")]
    [InlineData("78qp9l5alslt6yj8")]
    [InlineData("1wj1ysgxpuuz9bc7")]
    [InlineData("lists/goblin-reclaimers")]
    [InlineData("lists/hdf-artillery-blob")]
    [InlineData("lists/ratmen-clans")]
    [InlineData("lists/war-disciples")]
    [InlineData("lists/vinci-wagons", RuleSets.Aof36Id)]
    [InlineData("lists/wood-elf-host", RuleSets.Aof36Id)]
    public void The_simulators_armies_are_the_imports_of_its_lists(string name, string rules = RuleSets.Gf360Id)
    {
        var list = ArmyForgeClient.Parse(File.ReadAllText(Path.Combine(Root(), "sim/Lifecycle/Armies", rules == RuleSets.Aof36Id ? "aof-3.6" : "3.6", $"{name}.json")));
        var imported = Shape(ArmyForgeImport.ToArmy(list, "sim", Catalog(rules), RuleSets.Of(rules)));
        var file = Path.Combine(Root(), "sim/Computer/Armies", $"{Path.GetFileName(name)}.json");
        if (Environment.GetEnvironmentVariable("TABLETOP_WRITE_AI_ARMY") == "1") File.WriteAllText(file, imported + "\n");
        else Assert.Equal(imported, File.ReadAllText(file).TrimEnd());
    }
}
