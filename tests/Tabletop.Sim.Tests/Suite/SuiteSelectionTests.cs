using Tabletop.Content;
using Tabletop.Sim.Scenarios;
using Tabletop.Sim.Suite;

namespace Tabletop.Sim.Tests.Suite;

public class SuiteSelectionTests
{
    static readonly IReadOnlyList<TestGame> Games =
    [
        SuiteFixtures.Game(name: "melee-brawl", group: "core"),
        SuiteFixtures.Game(name: "volley", group: "core"),
        SuiteFixtures.Game(name: "furious-counter", group: "special"),
        SuiteFixtures.Game(name: "orc-rules", group: "army:3.5:orc"),
        SuiteFixtures.Game(name: "orc-spells", group: "spells:3.5:orc"),
        SuiteFixtures.Game(name: "elf-spells", group: "spells:3.5:elf"),
    ];

    static IEnumerable<string> Names(params string[] only) => SuiteCatalog.Select(Games, only).Select(g => g.Name);

    [Fact]
    public void Only_selects_by_game_name_and_by_group()
    {
        Assert.Equal(Games.Select(g => g.Name), Names());
        Assert.Equal(["melee-brawl", "volley"], Names("core"));
        Assert.Equal(["furious-counter"], Names("special"));
        Assert.Equal(["orc-rules"], Names("army:3.5:orc"));
        Assert.Equal(["orc-spells"], Names("spells:3.5:orc"));
        Assert.Equal(["volley", "orc-rules", "elf-spells"], Names("elf-spells", "volley", "army:3.5:orc"));   // the games' own order
        Assert.Equal(["volley"], Names("volley", "volley"));
    }

    [Fact]
    public void A_two_edition_game_expands_to_a_bare_and_an_at_3_6_name_and_only_selects_either()
    {
        var games = SuiteCatalog.Expand(
        [
            SuiteFixtures.Game(name: "volley", group: "core") with { Editions = [RuleSets.Gf351.Id, RuleSets.Gf360.Id] },
            SuiteFixtures.Game(name: "brawl", group: "core"),
            SuiteFixtures.Game(name: "orc-rules", group: SuiteCatalog.ArmyGroup(RuleSets.Gf351.Id, "orc")),
            SuiteFixtures.Game(name: "orc-rules", group: SuiteCatalog.ArmyGroup(RuleSets.Gf360.Id, "orc")) with { Edition = RuleSets.Gf360.Id },
        ]);

        Assert.Equal(["volley", "volley@3.6", "volley@aof-3.6", "brawl", "orc-rules", "orc-rules@3.6"], games.Select(g => g.Name));
        Assert.Equal([RuleSets.Gf351.Id, RuleSets.Gf360.Id, RuleSets.Aof36.Id, RuleSets.Gf351.Id, RuleSets.Gf351.Id, RuleSets.Gf360.Id], games.Select(g => g.Edition));
        Assert.All(games, g => Assert.Equal(g.Edition, g.Scenario.Rules));                  // the run compiles against its edition
        Assert.Equal(["core", "core", "core", "core", "army:3.5:orc", "army:3.6:orc"], games.Select(g => g.Group));
        Assert.Equal("orc", SuiteCatalog.BookOf(games[5].Group));

        IEnumerable<string> Picked(params string[] only) => SuiteCatalog.Select(games, only).Select(g => g.Name);
        Assert.Equal(["volley"], Picked("volley"));
        Assert.Equal(["volley@3.6"], Picked("volley@3.6"));
        Assert.Equal(["volley@aof-3.6"], Picked("volley@aof-3.6"));
        Assert.Equal(["volley", "volley@3.6", "volley@aof-3.6", "brawl"], Picked("core"));
        Assert.Equal(["orc-rules@3.6"], Picked("army:3.6:orc"));
    }

    [Fact]
    public void An_army_or_spell_game_with_more_than_one_edition_is_refused()
    {
        var both = new[] { RuleSets.Gf351.Id, RuleSets.Gf360.Id };
        var army = Assert.Throws<InvalidOperationException>(() => SuiteCatalog.Expand([SuiteFixtures.Game(name: "orc-rules", group: SuiteCatalog.ArmyGroup(RuleSets.Gf351.Id, "orc")) with { Editions = both }]));
        Assert.Contains("orc-rules", army.Message);
        Assert.Throws<InvalidOperationException>(() => SuiteCatalog.Expand([SuiteFixtures.Game(name: "orc-spells", group: SuiteCatalog.SpellsGroup(RuleSets.Gf351.Id, "orc")) with { Editions = both }]));
    }

