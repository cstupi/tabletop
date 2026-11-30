using Tabletop.Content;
using Tabletop.Management.Content.Armies;
using Tabletop.Management.Games;
using Tabletop.Management.Http;
using Tabletop.Protocol;

namespace Tabletop.Management.Tests;

/// <summary>The API carries each rule set's facts and decides army compatibility, so the clients hold no rule-set list.</summary>
public class RuleSetFactsTests : IClassFixture<ManagementFactory>
{
    private readonly ManagementFactory _f;
    public RuleSetFactsTests(ManagementFactory f) => _f = f;

    [Theory]
    [InlineData(RuleSets.Aof36Id, "{\"id\":\"age-of-fantasy-3.6\",\"gameSystem\":\"age-of-fantasy\",\"edition\":\"3.6\",\"displayName\":\"Age of Fantasy 3.6\"}")]
    [InlineData(RuleSets.Gf351Id, "{\"id\":\"grimdark-future\",\"gameSystem\":\"grimdark-future\",\"edition\":\"3.5\",\"displayName\":\"Grimdark Future 3.5\"}")]
    [InlineData("grimdark-future-3.4", null)]
    public async Task Properties_games_and_summaries_carry_the_rule_sets_facts(string gameRules, string? facts)
    {
        var hash = $"sha256:facts-{Guid.NewGuid():N}";
        _f.Rows.SeedProperties(hash, hash, gameRules);
        var c = await _f.AuthenticatedClient(Guid.CreateVersion7(), "Clay");
        var expected = facts is null ? null : System.Text.Json.JsonSerializer.Deserialize<RuleSetFacts>(facts, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        var json = await c.GetStringAsync("/v1/properties");
        if (facts is not null) Assert.Contains($"\"ruleSetFacts\":{facts}", json);
        var listed = (await c.GetJson<List<PropertiesSummary>>("/v1/properties")).SingleOrDefault(p => p.ContentHash == hash);
        Assert.Equal(expected, listed?.RuleSetFacts);     // a set outside the catalog is not listed

        var game = await c.PostJson<GameInfo>("/v1/games", new CreateGameRequest("Saturday", hash, SchedulerShape.AlternatingActivation, Enforcement.Warn, false));
        Assert.Equal(expected, (await c.GetJson<GameInfo>($"/v1/games/{game.Id}")).RuleSetFacts);
        var summaries = await c.GetStringAsync("/v1/games?limit=200");
        if (facts is not null) Assert.Contains($"\"ruleSetFacts\":{facts}", summaries);
        Assert.Equal(expected, (await c.GetJson<Page<GameSummary>>("/v1/games?limit=200")).Items.Single(g => g.Id == game.Id).RuleSetFacts);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(RuleSets.Aof36Id, null)]
    [InlineData(RuleSets.Gf360Id, "Age of Fantasy 3.6 list; this game plays Grimdark Future 3.6")]
    public async Task Army_list_carries_display_name_and_the_named_rule_sets_disabled_reason(string? gameRules, string? reason)
    {
        var c = await _f.AuthenticatedClient(Guid.CreateVersion7());
        var army = await c.PostJson<Army>("/v1/armies/import", new ImportRequest("https://army-forge.onepagerules.com/share?id=aof-minimal"));
        var listed = Assert.Single((await c.GetJson<Page<ArmySummary>>(gameRules is null ? "/v1/armies" : $"/v1/armies?gameRules={gameRules}")).Items);
        Assert.Equal((army.Id, "Age of Fantasy 3.6", reason), (listed.Id, listed.DisplayName, listed.DisabledReason));
        Assert.Contains("\"displayName\":\"Age of Fantasy 3.6\"", await c.GetStringAsync("/v1/armies"));
    }

    [Theory]
    [InlineData("grimdark-future-3.4")]
    [InlineData("")]
    public async Task Army_list_refuses_a_rule_set_outside_the_catalog(string gameRules)
    {
        var c = await _f.AuthenticatedClient(Guid.CreateVersion7());
        Assert.Equal(System.Net.HttpStatusCode.UnprocessableEntity, (await c.GetAsync($"/v1/armies?gameRules={gameRules}")).StatusCode);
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
}
