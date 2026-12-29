namespace Tabletop.Geometry.Tests;

/// <summary>Terrain with levels: which Solids are raised, where a base may end its move, and when a move needs the level search.</summary>
public class LevelsTests
{
    /// <summary>A box at a point of a frame turned about the origin: every case is asked square on and at 30°.</summary>
    static WorldVolume Deck(double yaw, double x, double y, double width = 7, double length = 3.5, double bottom = 2.75, double top = 3)
    {
        var at = new Point2(x, y).Rotate(new Yaw(yaw));
        return Fx.Box(20 + at.X, 20 + at.Y, width, length, bottom, top, yaw: yaw);
    }

    static PlacedModel On(double yaw, double x, double y, double z = 3, double diameter = 1.26)
    {
        var at = new Point2(x, y).Rotate(new Yaw(yaw));
        return Fx.Model(20 + at.X, 20 + at.Y, z, diameter);
    }

    [Fact]
    public void Only_a_solid_off_its_piece_s_base_is_raised()
    {
        Assert.True(Deck(0, 0, 0).IsRaised());
        Assert.False(Fx.Box(0, 0, 4, 4, 0, 3).IsRaised());
        Assert.False(Fx.Box(0, 0, 4, 4, 0, 3, z: 3).IsRaised());                         // a hut lifted onto a deck stands on its own base
        Assert.False(Fx.Box(0, 0, 4, 4, 2, 3, VolumeKind.Area).IsRaised());
    }

    [Theory]
    [InlineData(0), InlineData(30), InlineData(77)]
    public void A_base_ends_wholly_on_a_deck(double yaw)
    {
        WorldVolume[] deck = [Deck(yaw, 0, 0)];
        Assert.True(Levels.Supported(On(yaw, 0, 0), deck));
        Assert.True(Levels.Supported(On(yaw, 3.5 - 0.63, 1.75 - 0.63), deck));           // into the corner
        Assert.False(Levels.Supported(On(yaw, 3.5 - 0.63 + 0.1, 0), deck));
        Assert.False(Levels.Supported(On(yaw, 0, 1.75 - 0.63 + 0.1), deck));
        Assert.False(Levels.Supported(On(yaw, 4.5, 0), deck));                           // off it altogether
    }

    [Theory]
    [InlineData(0), InlineData(30), InlineData(77)]
    public void Two_decks_a_joint_apart_are_one_floor(double yaw)
    {
        PlacedModel across = On(yaw, 3.6, 0), corner = On(yaw, 3.6, 1.75 - 0.63), over = On(yaw, 3.6, 1.75 - 0.53);
        Assert.True(Levels.Supported(across, [Deck(yaw, 0, 0), Deck(yaw, 7, 0)]));
        Assert.True(Levels.Supported(across, [Deck(yaw, 0, 0), Deck(yaw, 7.2, 0)]));
        Assert.True(Levels.Supported(corner, [Deck(yaw, 0, 0), Deck(yaw, 7.2, 0)]));
        Assert.False(Levels.Supported(over, [Deck(yaw, 0, 0), Deck(yaw, 7.2, 0)]));
        Assert.False(Levels.Supported(across, [Deck(yaw, 0, 0), Deck(yaw, 7.3, 0)]));
        Assert.True(Levels.Supported(across, [Deck(yaw, 0, 0), Deck(yaw, 6.6, 0)]));     // overlapping
        Assert.False(Levels.Supported(across, [Deck(yaw, 0, 0), Deck(yaw, 7, 0, top: 3.5)]));
    }

    [Fact]
    public void A_deck_turned_beside_another_joins_only_where_they_are_close()
    {
        var square = Deck(0, 0, 0);
        var turned = Fx.Box(20 + 3.5 + 3.5, 20, 7, 3.5, 2.75, 3, yaw: 30);               // its near corner runs under the square one's edge
        Assert.True(Levels.Supported(Fx.Model(20 + 3.5, 20 - 0.4, 3, 0.4), [square, turned]));
        Assert.False(Levels.Supported(Fx.Model(20 + 3.5 + 0.2, 20 + 1.6, 3, 1.26), [square, turned]));
    }

    [Fact]
    public void An_oval_and_a_square_base_are_held_by_their_own_outline()
    {
        WorldVolume[] deck = [Deck(0, 0, 0)];
        Assert.True(Levels.Supported(Fx.Model(Base.Oval(3.4, 2), 20, 20, 3, yaw: 90), deck));
        Assert.False(Levels.Supported(Fx.Model(Base.Oval(4, 2), 20, 20, 3, yaw: 0), [Deck(0, 0, 0, width: 3.5)]));
    }

    [Fact]
    public void The_table_and_a_solid_from_its_base_hold_any_base()
    {
        WorldVolume hill = Fx.Box(30, 20, 6, 6, 0, 3), deck = Deck(0, 0, 0);
        Assert.True(Levels.Supported(On(0, 3.6, 0, z: 0), [deck]));
        Assert.True(Levels.Supported(Fx.Model(30, 23.5, 3), [hill]));                    // a sliver of the hill, no deck about
        Assert.True(Levels.Supported(Fx.Model(30, 23.5, 3), [hill, deck]));
        Assert.True(Levels.Supported(Fx.Model(27 - 0.1, 20, 3), [hill, Fx.Box(23.5, 20, 6, 3.5, 2.75, 3)]));    // half on a ramp's top, half on a deck
    }

    [Fact]
    public void An_impassable_top_is_no_floor() =>
        Assert.False(Levels.Supported(On(0, 3.6, 0), [Deck(0, 0, 0), Fx.Box(27, 20, 7, 3.5, 2.75, 3, d: TerrainDeclarations.Impassable)]));

    [Fact]
    public void Levels_apply_only_where_raised_terrain_is_in_reach()
    {
        var start = Fx.Model(10, 20);
        WorldVolume hill = Fx.Box(14, 20, 4, 4, 0, 2), tower = Fx.Box(14, 20, 4, 4, 0, 6, d: TerrainDeclarations.Impassable);
        var wood = Fx.Cylinder(14, 20, 3, 0, 6, VolumeKind.Area, TerrainDeclarations.Difficult);
        Assert.False(Levels.Apply(start, 6, [hill, tower, wood], [tower]));
        Assert.True(Levels.Apply(start, 6, [hill, Deck(0, 0, 0)], []));                  // the deck's edge is 5.87" from the base
        Assert.False(Levels.Apply(start, 5, [hill, Deck(0, 0, 0)], []));
        Assert.True(Levels.Apply(start, 6, [], [Fx.Box(14, 20, 4, 4, 2.5, 3, d: TerrainDeclarations.Impassable)]));
    }
}
