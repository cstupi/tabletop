using Tabletop.Content;
using Tabletop.Sim.Lifecycle;

namespace Tabletop.Sim.Tests.Lifecycle;

public class LifecycleArmyTests
{
    static List<string> Names(System.Text.Json.Nodes.JsonObject list) => list["units"]!.AsArray().Select(u => (string)u!["name"]!).ToList();
    static List<string> Rules(System.Text.Json.Nodes.JsonObject list, string unit) =>
        list["units"]!.AsArray().Single(u => (string)u!["name"]! == unit)!["rules"]!.AsArray().Select(r => (string)r!["name"]!).ToList();

    [Theory]
    [InlineData(RuleSets.Gf360Id, "Blood Beast Riders")]
    [InlineData(RuleSets.Gf351Id, "Beast Riders")]
    public void Book_0_keeps_the_first_unjoined_unit_of_each_name(string ruleSet, string riders)
    {
        var list = LifecycleArmy.List(ruleSet: ruleSet);
        Assert.Equal(["Blood Warriors", "Blood Hounds", riders], Names(list));
        Assert.Equal(riders, LifecycleArmy.AmbushUnit(ruleSet));
        Assert.All(list["units"]!.AsArray(), u => Assert.Null(u!["joinToUnit"]));
        Assert.Equal("gf", (string)list["gameSystem"]!);
        Assert.DoesNotContain("Ambush", Rules(list, riders));
    }

    [Theory]
    [InlineData(RuleSets.Gf360Id)]
    [InlineData(RuleSets.Gf351Id)]
    public void The_ambush_list_gives_the_riders_ambush_and_nothing_else_changes(string ruleSet)
    {
        var plain = LifecycleArmy.List(ruleSet: ruleSet);
        var ambush = LifecycleArmy.List(ambush: true, ruleSet: ruleSet);
        var riders = LifecycleArmy.AmbushUnit(ruleSet);
        Assert.Equal([.. Rules(plain, riders), "Ambush"], Rules(ambush, riders));
        Assert.Equal(Rules(plain, "Blood Hounds"), Rules(ambush, "Blood Hounds"));
        Assert.Equal(Names(plain), Names(ambush));
        Assert.Throws<ArgumentException>(() => LifecycleArmy.List(1, ambush: true, ruleSet: ruleSet));
    }

    [Theory]
    [InlineData(RuleSets.Gf360Id)]
    [InlineData(RuleSets.Gf351Id)]
    public void Four_books_each_give_a_list_of_three_unjoined_units_of_that_book(string ruleSet)
    {
        Assert.Equal(4, LifecycleArmy.Books(ruleSet).Count);
        Assert.Equal(4, LifecycleArmy.Books(ruleSet).Distinct().Count());
        for (var book = 0; book < LifecycleArmy.Books(ruleSet).Count; book++)
        {
            var list = LifecycleArmy.List(book, ruleSet: ruleSet);
            Assert.Equal(3, list["units"]!.AsArray().Count);
            Assert.Equal("gf", (string)list["gameSystem"]!);
            Assert.All(list["units"]!.AsArray(), u =>
            {
                Assert.Null(u!["joinToUnit"]);
                if (ruleSet == RuleSets.Gf360.Id || book > 0) Assert.Equal(LifecycleArmy.Books(ruleSet)[book], (string)u["armyId"]!);
            });
        }
    }

    [Fact]
    public void The_lists_are_3_6_by_default_and_differ_from_the_3_5_cut_of_each_book()
    {
        for (var book = 0; book < LifecycleArmy.Books(RuleSets.Gf360.Id).Count; book++)
        {
            Assert.Equal(LifecycleArmy.List(book, ruleSet: RuleSets.Gf360.Id).ToJsonString(), LifecycleArmy.List(book).ToJsonString());
            Assert.NotEqual(LifecycleArmy.List(book, ruleSet: RuleSets.Gf351.Id).ToJsonString(), LifecycleArmy.List(book).ToJsonString());
        }
    }

    [Fact]
    public void The_age_of_fantasy_lists_are_dwarves_and_orcs_of_about_750_points_of_unjoined_units_and_no_ambush()
    {
        Assert.Equal(["RJDq2ZD7wjlAcUVB", "AQSDPFVL1DiNNnSU"], LifecycleArmy.Books(RuleSets.Aof36.Id));
        Assert.Equal(["Dwarves", "Orcs"], LifecycleArmy.Books(RuleSets.Aof36.Id).Select((_, book) => (string)LifecycleArmy.List(book, ruleSet: RuleSets.Aof36.Id)["name"]!));
        for (var book = 0; book < 2; book++)
        {
            var list = LifecycleArmy.List(book, ruleSet: RuleSets.Aof36.Id);
            Assert.Equal("aof", (string)list["gameSystem"]!);
            Assert.InRange(LifecycleArmy.UnitsOf(list), 7, 8);
            Assert.All(list["units"]!.AsArray(), u =>
            {
                Assert.Null(u!["joinToUnit"]);
                Assert.Equal(LifecycleArmy.Books(RuleSets.Aof36.Id)[book], (string)u["armyId"]!);
            });
        }
        Assert.Throws<ArgumentException>(() => LifecycleArmy.List(ambush: true, ruleSet: RuleSets.Aof36.Id));
        Assert.Throws<ArgumentException>(() => LifecycleArmy.For(new Seat(0, 1, List: "ratmen-clans"), false, RuleSets.Aof36.Id));
    }

