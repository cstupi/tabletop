using System.Text.Json.Nodes;
using Tabletop.Content;
using Tabletop.Management.Content.Armies;

namespace Tabletop.Management.Tests;

/// <summary>A Command Group upgrade (Sergeant, Musician, Banner) is a rule gain Army Forge's export carries in `selectedUpgrades` alone,
/// never in the entry's `rules` or `loadout` (the real export `army-forge-c2-6YsWRH3py.json`: Blood Warriors and Beast Riders). Each
/// selection is one model's: the rule lands on one slot, a different slot per selection.</summary>
public class ArmyForgeCommandGroupTests
{
    static readonly Dictionary<string, PropertyLevel> Catalog = new();
    static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
    static readonly string[] CommandGroup = ["Sergeant", "Musician", "Banner"];

    static List<string> Holders(Unit u, string rule) =>
        u.Models.Where(m => m.Properties.Any(p => p.Name == rule)).Select(m => m.Name).ToList();

    [Fact]
    public void The_real_exports_banner_and_musician_reach_one_model_each()
    {
        var army = ArmyForgeImport.ToArmy(ArmyForgeClient.Parse(Fixture("army-forge-c2-6YsWRH3py.json")), "x", Catalog, RuleSets.Gf360);
        foreach (var warriors in army.Units.Where(u => u.Name == "Blood Warriors"))
        {
            // Two combined entries; the host bought a Banner and a Musician.
            Assert.Single(Holders(warriors, "Banner"));
            Assert.Single(Holders(warriors, "Musician"));
            Assert.NotEqual(Holders(warriors, "Banner"), Holders(warriors, "Musician"));
            Assert.DoesNotContain(warriors.Properties, p => p.Name is "Banner" or "Musician");
        }
        var riders = army.Units.Single(u => u.Name == "Beast Riders");
        Assert.Single(Holders(riders, "Banner"));
    }

    /// <summary>The AoF 3.6.1 Command Group section and options as the book dump has them (Dwarf book shape; option rows trimmed to the
    /// entry's own cost row).</summary>
    static JsonObject Selection(string instance, string optionUid, string rule, string ruleId, int cost) => (JsonObject)JsonNode.Parse($$$"""
        {"instanceId":"{{{instance}}}",
         "upgrade":{"id":"pSzZn1i","uid":"4hH8jUe","label":"Upgrade up to three models with one each","parentPackageUid":"E1",
                    "type":"ArmyBookUpgradeSection","variant":"upgrade","model":true,"affects":{"type":"up to","value":3},"select":{"type":"exactly","value":1}},
         "option":{"uid":"{{{optionUid}}}","cost":{{{cost}}},"type":"ArmyBookUpgradeOption","costs":[{"cost":{{{cost}}},"unitId":"dwWar"}],
                   "gains":[{"id":"{{{ruleId}}}","name":"{{{rule}}}","type":"ArmyBookRule","label":"{{{rule}}}","count":1}],
                   "label":"{{{rule}}}","parentPackageUid":"E1","parentSectionUid":"4hH8jUe","parentSectionId":"4hH8jUe","id":"{{{optionUid}}}"}}
        """)!;

    [Fact]
    public void An_age_of_fantasy_command_group_puts_sergeant_musician_and_banner_on_three_models()
    {
        var list = JsonNode.Parse(Fixture("army-forge-aof-minimal.json"))!;
        var warriors = list["units"]!.AsArray().Single(u => (string?)u!["name"] == "Dwarf Warriors")!;
        warriors["selectedUpgrades"] = new JsonArray(
            Selection("i1", "GKvIlfY", "Sergeant", "8HWdOwMYcI0p", 5),
            Selection("i2", "87olQse", "Musician", "qrG_DXJez5Dg", 5),
            Selection("i3", "Onk5i73", "Banner", "ywXKQKPOLjTF", 10));
        var af = ArmyForgeClient.Parse(list.ToJsonString());
        var unit = ArmyForgeImport.ToArmy(af, "x", Catalog, ArmyForgeImport.ImportRuleSet(af)).Units.Single(u => u.Name == "Dwarf Warriors");

        foreach (var rule in CommandGroup) Assert.Single(Holders(unit, rule));
        Assert.Equal(3, CommandGroup.SelectMany(r => Holders(unit, r)).Distinct().Count());
        Assert.DoesNotContain(unit.Properties, p => CommandGroup.Contains(p.Name));
        Assert.All(unit.Models, m => Assert.Equal(["Hand Weapon"], m.Weapons.Select(w => w.Name)));
        Assert.Equal(130, unit.Points);
    }

