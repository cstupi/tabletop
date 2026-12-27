using Tabletop.Content;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests;

/// <summary>OprCore: what differs between the OPR core rules 3.5.1 and 3.6, read off the game's rule set (rule-set versions spec → Where the rules live).</summary>
public class OprCoreTests
{
    [Fact]
    public void Of_reads_the_games_rule_set()
    {
        var state = Infrastructure.Armies.State([], []);
        Assert.Same(OprCore.V351, OprCore.Of(state));
        Assert.Same(OprCore.V36, OprCore.Of(state.Under(RuleSets.Gf360.Id)));
        Assert.Same(OprCore.V36, OprCore.Of(state.Under(RuleSets.Aof36.Id)));
    }

    [Fact]
    public void The_3_5_1_values_are_todays_constants()
    {
        var e = OprCore.V351;
        Assert.Equal((GfNames.MeleeHorizontal, GfNames.MeleeVertical, GfNames.ScoutReach), (e.MeleeHorizontal, e.MeleeVertical, e.ScoutReach));
        Assert.True(e.ArtilleryHoldOnly && e.FatiguedSixesTrigger && e.CounterReducesImpact);
    }

    [Fact]
    public void The_3_6_0_values_are_the_rules_diffs()
    {
        var e = OprCore.V36;
        Assert.Equal((3.0, 3.0, 9.0, 9.0), (e.MeleeHorizontal, e.MeleeVertical, e.ScoutReach, e.ScoutClearance));
        Assert.Equal(9, e.HeroAuraTough);
        Assert.Equal((2.0 / 3, 0.75), (e.SideBattleLong, e.SideBattleShort));
    }

    [Fact]
    public void Both_editions_offer_the_same_options_but_for_the_scoring()
    {
        var (old, now) = (GrimdarkFutureRules.V351.OptionCatalog, GrimdarkFutureRules.V360.OptionCatalog);
        Assert.Equal(old.Options.Select(o => o.Key), now.Options.Select(o => o.Key));
        Assert.Equal(ContentJson.Serialize(old with { Options = [.. old.Options.Where(o => o.Key != "scoring")] }), ContentJson.Serialize(now with { Options = [.. now.Options.Where(o => o.Key != "scoring")] }));
    }

    /// <summary>Welcome carries IGameRules.Zones: Side Battle's legs, 3.5.1 p.22 (54", 30") and 3.6.0 p.21 (48", 36") on 72×48.</summary>
    [Fact]
    public void The_zone_legs_are_the_editions()
    {
        Assert.Equal(Tabletop.Geometry.ZoneLegs.Default, GrimdarkFutureRules.V351.Zones);
        Assert.Equal(new Tabletop.Geometry.ZoneLegs(2.0 / 3, 0.75), GrimdarkFutureRules.V360.Zones);
    }
}
