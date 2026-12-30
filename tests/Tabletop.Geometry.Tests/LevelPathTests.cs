namespace Tabletop.Geometry.Tests;

/// <summary>Moves over terrain with levels (Climb): under a deck, onto and off it, between decks, and what blocks on which level.</summary>
public class LevelPathTests
{
    static readonly TableSize Table = new(48, 48);
    static readonly Climb Step = new(3);

    /// <summary>A deck about (20, 20): 0.25" thick, its top at `top`.</summary>
    static WorldVolume Deck(double width = 7, double length = 7, double top = 3, double x = 20, double y = 20, double yaw = 0) => Fx.Box(x, y, width, length, top - 0.25, top, yaw: yaw);

    static WorldVolume Wall(double x, double y, double width, double length, double bottom, double top) =>
        Fx.Box(x, y, width, length, bottom, top, d: TerrainDeclarations.Impassable | TerrainDeclarations.BlocksLineOfSight);

    static MoveCheck Check(PlacedModel start, Point2 to, IReadOnlyList<WorldVolume> terrain, double? level = null, double allowance = 12, IReadOnlyList<PlacedModel>? models = null, MoveUnits? units = null,
        MoveJump? jump = null)
    {
        List<WorldVolume> Of(TerrainDeclarations d) => [.. terrain.Where(v => v.Volume.Declarations.HasFlag(d))];
        return Movement.Check(start, to, allowance, Of(TerrainDeclarations.Impassable), Of(TerrainDeclarations.Difficult), 6, Table, models, terrain, Of(TerrainDeclarations.Dangerous), units: units, jump: jump,
            climb: Step with { To = level });
    }

    static void Goes(MoveCheck move, double length, double level)
    {
        Assert.True(move.WithinAllowance && !move.CrossesImpassable && !move.CrossesModels, $"{move}");
        Assert.Equal(length, move.Distance, 0.05);
        Assert.Equal(level, move.Level!.Value, 6);
        Assert.Equal(level, move.Track!.Points[^1].Z, 6);
    }

    static void NoWay(MoveCheck move) => Assert.False(move.WithinAllowance && !move.CrossesImpassable, $"{move}");

    [Fact] public void Walks_under_a_deck() => Goes(Check(Fx.Model(14, 20), new(26, 20), [Deck()], 0), 12, 0);

    [Fact]
    public void Ends_under_a_deck()
    {
        Goes(Check(Fx.Model(14, 20), new(20, 20), [Deck()], 0), 6, 0);
        Goes(Check(Fx.Model(14, 20), new(23.3, 20), [Deck()], 0), 9.3, 0);                 // half out from under it
    }

    [Fact]
    public void Climbs_over_the_edge()
    {
        var up = Check(Fx.Model(14, 20), new(20, 20), [Deck()], 3);
        Goes(up, 6, 3);
        Assert.Equal([new(14, 20, 0), new(16.5, 20, 0), new(16.5, 20, 3), new(20, 20, 3)], up.Track!.Points.Select(p => new Point3(Math.Round(p.X, 3), Math.Round(p.Y, 3), p.Z)));
        Goes(Check(Fx.Model(20, 20, 3), new(14, 20), [Deck()], 0), 6, 0);
        Goes(Check(Fx.Model(20, 20, 3), new(22, 21), [Deck()], 3), Math.Sqrt(5), 3);
        Goes(Check(Fx.Model(14, 18), new(20, 20), [Deck(yaw: 30)], 3), Math.Sqrt(40), 3);
        Goes(Check(Fx.Model(14, 20), new(20, 20), [Deck()], 3, allowance: 6), 6, 3);
    }

    [Fact]
    public void From_under_to_on_top_goes_out_and_back()
    {
        Goes(Check(Fx.Model(20, 20), new(20, 20), [Deck()], 3), 7, 3);
        Goes(Check(Fx.Model(20, 20, 3), new(20, 20), [Deck()], 0), 7, 0);
        NoWay(Check(Fx.Model(20, 20), new(20, 20), [Deck()], 3, allowance: 6.9));
        Goes(Check(Fx.Model(20, 20), new(20, 20), [Deck()], 0), 0, 0);
    }

