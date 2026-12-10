using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Management.Content.Armies;

namespace Tabletop.Management.Tests;

/// <summary>Army-book shapes for the move tests, as Army Forge's book dump has them (Dark Elves, AoF 3.6.1: Witches).</summary>
internal static class UpgradeFixtures
{
    public static string W(string name, int count, int range = 0, string rules = "") =>
        $$"""{"name":"{{name}}","type":"ArmyBookWeapon","count":{{count}},"range":{{range}},"attacks":1,"specialRules":[{{rules}}]}""";
    public static string Rule(string name, int? rating = null) =>
        rating is { } r ? $$"""{"name":"{{name}}","type":"ArmyBookRule","rating":{{r}},"count":1}""" : $$"""{"name":"{{name}}","type":"ArmyBookRule","count":1}""";
    public static string Item(string name, string content, string? round = null) =>
        $$"""{"name":"{{name}}","type":"ArmyBookItem","count":1,{{(round is null ? "" : $"\"bases\":{{\"round\":\"{round}\"}},")}}"content":[{{content}}]}""";

    public static JsonNode Book(string name, int size, string weapons, string rules = "", string round = "25") => JsonNode.Parse(
        $$"""{"name":"{{name}}","size":{{size}},"quality":4,"defense":5,"bases":{"round":"{{round}}"},"rules":[{{rules}}],"weapons":[{{weapons}}],"items":[]}""")!;
    public static JsonNode Witches() => Book("Witches", 5, W("Dual Toxin Daggers", 5, rules: """{"name":"Bane","type":"ArmyBookRule"}"""));

    public static JsonNode Section(string uid, string label, string variant, string affects, string[] targets, params (string Label, string Gains)[] options) => JsonNode.Parse($$"""
        {"uid":"{{uid}}","label":"{{label}}","variant":"{{variant}}","affects":{{affects}},"select":{"type":"exactly","value":1},
         "targets":[{{string.Join(",", targets.Select(t => $"\"{t}\""))}}],
         "options":[{{string.Join(",", options.Select(o => $$"""{"label":"{{o.Label}}","gains":[{{o.Gains}}]}"""))}}]}
        """)!;

    public static JsonNode Catchpole() => Section("cp", "Replace one Dual Toxin Daggers", "replace", """{"type":"exactly","value":1}""", ["Dual Toxin Daggers"],
        ("Spiked Catchpole", W("Spiked Catchpole", 1)));
    public static JsonNode Whip() => Section("wp", "Replace one Dual Toxin Daggers", "replace", """{"type":"exactly","value":1}""", ["Dual Toxin Daggers"],
        ("Barbed Whip", W("Barbed Whip", 1)));
    public static JsonNode CommandGroup() => Section("cg", "Upgrade up to three models with one each", "upgrade", """{"type":"up to","value":3}""", [],
        ("Sergeant", Rule("Sergeant")), ("Musician", Rule("Musician")), ("Banner", Rule("Banner")));

    /// <summary>Takes each named option of the section, in order.</summary>
    public static ArmyForgeExportBuilder Take(this ArmyForgeExportBuilder b, JsonNode section, params string[] options)
    {
        foreach (var label in options)
            Assert.True(b.Apply(section, section["options"]!.AsArray().First(o => (string?)o!["label"] == label)!), label);
        return b;
    }

    public static string List(params JsonObject[] entries)
    {
        var list = ArmyForgeExportBuilder.List(entries);
        list["gameSystem"] = "aof";
        return list.ToJsonString();
    }

    public static StoredArmy Import(params JsonObject[] entries) =>
        ArmyForgeImport.ToStored(ArmyForgeClient.Parse(List(entries)), "x", new Dictionary<string, PropertyLevel>(), RuleSets.Of(RuleSets.ByListCode("aof")!.ImportsAs));

    public static StoredArmy WitchesWithCatchpoleAndSergeant() =>
        Import(new ArmyForgeExportBuilder(Witches()).Take(Catchpole(), "Spiked Catchpole").Take(CommandGroup(), "Sergeant").Entry("w", null));

