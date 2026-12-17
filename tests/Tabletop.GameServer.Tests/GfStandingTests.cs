using Tabletop.Content;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// The terrain a unit stands in (terrain standing spec): ModelFacts.Standing, what applies where it stands now (cover, p.11 / 3.6.0 p.12's terrain
/// half; difficult, a model standing in it, its next move capped at 6"; dangerous, a model "activated in it" tests), and StandingTerms, the same test
/// in geometry on a move Ask and a deploy pick. The piece is a 3"×3" area centred on (10, -6); every base has radius 0.63.
/// </summary>
public class GfStandingTests
{
    static readonly Point3 Centre = new(10, -6, 0);
    static readonly Point3 Out1 = new(20, 6, 0), Out2 = new(22, 6, 0);
    static Point3 In(double dx) => Centre with { X = Centre.X + dx };

    static TerrainPlacement Piece(TerrainDeclarations declarations, Point3? at = null, double w = 3, double l = 3) =>
        new(Guid.CreateVersion7(), VisualRef.OfBuiltin("wood"), at ?? Centre, new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(w, l), new Point2(0, 0), new Yaw(0), 0, 3, declarations, null))]);

    static (Sim Sim, Unit Unit) Placed(string rules, Point3[] at, TerrainDeclarations declarations, PropertyInstance[]? unitRules = null)
    {
        var unit = Unit("Squad", "4+", "4+", [], at.Length, unitRules ?? []);
        var sim = Sim.Gf(rules, State([Unit("Other", "4+", "4+", [], 1, [])], [unit], terrain: [Piece(declarations)]));
        sim.Append([new ModelsMoved(unit.Models.Select((m, i) => new ModelRelocation(m.Id, sim.Model(m.Id).Location, new OnTable(new Placement(at[i], new Yaw(0))))).ToList())]);
        return (sim, unit);
    }

    static IReadOnlyList<string>? StandingOf(Sim sim, Unit unit) =>
        ((IGameRules)sim.State.Rules).TerrainStanding(sim.State, sim.Engine.Properties).GetValueOrDefault(unit.Id);

    [Theory]
    [MemberData(nameof(Editions.Gf), MemberType = typeof(Editions))]
    public void A_unit_in_a_wood_is_in_cover_and_in_difficult_ground(string rules)
    {
        var (sim, unit) = Placed(rules, [In(-0.7), In(0.7), Out1], TerrainDeclarations.Cover | TerrainDeclarations.Difficult);
        Assert.Equal(["cover", "difficult"], StandingOf(sim, unit));
    }

    [Theory]
    [MemberData(nameof(Editions.Gf), MemberType = typeof(Editions))]
    public void One_model_touching_difficult_ground_is_enough_though_cover_needs_a_majority(string rules)
    {
        var (sim, unit) = Placed(rules, [In(1.8), Out1, Out2], TerrainDeclarations.Cover | TerrainDeclarations.Difficult);   // its rim over the edge
        Assert.Equal(["difficult"], StandingOf(sim, unit));
    }

    [Theory]
    [MemberData(nameof(Editions.Gf), MemberType = typeof(Editions))]
    public void A_model_whose_centre_is_in_dangerous_ground_stands_in_it(string rules)
    {
        var (sim, unit) = Placed(rules, [In(0), Out1], TerrainDeclarations.Dangerous);
        Assert.Equal(["dangerous"], StandingOf(sim, unit));
    }

    [Theory]
    [MemberData(nameof(Editions.Gf), MemberType = typeof(Editions))]
    public void A_unit_on_open_ground_is_left_out(string rules)
    {
        var (sim, unit) = Placed(rules, [Out1, Out2], TerrainDeclarations.Cover | TerrainDeclarations.Difficult | TerrainDeclarations.Dangerous);
        Assert.Null(StandingOf(sim, unit));
    }

    [Theory]
    [MemberData(nameof(Editions.Gf), MemberType = typeof(Editions))]
    public void Strider_ignores_difficult_ground_and_still_stands_in_dangerous(string rules)
    {
        var (sim, unit) = Placed(rules, [In(0)], TerrainDeclarations.Difficult | TerrainDeclarations.Dangerous, [P(GfNames.Strider)]);
        Assert.Equal(["dangerous"], StandingOf(sim, unit));
    }

    [Theory]
    [MemberData(nameof(Editions.Gf), MemberType = typeof(Editions))]
    public void Flying_ignores_difficult_and_dangerous_ground_and_keeps_cover(string rules)
    {
        var (sim, unit) = Placed(rules, [In(0)], TerrainDeclarations.Cover | TerrainDeclarations.Difficult | TerrainDeclarations.Dangerous, [P(GfNames.Flying)]);
        Assert.Equal(["cover"], StandingOf(sim, unit));
    }

    [Fact]
    public void The_terms_name_the_volumes_and_the_majority_and_whole_base_for_several_models()
    {
        var (sim, unit) = Placed(RuleSets.Gf351.Id, [Out1, Out2, new Point3(24, 6, 0), new Point3(26, 6, 0)], TerrainDeclarations.Cover | TerrainDeclarations.Difficult);
        var volume = sim.State.Board.Table.Terrain[0].Volumes[0].Id;
        var terms = GfStanding.ForMove(sim.State, sim.Engine.Properties, unit.Id);
        Assert.Equal([volume], terms.CoverVolumeIds);
        Assert.Equal([volume], terms.DifficultVolumeIds);
        Assert.Empty(terms.DangerousVolumeIds);
        Assert.True(terms.CoverWholeBase);
        Assert.Equal(3, terms.CoverNeeded);   // more than half of 4
    }

    [Fact]
    public void A_single_model_unit_is_in_cover_by_its_base_centre_and_a_strider_lists_no_difficult_ground()
    {
        var (sim, unit) = Placed(RuleSets.Gf351.Id, [Out1], TerrainDeclarations.Cover | TerrainDeclarations.Difficult, [P(GfNames.Strider)]);
        var terms = GfStanding.ForMove(sim.State, sim.Engine.Properties, unit.Id);
        Assert.False(terms.CoverWholeBase);
        Assert.Equal(1, terms.CoverNeeded);
        Assert.Empty(terms.DifficultVolumeIds);
    }

    [Theory]
    [MemberData(nameof(Editions.Gf), MemberType = typeof(Editions))]
    public void An_advance_carries_the_movers_terms(string rules)
    {
        var mover = Unit("Squad", "4+", "4+", [], 3, []);
        var sim = Sim.Gf(rules, State([mover], [Unit("B", "4+", "4+", [], 1, [])], terrain: [Piece(TerrainDeclarations.Cover | TerrainDeclarations.Dangerous)]),
            Enumerable.Repeat(4, 30).ToArray());
        sim.Start(GfNames.AdvanceSeq, new SequenceContext(mover.Id, [], [], GfNames.Advance));
        var region = Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal);
        Assert.Equal(GfStanding.ForMove(sim.State, sim.Engine.Properties, mover.Id), region.Standing!, new TermsComparer());
        Assert.Equal(2, region.Standing!.CoverNeeded);
        Assert.Single(region.Standing.DangerousVolumeIds);
    }

    [Fact]
    public void Each_unit_of_the_deploy_pick_carries_its_terms_over_every_model_it_will_place()
    {
        var h = new SchedulerHarness([TestArmies.Build("A", 2, 3), TestArmies.Build("B", 2, 1)], enforcement: Enforcement.Warn, rules: GrimdarkFutureRules.V351);
        h.Dice.Enqueue(6); h.Dice.Enqueue(1);
        h.Run();
        var pick = Assert.IsType<PieceSelection>(h.Open.Legal);
        Assert.Equal(AskQuestions.Deploy, h.Open.Question);
        Assert.Equal(pick.Eligible.Order(), pick.Standing!.Keys.Order());
        Assert.All(pick.Standing.Values, t => Assert.Equal(2, t.CoverNeeded));   // 3 models each: 2 is a majority
    }

    [Fact]
    public void Wrapping_rulesets_forward_it()
    {
        var (sim, unit) = Placed(RuleSets.Gf351.Id, [In(0)], TerrainDeclarations.Cover);
        Assert.Equal(["cover"], new WithSequences(GrimdarkFutureRules.V351).TerrainStanding(sim.State, sim.Engine.Properties)[unit.Id]);
        Assert.Equal(["cover"], FakeRules.Gf().TerrainStanding(sim.State, sim.Engine.Properties)[unit.Id]);
        Assert.Empty(((IGameRules)new StubRules()).TerrainStanding(sim.State, sim.Engine.Properties));
    }

    sealed class TermsComparer : IEqualityComparer<StandingTerms>
    {
        public bool Equals(StandingTerms? a, StandingTerms? b) => a is not null && b is not null && a.CoverVolumeIds.SequenceEqual(b.CoverVolumeIds)
            && a.CoverWholeBase == b.CoverWholeBase && a.CoverNeeded == b.CoverNeeded && a.DifficultVolumeIds.SequenceEqual(b.DifficultVolumeIds)
            && a.DangerousVolumeIds.SequenceEqual(b.DangerousVolumeIds);
        public int GetHashCode(StandingTerms t) => t.CoverNeeded;
    }
}
