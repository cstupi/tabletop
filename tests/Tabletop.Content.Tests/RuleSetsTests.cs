namespace Tabletop.Content.Tests;

public class RuleSetsTests
{
    [Fact]
    public void Of_finds_a_rule_set_by_id_and_throws_on_an_unknown_one()
    {
        Assert.Equal(RuleSets.Gf360, RuleSets.Of("grimdark-future-3.6"));
        Assert.Equal(RuleSets.Gf351, RuleSets.Of("grimdark-future"));
        Assert.Throws<ArgumentException>(() => RuleSets.Of("x"));
        Assert.Null(RuleSets.Find("x"));
    }

    [Fact]
    public void Game_systems_resolve_by_list_code()
    {
        Assert.Equal(RuleSets.GrimdarkFuture, RuleSets.ByListCode("gf"));
        Assert.Equal(RuleSets.AgeOfFantasy, RuleSets.ByListCode("aof"));
        Assert.Null(RuleSets.ByListCode("x"));
    }

    [Fact]
    public void Facts_carry_the_display_name_and_are_null_outside_the_catalog()
    {
        Assert.Equal(new RuleSetFacts("age-of-fantasy-3.6", "age-of-fantasy", "3.6", "Age of Fantasy 3.6"), RuleSets.Facts("age-of-fantasy-3.6"));
        Assert.Null(RuleSets.Facts("grimdark-future-3.4"));
        Assert.Equal("kill-team 3.6", RuleSets.DisplayName("kill-team", "3.6"));
    }

    [Theory]
    [InlineData("grimdark-future", "3.5", "grimdark-future", null)]
    [InlineData("age-of-fantasy", "3.6", "age-of-fantasy-3.6", null)]
    [InlineData("grimdark-future", "3.5", "grimdark-future-3.6", "Grimdark Future 3.5 list; this game plays Grimdark Future 3.6; re-import it from Army Forge")]
    [InlineData("grimdark-future", "3.6", "grimdark-future", "Grimdark Future 3.6 list; this game plays Grimdark Future 3.5")]
    [InlineData("age-of-fantasy", "3.6", "grimdark-future-3.6", "Age of Fantasy 3.6 list; this game plays Grimdark Future 3.6")]
    [InlineData("grimdark-future", "3.5", "age-of-fantasy-3.6", "Grimdark Future 3.5 list; this game plays Age of Fantasy 3.6")]
    [InlineData("kill-team", "3.6", "age-of-fantasy-3.6", "kill-team 3.6 list; this game plays Age of Fantasy 3.6")]
    public void Breach_names_both_and_adds_the_reimport_for_an_older_edition_of_the_game_system(string system, string edition, string game, string? expected) =>
        Assert.Equal(expected, RuleSets.Breach(system, edition, RuleSets.Of(game)));

    [Fact]
    public void The_catalog_is_consistent()
    {
        Assert.Equal(RuleSets.All.Count, RuleSets.All.Select(r => r.Id).Distinct().Count());
        Assert.All(RuleSets.All, r => Assert.Contains(RuleSets.Systems, s => s.Id == r.GameSystem));
        Assert.All(RuleSets.Systems, s => Assert.Equal(s.Id, RuleSets.Of(s.ImportsAs).GameSystem));
    }

    [Fact]
    public void New_games_default_to_3_6() => Assert.Equal(RuleSets.Gf360, RuleSets.Default);
}
