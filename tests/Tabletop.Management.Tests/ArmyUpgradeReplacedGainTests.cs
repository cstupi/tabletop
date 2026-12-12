using Tabletop.Content;
using Tabletop.Management.Content.Armies;

namespace Tabletop.Management.Tests;

/// <summary>An upgrade whose gains a later replace took in part (Dark Elves Snake Sisters: every Blood Glaive for a Seeker Bow and Strike,
/// then one Seeker Bow for a Splinter-Barb Bow): the chip names what its model still holds (issue #106), and the later replace may move to
/// a model holding a gained target (issue #107).</summary>
public class ArmyUpgradeReplacedGainTests
{
    static string Gain(string name, int range, string label) =>
        $$"""{"name":"{{name}}","type":"ArmyBookWeapon","count":1,"range":{{range}},"attacks":1,"specialRules":[],"label":"{{label}}"}""";

    static StoredArmy SnakeSisters()
    {
        var book = UpgradeFixtures.Book("Snake Sisters", 3, UpgradeFixtures.W("Blood Glaive", 3), round: "40");
        var bows = UpgradeFixtures.Section("bows", "Replace all Blood Glaives", "replace", """{"type":"all"}""", ["Blood Glaives"],
            ("Seeker Bow (18\\\", A3, Bane), Strike (A1)", Gain("Seeker Bow", 18, "Seeker Bow (18\\\", A3, Bane)") + "," + Gain("Strike", 0, "Strike (A1)")));
        var barb = UpgradeFixtures.Section("barb", "Replace one Seeker Bow", "replace", """{"type":"exactly","value":1}""", ["Seeker Bow"],
            ("Splinter-Barb Bow (18\\\", A2, Blast(3), Shred)", Gain("Splinter-Barb Bow", 18, "Splinter-Barb Bow (18\\\", A2, Blast(3), Shred)")));
        return UpgradeFixtures.Import(new ArmyForgeExportBuilder(book).Take(bows, "Seeker Bow (18\", A3, Bane), Strike (A1)")
            .Take(barb, "Splinter-Barb Bow (18\", A2, Blast(3), Shred)").Entry("s", null));
    }

    static ModelSlot BarbHolder(StoredArmy a) => a.Holder("Splinter-Barb Bow (18\", A2, Blast(3), Shred)");
    static IEnumerable<string> Chips(StoredArmy a, ModelSlot m) => ArmyUpgrades.Views(a.Army, a.Recipes).Where(v => v.SlotId == m.Id).Select(v => v.Label);

    [Fact]
    public void The_chip_of_an_upgrade_a_later_replace_took_from_names_what_its_model_still_holds()
    {
        var a = SnakeSisters();
        var barb = BarbHolder(a);
        Assert.Equal(["Splinter-Barb Bow", "Strike"], barb.Weapons().Order());
        Assert.Equal(["Strike (A1)", "Splinter-Barb Bow (18\", A2, Blast(3), Shred)"], Chips(a, barb));
        var other = a.Army.Units[0].Models.First(m => m.Id != barb.Id);
        Assert.Equal(["Seeker Bow (18\", A3, Bane), Strike (A1)"], Chips(a, other));
    }

    [Fact]
    public void A_replace_of_a_gained_weapon_may_move_to_a_model_holding_one()
    {
        var a = SnakeSisters();
        var up = a.Upgrade("Splinter-Barb Bow (18\", A2, Blast(3), Shred)");
        var from = BarbHolder(a);
        var view = ArmyUpgrades.Views(a.Army, a.Recipes).Single(v => v.Id == up.Id);
        Assert.Equal(2, view.MoveTo.Count);
        Assert.All(view.MoveTo, t => Assert.Null(t.Refused));

        var to = a.Army.Units[0].Models.First(m => m.Id != from.Id);
        var r = ArmyUpgrades.Move(a, up.Id, to.Id);
        Assert.True(r.Moved is not null, r.Refused);
        var moved = r.Moved!;
        Assert.Equal(["Seeker Bow", "Strike"], moved.Slot(from.Ordinal).Weapons().Order());
        Assert.Equal(["Splinter-Barb Bow", "Strike"], moved.Slot(to.Ordinal).Weapons().Order());
        // The Seeker Bow given back is the old holder's own Seeker Bow and Strike again; the new holder's first upgrade keeps its Strike.
        Assert.Equal(["Seeker Bow (18\", A3, Bane), Strike (A1)"], Chips(moved, moved.Slot(from.Ordinal)));
        Assert.Equal(["Strike (A1)", "Splinter-Barb Bow (18\", A2, Blast(3), Shred)"], Chips(moved, moved.Slot(to.Ordinal)));
        Assert.Equal(["Seeker Bow", "Strike"], moved.Recipes[from.Id].Upgrades.Single(u => u.SectionUid == "bows").Gave.Order());
        Assert.Equal(["Strike"], moved.Recipes[to.Id].Upgrades.Single(u => u.SectionUid == "bows").Gave);

        // And back again.
        var back = ArmyUpgrades.Move(moved, up.Id, from.Id);
        Assert.True(back.Moved is not null, back.Refused);
        Assert.Equal(UpgradeFixtures.Played(a.Army), UpgradeFixtures.Played(back.Moved!.Army));
    }

    /// <summary>The Dark Elves list that showed it (share id UZ1MWLrP4bLq).</summary>
    [Fact]
    public void The_real_snake_sisters_list_shows_one_bow_per_model()
    {
        var list = ArmyForgeClient.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "army-forge-UZ1MWLrP4bLq.json")));
        var a = ArmyForgeImport.ToStored(list, "x", new Dictionary<string, PropertyLevel>(), ArmyForgeImport.ImportRuleSet(list));
        var unit = a.Army.Units.Single(u => u.Name == "Snake Sisters");
        var barb = unit.Models.Single(m => m.Weapons().Contains("Splinter-Barb Bow"));
        Assert.Equal(["Splinter-Barb Bow", "Strike"], barb.Weapons().Order());
        var chips = ArmyUpgrades.Views(a.Army, a.Recipes).Where(v => v.SlotId == barb.Id).Select(v => v.Label).ToList();
        Assert.DoesNotContain(chips, c => c.Contains("Seeker Bow"));
        var view = ArmyUpgrades.Views(a.Army, a.Recipes).Single(v => v.SlotId == barb.Id && v.Label.StartsWith("Splinter-Barb Bow"));
        Assert.All(view.MoveTo, t => Assert.Null(t.Refused));
    }
}
