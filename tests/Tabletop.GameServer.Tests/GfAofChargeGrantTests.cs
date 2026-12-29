using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>A once grant a charge reads off its target (Rapid Charge Mark, World of Pain: "friendly units gets Rapid Charge against once") is spent by that charge's move.</summary>
public class GfAofChargeGrantTests
{
    // The same row World of Pain has: an opponent-subject, once grant of Rapid Charge.
    const string Mark = "Rapid Charge Mark";

    /// <summary>A and B facing each other `gap` inches apart, edge to edge; the mark on B; A's charge declared, its move asked.</summary>
    static (Sim Sim, Unit A, Unit B) Charging(double gap, PropertyInstance[] chargerRules)
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Tough", 9), .. chargerRules], Melee("Blade", 1));
        var b = Unit("B", "4+", "4+", [], 1, [P("Tough", 9)], Melee("Fist", 1));
        var sim = Sim.Aof(State([a], [b], x1: -12, x2: -12 + gap + 1.26), Enumerable.Repeat(1, 40).ToArray());
        var row = Assert.Single(TestProperties.CoreAof.Entry(Mark)!.Effects, e => e.Duration == EffectDuration.Once);
        sim.Append([new GrantAdded(b.Id, new Grant(Guid.CreateVersion7(), row.Id, Mark, a.Id, 1))]);
        sim.Append([new ActionRecorded(a.Id, GfNames.Charge)]);
        sim.Start(GfNames.ChargeSeq, new SequenceContext(a.Id, [], [], GfNames.Charge));
        return (sim, a, b);
    }

    static void Move(Sim sim, Guid model, double dx)
    {
        var at = ((OnTable)sim.Model(model).Location).Placement;
        sim.Answer(Samples.Team1, new Destinations([new ModelRelocation(model, sim.Model(model).Location, new OnTable(at with { Position = at.Position with { X = at.Position.X + dx } }))]));
    }

    [Theory]
    [InlineData(14, false)]     // only the spell reaches: 12" + 4"
    [InlineData(10, false)]     // reached without it: "next time the effect would apply" is still this charge
    [InlineData(14, true)]      // the charger's own Rapid Charge reaches; the spell is used all the same
    public void The_charge_spends_the_grant_on_its_target(double gap, bool own)
    {
        var (sim, a, b) = Charging(gap, own ? [P("Rapid Charge")] : []);
        // With its own Rapid Charge the two copies add to 20" today, which is not what this test is about.
        if (!own) Assert.Equal(16.0, Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).Allowance);
        Assert.Single(sim.Unit(b.Id).Grants);
        Move(sim, a.Models[0].Id, gap);
        Assert.Empty(sim.Unit(b.Id).Grants);
    }
}
