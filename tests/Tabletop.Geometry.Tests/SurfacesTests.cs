namespace Tabletop.Geometry.Tests;

/// <summary>Held pieces lift over spec → Surfaces: the heights a body could rest at, open where it overlaps no Solid; the rest nearest a level.</summary>
public class SurfacesTests
{
    static readonly WorldVolume Hill = Fx.Box(12, 12, 6, 6, 0, 2);                       // x and y 9..15, top 2
    static readonly WorldVolume Deck = Fx.Box(12, 10, 8, 4, 3, 4);                       // x 8..16, y 8..12, Z 3..4

    [Fact] public void The_open_table_has_one_surface() => Assert.Equal([0.0], Collision.Surfaces(Fx.Model(30, 30), []));

    [Fact]
    public void A_hill_hides_the_table()
    {
        Assert.Equal([2.0], Collision.Surfaces(Fx.Model(15.2, 12), [Hill]));
        Assert.Equal(2, Collision.RestNear(Fx.Model(15.2, 12), [Hill], 0), 6);
    }

    [Fact]
    public void A_bridge_with_room_has_two_surfaces()
    {
        var under = Fx.Model(12, 10);
        Assert.Equal([0.0, 4.0], Collision.Surfaces(under, [Deck]));
        Assert.Equal(0, Collision.RestNear(under, [Deck], 0));
        Assert.Equal(4, Collision.RestNear(under, [Deck], 3.9), 6);
        Assert.Equal(4, Collision.RestNear(under, [Deck], double.PositiveInfinity), 6);
    }

    [Fact] public void A_low_bridge_has_no_room_under_it() => Assert.Equal([2.0], Collision.Surfaces(Fx.Model(12, 10), [Fx.Box(12, 10, 8, 4, 1, 2)]));

    [Fact] public void A_tie_takes_the_higher() => Assert.Equal(4, Collision.RestNear(Fx.Model(12, 10), [Deck], 2), 6);

    [Fact]
    public void An_area_floor_is_a_surface_for_a_model_not_a_piece()
    {
        var lifted = Fx.Cylinder(30, 30, 3, 0, 6, VolumeKind.Area, z: 2);
        Assert.Equal([0.0, 2.0], Collision.Surfaces(Fx.Model(30, 30), [lifted]));
        Assert.Equal([0.0], Collision.Surfaces([Fx.Box(30, 30, 2, 2, 0, 1)], [lifted]));
    }

    [Fact]
    public void A_piece_reads_each_of_its_volumes_heights()
    {
        Assert.Equal([0.0, 4.0], Collision.Surfaces([Fx.Box(12, 10, 2, 2, 0, 2)], [Deck]));
        Assert.Equal([4.0], Collision.Surfaces([Fx.Box(12, 10, 2, 2, 0, 3.5)], [Deck]));
    }

    [Fact]
    public void The_highest_open_surface_is_the_rest_height()
    {
        PlacedModel[] models = [Fx.Model(30, 30), Fx.Model(15.2, 12), Fx.Model(15.63, 12), Fx.Model(15, 12), Fx.Model(12, 10)];
        WorldVolume[] volumes = [Hill, Fx.Box(16, 12, 2, 2, 0, 4), Deck, Fx.Cylinder(16, 12, 3, 0, 6, VolumeKind.Area, z: 2)];
        foreach (var m in models) Assert.Equal(Collision.RestHeight(m, volumes), Collision.Surfaces(m, volumes)[^1], 6);
    }

    [Theory]
    [InlineData(0, 0.4, 0)] [InlineData(0, 0.5, 0)] [InlineData(0, 0.6, 3)]
    [InlineData(30, 0.4, 0)] [InlineData(30, 0.5, 0)] [InlineData(30, 0.6, 3)]
    public void A_deck_overlapping_another_at_its_height_a_little_stays_level(double yaw, double over, double rest)
    {
        // The other's near side is x = 20 at any yaw; the dragged one's nearest corner or side is `over` past it.
        var other = Fx.Box(23.5, 20, 7, 40, 2.75, 3);
        WorldVolume At(double x) => Fx.Box(x, 20, 7, 3.5, 2.75, 3, yaw: yaw);
        var piece = At(20 + over - At(0).WorldOutline().BoundaryPoints(8).Max(p => p.X));
        Assert.Equal(rest, Collision.RestNear([piece], [other], double.PositiveInfinity), 6);
        Assert.Equal(rest, Collision.Land([piece], piece.Transform.Position.Horizontal, [], [other]).Position.Z, 6);
        Assert.Equal(rest, Collision.RestNear([piece], [other], 0), 6);
    }

    [Fact]
    public void A_deck_a_little_over_a_higher_one_or_a_wall_is_lifted_as_ever()
    {
        var piece = Fx.Box(16.9, 20, 7, 3.5, 2.75, 3);                                   // to x 20.4
        Assert.Equal(3.1, Collision.RestNear([piece], [Fx.Box(23.5, 20, 7, 4, 2.85, 3.1)], double.PositiveInfinity), 6);
        Assert.Equal(3, Collision.RestNear([piece], [Fx.Box(23.5, 20, 7, 4, 0, 3, d: TerrainDeclarations.Impassable)], double.PositiveInfinity), 6);
    }

    /// <summary>A ramp of twelve half-inch slices up to 3", its top end at x.</summary>
    static List<WorldVolume> RampTo(double x) => [.. Enumerable.Range(0, 12).Select(i => Fx.Box(x - 5.75 + i * 0.5, 20, 0.5, 3, 0, 0.25 * (i + 1)))];

    [Theory] [InlineData(0, 0)] [InlineData(0.4, 0)] [InlineData(0.5, 0)] [InlineData(0.6, 3)]
    public void A_ramp_pushed_a_little_into_a_deck_stays_on_the_ground_and_so_does_a_deck_pushed_onto_a_ramp(double over, double rest)
    {
        var deck = Fx.Box(23.5, 20, 7, 3.5, 2.75, 3);                                    // from x 20
        var ramp = RampTo(20 + over);
        Assert.Equal(rest, Collision.RestNear(ramp, [deck], double.PositiveInfinity), 6);
        Assert.Equal(rest, Collision.RestNear([deck], ramp, double.PositiveInfinity), 6);
    }

    [Fact]
    public void A_hut_or_a_model_a_little_over_a_deck_as_high_as_itself_stands_on_the_deck()
    {
        var deck = Fx.Box(23.5, 20, 7, 3.5, 2.75, 3);
        Assert.Equal(3, Collision.RestNear([Fx.Box(18.4, 20, 4, 3, 0, 3, d: TerrainDeclarations.Impassable)], [deck], double.PositiveInfinity), 6);
        var model = Fx.Model(19.6, 20);
        Assert.Equal([3.0], Collision.Surfaces(model with { Body = model.Body with { Height = 3 } }, [deck]));
    }

    [Fact]
    public void A_walkway_butted_between_two_others_stays_level_and_one_on_top_of_a_deck_stays_there()
    {
        var piece = Fx.Box(20, 20, 7, 3.5, 2.75, 3);
        Assert.Equal(0, Collision.RestNear([piece], [Fx.Box(13.4, 20, 7, 3.5, 2.75, 3), Fx.Box(26.6, 20, 7, 3.5, 2.75, 3)], double.PositiveInfinity), 6);
        Assert.Equal(3, Collision.RestNear([piece], [Fx.Box(20, 20, 7, 3.5, 2.75, 3)], double.PositiveInfinity), 6);
    }
}