    [Fact]
    public void A_step_over_three_inches_is_no_way()
    {
        Goes(Check(Fx.Model(14, 20), new(20, 20), [Deck(top: 3)], 3), 6, 3);
        NoWay(Check(Fx.Model(14, 20), new(20, 20), [Deck(top: 3.1)], 3.1));
        NoWay(Check(Fx.Model(20, 20, 3.1), new(14, 20), [Deck(top: 3.1)], 0));
    }

    [Fact]
    public void Two_steps_reach_the_tower_top()
    {
        // The lower deck stands 2" out in front (y down) of the upper one, their backs flush.
        WorldVolume[] tower = [Deck(4.5, 6.5, 3), Deck(4.5, 4.5, 6, y: 21)];
        Goes(Check(Fx.Model(20, 14), new(20, 21), tower, 6), 7, 6);
        Goes(Check(Fx.Model(20, 21, 6), new(20, 14), tower, 0), 7, 0);
        NoWay(Check(Fx.Model(20, 26), new(20, 21), tower, 6, allowance: 7));               // the lower deck gives no foothold behind
        NoWay(Check(Fx.Model(15, 22), new(20, 22), tower, 6, allowance: 6));               // nor at the side
        var round = Check(Fx.Model(15, 21), new(20, 21), tower, 6, allowance: 12);
        Assert.True(round.WithinAllowance && round.Distance > 6, $"{round}");              // but round to the front it goes
        Goes(Check(Fx.Model(20, 26), new(20, 21), tower, 3), 5, 3);
    }

    [Fact]
    public void Steps_from_a_deck_to_a_higher_one_beside_it()
    {
        WorldVolume[] stair = [Deck(4, 4, 3), Deck(4, 4, 6, x: 24)];
        Goes(Check(Fx.Model(20, 20, 3), new(24, 20), stair, 6), 4, 6);
        Goes(Check(Fx.Model(16, 20), new(24, 20), stair, 6), 8, 6);
        NoWay(Check(Fx.Model(28, 20), new(24, 20), stair, 6, allowance: 6));
    }

    [Fact]
    public void Crosses_a_joint_and_no_wider_gap_on_top()
    {
        // At 6" there is no way down and up again.
        Goes(Check(Fx.Model(20, 20, 6), new(27.2, 20), [Deck(top: 6), Deck(top: 6, x: 27.2)], 6), 7.2, 6);
        Goes(Check(Fx.Model(20, 20, 6), new(26.8, 21), [Deck(top: 6), Deck(top: 6, x: 26.8)], 6), Math.Sqrt(6.8 * 6.8 + 1), 6);
        NoWay(Check(Fx.Model(20, 20, 6), new(27.4, 20), [Deck(top: 6), Deck(top: 6, x: 27.4)], 6));
    }

    [Fact]
    public void Turns_the_corner_of_two_decks()
    {
        WorldVolume[] ell = [Deck(8, 4, 6), Deck(4, 8, 6, x: 22, y: 26)];                    // the inside corner at (20, 22)
        var turn = Check(Fx.Model(17, 20, 6), new(22, 27), ell, 6);
        var round = new Point2(17, 20).DistanceTo(new(20, 22)) + new Point2(20, 22).DistanceTo(new(22, 27));
        Goes(turn, turn.Distance, 6);
        Assert.InRange(turn.Distance, round - 0.12, round + 0.01);                         // the joint lets it cut the corner a little
    }

