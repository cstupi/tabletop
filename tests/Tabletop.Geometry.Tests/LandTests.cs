namespace Tabletop.Geometry.Tests;

/// <summary>Held pieces lift over spec → Lifted and Landing: straight to the target, drawn over what is under it, landed at the nearest clear spot.</summary>
public class LandTests
{
    static readonly WorldVolume Wall = Fx.Box(10, 10, 0.5, 20, 0, 6);                     // x 9.75..10.25, y 0..20
    static readonly WorldVolume Hill = Fx.Box(12, 12, 6, 6, 0, 2);                       // x and y 9..15, top 2
    static PlacedModel At(Point3 p) => Fx.Model(p.X, p.Y, p.Z);

    [Fact] public void A_free_spot_is_landed_on_as_it_is() => Assert.Equal(new Point3(5, 5, 0), Collision.Land(Fx.Model(0, 0), new(5, 5), [], [], []));

    [Fact]
    public void A_spot_on_a_base_lands_at_the_nearest_clear_spot()
    {
        var other = Fx.Model(5, 5);
        var end = Collision.Land(Fx.Model(0, 0), new(5, 5), [other], [], []);
        Assert.False(Overlap.Bases(At(end), other));
        Assert.True(end.Horizontal.DistanceTo(new Point2(5, 5)) <= 1.5 + 1e-9, $"at {end}");
    }

    [Fact]
    public void A_spot_in_a_wall_lands_beside_it()
    {
        var end = Collision.Land(Fx.Model(0, 0), new(10, 10), [], [Wall], [Wall]);
        Assert.True(Math.Abs(end.X - 10) >= 0.25 + 0.63 - 1e-3, $"at {end}");
        Assert.True(end.Horizontal.DistanceTo(new Point2(10, 10)) <= 1 + 1e-9, $"at {end}");
    }

    [Fact] public void A_model_on_another_storey_does_not_move_the_landing() =>
        Assert.Equal(new Point3(5, 5, 0), Collision.Land(Fx.Model(0, 0), new(5, 5), [Fx.Model(5, 5, z: 4)], [], []));

    [Fact]
    public void The_landing_rests_on_its_highest_open_surface()
    {
        Assert.Equal(new Point3(12, 12, 2), Collision.Land(Fx.Model(0, 0), new(12, 12), [], [], [Hill]));
        var deck = Fx.Box(30, 10, 8, 4, 3, 4);
        Assert.Equal(new Point3(30, 10, 4), Collision.Land(Fx.Model(0, 0), new(30, 10), [], [], [deck]));
    }

    [Fact]
    public void Only_allowed_spots_are_candidates()
    {
        var end = Collision.Land(Fx.Model(0, 0), new(5, 5), [Fx.Model(5, 5)], [], [], p => p.X <= 4);
        Assert.True(end.X <= 4, $"at {end}");
    }

    [Fact]
    public void A_group_lands_in_drag_order()
    {
        var ends = Collision.Land([(Fx.Model(0, 0), new Point2(5, 5), null), (Fx.Model(0, 2), new Point2(5, 5), null)], [], [], []);
        Assert.Equal(new Point3(5, 5, 0), ends[0]);
        Assert.False(Overlap.Bases(At(ends[0]), At(ends[1])));
    }

    // Fx.Model's base is 1.26" across: centres 2.26" apart are bases 1" apart.
    static readonly Guid Enemy = Guid.CreateVersion7();
    static LandGap Gap(PlacedModel? start, double? farthest = null, params PlacedModel[] others) => new(1, [start], [.. others.Select(o => new UnitBody(Enemy, o))], farthest is { } f ? [f] : null);
    static Point3 Landed(PlacedModel from, Point2 to, PlacedModel other, LandGap? gap, Func<Point3, bool>? within = null) =>
        Collision.Land([(from, to, within)], [other], [], [], gap: gap)[0];

    [Fact]
    public void A_landing_too_close_to_another_unit_moves_to_the_nearest_spot_that_keeps_the_gap()
    {
        var other = Fx.Model(10, 10);
        var end = Landed(Fx.Model(20, 10), new(11.5, 10), other, Gap(Fx.Model(20, 10), null, other));
        Assert.True(Distance.BodyToBody(At(end), other) >= 1 - 1e-6, $"at {end}");
        Assert.InRange(end.Horizontal.DistanceTo(new Point2(11.5, 10)), 0.76 - 1e-6, 0.76 + 0.3);
    }

    [Fact]
    public void A_landing_that_keeps_the_gap_stays_where_it_was_dropped()
    {
        var other = Fx.Model(10, 10);
        Assert.Equal(new Point3(12.3, 10, 0), Landed(Fx.Model(20, 10), new(12.3, 10), other, Gap(Fx.Model(20, 10), null, other)));
    }