    [Fact]
    public void An_AoF_game_is_named_with_its_label_and_has_no_twin()
    {
        var games = SuiteCatalog.Expand(
        [
            SuiteFixtures.Game(name: "brace", group: "special").InAof(),
            SuiteFixtures.Game(name: "volley", group: "core").BothEditions().InAof(),
            SuiteFixtures.Game(name: "kept", group: SuiteCatalog.ArmyGroup(RuleSets.Gf351.Id, "elf")).InAof(),
        ]);

        Assert.Equal(["brace@aof-3.6", "volley@aof-3.6", "kept@aof-3.6"], games.Select(g => g.Name));
        Assert.All(games, g => Assert.Equal((RuleSets.Aof36.Id, RuleSets.Aof36.Id), (g.Edition, g.Scenario.Rules)));
        Assert.Equal(["special", "core", "army:aof-3.6:elf"], games.Select(g => g.Group));
        Assert.Equal(["brace@aof-3.6"], SuiteCatalog.Select(games, ["brace@aof-3.6"]).Select(g => g.Name));
    }

    [Fact]
    public void BookOf_takes_a_three_part_group_only()
    {
        Assert.Equal("orc", SuiteCatalog.BookOf("army:3.5:orc"));
        Assert.Throws<ArgumentException>(() => SuiteCatalog.BookOf("army:orc"));
        Assert.Throws<ArgumentException>(() => SuiteCatalog.BookOf("core"));
    }

    [Fact]
    public void A_game_under_3_6_alone_is_named_at_3_6()
    {
        var game = SuiteCatalog.Expand([SuiteFixtures.Game(name: "c1", group: "core") with { Edition = RuleSets.Gf360.Id }])[0];
        Assert.Equal(("c1@3.6", RuleSets.Gf360.Id, RuleSets.Gf360.Id), (game.Name, game.Edition, game.Scenario.Rules));
    }

    [Fact]
    public void A_core_or_special_game_under_3_6_also_runs_under_age_of_fantasy()
    {
        var games = SuiteCatalog.Expand(
        [
            SuiteFixtures.Game(name: "c1", group: "core") with { Edition = RuleSets.Gf360.Id },
            SuiteFixtures.Game(name: "s1", group: "special") with { Editions = [RuleSets.Gf351.Id, RuleSets.Gf360.Id] },
            SuiteFixtures.Game(name: "orc-rules", group: SuiteCatalog.ArmyGroup(RuleSets.Gf360.Id, "orc")) with { Edition = RuleSets.Gf360.Id },
        ]);

        Assert.Equal(["c1@3.6", "c1@aof-3.6", "s1", "s1@3.6", "s1@aof-3.6", "orc-rules@3.6"], games.Select(g => g.Name));
        Assert.Equal([RuleSets.Gf360.Id, RuleSets.Aof36.Id, RuleSets.Gf351.Id, RuleSets.Gf360.Id, RuleSets.Aof36.Id, RuleSets.Gf360.Id], games.Select(g => g.Edition));
        Assert.All(games, g => Assert.Equal(g.Edition, g.Scenario.Rules));
        Assert.Equal(["core", "core", "special", "special", "special", "army:3.6:orc"], games.Select(g => g.Group));
    }

    /// <summary>Every 3.6 core or special game of the catalog has its Age of Fantasy twin (the core rules are identical), but the ones
    /// SuiteCatalog.GrimdarkOnly names.</summary>
    [Fact]
    public void Core_36_games_also_run_under_aof()
    {
        var all = SuiteCatalog.All;
        var core36 = all.Where(g => g.Edition == RuleSets.Gf360.Id && g.Group is SuiteCatalog.CoreGroup or SuiteCatalog.SpecialGroup).ToList();
        Assert.NotEmpty(core36);
        Assert.All(core36.Where(g => !SuiteCatalog.GrimdarkOnly.Contains(g.Name[..g.Name.LastIndexOf('@')])), g =>
        {
            var twin = all.SingleOrDefault(t => t.Name == g.Name[..g.Name.LastIndexOf('@')] + "@aof-3.6");
            Assert.True(twin is not null, $"{g.Name} has no @aof-3.6 twin");
            Assert.Equal((RuleSets.Aof36.Id, g.Group, g.Covers), (twin!.Edition, twin.Group, twin.Covers));
        });
    }