    public static ModelSlot Slot(this StoredArmy a, int ordinal) => a.Army.Units[0].Models.Single(m => m.Ordinal == ordinal);
    public static SlotUpgrade Upgrade(this StoredArmy a, string label) => a.Recipes.Values.SelectMany(r => r.Upgrades).Single(u => u.Label == label);
    public static ModelSlot Holder(this StoredArmy a, string label) =>
        a.Army.Units.SelectMany(u => u.Models).Single(m => a.Recipes.TryGetValue(m.Id, out var r) && r.Upgrades.Any(u => u.Label == label));
    public static IReadOnlyList<string> Weapons(this ModelSlot m) => [.. m.Weapons.Select(w => w.Name)];
    public static IReadOnlyList<string> Rules(this ModelSlot m) => [.. m.Properties.Select(p => p.Parameter is { } n ? $"{p.Name}({n})" : p.Name)];

    /// <summary>What a slot plays as, ids aside: name, base, height, rules and weapons with their stats and rules.</summary>
    public static string Played(Army a) => string.Join("\n", a.Units.SelectMany(u => u.Models).Select(m =>
        $"{m.Name} | {m.Base} {m.Height} {m.Vehicle} | {string.Join(",", m.Rules())} | " +
        string.Join("; ", m.Weapons.Select(w => $"{w.Name} {string.Join(",", w.Stats.Select(s => $"{s.Key}={s.Value}"))} {string.Join(",", w.Properties.Select(p => $"{p.Name}{p.Parameter}"))}"))));
}

/// <summary>Moving an upgrade to another model (spec 2026-12-10-move-upgrade-design.md, issue #103): the import's recipes, who may take an
/// upgrade, and the slots rebuilt after a move.</summary>
public class ArmyUpgradeMoveTests
{
    static StoredArmy Moved(StoredArmy a, SlotUpgrade up, ModelSlot to)
    {
        var r = ArmyUpgrades.Move(a, up.Id, to.Id);
        Assert.True(r.Moved is not null, r.Refused ?? "not found");
        return r.Moved!;
    }

    static string Refused(StoredArmy a, SlotUpgrade up, ModelSlot to)
    {
        var r = ArmyUpgrades.Move(a, up.Id, to.Id);
        Assert.Null(r.Moved);
        return r.Refused!;
    }

    [Fact]
    public void The_import_places_the_catchpole_and_the_sergeant_on_two_witches_and_records_both()
    {
        var a = UpgradeFixtures.WitchesWithCatchpoleAndSergeant();
        Assert.Equal(["Spiked Catchpole"], a.Holder("Spiked Catchpole").Weapons());
        Assert.Contains("Sergeant", a.Holder("Sergeant").Rules());
        Assert.NotEqual(a.Holder("Spiked Catchpole").Id, a.Holder("Sergeant").Id);
        Assert.Equal([new UpgradeTake("Dual Toxin Daggers", 1)], a.Upgrade("Spiked Catchpole").Takes);
        Assert.True(a.Upgrade("Sergeant").Movable);
        Assert.Equal(["Spiked Catchpole"], a.Upgrade("Spiked Catchpole").Gave);
        Assert.Equal(["Sergeant"], a.Upgrade("Sergeant").Gave);
    }

    [Fact]
    public void The_sergeant_moves_onto_the_catchpole_witch()
    {
        var a = UpgradeFixtures.WitchesWithCatchpoleAndSergeant();
        var view = ArmyUpgrades.Views(a.Army, a.Recipes).Single(v => v.Label == "Sergeant");
        var catchpole = a.Holder("Spiked Catchpole");
        Assert.Contains(view.MoveTo, t => t.SlotId == catchpole.Id && t.Refused is null);
        Assert.Equal(4, view.MoveTo.Count);

        var moved = Moved(a, a.Upgrade("Sergeant"), catchpole);
        var now = moved.Army.Units[0].Models.Single(m => m.Id == catchpole.Id);
        Assert.Equal(["Spiked Catchpole"], now.Weapons());
        Assert.Contains("Sergeant", now.Rules());
        Assert.Single(moved.Army.Units[0].Models, m => m.Rules().Contains("Sergeant"));
        Assert.Equal(catchpole.Id, moved.Holder("Sergeant").Id);
    }

