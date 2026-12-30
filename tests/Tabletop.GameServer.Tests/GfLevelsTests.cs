using Tabletop.Content;
using Tabletop.Engine.Dispatch;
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
/// Terrain with levels, under strict. 3.6.1 p.12 Climbable: terrain "over 3” tall count as Impassable terrain, but any terrain piece that is up to 3” tall may be climbed as part
/// of a unit’s move (units may not end their move mid-climb)"; 3.5.1 p.11 Elevated and Age of Fantasy 3.6.1 p.12 say the same. The height an answer names decides the level.
/// </summary>
public class GfLevelsTests
{
    public static TheoryData<string> Editions => [RuleSets.Gf360Id, RuleSets.Gf351Id, RuleSets.Aof36Id];

    const TerrainDeclarations Wall = TerrainDeclarations.Impassable | TerrainDeclarations.BlocksLineOfSight;

    static TerrainPlacement Piece(double x, double y, double z, params Volume[] volumes) =>
        new(Guid.CreateVersion7(), VisualRef.OfBuiltin("piece"), new Point3(x, y, z), new Yaw(0), 1, [.. volumes.Select(v => new TerrainVolume(Guid.CreateVersion7(), v))]);

    static Volume Box(double width, double length, double bottom, double top, TerrainDeclarations d = TerrainDeclarations.None, VolumeKind kind = VolumeKind.Solid) =>
        new(kind, Footprint.Rect(width, length), new Point2(0, 0), new Yaw(0), bottom, top, d, null);

    /// <summary>A deck 6" wide, its top at 3": x 23..29, y 20..28.</summary>
    static TerrainPlacement Deck() => Piece(26, 24, 0, Box(6, 8, 2.75, 3));

    static Sim New(string edition, GameState state) => edition == RuleSets.Aof36Id ? Sim.Aof(state, 4, 4, 4, 4) : Sim.Gf(edition, state, 4, 4, 4, 4);

    static void Place(Sim sim, Guid model, double x, double y, double z = 0) => sim.Append([new ModelsMoved([At(sim, model, x, y, z)])]);

    static ModelRelocation At(Sim sim, Guid model, double x, double y, double z = 0) =>
        new(model, sim.Model(model).Location, new OnTable(new Placement(new Point3(x, y, z), new Yaw(0))));

    static AnswerBreachFound? Breach(Sim sim, params ModelRelocation[] moves) => RulesOf(sim).AnswerBreach(sim.State, sim.AskFor(Samples.Team1), new Destinations(moves));

    static GrimdarkFutureRules RulesOf(Sim sim) => (GrimdarkFutureRules)sim.State.Rules;

    static double Z(Sim sim, Guid model) => ((OnTable)sim.Model(model).Location).Placement.Position.Z;

    static Sim Acting(string edition, string action, TerrainPlacement[] terrain, (double X, double Y, double Z)[] at, out Unit unit, params PropertyInstance[] rules)
    {
        unit = Unit("A", "4+", "4+", rules, at.Length, []);
        var sim = New(edition, State([unit], [Unit("B", "4+", "4+", [], 1, [])], enforcement: Enforcement.Strict, terrain: terrain));
        for (var i = 0; i < at.Length; i++) Place(sim, unit.Models[i].Id, at[i].X, at[i].Y, at[i].Z);
        sim.Start(action == GfNames.Rush ? GfNames.RushSeq : GfNames.AdvanceSeq, new SequenceContext(unit.Id, [], [], action));
        return sim;
    }

    static void Goes(Sim sim, params ModelRelocation[] moves)
    {
        Assert.Null(Breach(sim, moves)?.Detail);
        Assert.IsType<Applied>(sim.Dispatch(new AnswerAsk(sim.AskFor(Samples.Team1).Id, new Destinations(moves)), Samples.P1, Samples.Team1));
        sim.Run();
        foreach (var m in moves) Assert.Equal(((OnTable)m.To).Placement.Position, ((OnTable)sim.Model(m.ModelId).Location).Placement.Position);
    }