    [Fact]
    public void Book_group_ids_keep_their_edition_labels()
    {
        Assert.Equal("army:3.5:orc", SuiteCatalog.ArmyGroup(RuleSets.Gf351.Id, "orc"));
        Assert.Equal("army:3.6:orc", SuiteCatalog.ArmyGroup(RuleSets.Gf360.Id, "orc"));
        Assert.Equal("spells:aof-3.6:orc", SuiteCatalog.SpellsGroup(RuleSets.Aof36.Id, "orc"));
        Assert.Contains(SuiteCatalog.All, g => g.Group.StartsWith("army:3.5:", StringComparison.Ordinal));
        Assert.Contains(SuiteCatalog.All, g => g.Group.StartsWith("army:3.6:", StringComparison.Ordinal));
    }

    [Fact]
    public void An_item_that_matches_nothing_is_a_usage_error()
    {
        var error = Assert.Throws<UsageException>(() => Names("core", "spells:dwarf"));
        Assert.Contains("spells:dwarf", error.Message);
    }

    [Fact]
    public void The_suite_arguments_parse()
    {
        var plain = SuiteArguments.Parse([]);
        Assert.Empty(plain.Only);
        Assert.Equal((DriverKind.InProcess, false, false, (string?)null, (ulong?)null), (plain.Driver, plain.Keep, plain.List, plain.Out, plain.Seed));

        var full = SuiteArguments.Parse(["--only", "core, spells:orc", "--only", "volley", "--driver", "socket", "--keep", "--out", "/tmp/s", "--list"]);
        Assert.Equal(["core", "spells:orc", "volley"], full.Only);
        Assert.Equal((DriverKind.Socket, true, true, "/tmp/s"), (full.Driver, full.Keep, full.List, full.Out));
        Assert.Equal(4UL, SuiteArguments.Parse(["--seed", "4"]).Seed);

        Assert.Throws<UsageException>(() => SuiteArguments.Parse(["--seed", "four"]));
        Assert.Throws<UsageException>(() => SuiteArguments.Parse(["--seed"]));

        Assert.Throws<UsageException>(() => SuiteArguments.Parse(["--driver", "carrier-pigeon"]));
        Assert.Throws<UsageException>(() => SuiteArguments.Parse(["--only"]));
        Assert.Throws<UsageException>(() => SuiteArguments.Parse(["core"]));
    }

    [Fact]
    public void Replay_reruns_one_game_alone_with_keep()
    {
        Assert.Equal("dotnet run --project sim -- suite --only volley --keep", SuiteRunner.ReplayOf(Games[1], DriverKind.InProcess));
        Assert.Equal("dotnet run --project sim -- suite --only 'two words' --keep --driver socket",
            SuiteRunner.ReplayOf(SuiteFixtures.Game(name: "two words"), DriverKind.Socket));
        Assert.Equal("dotnet run --project sim -- suite --only 'it'\\''s $HOME' --keep",          // single quotes: the shell expands nothing
            SuiteRunner.ReplayOf(SuiteFixtures.Game(name: "it's $HOME"), DriverKind.InProcess));
        Assert.Equal("dotnet run --project sim -- suite --only volley --keep --seed 4", SuiteRunner.ReplayOf(Games[1], DriverKind.InProcess, 4));
    }

    /// <summary>Guards for the four group files: what --only, the replay line and coverage rely on.</summary>
    [Fact]
    public void Catalog_games_have_unique_selectable_names_known_groups_and_covers_in_the_catalog()
    {
        var all = SuiteCatalog.All;
        Assert.Equal(all.Count, all.Select(g => g.Name).Distinct().Count());
        Assert.All(all, g => Assert.DoesNotContain(',', g.Name));
        Assert.All(all, g => Assert.True(g.Name.Length <= 56, $"{g.Name}: a socket run mints sim-<name>-<n>, and management takes 64 characters"));
        Assert.All(all, g => Assert.True(g.Group is SuiteCatalog.CoreGroup or SuiteCatalog.SpecialGroup
            || g.Group.StartsWith(SuiteCatalog.ArmyPrefix) || g.Group.StartsWith(SuiteCatalog.SpellsPrefix), $"{g.Name}: group '{g.Group}'"));
        Assert.All(all, g => Assert.Empty(g.Covers.Where(c => ScenarioCompiler.CorePropertiesOf(g.Edition).Entry(c) is null)));
        Assert.All(all, g => Assert.Equal(g.Edition, g.Scenario.Rules));
        Assert.All(all, g => Assert.DoesNotContain(all, other => other.Name == g.Group));    // a name never shadows a group
    }
}