    [Fact]
    public void A_replace_moves_with_its_line_and_the_new_holder_gives_hers_back()
    {
        var a = UpgradeFixtures.WitchesWithCatchpoleAndSergeant();
        var old = a.Holder("Spiked Catchpole");
        var first = a.Slot(1);
        var moved = Moved(a, a.Upgrade("Spiked Catchpole"), first);
        Assert.Equal(["Spiked Catchpole"], moved.Slot(1).Weapons());
        Assert.Equal(["Dual Toxin Daggers"], moved.Slot(old.Ordinal).Weapons());
        Assert.Equal(4, moved.Army.Units[0].Models.Count(m => m.Weapons().SequenceEqual(["Dual Toxin Daggers"])));
        Assert.Equal(["Bane"], moved.Slot(old.Ordinal).Weapons.Single().Properties.Select(p => p.Name));
    }

    [Fact]
    public void Moving_there_and_back_gives_the_imported_army()
    {
        var a = UpgradeFixtures.WitchesWithCatchpoleAndSergeant();
        var sergeant = a.Holder("Sergeant");
        var there = Moved(a, a.Upgrade("Sergeant"), a.Slot(1));
        var back = Moved(there, there.Upgrade("Sergeant"), there.Slot(sergeant.Ordinal));
        Assert.Equal(UpgradeFixtures.Played(a.Army), UpgradeFixtures.Played(back.Army));
        var poled = Moved(back, back.Upgrade("Spiked Catchpole"), back.Slot(2));
        var unpoled = Moved(poled, poled.Upgrade("Spiked Catchpole"), poled.Slot(a.Holder("Spiked Catchpole").Ordinal));
        Assert.Equal(UpgradeFixtures.Played(a.Army), UpgradeFixtures.Played(unpoled.Army));
        Assert.Equal(a.Army.Units[0].Models.Select(m => m.Weapons.Select(w => w.Id).ToList()), unpoled.Army.Units[0].Models.Select(m => m.Weapons.Select(w => w.Id).ToList()));
    }

    [Fact]
    public void A_witch_holding_one_command_upgrade_takes_no_other()
    {
        var a = UpgradeFixtures.Import(new ArmyForgeExportBuilder(UpgradeFixtures.Witches()).Take(UpgradeFixtures.CommandGroup(), "Sergeant", "Musician").Entry("w", null));
        var musician = a.Holder("Musician");
        Assert.Equal($"{musician.Name} already has Musician from the same upgrade.", Refused(a, a.Upgrade("Sergeant"), musician));
        var view = ArmyUpgrades.Views(a.Army, a.Recipes).Single(v => v.Label == "Sergeant");
        Assert.Equal($"{musician.Name} already has Musician from the same upgrade.", view.MoveTo.Single(t => t.SlotId == musician.Id).Refused);
    }

    [Fact]
    public void A_replace_goes_only_to_a_witch_holding_the_line_it_took()
    {
        var a = UpgradeFixtures.Import(new ArmyForgeExportBuilder(UpgradeFixtures.Witches()).Take(UpgradeFixtures.Catchpole(), "Spiked Catchpole").Take(UpgradeFixtures.Whip(), "Barbed Whip").Entry("w", null));
        var whip = a.Holder("Barbed Whip");
        Assert.Equal($"{whip.Name} has no Dual Toxin Daggers to give up.", Refused(a, a.Upgrade("Spiked Catchpole"), whip));
    }

    [Fact]
    public void An_upgrade_every_model_took_does_not_move()
    {
        var all = UpgradeFixtures.Section("lf", "Upgrade all models with one upgrade", "upgrade", """{"type":"all"}""", [], ("Looting Frenzy", UpgradeFixtures.Rule("Looting Frenzy")));
        var a = UpgradeFixtures.Import(new ArmyForgeExportBuilder(UpgradeFixtures.Witches()).Take(all, "Looting Frenzy").Take(UpgradeFixtures.CommandGroup(), "Sergeant").Entry("w", null));
        Assert.Contains(a.Army.Units[0].Properties, p => p.Name == "Looting Frenzy");
        Assert.All(ArmyUpgrades.Views(a.Army, a.Recipes).Where(v => v.Label == "Looting Frenzy"), v => Assert.Empty(v.MoveTo));
        Assert.Equal("Looting Frenzy can't move to another model.", Refused(a, a.Recipes[a.Slot(5).Id].Upgrades.First(u => u.Label == "Looting Frenzy"), a.Slot(1)));
    }

