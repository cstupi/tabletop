using Tabletop.Content;
using Tabletop.Engine.Interpreter;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// p.7: "Units may only take a Charge action if at least one model is within charge distance of the target unit (including any additional movement
/// from special rules)". Teleport: "Once per activation, before attacking, you may place this model anywhere fully within 3" of its position when using
/// Advance/Charge actions": a Teleport model's charge reach is its charge distance plus 3".
/// The units stand one model each on 1.26" bases, their centres at x1 and 0, so the gap is -x1 - 1.26.
/// </summary>
public class GfTeleportChargeTests
{
    static Unit Charger(string rule = "Teleport") => Unit("A", "4+", "4+", [], 1, [P(rule)], Melee("Fist", 1));
    static Unit Target() => Unit("T", "4+", "4+", [], 1, [], Melee("Fist", 1));

    /// <summary>A walk of `walk` along x and a Teleport of `jump` after it, in one answer.</summary>
    static Destinations Dragged(Sim sim, Guid m, double walk, double jump)
    {
        Placement At(double dx) => ((OnTable)Shifted(sim, m, dx).To).Placement;
        return new Destinations([Shifted(sim, m, walk + jump)], Jumps: [new ModelJump(m, "Teleport", At(walk), At(walk + jump))]);
    }

    static ModelRelocation Shifted(Sim sim, Guid m, double dx)
    {
        var at = ((OnTable)sim.Model(m).Location).Placement;
        return new ModelRelocation(m, sim.Model(m).Location, new OnTable(at with { Position = at.Position with { X = at.Position.X + dx } }));
    }

    [Theory]
    [InlineData(-13.5, true)]     // 12.24" gap
    [InlineData(-16.2, true)]     // 14.94": 12" + 3"
    [InlineData(-16.5, false)]    // 15.24": beyond 12" + 3"
    public void A_teleport_model_reaches_a_charge_target_three_inches_beyond_its_charge_distance(double x1, bool reached)
    {
        var a = Charger(); var t = Target();
        var s = State([a], [t], x1: x1, x2: 0).Under(RuleSets.Gf360.Id);
        Assert.Equal(reached, GfMelee.ChargeTargets(s, TestProperties.Core36, a.Id).Contains(t.Id));
    }

    /// <summary>8" in the open, the placement over the wood, and on to the target: the charge never moves in difficult ground, so no cap holds it.</summary>
    [Theory]
    [InlineData("Teleport", 1, true)]
    [InlineData("Teleport", 2, false)]      // 3.26" from clear ground to clear ground
    [InlineData("Fearless", 1, false)]
    public void A_teleport_over_a_wood_with_no_way_round_reaches_the_target_behind_it(string rule, double depth, bool reached)
    {
        var a = Charger(rule); var t = Target();
        var wood = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("wood"), new Point3(-6, -18.5, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(depth, 60), new Point2(0, 0), new Yaw(0), 0, 3, TerrainDeclarations.Difficult, null))]);
        var s = State([a], [t], x1: -13, x2: 0, terrain: [wood]).Under(RuleSets.Gf360.Id);          // 11.74" gap
        Assert.Equal(reached, GfMelee.ChargeTargets(s, TestProperties.Core36, a.Id).Contains(t.Id));
    }

    [Fact]
    public void Without_teleport_the_reach_is_the_charge_distance_alone()
    {
        var a = Unit("A", "4+", "4+", [], 1, [], Melee("Fist", 1)); var t = Target();
        var s = State([a], [t], x1: -13.5, x2: 0).Under(RuleSets.Gf360.Id);
        Assert.Empty(GfMelee.ChargeTargets(s, TestProperties.Core36, a.Id));
    }

    [Fact]
    public void Charge_is_offered_on_the_activate_ask_when_only_teleport_reaches()
    {
        var a = Charger(); var t = Target();
        var s = State([a], [t], x1: -15, x2: 0).Under(RuleSets.Gf360.Id);
        var (actions, note) = GrimdarkFutureRules.ActivationChoices(s, TestProperties.Core36, s.Projection.Units[a.Id], [GfNames.Hold, GfNames.Advance, GfNames.Rush, GfNames.Charge]);
        Assert.Contains(GfNames.Charge, actions);
        Assert.Null(note);
    }

    [Fact]
    public void A_charge_beyond_twelve_inches_walks_its_full_distance_and_teleports_into_contact_in_one_move_and_fights()
    {
        var a = Charger(); var t = Target(); var m = a.Models[0].Id;
        var sim = Sim.Gf36(State([a], [t], x1: -15, x2: 0, enforcement: Enforcement.Strict), Enumerable.Repeat(4, 60).ToArray());   // 13.74" gap
        sim.Start(GfNames.ChargeSeq, new SequenceContext(a.Id, [], [], GfNames.Charge));
        sim.Answer(Samples.Team1, new SelectedPieces([t.Id]));
        sim.Answer(Samples.Team1, Dragged(sim, m, 12, 1.73));                                   // 0.01" short of base contact, inside the 1" no other move may enter: drawn in
        Assert.Equal(-1.26, ((OnTable)sim.Model(m).Location).Placement.Position.X, 6);
        Assert.Contains(sim.Emitted.OfType<SequenceStarted>(), e => e.Sequence == GfNames.Melee);
    }

    [Fact]
    public void A_charge_can_teleport_part_way_and_go_on_with_what_is_left()
    {
        var a = Charger(); var t = Target(); var m = a.Models[0].Id;
        var sim = Sim.Gf36(State([a], [t], x1: -15, x2: 0, enforcement: Enforcement.Strict), Enumerable.Repeat(4, 60).ToArray());
        sim.Start(GfNames.ChargeSeq, new SequenceContext(a.Id, [], [], GfNames.Charge));
        sim.Answer(Samples.Team1, new SelectedPieces([t.Id]));
        sim.Answer(Samples.Team1, Dragged(sim, m, 8, 3) with { Continues = true });              // 8" and the jump, then a stop 2.74" short of contact
        Assert.Equal(4.0, Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).Allowance, 1);
        sim.Answer(Samples.Team1, new Destinations([Shifted(sim, m, 2.73)]));
        Assert.Contains(sim.Emitted.OfType<SequenceStarted>(), e => e.Sequence == GfNames.Melee);
    }
}