    [Fact]
    public void Without_a_replay_the_command_group_still_takes_three_models()
    {
        var list = JsonNode.Parse(Fixture("army-forge-aof-minimal.json"))!;
        var warriors = list["units"]!.AsArray().Single(u => (string?)u!["name"] == "Dwarf Warriors")!;
        warriors["selectedUpgrades"] = new JsonArray(
            Selection("i1", "GKvIlfY", "Sergeant", "8HWdOwMYcI0p", 5),
            Selection("i2", "87olQse", "Musician", "qrG_DXJez5Dg", 5),
            Selection("i3", "Onk5i73", "Banner", "ywXKQKPOLjTF", 10));
        warriors["weapons"] = new JsonArray();   // the selections no longer give the loadout: the lines are dealt
        var af = ArmyForgeClient.Parse(list.ToJsonString());
        var unit = ArmyForgeImport.ToArmy(af, "x", Catalog, ArmyForgeImport.ImportRuleSet(af)).Units.Single(u => u.Name == "Dwarf Warriors");

        foreach (var rule in CommandGroup) Assert.Single(Holders(unit, rule));
        Assert.Equal(3, CommandGroup.SelectMany(r => Holders(unit, r)).Distinct().Count());
    }

    static string? Up(string relative)
    {
        for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d is not null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, relative))) return Path.Combine(d.FullName, relative);
        return null;
    }

    /// <summary>Spawn and Split from an upgrade are not placed: their reserve unit is not built from `selectedUpgrades`, so the option
    /// imports as it did before rule gains were read (Ratmen Clans 3.5, Great Mecha-Beast, "Replace Heavy Claw").</summary>
    [SkippableFact]
    public void A_spawn_gain_of_an_upgrade_is_left_out()
    {
        var books = Up(Path.Combine(".superpowers", "armyforge", "grimdark-future", "3.5", "books"));
        Skip.If(books is null, ".superpowers/armyforge/grimdark-future/3.5/books not found above the test directory");
        const string ratmen = "hk70l4d471plza00";
        var book = JsonNode.Parse(File.ReadAllText(Path.Combine(books, ratmen + ".json")))!;
        var beast = book["units"]!.AsArray().Single(u => (string?)u!["name"] == "Great Mecha-Beast")!;
        var section = book["upgradePackages"]!.AsArray().SelectMany(p => p!["sections"]!.AsArray()).Single(s => (string?)s!["uid"] == "dEU1d")!;
        var option = section["options"]!.AsArray().First(o => o!["gains"]!.AsArray().Any(g => (string?)g!["name"] == "Spawn"))!;
        var builder = new ArmyForgeExportBuilder(beast);
        Assert.True(builder.Apply(section, option));
        var af = ArmyForgeClient.Parse(ArmyForgeExportBuilder.List(builder.Entry("a", ratmen)).ToJsonString());
        var army = ArmyForgeImport.ToArmy(af, "x", Catalog, RuleSets.Gf351);

        Assert.Single(army.Units);
        Assert.DoesNotContain(army.Units[0].Properties, p => p.Name == ArmyBookReserves.Spawn);
        Assert.All(army.Units[0].Models, m => Assert.DoesNotContain(m.Properties, p => p.Name == ArmyBookReserves.Spawn));
    }
}