    [Fact]
    public void An_upgrade_a_later_selection_stands_on_does_not_move()
    {
        var scope = UpgradeFixtures.Section("sc", "Upgrade one Spiked Catchpole", "attachment", """{"type":"exactly","value":1}""", ["Spiked Catchpole"],
            ("Hook", UpgradeFixtures.W("Hook", 1)));
        var a = UpgradeFixtures.Import(new ArmyForgeExportBuilder(UpgradeFixtures.Witches()).Take(UpgradeFixtures.Catchpole(), "Spiked Catchpole").Take(scope, "Hook").Entry("w", null));
        Assert.False(a.Upgrade("Spiked Catchpole").Movable);
        Assert.Equal(a.Holder("Spiked Catchpole").Id, a.Holder("Hook").Id);
    }

    [Fact]
    public void A_mount_takes_its_base_and_gives_the_old_rider_the_entrys()
    {
        var mount = UpgradeFixtures.Section("mt", "Upgrade one model with", "upgrade", """{"type":"exactly","value":1}""", [],
            ("Dark Steed", UpgradeFixtures.Item("Dark Steed", UpgradeFixtures.Rule("Tough", 3), round: "60")));
        var a = UpgradeFixtures.Import(new ArmyForgeExportBuilder(UpgradeFixtures.Book("Riders", 3, UpgradeFixtures.W("Spear", 3))).Take(mount, "Dark Steed").Entry("r", null));
        var rider = a.Holder("Dark Steed");
        Assert.Equal(Base.Circle(60 / 25.4), rider.Base);
        Assert.Equal("Riders (Dark Steed) 3", rider.Name);
        var moved = Moved(a, a.Upgrade("Dark Steed"), a.Slot(1));
        Assert.Equal(Base.Circle(60 / 25.4), moved.Slot(1).Base);
        Assert.Equal(["Tough(3)"], moved.Slot(1).Rules());
        Assert.Equal("Riders (Dark Steed) 1", moved.Slot(1).Name);
        Assert.Equal(Base.Circle(25 / 25.4), moved.Slot(rider.Ordinal).Base);
        Assert.Equal(ArmyForgeImport.HeightFromBase(Base.Circle(25 / 25.4)), moved.Slot(rider.Ordinal).Height);
        Assert.Equal("Riders 3", moved.Slot(rider.Ordinal).Name);
        Assert.Empty(moved.Slot(rider.Ordinal).Rules());
    }

    [Fact]
    public void A_base_the_player_set_stays_on_its_slot()
    {
        var mount = UpgradeFixtures.Section("mt", "Upgrade one model with", "upgrade", """{"type":"exactly","value":1}""", [],
            ("Dark Steed", UpgradeFixtures.Item("Dark Steed", UpgradeFixtures.Rule("Tough", 3), round: "60")));
        var a = UpgradeFixtures.Import(new ArmyForgeExportBuilder(UpgradeFixtures.Book("Riders", 3, UpgradeFixtures.W("Spear", 3))).Take(mount, "Dark Steed").Entry("r", null));
        var custom = Base.Circle(40 / 25.4);
        var army = a.Army with { Units = [a.Army.Units[0] with { Models = [.. a.Army.Units[0].Models.Select(m => m.Ordinal == 1 ? m with { Base = custom, Height = 2 } : m)] }] };
        var moved = Moved(a with { Army = army }, a.Upgrade("Dark Steed"), a.Slot(1));
        Assert.Equal(custom, moved.Slot(1).Base);
        Assert.Equal(2, moved.Slot(1).Height);
    }

    [Fact]
    public void A_takedown_strike_moves_with_the_upgrade_that_gave_it()
    {
        var champion = UpgradeFixtures.Section("ch", "Upgrade one model with", "upgrade", """{"type":"exactly","value":1}""", [],
            ("Champion", UpgradeFixtures.Rule(ArmyBookAdditions.TakedownStrike, 1)));
        var a = UpgradeFixtures.Import(new ArmyForgeExportBuilder(UpgradeFixtures.Witches()).Take(champion, "Champion").Entry("w", null));
        var holder = a.Holder("Champion");
        Assert.Contains(ArmyBookAdditions.TakedownStrike, holder.Weapons());
        var moved = Moved(a, a.Upgrade("Champion"), a.Slot(1));
        Assert.Equal(["Dual Toxin Daggers", ArmyBookAdditions.TakedownStrike], moved.Slot(1).Weapons());
        Assert.Equal(["Dual Toxin Daggers"], moved.Slot(holder.Ordinal).Weapons());
    }