    [Fact]
    public void A_unit_the_model_began_within_the_gap_of_is_not_kept_from()
    {
        var other = Fx.Model(10, 10); var start = Fx.Model(11.8, 10);
        Assert.Equal(new Point3(11.5, 10, 0), Landed(start, new(11.5, 10), other, Gap(start, null, other)));
    }

    [Fact]
    public void Where_no_spot_keeps_the_gap_it_lands_as_without_one()
    {
        var other = Fx.Model(10, 10); var from = Fx.Model(20, 10);
        bool Near(Point3 p) => p.Horizontal.DistanceTo(new Point2(10, 10)) <= 2;
        Assert.Equal(Landed(from, new(10.5, 10), other, null, Near), Landed(from, new(10.5, 10), other, Gap(from, null, other), Near));
    }

    [Fact]
    public void In_a_crowd_with_no_such_spot_near_it_lands_as_without_a_gap()
    {
        var crowd = (from i in Enumerable.Range(0, 9) from j in Enumerable.Range(0, 9) select Fx.Model(10 + i * 2.6, 10 + j * 2.6)).ToArray();   // room between bases, none 1" off
        var from = Fx.Model(5, 20);
        Point3 Land(LandGap? gap) => Collision.Land([(from, new Point2(20.4, 20.4), null)], crowd, [], [], gap: gap)[0];
        Assert.Equal(Land(null), Land(Gap(from, null, crowd)));
    }

    [Fact]
    public void The_gap_moves_no_model_past_its_reach()
    {
        var other = Fx.Model(10, 10); var start = Fx.Model(5.5, 10);   // at its 6" the drop is past the enemy: the nearest gap spot is farther still
        var free = Landed(start, new(11.5, 10), other, Gap(start, null, other));
        Assert.True(free.Horizontal.DistanceTo(new Point2(5.5, 10)) > 6);
        var held = Landed(start, new(11.5, 10), other, Gap(start, 6, other));
        Assert.True(held.Horizontal.DistanceTo(new Point2(5.5, 10)) <= 6 + 1e-6, $"at {held}");
        Assert.True(Distance.BodyToBody(At(held), other) >= 1 - 1e-6, $"at {held}");
    }

    /// <summary>A Hero that may jump and a model that may not, dropped on either side of the same enemy: each is held to its own reach.</summary>
    [Fact]
    public void The_gap_holds_each_model_of_a_drag_to_its_own_reach()
    {
        var other = Fx.Model(20, 10);
        PlacedModel?[] starts = [Fx.Model(7, 10), Fx.Model(20, 21)];
        IReadOnlyList<Point3> Land(double[]? farthest) => Collision.Land([(starts[0]!.Value, new Point2(18.4, 10), null), (starts[1]!.Value, new Point2(20, 11.6), null)], [other], [], [],
            gap: new LandGap(1, starts, [new UnitBody(Enemy, other)], farthest));
        var free = Land(null);
        Assert.True(free[0].Horizontal.DistanceTo(new Point2(7, 10)) > 10 && free[1].Horizontal.DistanceTo(new Point2(20, 21)) > 8);
        Assert.Equal(free, Land([18, 12]));
        var held = Land([18, 8]);
        Assert.Equal(free[0], held[0]);
        Assert.True(held[1].Horizontal.DistanceTo(new Point2(20, 21)) <= 8 + 1e-6, $"at {held[1]}");
    }

    [Fact]
    public void A_group_keeps_the_gap_and_its_own_bases()
    {
        var other = Fx.Model(10, 10);
        PlacedModel?[] starts = [Fx.Model(20, 9), Fx.Model(20, 11), Fx.Model(21.5, 10)];
        var ends = Collision.Land([(starts[0]!.Value, new Point2(11.4, 9.3), null), (starts[1]!.Value, new Point2(11.4, 10.7), null), (starts[2]!.Value, new Point2(12.9, 10), null)], [other], [], [],
            gap: new LandGap(1, starts, [new UnitBody(Enemy, other)]));
        foreach (var e in ends) Assert.True(Distance.BodyToBody(At(e), other) >= 1 - 1e-6, $"at {e}");
        Assert.False(Overlap.Bases(At(ends[0]), At(ends[1])) || Overlap.Bases(At(ends[0]), At(ends[2])) || Overlap.Bases(At(ends[1]), At(ends[2])));
    }

    [Fact]
    public void The_hover_is_half_an_inch_over_the_highest_thing_under_it()
    {
        Assert.Equal(4, Collision.Hover(Fx.Model(12, 12), [Hill], [Fx.Model(12.5, 12, z: 2)]), 6);
        Assert.Equal(Collision.Lift, Collision.Hover(Fx.Model(40, 40), [Hill], []), 6);
        var wood = Fx.Cylinder(30, 30, 3, 0, 6, VolumeKind.Area);
        Assert.Equal(6.5, Collision.Hover([Fx.Box(30, 30, 2, 2, 0, 1)], [wood]), 6);
    }

