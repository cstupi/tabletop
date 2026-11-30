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
    }

    [Fact]
    public void Aof_plays_the_3_6_core()
    {
        var rules = Assert.IsType<GrimdarkFutureRules>(GameModules.Shipped.Resolve(RuleSets.Aof36.Id));
        Assert.Same(OprCore.V36, rules.Core);
    }

    [Fact]
    public void Registry_refuses_a_catalog_mismatch()
    {
        var unplayed = Assert.Throws<InvalidOperationException>(() => new GameModules([new OprModule()], [.. RuleSets.All, Unknown]));
        Assert.Contains("no-such-rules", unplayed.Message);
        var uncatalogued = Assert.Throws<InvalidOperationException>(() => new GameModules([new OprModule(), new Playing(Unknown)], RuleSets.All));
        Assert.Contains("no-such-rules", uncatalogued.Message);
        var twice = Assert.Throws<InvalidOperationException>(() => new GameModules([new OprModule(), new Playing(RuleSets.Gf360)], RuleSets.All));
        Assert.Contains(RuleSets.Gf360.Id, twice.Message);
        var foreign = Assert.Throws<InvalidOperationException>(() => new GameModules([new Playing(RuleSets.Gf360, GameModules.Shipped.Documents)], [RuleSets.Gf360]));
        Assert.Contains($"'{RuleSets.Gf351.Id}'", foreign.Message);
    }

    [Fact]
    public void Registry_wants_exactly_one_document_per_rule_set()
    {
        var doc = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Gf360.Id);
        Assert.Equal(RuleSets.All.Count, GameModules.Shipped.Documents.Count);
        var none = Assert.Throws<InvalidOperationException>(() => new GameModules([new Playing(RuleSets.Gf360)], [RuleSets.Gf360]));
        Assert.Contains($"'{RuleSets.Gf360.Id}'", none.Message);
        var two = Assert.Throws<InvalidOperationException>(() => new GameModules([new Playing(RuleSets.Gf360, [doc, doc])], [RuleSets.Gf360]));
        Assert.Contains($"'{RuleSets.Gf360.Id}'", two.Message);
    }

    [Fact]
    public void Each_table_rows_game_is_its_rule_sets_system()
    {
        Assert.All(GrimdarkFutureRules.All, r => Assert.Equal(r.RuleSet.GameSystem, r.Game.System.Id));
        Assert.Same(OprGame.AgeOfFantasy, GrimdarkFutureRules.Aof36.Game);
    }

    [Fact]
    public void Unknown_id_throws()
    {
        Assert.Throws<UnknownGameRulesException>(() => GameModules.Shipped.Resolve("x"));
        Assert.Throws<UnknownGameRulesException>(() => new OprModule().Rules("x"));
        Assert.Throws<UnknownGameRulesException>(() => GrimdarkFutureRules.Of("x"));
    }

    [Fact]
    public void Seeded_hashes_match_the_pins()
    {
        var docs = GameModules.Shipped.Documents;
        Assert.Equal("sha256:c43d9fb4898fbe174847a458a77b167e6bd561b1f8cff1634654d899eefa457b",
            PropertiesJson.Hash(docs.Single(d => d.GameRules == RuleSets.Gf351.Id)));
        Assert.Equal("sha256:aeb3f8a1e6a36d00aae140355c35cefb52d1465b00a24ef7b601ac3a063908f8",
            PropertiesJson.Hash(docs.Single(d => d.GameRules == RuleSets.Gf360.Id)));
        Assert.Equal("sha256:e90d16c9996e7281b42a3b87c210de672c1c4c02d9e9a51b71a70b28363b1b9b",
            PropertiesJson.Hash(docs.Single(d => d.GameRules == RuleSets.Aof36.Id)));
    }

    static readonly RuleSet Unknown = new("no-such-rules", RuleSets.GrimdarkFuture.Id, ArmyEditions.V36);

    /// <summary>A module playing one rule set with the given documents, for the registry's catalog checks.</summary>
    sealed class Playing(RuleSet ruleSet, IReadOnlyList<PropertySetDocument>? documents = null) : IGameModule
    {
        public IReadOnlyList<RuleSet> RuleSets => [ruleSet];
        public IGameRules Rules(string ruleSetId) => throw new UnknownGameRulesException(ruleSetId);
        public IReadOnlyList<PropertySetDocument> Documents() => documents ?? [];
    }
}