    [Fact]
    public void A_reinforcement_copy_takes_the_same_move()
    {
        var a = UpgradeFixtures.Import(new ArmyForgeExportBuilder(UpgradeFixtures.Book("Witches", 5, UpgradeFixtures.W("Dual Toxin Daggers", 5), UpgradeFixtures.Rule(ArmyBookReserves.Reinforcement)))
            .Take(UpgradeFixtures.CommandGroup(), "Sergeant").Entry("w", null));
        var copy = a.Army.Units.Single(u => u.Reserve?.Property == ArmyBookReserves.Reinforcement);
        var sergeant = a.Army.Units[0].Models.Single(m => m.Rules().Contains("Sergeant"));
        Assert.Contains("Sergeant", copy.Models[sergeant.Ordinal - 1].Rules());
        Assert.All(ArmyUpgrades.Views(a.Army, a.Recipes).Where(v => copy.Models.Any(m => m.Id == v.SlotId)), v => Assert.Empty(v.MoveTo));

        var moved = ArmyUpgrades.Move(a, a.Recipes[sergeant.Id].Upgrades.Single().Id, a.Slot(1).Id).Moved!;
        var copyNow = moved.Army.Units.Single(u => u.Id == copy.Id);
        Assert.Contains("Sergeant", copyNow.Models[0].Rules());
        Assert.DoesNotContain("Sergeant", copyNow.Models[sergeant.Ordinal - 1].Rules());
        Assert.NotNull(moved.Army.CopiedBy(copyNow));
    }

    [Fact]
    public void A_combined_partners_model_is_another_entry()
    {
        var host = new ArmyForgeExportBuilder(UpgradeFixtures.Witches()).Take(UpgradeFixtures.CommandGroup(), "Sergeant").Entry("a", null, combined: true);
        var partner = new ArmyForgeExportBuilder(UpgradeFixtures.Witches()).Entry("b", null, combined: true, joinTo: "a");
        var a = UpgradeFixtures.Import(host, partner);
        Assert.Equal(10, a.Army.Units[0].Models.Count);
        var other = a.Army.Units[0].Models.Single(m => m.Ordinal == 10);
        Assert.Equal($"{other.Name} is another Army Forge entry of the unit.", Refused(a, a.Upgrade("Sergeant"), other));
    }

    [Fact]
    public void Lines_dealt_without_selections_record_no_upgrades()
    {
        var a = UpgradeFixtures.Import(new ArmyForgeExportBuilder(UpgradeFixtures.Witches()).Take(UpgradeFixtures.Catchpole(), "Spiked Catchpole").Entry("w", null, withSelections: false));
        Assert.All(a.Recipes.Values, r => Assert.Empty(r.Upgrades));
        Assert.Empty(ArmyUpgrades.Views(a.Army, a.Recipes));
    }

    [Fact]
    public void An_upgrade_or_slot_outside_the_army_is_not_found()
    {
        var a = UpgradeFixtures.WitchesWithCatchpoleAndSergeant();
        Assert.True(ArmyUpgrades.Move(a, Guid.NewGuid(), a.Slot(1).Id).NotFound);
        Assert.True(ArmyUpgrades.Move(a, a.Upgrade("Sergeant").Id, Guid.NewGuid()).NotFound);
        Assert.True(ArmyUpgrades.Move(a, a.Upgrade("Sergeant").Id, a.Holder("Sergeant").Id).NotFound);
    }
}

/// <summary>The move over HTTP: the army's upgrades in each answer, 200, 422 and 404.</summary>
public class ArmyUpgradeMoveEndpointTests : IClassFixture<ManagementFactory>
{
    private readonly ManagementFactory _f;
    public ArmyUpgradeMoveEndpointTests(ManagementFactory f) => _f = f;

    sealed record View(Guid Id, List<Unit> Units, List<UpgradeView> Upgrades);