    // A charger from (20, 24) towards a target model at (28, 24): 1.26" bases touch with centres 1.26" apart, at x 26.74.
    static readonly PlacedModel Charger = Fx.Model(20, 24), Target = Fx.Model(28, 24);
    static MoveReach Reach12 => MoveReach.Build(Charger, 12, [], [], null, new TableSize(72, 48), [Target]);
    static double Gap(Point3 end, PlacedModel to) => Distance.EdgeToEdge(At(end), to);

    [Theory]
    [InlineData(0.0)] [InlineData(0.05)] [InlineData(0.2)] [InlineData(0.5)]
    public void A_drop_onto_the_target_s_base_lands_touching_it(double overlap)
    {
        // The drag's path (TableInput.Place): the target held to the reach (MoveReach.Clamp), then landed within it.
        var reach = Reach12;
        var end = Collision.Land(Charger, reach.Clamp(new Point2(26.74 + overlap, 24)), [Target], [], [], p => reach.Reaches(p.Horizontal));
        Assert.InRange(Gap(end, Target), 0, 1e-3);
    }

    [Fact]
    public void Without_an_abutment_a_drop_shortByof_the_target_stays_where_it_was_dropped()
    {
        // Why a charge needed an overlapping drop: a drop 0.3" short is a free spot, so it lands there, outside the old 0.25" slack.
        var reach = Reach12;
        var end = Collision.Land(Charger, new Point2(26.44, 24), [Target], [], [], p => reach.Reaches(p.Horizontal));
        Assert.Equal(0.3, Gap(end, Target), 6);
    }

    [Theory]
    [InlineData(0.1)] [InlineData(0.3)] [InlineData(0.48)]
    public void With_an_abutment_a_drop_within_its_distance_lands_flush_against_the_target(double shortBy)
    {
        var reach = Reach12;
        var end = Collision.Land(Charger, new Point2(26.74 - shortBy, 24.1), [Target], [], [], p => reach.Reaches(p.Horizontal), new Abutment([Target], 0.5));
        Assert.InRange(Gap(end, Target), 0, 1e-6);
        Assert.False(Overlap.Bases(At(end), Target));
    }

    [Fact]
    public void A_drop_farther_than_the_abutment_distance_stays_where_it_was_dropped()
    {
        var end = Collision.Land(Charger, new Point2(26.04, 24), [Target], [], [], null, new Abutment([Target], 0.5));
        Assert.Equal(0.7, Gap(end, Target), 6);
    }

    [Fact]
    public void An_oval_target_is_abutted_at_its_nearest_edge()
    {
        var oval = Fx.Model(Base.Oval(2.36, 1.38), 28, 24, yaw: 30);
        var end = Collision.Land(Charger, new Point2(26.3, 24.5), [oval], [], [], null, new Abutment([oval], 0.5));
        Assert.InRange(Gap(end, oval), 0, 1e-6);
        Assert.False(Overlap.Bases(At(end), oval));
    }

    [Fact]
    public void An_abutment_that_would_overlap_another_model_is_not_taken()
    {
        // A friend standing where the flush spot would put the charger on its base.
        var friend = Fx.Model(26.6, 25.25);
        var dropped = new Point2(26.4, 24);   // 0.34" from the target; flush at (26.74, 24) would overlap the friend
        var end = Collision.Land(Charger, dropped, [Target, friend], [], [], null, new Abutment([Target], 0.5));
        Assert.Equal(new Point3(26.4, 24, 0), end);
    }

    [Fact]
    public void An_abutment_outside_the_reach_is_not_taken()
    {
        var reach = MoveReach.Build(Charger, 6.5, [], [], null, new TableSize(72, 48), [Target]);
        var end = Collision.Land(Charger, new Point2(26.44, 24), [Target], [], [], p => reach.Reaches(p.Horizontal), new Abutment([Target], 0.5));
        Assert.Equal(new Point3(26.44, 24, 0), end);
    }

    [Fact]
    public void A_lifted_piece_lands_clear_of_walls()
    {
        var crate = Fx.Box(2, 10, 2, 2, 0, 2);
        var end = Collision.Land([crate], new(10, 10), [Wall], [Wall]);
        Assert.Equal(Collision.Clear([crate with { Transform = crate.Transform with { Position = new Point3(10, 10, 0) } }], [Wall], [Wall]), end);
        Assert.False(Collision.Blocked([crate with { Transform = end }], [Wall]));
    }
}