    [Theory]
    [InlineData(RuleSets.Gf360Id, "goblin-reclaimers", "Goblin Reclaimers", 8, 5)]
    [InlineData(RuleSets.Gf360Id, "war-disciples", "War Disciples", 6, 5)]
    [InlineData(RuleSets.Gf360Id, "hdf-artillery-blob", "HDF Artillery Blob", 7, 5)]
    [InlineData(RuleSets.Gf360Id, "ratmen-clans", "Ratmen Clans", 6, 4)]
    [InlineData(RuleSets.Aof36Id, "vinci-wagons", "Vinci Wagons", 10, 9)]
    [InlineData(RuleSets.Aof36Id, "wood-elf-host", "Wood Elf Host", 9, 7)]
    public void A_whole_list_is_the_army_forge_export_with_joined_entries_counted_once(string ruleSet, string list, string name, int entries, int units)
    {
        var body = LifecycleArmy.List(ruleSet, list);
        Assert.Equal(name, (string)body["name"]!);
        Assert.Equal(RuleSets.Of(ruleSet).GameSystem == RuleSets.AgeOfFantasy.Id ? "aof" : "gf", (string)body["gameSystem"]!);
        Assert.Equal(1000, (int)body["pointsLimit"]!);
        Assert.InRange((int)body["listPoints"]!, 950, 1000);
        Assert.Equal(entries, body["units"]!.AsArray().Count);
        Assert.Equal(units, LifecycleArmy.UnitsOf(body));
        Assert.Equal(body.ToJsonString(), LifecycleArmy.For(new Seat(0, 1, List: list), false, ruleSet).ToJsonString());
    }

    [Fact]
    public void Each_rule_set_holds_its_own_whole_lists()
    {
        Assert.Equal(["vinci-wagons", "wood-elf-host"], LifecycleArmy.Lists(RuleSets.Aof36.Id));
        Assert.Equal(["goblin-reclaimers", "war-disciples", "hdf-artillery-blob", "ratmen-clans"], LifecycleArmy.Lists(RuleSets.Gf360.Id));
        Assert.Empty(LifecycleArmy.Lists(RuleSets.Gf351.Id));
        var unknown = Assert.Throws<ArgumentException>(() => LifecycleArmy.List(RuleSets.Aof36.Id, "ratmen-clans"));
        Assert.Contains("vinci-wagons, wood-elf-host", unknown.Message);
        Assert.Throws<ArgumentException>(() => LifecycleArmy.For(new Seat(0, 1, List: "vinci-wagons"), false, RuleSets.Gf360.Id));
    }

    [Fact]
    public void A_seat_without_a_list_takes_its_books_cut_and_a_whole_list_takes_no_ambush_and_no_other_edition()
    {
        Assert.Equal(LifecycleArmy.List(2).ToJsonString(), LifecycleArmy.For(new Seat(0, 1, 2), false, RuleSets.Gf360.Id).ToJsonString());
        Assert.Equal(3, LifecycleArmy.UnitsOf(LifecycleArmy.List(2)));
        Assert.Throws<ArgumentException>(() => LifecycleArmy.For(new Seat(0, 1, List: "ratmen-clans"), true, RuleSets.Gf360.Id));
        Assert.Throws<ArgumentException>(() => LifecycleArmy.For(new Seat(0, 1, List: "ratmen-clans"), false, RuleSets.Gf351.Id));
        Assert.Throws<ArgumentException>(() => LifecycleArmy.List(RuleSets.Gf360.Id, "nope"));
    }

    [Fact]
    public void Every_list_plays_once_in_a_two_player_whole_game_of_its_rule_set_and_the_self_play_one_seats_ratmen_and_hdf_on_one_account()
    {
        var whole = LifecycleShapes.All.Where(s => s.Whole).ToList();
        Assert.Equal(["goblins-vs-disciples", "hdf-vs-ratmen", "self-play-ratmen-hdf", "whole-lists-aof"], whole.Select(s => s.Name));
        foreach (var ruleSet in new[] { RuleSets.Gf360.Id, RuleSets.Aof36.Id })
            Assert.Equal(LifecycleArmy.Lists(ruleSet).Order(),
                whole.Where(s => s.Rules == ruleSet && s.Accounts.Count == 2).SelectMany(s => s.Seats).Select(s => s.List!).Order());
        Assert.Equal([RuleSets.Gf360.Id, RuleSets.Gf360.Id, RuleSets.Gf360.Id, RuleSets.Aof36.Id], whole.Select(s => s.Rules));
        var aof = whole.Single(s => s.Name == "whole-lists-aof");
        Assert.Equal([new Seat(0, 1, List: "vinci-wagons"), new Seat(1, 2, List: "wood-elf-host")], aof.Seats);
        Assert.InRange(aof.Name.Length, 1, 21);
        var self = whole.Single(s => s.Accounts.Count == 1);
        Assert.Equal(["ratmen-clans", "hdf-artillery-blob"], self.Seats.Select(s => s.List));
        Assert.DoesNotContain(LifecycleShapes.All.Where(s => !s.Whole), s => s.Seats.Any(x => x.List is not null));
    }
}