    async Task<(HttpClient Client, View Army)> Imported(Guid owner)
    {
        var c = await _f.AuthenticatedClient(owner);
        var id = "t" + Guid.NewGuid().ToString("N");
        FakeArmyForge.Lists[id] = UpgradeFixtures.List(new ArmyForgeExportBuilder(UpgradeFixtures.Witches())
            .Take(UpgradeFixtures.Catchpole(), "Spiked Catchpole").Take(UpgradeFixtures.CommandGroup(), "Sergeant", "Musician").Entry("w", null));
        var r = await c.PostAsJsonAsync("/v1/armies/import", new ImportRequest(id), ContentJson.Options);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var imported = (await r.Content.ReadFromJsonAsync<View>(ContentJson.Options))!;
        Assert.Equal(3, imported.Upgrades.Count);
        return (c, imported);
    }

    static Guid HolderOf(View a, string label) => a.Upgrades.Single(u => u.Label == label).SlotId;

    [Fact]
    public async Task A_move_answers_the_army_after_it_and_get_shows_the_same()
    {
        var (c, a) = await Imported(Guid.CreateVersion7());
        var sergeant = a.Upgrades.Single(u => u.Label == "Sergeant");
        var catchpole = HolderOf(a, "Spiked Catchpole");
        var r = await c.PostAsJsonAsync($"/v1/armies/{a.Id}/upgrades/{sergeant.Id}/move", new MoveUpgradeRequest(catchpole), ContentJson.Options);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var moved = (await r.Content.ReadFromJsonAsync<View>(ContentJson.Options))!;
        Assert.Equal(catchpole, HolderOf(moved, "Sergeant"));
        var slot = moved.Units[0].Models.Single(m => m.Id == catchpole);
        Assert.Equal(["Spiked Catchpole"], slot.Weapons.Select(w => w.Name));
        Assert.Contains(slot.Properties, p => p.Name == "Sergeant");
        var got = await c.GetJson<View>($"/v1/armies/{a.Id}");
        Assert.Equal(catchpole, HolderOf(got, "Sergeant"));
        Assert.Equal(UpgradeFixtures.Played(new Army(a.Id, "", "", "", moved.Units)), UpgradeFixtures.Played(new Army(a.Id, "", "", "", got.Units)));
    }

    [Fact]
    public async Task A_refused_move_is_422_with_its_reason_and_changes_nothing()
    {
        var (c, a) = await Imported(Guid.CreateVersion7());
        var sergeant = a.Upgrades.Single(u => u.Label == "Sergeant");
        var musician = HolderOf(a, "Musician");
        var r = await c.PostAsJsonAsync($"/v1/armies/{a.Id}/upgrades/{sergeant.Id}/move", new MoveUpgradeRequest(musician), ContentJson.Options);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        var name = a.Units[0].Models.Single(m => m.Id == musician).Name;
        Assert.Equal($"{name} already has Musician from the same upgrade.", System.Text.Json.JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("detail").GetString());
        Assert.Equal(sergeant.SlotId, HolderOf(await c.GetJson<View>($"/v1/armies/{a.Id}"), "Sergeant"));
    }

    [Fact]
    public async Task Another_owners_army_and_an_unknown_upgrade_are_404()
    {
        var (_, a) = await Imported(Guid.CreateVersion7());
        var stranger = await _f.AuthenticatedClient(Guid.CreateVersion7());
        var sergeant = a.Upgrades.Single(u => u.Label == "Sergeant");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/v1/armies/{a.Id}/upgrades/{sergeant.Id}/move", new MoveUpgradeRequest(a.Units[0].Models[0].Id), ContentJson.Options)).StatusCode);
        var (own, mine) = await Imported(Guid.CreateVersion7());
        Assert.Equal(HttpStatusCode.NotFound, (await own.PostAsJsonAsync($"/v1/armies/{mine.Id}/upgrades/{Guid.NewGuid()}/move", new MoveUpgradeRequest(mine.Units[0].Models[0].Id), ContentJson.Options)).StatusCode);
    }

    [Fact]
    public async Task An_army_stored_without_recipes_shows_no_upgrades()
    {
        var owner = Guid.CreateVersion7();
        var c = await _f.AuthenticatedClient(owner);
        var stored = UpgradeFixtures.WitchesWithCatchpoleAndSergeant();
        var repo = (IArmyRepository)_f.Services.GetService(typeof(IArmyRepository))!;
        await repo.Insert(owner, stored.Army);
        var got = await c.GetJson<View>($"/v1/armies/{stored.Army.Id}");
        Assert.Empty(got.Upgrades);
        Assert.Equal(5, got.Units[0].Models.Count);
    }
}
