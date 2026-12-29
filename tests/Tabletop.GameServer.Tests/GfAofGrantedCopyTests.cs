using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>p.13: "Effects from multiple instances of the same special rule or spell don't stack, unless it is a rule with (X) in its name".
/// A granted copy of a rule is an instance of it like any other.</summary>
public class GfAofGrantedCopyTests
{
    const string Mark = "Rapid Charge Mark";

    static (LiveSet Live, Guid[] Grants) Charging(int marks, params PropertyInstance[] chargerRules)
    {
        var a = Unit("A", "4+", "4+", [], 1, chargerRules, Melee("Blade", 1));
        var b = Unit("B", "4+", "4+", [], 1, [], Melee("Fist", 1));
        var sim = Sim.Aof(State([a], [b]), 4);
        var row = Assert.Single(TestProperties.CoreAof.Entry(Mark)!.Effects, e => e.Duration == EffectDuration.Once);
        var grants = Enumerable.Range(0, marks).Select(_ => Guid.CreateVersion7()).ToArray();
        foreach (var id in grants) sim.Append([new GrantAdded(b.Id, new Grant(id, row.Id, Mark, a.Id, 1))]);
        var live = LiveProperties.Settle(new Interaction(sim.State, TestProperties.CoreAof, Party.Whole(sim.State, a.Id), Party.Whole(sim.State, b.Id), AttackKind.Melee, GfNames.Charge, null, []));
        return (live, grants);
    }

    [Theory]
    [InlineData(1, true)]       // the charger's own and a granted one
    [InlineData(2, false)]      // two granted
    [InlineData(2, true)]
    public void Copies_of_Rapid_Charge_add_4_inches_once_and_every_grant_is_used(int marks, bool own)
    {
        var (live, grants) = Charging(marks, own ? [P("Rapid Charge")] : []);
        Assert.Equal(16.0, StatReader.ActionDistance(live, Side.Attacker, GfNames.Charge));
        Assert.Equal(grants.Order(), live.GrantsRead.Select(x => x.GrantId).Order());
    }

    [Fact]
    public void A_rule_with_X_still_adds_a_granted_copy()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Ravage", 1), P("Ravage Aura")], Melee("Blade", 1));
        var b = Unit("B", "4+", "4+", [], 1, [], Melee("Fist", 1));
        var sim = Sim.Aof(State([a], [b]), 4);
        var set = LiveProperties.Settle(new Interaction(sim.State, TestProperties.CoreAof, Party.Whole(sim.State, a.Id), Party.Whole(sim.State, b.Id), AttackKind.Melee, GfNames.Charge, null, []));
        Assert.Equal(2, set.Live.Where(p => p.Entry.Name == "Ravage").Sum(p => p.Parameter));
    }

    /// <summary>Rapid Charge Aura repeats Rapid Charge's row rather than granting the rule.</summary>
    [Theory]
    [InlineData(0, "Rapid Charge", "Rapid Charge Aura")]
    [InlineData(1, "Rapid Charge Aura")]
    [InlineData(1, "Rapid Charge", "Rapid Charge Aura")]
    public void An_Aura_and_its_rule_add_4_inches_once(int marks, params string[] rules)
    {
        var (live, grants) = Charging(marks, [.. rules.Select(r => P(r))]);
        Assert.Equal(16.0, StatReader.ActionDistance(live, Side.Attacker, GfNames.Charge));
        Assert.Equal(grants, live.GrantsRead.Select(x => x.GrantId));
    }
}

