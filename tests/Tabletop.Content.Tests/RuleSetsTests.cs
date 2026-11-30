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
    public void Game_systems_resolve_by_list_code_and_serve_their_current_rule_set()
    {
        Assert.Equal(RuleSets.GrimdarkFuture, RuleSets.ByListCode("gf"));
        Assert.Equal(RuleSets.AgeOfFantasy, RuleSets.ByListCode("aof"));
        Assert.Null(RuleSets.ByListCode("x"));
        Assert.Equal(RuleSets.Gf360, RuleSets.Served("grimdark-future"));
    }

    [Fact]
    public void Served_aof_is_aof36()
    {
        Assert.Equal(RuleSets.Aof36, RuleSets.Served("age-of-fantasy"));
        Assert.Equal(("age-of-fantasy-3.6", "age-of-fantasy", "3.6", "aof-3.6"), (RuleSets.Aof36.Id, RuleSets.Aof36.GameSystem, RuleSets.Aof36.Edition, RuleSets.Aof36.Label));
        Assert.Contains(RuleSets.Aof36, RuleSets.All);
    }

    [Fact]
    public void An_army_system_and_edition_name_the_rule_set_it_plays()
    {
        Assert.Equal(RuleSets.Gf351, RuleSets.For("grimdark-future", "3.5"));
        Assert.Equal(RuleSets.Gf360, RuleSets.For("grimdark-future", "3.6"));
        Assert.Equal(RuleSets.Aof36, RuleSets.For("age-of-fantasy", "3.6"));
        Assert.Null(RuleSets.For("grimdark-future", "3.7"));
    }

    [Fact]
    public void Display_names_join_system_and_edition()
    {
        Assert.Equal("Grimdark Future 3.5", RuleSets.DisplayName(RuleSets.Gf351));
        Assert.Equal("Grimdark Future 3.6", RuleSets.DisplayName(RuleSets.Gf360));
        Assert.Equal("Age of Fantasy 3.6", RuleSets.DisplayName(RuleSets.Aof36));
    }

    [Fact]
    public void The_catalog_is_consistent()
    {
        Assert.Equal(RuleSets.All.Count, RuleSets.All.Select(r => r.Id).Distinct().Count());
        Assert.All(RuleSets.All, r => Assert.Contains(RuleSets.Systems, s => s.Id == r.GameSystem));
        Assert.Equal(RuleSets.Ids.Gf351, RuleSets.Gf351.Id);
        Assert.Equal(RuleSets.Ids.Gf360, RuleSets.Gf360.Id);
        Assert.Equal(RuleSets.Ids.Aof36, RuleSets.Aof36.Id);
    }

    [Fact]
    public void New_games_default_to_3_6() => Assert.Equal(RuleSets.Gf360, RuleSets.Default);
}
