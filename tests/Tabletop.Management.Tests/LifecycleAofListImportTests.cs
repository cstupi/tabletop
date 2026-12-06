using Tabletop.Content;
using Tabletop.Management.Content.Armies;

namespace Tabletop.Management.Tests;

/// <summary>The simulator's whole Age of Fantasy lists (sim/Lifecycle/Armies/aof-3.6/lists/), export bodies composed from the AoF 3.6.1 Army
/// Forge dump, go through the import a player's list takes and give the units, joins, combined units, upgrades and points the lists name.</summary>
public class LifecycleAofListImportTests
{
    static readonly IReadOnlyDictionary<string, PropertyLevel> Catalog = new Dictionary<string, PropertyLevel>();

    static string ListPath(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var path = Path.Combine(d.FullName, "sim", "Lifecycle", "Armies", "aof-3.6", "lists", $"{name}.json");
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException($"sim/Lifecycle/Armies/aof-3.6/lists/{name}.json not found above {AppContext.BaseDirectory}");
    }

    static Army Import(string name, out AfList list)
    {
        list = ArmyForgeClient.Parse(File.ReadAllText(ListPath(name)));
        Assert.Equal(RuleSets.Aof36, ArmyForgeImport.ImportRuleSet(list));
        return ArmyForgeImport.ToArmy(list, "lifecycle", Catalog, RuleSets.Aof36);
    }

    static IEnumerable<string> Names(IEnumerable<PropertyInstance> props) => props.Select(p => p.Parameter is { } n ? $"{p.Name}({n})" : p.Name);
    static bool Holds(Unit u, string property) => Names(u.Properties).Contains(property) || u.Models.Any(m => Names(m.Properties).Contains(property));

    [Fact]
    public void Vinci_wagons_imports_its_units_with_the_leader_on_the_militia_and_the_caster_and_the_wagon()
    {
        var army = Import("vinci-wagons", out _);
        Assert.Equal(("Vinci Wagons", "age-of-fantasy", "3.6"), (army.Name, army.GameSystem, army.Edition));
        Assert.Equal(["Militia", "Vinci Scholar", "Support Wagon", "City Guard (Crossbow, Bot-Bow Drone)", "City Guard (Flamebolt Crossbow)", "Automa Guard", "Automa-Horse Riders", "Harlequins", "Automa Drones"],
            army.Units.Select(u => u.Name));
        var militia = army.Units[0];
        Assert.Equal(11, militia.Models.Count);
        Assert.Contains(militia.Models, m => Names(m.Properties).Contains("Hero") && m.Weapons.Any(w => w.Name == "Dual Armblades"));
        Assert.Equal(10, militia.Models.Count(m => m.Weapons.Any(w => w.Name == "Spear")));
        Assert.True(Holds(army.Units[1], "Caster(2)"));
        Assert.True(Holds(army.Units[2], "Transport(11)"));
        Assert.All(army.Units, u => Assert.True(Holds(u, "Vinci Tech"), u.Name));
        Assert.Equal(955, army.Units.Sum(u => u.Points));
    }

    [Fact]
    public void Wood_elf_host_imports_its_units_with_the_leader_joined_the_guardians_combined_the_caster_and_the_scouts()
    {
        var army = Import("wood-elf-host", out _);
        Assert.Equal(("Wood Elf Host", "age-of-fantasy", "3.6"), (army.Name, army.GameSystem, army.Edition));
        Assert.Equal(["Glade Defenders", "Glade Guardians", "Eternal Elder", "Glade Scouts", "Treemen", "Eternal Revenants", "Deer Riders"],
            army.Units.Select(u => u.Name));
        Assert.Equal(11, army.Units[0].Models.Count);
        Assert.Contains(army.Units[0].Models, m => Names(m.Properties).Contains("Hero"));
        Assert.Equal(10, army.Units[1].Models.Count);
        Assert.True(Holds(army.Units[2], "Caster(2)"));
        Assert.True(Holds(army.Units[3], "Scout"));
        Assert.All(army.Units, u => Assert.True(Holds(u, "Wild Veil"), u.Name));
        Assert.Equal(995, army.Units.Sum(u => u.Points));
    }

    [Theory]
    [InlineData("vinci-wagons", "Militia")]
    [InlineData("wood-elf-host", "Glade Defenders")]
    public void The_command_group_puts_sergeant_musician_and_banner_on_three_models_of_its_unit(string name, string unit)
    {
        var army = Import(name, out var list);
        var entry = list.Units.Single(u => u.Name == unit);
        var taken = entry.SelectedUpgrades!.Value.EnumerateArray().Select(s => s.GetProperty("option").GetProperty("label").GetString()).ToList();
        Assert.Subset(taken.ToHashSet(), new HashSet<string?> { "Sergeant", "Musician", "Banner" });
        var group = army.Units.Single(u => u.Name == unit);
        var holders = new[] { "Sergeant", "Musician", "Banner" }.Select(rule => Assert.Single(group.Models, m => m.Properties.Any(p => p.Name == rule)).Id).ToList();
        Assert.Equal(3, holders.Distinct().Count());
        Assert.DoesNotContain(group.Properties, p => p.Name is "Sergeant" or "Musician" or "Banner");
    }
}