    [Fact]
    public void Never_through_a_deck_from_under_its_edge()
    {
        // Under a deck walled all round but far off: up is out through the gap, not through the floor.
        WorldVolume[] room = [Deck(), Wall(16.4, 20, 0.2, 7.2, 0, 6), Wall(20, 16.4, 7.2, 0.2, 0, 6), Wall(20, 23.6, 7.2, 0.2, 0, 6)];
        Goes(Check(Fx.Model(18, 20), new(18, 20), room, 3), 11, 3);
    }

    [Fact] public void A_wall_overhead_does_not_block() => Goes(Check(Fx.Model(14, 20), new(26, 20), [Wall(20, 20, 4, 4, 3, 6)], 0), 12, 0);

    [Fact]
    public void Through_a_doorway_not_the_wall()
    {
        WorldVolume[] wall = [Wall(20, 10, 0.4, 18, 0, 6), Wall(20, 30, 0.4, 18, 0, 6), Wall(20, 20, 0.4, 2, 2.5, 6)];    // a 2" doorway at y 19..21
        Goes(Check(Fx.Model(16, 20), new(24, 20), wall, 0), 8, 0);
        var round = Check(Fx.Model(16, 25), new(24, 25), wall, 0, allowance: 14);
        Assert.True(round.WithinAllowance && round.Distance > 10, $"{round}");
        NoWay(Check(Fx.Model(16, 25), new(24, 25), wall, 0, allowance: 9));
        NoWay(Check(Fx.Model(16, 20, height: 2.6), new(24, 20), wall, 0));                 // too tall for the lintel
    }

    [Fact]
    public void A_tall_model_goes_round()
    {
        // Too high to climb, so the way is beneath or round.
        WorldVolume[] deck = [Fx.Box(20, 20, 7, 7, 2.75, 3.1)];
        Goes(Check(Fx.Model(14, 20, height: 2.7), new(26, 20), deck, 0, allowance: 20), 12, 0);
        var round = Check(Fx.Model(14, 20, height: 2.8), new(26, 20), deck, 0, allowance: 20);
        Assert.True(round.WithinAllowance && round.Distance > 13 && round.Level == 0, $"{round}");
        NoWay(Check(Fx.Model(14, 20, height: 2.8), new(20, 20), deck, 0, allowance: 20));
    }

    [Fact]
    public void A_tall_model_climbs_a_deck_it_cannot_go_under()
    {
        Goes(Check(Fx.Model(14, 20, height: 4), new(20, 20), [Deck()], 3), 6, 3);
        Goes(Check(Fx.Model(20, 20, 3, height: 4), new(14, 20), [Deck()], 0), 6, 0);
        Goes(Check(Fx.Model(14, 20, height: 4), new(20, 20), [Deck()], 0), 6, 3);           // no room beneath: on top is the level there is
    }

    [Fact]
    public void A_hill_beside_a_deck_is_a_step_up()
    {
        WorldVolume[] both = [Deck(), Fx.Box(14.5, 20, 4, 4, 0, 2)];
        Goes(Check(Fx.Model(14, 20, 2), new(20, 20), both, 3), 6, 3);
        Goes(Check(Fx.Model(20, 20, 3), new(14, 20), both, 2), 6, 2);
        WorldVolume[] high = [Deck(top: 5), Fx.Box(14.5, 20, 4, 4, 0, 2)];
        Goes(Check(Fx.Model(10, 20), new(20, 20), high, 5), 10, 5);
        NoWay(Check(Fx.Model(20, 10), new(20, 20), high, 5, allowance: 10));
    }

    [Fact]
    public void A_ramp_leads_up_its_length()
    {
        var ramp = Enumerable.Range(0, 12).Select(i => Fx.Box(10.75 + i * 0.5, 20, 0.5, 3, 0, 0.25 * (i + 1))).ToList();    // up from x 10.5 to a deck at 16.5
        Goes(Check(Fx.Model(8, 20), new(20, 20), [Deck(), .. ramp], 3), 12, 3);
        Goes(Check(Fx.Model(8, 20), new(13.5, 20), [Deck(), .. ramp], 1.75), 5.5, 2);                   // its uphill edge on the eighth slice
    }

