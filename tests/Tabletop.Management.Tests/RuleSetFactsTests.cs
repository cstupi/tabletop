using Tabletop.Content;
using Tabletop.Management.Content.Armies;
using Tabletop.Management.Games;
using Tabletop.Management.Http;
using Tabletop.Protocol;

namespace Tabletop.Management.Tests;

/// <summary>The API carries each rule set's facts (game system, edition, display name, served), so the clients hold no rule-set list.</summary>
public class RuleSetFactsTests : IClassFixture<ManagementFactory>
{
    private readonly ManagementFactory _f;
    public RuleSetFactsTests(ManagementFactory f) => _f = f;

    [Fact]
    public async Task Properties_list_carries_rule_set_facts()
    {
        _f.Rows.SeedProperties("sha256:facts-aof", "Facts AoF", "age-of-fantasy-3.6");
        _f.Rows.SeedProperties("sha256:facts-351", "Facts GF 3.5", "grimdark-future");
        _f.Rows.SeedProperties("sha256:facts-old", "Facts old", "grimdark-future-3.4");
        var c = await _f.AuthenticatedClient(Guid.CreateVersion7(), "Clay");
        var listed = (await c.GetJson<List<PropertiesSummary>>("/v1/properties")).Where(p => p.Name.StartsWith("Facts ")).ToDictionary(p => p.Name);
        Assert.Equal(new PropertiesSummary("sha256:facts-aof", "Facts AoF", "age-of-fantasy-3.6", false, "age-of-fantasy", "3.6", "Age of Fantasy 3.6", true), listed["Facts AoF"]);
        Assert.Equal(new PropertiesSummary("sha256:facts-351", "Facts GF 3.5", "grimdark-future", false, "grimdark-future", "3.5", "Grimdark Future 3.5", false), listed["Facts GF 3.5"]);
        Assert.Equal(new PropertiesSummary("sha256:facts-old", "Facts old", "grimdark-future-3.4", false, null, null, null, false), listed["Facts old"]);
    }

    [Fact]
    public async Task Properties_json_names_the_facts_in_camel_case()
    {
        _f.Rows.SeedProperties("sha256:facts-json", "Facts json", "grimdark-future-3.6");
        var c = await _f.AuthenticatedClient(Guid.CreateVersion7(), "Clay");
        var json = await c.GetStringAsync("/v1/properties");
        Assert.Contains("\"gameSystem\":\"grimdark-future\",\"edition\":\"3.6\",\"displayName\":\"Grimdark Future 3.6\",\"served\":true", json);
    }

    [Fact]
    public async Task Game_summary_carries_rule_set_facts()
    {
        _f.Rows.SeedProperties("sha256:facts-game-aof", "Facts game AoF", "age-of-fantasy-3.6");
        var c = await _f.AuthenticatedClient(Guid.CreateVersion7(), "Clay");
        var game = await c.PostJson<GameInfo>("/v1/games", new CreateGameRequest("Saturday", "sha256:facts-game-aof", SchedulerShape.AlternatingActivation, Enforcement.Warn, false));
        Assert.Equal(("age-of-fantasy", "3.6", "Age of Fantasy 3.6"), (game.GameSystem, game.Edition, game.DisplayName));
        var got = await c.GetJson<GameInfo>($"/v1/games/{game.Id}");
        Assert.Equal(("age-of-fantasy", "3.6", "Age of Fantasy 3.6"), (got.GameSystem, got.Edition, got.DisplayName));
        var summary = (await c.GetJson<Page<GameSummary>>("/v1/games?limit=200")).Items.Single(g => g.Id == game.Id);
        Assert.Equal(("age-of-fantasy-3.6", "age-of-fantasy", "3.6", "Age of Fantasy 3.6"), (summary.GameRules, summary.GameSystem, summary.Edition, summary.DisplayName));
    }

    [Fact]
    public async Task Game_summary_of_an_unknown_rule_set_has_no_facts()
    {
        _f.Rows.SeedProperties("sha256:facts-game-old", "Facts game old", "grimdark-future-3.4");
        var c = await _f.AuthenticatedClient(Guid.CreateVersion7(), "Clay");
        var game = await c.PostJson<GameInfo>("/v1/games", new CreateGameRequest("Sunday", "sha256:facts-game-old", SchedulerShape.AlternatingActivation, Enforcement.Warn, false));
        Assert.Equal((null, null, null), (game.GameSystem, game.Edition, game.DisplayName));
        var summary = (await c.GetJson<Page<GameSummary>>("/v1/games?limit=200")).Items.Single(g => g.Id == game.Id);
        Assert.Equal(("grimdark-future-3.4", null, null, null), (summary.GameRules, summary.GameSystem, summary.Edition, summary.DisplayName));
    }

    [Fact]
    public async Task Army_summary_carries_display_name()
    {
        var c = await _f.AuthenticatedClient(Guid.CreateVersion7());
        var army = await c.PostJson<Army>("/v1/armies/import", new ImportRequest("https://army-forge.onepagerules.com/share?id=aof-minimal"));
        var json = await c.GetStringAsync("/v1/armies");
        Assert.Contains("\"displayName\":\"Age of Fantasy 3.6\"", json);
        Assert.Equal(army.Id, (await c.GetJson<Page<ArmySummary>>("/v1/armies")).Items.Single().Id);
    }

    [Theory]
    [InlineData("aof-minimal", "Age of Fantasy 3.6")]
    [InlineData("c2-6YsWRH3py", "Grimdark Future 3.6")]
    public async Task Army_detail_carries_display_name(string id, string expected)
    {
        var c = await _f.AuthenticatedClient(Guid.CreateVersion7());
        var army = await c.PostJson<Army>("/v1/armies/import", new ImportRequest($"https://army-forge.onepagerules.com/share?id={id}"));
        var json = await c.GetStringAsync($"/v1/armies/{army.Id}");
        Assert.Contains($"\"displayName\":\"{expected}\"", json);
    }

    [Theory]
    [InlineData("grimdark-future", "3.5", "Grimdark Future 3.5")]
    [InlineData("grimdark-future", "3.6", "Grimdark Future 3.6")]
    [InlineData("age-of-fantasy", "3.6", "Age of Fantasy 3.6")]
    [InlineData("age-of-fantasy", "3.5", "Age of Fantasy 3.5")]
    [InlineData("warhammer", "10", "warhammer 10")]
    public void Army_display_name_falls_back_to_system_and_edition(string system, string edition, string expected) =>
        Assert.Equal(expected, new ArmySummary(Guid.Empty, "Orcs", system, "x", 1, 1, edition).DisplayName);
}