    [Theory, MemberData(nameof(Editions))]
    public void The_height_sent_says_under_the_deck_or_on_it(string edition)
    {
        foreach (var z in new[] { 0.0, 3 })
        {
            var sim = Acting(edition, GfNames.Advance, [Deck()], [(20, 24, 0)], out var unit);
            Assert.Equal(3, ((MoveRegion)sim.AskFor(Samples.Team1).Legal).Climb);
            Goes(sim, At(sim, unit.Models[0].Id, 25, 24, z));
            Assert.Equal(z, Z(sim, unit.Models[0].Id));
        }
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_six_inch_step_is_refused_and_two_threes_are_not(string edition)
    {
        var tower = Piece(26, 24, 0, Box(6, 8, 5.75, 6));
        var sim = Acting(edition, GfNames.Rush, [tower], [(20, 24, 0)], out var unit);
        var breach = Breach(sim, At(sim, unit.Models[0].Id, 25, 24, 6));
        Assert.Equal(GfNames.MoveImpassableRule, breach?.Rule);
        Assert.EndsWith("would climb more than 3\" in one step", breach!.Detail);
        var stepped = Piece(26, 24, 0, Box(6, 8, 5.75, 6), new Volume(VolumeKind.Solid, Footprint.Rect(2, 8), new Point2(-4, 0), new Yaw(0), 2.75, 3, TerrainDeclarations.None, null));
        sim = Acting(edition, GfNames.Rush, [stepped], [(20, 24, 0)], out unit);
        Goes(sim, At(sim, unit.Models[0].Id, 25, 24, 6));
    }

    /// <summary>Deployment and other hand placements: a base that hangs off a floor or stands on a wall thinner than itself is a "physically impossible location".</summary>
    [Theory, MemberData(nameof(Editions))]
    public void A_model_is_not_placed_by_hand_where_nothing_holds_its_whole_base(string edition)
    {
        var sim = Acting(edition, GfNames.Advance, [Deck(), Piece(40, 24, 0, Box(0.4, 6, 0, 2.4, Wall)), Piece(50, 24, 0, Box(6, 6, 0, 8, Wall)), Piece(60, 24, 0, Box(6, 6, 0, 2))], [(20, 24, 0)], out var unit);
        string? Placed(double x, double z) => RulesOf(sim).PlacementBreach(sim.State, [At(sim, unit.Models[0].Id, x, 24, z)])?.Detail;
        Assert.Null(Placed(26, 3));
        Assert.Null(Placed(26, 0));                                                        // beneath the deck
        Assert.EndsWith("would stand partly off a floor", Placed(23.13, 3));
        Assert.EndsWith("would stand partly off a floor", Placed(40, 2.4));
        Assert.Null(Placed(50, 8));                                                        // a building's flat roof
        Assert.Null(Placed(57.2, 2));                                                      // the edge of a hill
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_model_may_not_end_partly_off_a_floor(string edition)
    {
        foreach (var flying in new[] { false, true })
        {
            var sim = Acting(edition, GfNames.Advance, [Deck()], [(20, 24, 0)], out var unit, flying ? [P("Flying")] : []);
            Assert.EndsWith("would end its move partly off a floor", Breach(sim, At(sim, unit.Models[0].Id, 23.13, 24, 3))?.Detail);
        }
    }

    [Theory, MemberData(nameof(Editions))]
    public void Turning_up_onto_the_deck_overhead_is_a_move_of_its_own(string edition)
    {
        var sim = Acting(edition, GfNames.Advance, [Deck()], [(26, 24, 0)], out var unit);
        Assert.Equal(GfNames.MoveAllowanceRule, Breach(sim, At(sim, unit.Models[0].Id, 26, 24, 3))?.Rule);                 // out by the edge and back is over 6"
        Assert.Null(Breach(sim, At(sim, unit.Models[0].Id, 26, 24)));
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_hut_on_a_deck_is_passed_beneath_and_never_stood_on(string edition)
    {
        var hut = Piece(26, 24, 3, Box(4, 3, 0, 3, Wall));
        foreach (var flying in new[] { false, true })
        {
            var sim = Acting(edition, GfNames.Rush, [Deck(), hut], [(20, 24, 0)], out var unit, flying ? [P("Flying")] : []);
            Assert.Equal(GfNames.MoveImpassableRule, Breach(sim, At(sim, unit.Models[0].Id, 26, 24, 6))?.Rule);
            Goes(sim, At(sim, unit.Models[0].Id, 26, 24));
        }
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_flying_model_lands_on_a_six_inch_deck(string edition)
    {
        var sim = Acting(edition, GfNames.Advance, [Piece(26, 24, 0, Box(6, 8, 5.75, 6))], [(20, 24, 0)], out var unit, P("Flying"));
        Assert.Null(((MoveRegion)sim.AskFor(Samples.Team1).Legal).Climb);
        Goes(sim, At(sim, unit.Models[0].Id, 25, 24, 6));
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_storey_wall_beneath_a_floor_does_not_refuse_a_landing_on_it(string edition)
    {
        var ruin = Piece(26, 24, 0, Box(6, 8, 2.75, 3), Box(0.4, 8, 0, 3, Wall));
        var sim = Acting(edition, GfNames.Advance, [ruin], [(24.5, 24, 3)], out var unit);
        Goes(sim, At(sim, unit.Models[0].Id, 26, 24, 3));
        sim = Acting(edition, GfNames.Advance, [ruin], [(24.5, 24, 0)], out unit);
        Assert.Equal(GfNames.MoveImpassableRule, Breach(sim, At(sim, unit.Models[0].Id, 27.5, 24))?.Rule);                 // the storey itself has a wall through it
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_charge_reaches_a_target_on_a_deck(string edition)
    {
        var (charger, target) = (Unit("C", "4+", "4+", [], 1, [], Melee("Fist", 1)), Unit("T", "4+", "4+", [], 1, [], Melee("Fist", 1)));
        var sim = New(edition, State([charger], [target], enforcement: Enforcement.Strict, terrain: [Deck()]));
        Place(sim, charger.Models[0].Id, 16, 24); Place(sim, target.Models[0].Id, 26, 24, 3);
        Assert.Contains(target.Id, GfMelee.ChargeTargets(sim.State, sim.Engine.Properties, charger.Id));
        sim.Start(GfNames.ChargeSeq, new SequenceContext(charger.Id, [], [], GfNames.Charge));
        sim.Answer(Samples.Team1, new SelectedPieces([target.Id]));
        Goes(sim, At(sim, charger.Models[0].Id, 24.74, 24, 3));
    }

    [Theory, MemberData(nameof(Editions))]
    public void Dangerous_ground_beneath_a_deck_tests_nobody_on_it(string edition)
    {
        var pit = Piece(26, 24, 0, Box(3, 8, 0, 0.5, TerrainDeclarations.Dangerous, VolumeKind.Area));
        foreach (var (z, tests) in new[] { (3.0, 0), (0.0, 1) })
        {
            var sim = Acting(edition, GfNames.Advance, [Deck(), pit], [(24, 24, z)], out var unit);
            Goes(sim, At(sim, unit.Models[0].Id, 28, 24, z));
            Assert.Equal(tests, sim.Emitted.OfType<SequenceStarted>().Count(s => s.Sequence.StartsWith(GfNames.DangerousTerrain)));
        }
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_unit_half_on_a_deck_is_in_coherency(string edition)
    {
        var sim = Acting(edition, GfNames.Advance, [Deck()], [(20, 24, 0), (20, 26, 0)], out var unit);
        Goes(sim, At(sim, unit.Models[0].Id, 23.7, 24, 3), At(sim, unit.Models[1].Id, 22.3, 24));
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_model_on_a_sliver_of_a_hill_still_moves_off_it(string edition)
    {
        var hill = Piece(26, 24, 0, Box(6, 8, 0, 3));
        var sim = Acting(edition, GfNames.Advance, [hill, Piece(26, 32, 0, Box(6, 6, 2.75, 3))], [(22.4, 24, 3)], out var unit);
        Goes(sim, At(sim, unit.Models[0].Id, 20, 24));
    }

    [Theory, MemberData(nameof(Editions))]
    public void Under_a_unit_on_a_walkway_the_ground_is_open(string edition)
    {
        var (unit, guard) = (Unit("A", "4+", "4+", [], 1, []), Unit("G", "4+", "4+", [], 3, []));
        var sim = New(edition, State([unit], [guard], enforcement: Enforcement.Strict, terrain: [Deck()]));
        Place(sim, unit.Models[0].Id, 21, 24);
        for (var i = 0; i < 3; i++) Place(sim, guard.Models[i].Id, 26, 22.5 + 1.5 * i, 3);
        sim.Start(GfNames.RushSeq, new SequenceContext(unit.Id, [], [], GfNames.Rush));
        Assert.Equal(GfNames.MoveSeparationRule, Breach(sim, At(sim, unit.Models[0].Id, 24, 24, 3))?.Rule);
        Goes(sim, At(sim, unit.Models[0].Id, 31, 24));
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_transport_on_a_deck_lets_its_unit_out_on_the_deck_or_off_it(string edition)
    {
        var (a, t) = (Unit("A", "4+", "4+", [], 1, []), Unit("T", "4+", "4+", [], 1, []));
        var sim = New(edition, State([a], [t], terrain: [Deck()]));
        var (rider, truck) = (a.Models[0].Id, t.Models[0].Id);
        Place(sim, truck, 26, 24, 3);
        bool Out(double x, double z) => GfMoves.ExitPlacement(sim.State, rider, truck, new Placement(new Point3(x, 24, z), new Yaw(0)), GfNames.ExitWithin) is not null;
        Assert.True(Out(24, 3));
        Assert.True(Out(24, 0));
        Assert.False(Out(23.1, 3));
    }

    [Theory, MemberData(nameof(Editions))]
    public void An_open_walkway_gives_no_cover_from_a_shooter_on_it_and_some_from_the_ground(string edition)
    {
        var (shooter, target) = (Unit("S", "4+", "4+", [], 1, []), Unit("T", "4+", "4+", [], 1, []));
        var walkway = Piece(26, 24, 0, Box(14, 4, 2.75, 3, TerrainDeclarations.BlocksLineOfSight));
        var sim = New(edition, State([shooter], [target], terrain: [walkway]));
        var (from, to) = (shooter.Models[0].Id, target.Models[0].Id);
        Place(sim, to, 31, 24, 3);
        Place(sim, from, 21, 24, 3);
        Assert.Empty(Battlefield.ModelsBehindSightBlockers(sim.State, target.Id, [from]));
        Place(sim, from, 10, 24);
        Assert.Equal([to], Battlefield.ModelsBehindSightBlockers(sim.State, target.Id, [from]));
    }

    [Theory, MemberData(nameof(Editions))]
    public void The_walls_of_a_ruin_give_cover_from_outside_it_and_none_against_who_shoots_from_inside(string edition)
    {
        // The ruin is x 21..31, y 20..28. The edge of its window, at x 26.1, hides part of a target straight ahead at (26, 34).
        var ruin = Piece(26, 24, 0, Box(10, 8, 0, 7, TerrainDeclarations.Cover, VolumeKind.Area), Box(2, 0.4, 0, 7, Wall) with { Offset = new Point2(1.1, 3) });
        foreach (var (y, screened) in new[] { (24.0, false), (18, true) })
        {
            var shooter = Unit("A", "4+", "4+", [], 1, []); var target = Unit("B", "4+", "4+", [], 1, []);
            var sim = New(edition, State([shooter], [target], enforcement: Enforcement.Strict, terrain: [ruin]));
            Place(sim, shooter.Models[0].Id, 26, y); Place(sim, target.Models[0].Id, 26, 34);
            Assert.Equal((true, screened), Sight.From(sim.State, shooter.Id).Look(shooter.Models[0].Id, target.Models[0].Id));
            Assert.Equal(screened, GfRolls.InCover(sim.State, target.Id, [shooter.Models[0].Id], ignoresSightObstructions: false));
        }
    }
}