    [Fact]
    public void A_solid_over_the_step_is_a_wall_unless_it_is_stood_on()
    {
        WorldVolume block = Fx.Box(14, 20, 3, 3, 0, 4), deck = Deck(x: 24);
        var round = Check(Fx.Model(10, 20), new(18, 20), [block, deck], 0, allowance: 14);
        Assert.True(round.WithinAllowance && round.Distance > 8.5, $"{round}");
        NoWay(Check(Fx.Model(10, 20), new(14, 20), [block, deck], 4));
        Goes(Check(Fx.Model(14, 20, 4), new(18, 20), [block, deck], 0), 4, 0);
    }

    [Fact]
    public void A_hill_on_a_deck_stands_on_that_deck()
    {
        WorldVolume[] both = [Deck(), Fx.Box(21, 20, 2, 2, 0, 1, z: 3)];
        Goes(Check(Fx.Model(14, 20), new(21, 20), both, 4), 7, 4);
        Goes(Check(Fx.Model(14, 20), new(21, 20), both, 0), 7, 0);
    }

    [Fact]
    public void A_hut_on_a_deck_leaves_the_ground_beneath_open()
    {
        WorldVolume[] both = [Deck(), Fx.Box(21, 20, 4, 3, 0, 3, d: TerrainDeclarations.Impassable, z: 3)];
        Goes(Check(Fx.Model(14, 20), new(21, 20), both, 0), 7, 0);
        NoWay(Check(Fx.Model(14, 20), new(21, 20), both[1..], 6));
        Assert.Equal(0, Check(Fx.Model(14, 20), new(21, 20), both, 6).Level!.Value);        // the roof and the deck in it are no level
    }

    [Fact]
    public void Models_block_on_their_own_level_only()
    {
        PlacedModel above = Fx.Model(17.3, 20, 3), beneath = Fx.Model(18, 20);
        Goes(Check(Fx.Model(14, 20), new(20, 20), [Deck()], 0, models: [above]), 6, 0);
        Assert.True(Check(Fx.Model(14, 20), new(20, 20), [Deck()], 3, models: [above]).Distance > 6.2);
        Assert.True(Check(Fx.Model(14, 20), new(20, 20), [Deck()], 0, models: [beneath]).Distance > 6.2);
        Goes(Check(Fx.Model(14, 20), new(20, 20), [Deck()], 3, models: [beneath]), 6, 3);
    }

    [Fact]
    public void A_unit_on_two_levels_leaves_the_ground_between_open()
    {
        Guid own = Guid.NewGuid(), other = Guid.NewGuid();
        // Three on the deck's near end, one on the ground past its far end: a hull over them all would close the way beneath.
        PlacedModel[] unit = [Fx.Model(18, 18.5, 3), Fx.Model(18, 20, 3), Fx.Model(18, 21.5, 3), Fx.Model(26, 20)];
        var units = new MoveUnits([.. unit.Select(_ => other)], own);
        Goes(Check(Fx.Model(21, 14), new(21, 26), [Deck()], 0, models: unit, units: units), 12, 0);
        var met = Check(Fx.Model(20, 20, 3), new(17.2, 20), [Deck()], 3, allowance: 2.9, models: unit, units: units);
        Assert.True(met.CrossesModels);
        Assert.Equal(other, met.Unit);
    }

    [Fact]
    public void Dangerous_ground_beneath_a_deck_is_not_entered_on_top()
    {
        var pit = Fx.Box(20, 20, 3, 9, 0, 0.5, VolumeKind.Area, TerrainDeclarations.Dangerous);
        WorldVolume[] both = [Deck(), pit];
        PlacedModel ground = Fx.Model(14, 20), top = Fx.Model(17.5, 20, 3);
        var under = Check(ground, new(26, 20), both, 0);
        Goes(under, 12, 0);
        Assert.Empty(Movement.VolumesOnPath(ground, under, [pit]));                         // it goes over the deck, for no more
        var over = Check(top, new(22.5, 20), both, 3);
        Goes(over, 5, 3);
        Assert.Empty(Movement.VolumesOnPath(top, over, [pit]));
        var into = Check(ground, new(20, 20), both, 0);
        Assert.Equal([pit.Id], Movement.VolumesOnPath(ground, into, [pit]));
    }

