using Tabletop.Content;
using Tabletop.Engine.Modules;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Modules;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests;

public class GameModulesTests
{
    [Fact]
    public void Resolves_every_shipped_rule_set()
    {
        foreach (var id in RuleSets.All.Select(r => r.Id)) Assert.Equal(id, GameModules.Shipped.Resolve(id).Id);
        Assert.Same(GrimdarkFutureRules.V351, GameModules.Shipped.Resolve(RuleSets.Gf351.Id));
        Assert.Same(GrimdarkFutureRules.V360, GameModules.Shipped.Resolve(RuleSets.Gf360.Id));
        Assert.Same(GrimdarkFutureRules.V351, GrimdarkFutureRules.Instance);
    }

    [Fact]
    public void Aof_resolves_to_the_3_6_engine()
    {
        var rules = Assert.IsType<GrimdarkFutureRules>(GameModules.Shipped.Resolve(RuleSets.Aof36.Id));
        Assert.Same(GrimdarkFutureRules.Aof36, rules);
        Assert.Same(GfEdition.Aof36, GfEdition.Of(RuleSets.Aof36.Id));
        Assert.Equal(GfEdition.V360 with { Id = "age-of-fantasy-3.6", Name = "Age of Fantasy v3.6.1", ContentFolder = "age-of-fantasy-3.6" }, GfEdition.Aof36);
    }

    [Fact]
    public void Registry_refuses_a_catalog_mismatch()
    {
        var unplayed = Assert.Throws<InvalidOperationException>(() => new GameModules([new OprModule()], [.. RuleSets.All.Select(r => r.Id), "no-such-rules"]));
        Assert.Contains("no-such-rules", unplayed.Message);
        var uncatalogued = Assert.Throws<InvalidOperationException>(() => new GameModules([new OprModule(), new Playing("no-such-rules")], RuleSets.All.Select(r => r.Id)));
        Assert.Contains("no-such-rules", uncatalogued.Message);
        var twice = Assert.Throws<InvalidOperationException>(() => new GameModules([new OprModule(), new Playing(RuleSets.Gf360.Id)], RuleSets.All.Select(r => r.Id)));
        Assert.Contains(RuleSets.Gf360.Id, twice.Message);
    }

    [Fact]
    public void Unknown_id_throws()
    {
        Assert.Throws<UnknownGameRulesException>(() => GameModules.Shipped.Resolve("x"));
        Assert.Throws<UnknownGameRulesException>(() => new OprModule().Rules("x"));
    }

    [Fact]
    public void Seeded_hashes_match_the_pins()
    {
        var docs = PropertiesSeeder.EmbeddedDocuments(GameModules.Shipped.ContentAssemblies);
        Assert.Equal("sha256:c43d9fb4898fbe174847a458a77b167e6bd561b1f8cff1634654d899eefa457b",
            PropertiesJson.Hash(docs.Single(d => d.GameRules == RuleSets.Gf351.Id)));
        Assert.Equal("sha256:5482cf1008c974a046e359e8f9c8ca3c3ef8bcd1ef7b50e769f6da969158c5fd",
            PropertiesJson.Hash(docs.Single(d => d.GameRules == RuleSets.Gf360.Id)));
        Assert.Equal("sha256:87c1eb72976b4f197ef3bcba69cadb43b6933c13d0b4c7b99583df9d39c00cea",
            PropertiesJson.Hash(docs.Single(d => d.GameRules == RuleSets.Aof36.Id)));
    }

    /// <summary>A module playing one id, for the registry's catalog checks.</summary>
    sealed class Playing(string id) : IGameModule
    {
        public IReadOnlyList<string> RuleSetIds => [id];
        public IGameRules Rules(string ruleSetId) => throw new UnknownGameRulesException(ruleSetId);
        public System.Reflection.Assembly Content => typeof(Playing).Assembly;
    }
}