    [Fact]
    public void A_difficult_wood_caps_only_the_level_it_is_on()
    {
        var wood = Fx.Box(20, 20, 4.5, 7, 0, 2, VolumeKind.Area, TerrainDeclarations.Difficult);
        Goes(Check(Fx.Model(12, 20), new(20, 20), [Deck(), wood], 3, allowance: 9), 8, 3);
        NoWay(Check(Fx.Model(12, 20), new(20, 20), [Deck(7, 7), wood], 0, allowance: 9));
        var there = Check(Fx.Model(15, 20), new(20, 20), [Deck(), wood], 0, allowance: 9);
        Goes(there, 5, 0);
        Assert.True(there.EntersDifficult);
        Assert.Equal(6, there.EffectiveAllowance);
    }

    [Fact]
    public void A_base_ends_nowhere_part_off_a_deck()
    {
        // Half off the deck there is only the ground: asked for the deck, it is the ground that is given.
        Assert.Equal(0, Check(Fx.Model(14, 20), new(17, 20), [Deck()], 3).Level!.Value);
        var reach = MoveReach.Build(Fx.Model(14, 20), 12, [], [], null, Table, surfaces: [Deck()], climb: Step);
        Assert.Equal([0.0], reach.LevelsAt(new(17, 20)));
        Assert.Equal([0.0, 3.0], reach.LevelsAt(new(20, 20)));
        Assert.Empty(reach.LevelsAt(new(27, 20)));
    }

    [Fact]
    public void A_model_half_off_a_deck_may_move_either_way()
    {
        var start = Fx.Model(16.3, 20, 3);                                                 // its centre past the edge at 16.5
        Goes(Check(start, new(20, 20), [Deck()], 3), 3.7, 3);
        Goes(Check(start, new(12, 20), [Deck()], 0), 4.3, 0);
        var sliver = Fx.Model(16.7 - 0.4, 20, 2);                                          // on a hill by a sliver, a deck near
        Goes(Check(sliver, new(12, 20), [Fx.Box(20, 20, 7.2, 7, 0, 2), Deck(x: 28)], 0), 4.3, 0);
    }

    [Fact]
    public void A_jump_lands_on_any_level_and_walks_on()
    {
        var over = Check(Fx.Model(12, 20), new(20, 20), [Deck(top: 6)], 6, jump: new(new(14, 20), new(19, 20)));
        Goes(over, 3, 6);
        Assert.Equal(1, over.Jump);
        NoWay(Check(Fx.Model(12, 20), new(20, 20), [Deck(top: 6)], 6, jump: new(new(12, 20), new(16, 20))));       // down short of it, with 6" to climb
        var reach = MoveReach.Build(Fx.Model(12, 20), 6, [], [], null, Table, surfaces: [Deck(top: 6)], jump: new JumpTerms(6), climb: Step);
        Assert.Equal([0.0, 6.0], reach.LevelsAt(new(20, 20)));
        Assert.True(reach.Reaches(new(20, 20), level: 6));
        Assert.Equal(MoveBand.Jump, reach.BandAt(new(20, 20), level: 6));
        var way = reach.Route(new(20, 20), level: 6);
        Assert.NotNull(way.Jump);
        Assert.Equal(6.0, way.Level);
        Goes(Check(Fx.Model(12, 20), new(20, 20), [Deck(top: 6)], 6, allowance: 6, jump: new(way.Points[way.Jump!.Value], way.Points[way.Jump!.Value + 1])), way.Distance, 6);
    }
}
