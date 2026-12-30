namespace Tabletop.Geometry.Tests;

/// <summary>A held model's landing over terrain with levels: on the level it keeps to.</summary>
public class LevelLandTests
{
    static readonly WorldVolume Deck = Fx.Box(20, 20, 7, 7, 2.75, 3);

    static Point3 Land(PlacedModel held, Point2 to, double? level, IReadOnlyList<WorldVolume>? walls = null, IReadOnlyList<PlacedModel>? models = null, params WorldVolume[] terrain) =>
        Collision.Land([(held, to, null)], models ?? [], walls ?? [], terrain, levels: [level])[0];

    [Theory, InlineData(0.0, 0), InlineData(3.0, 3), InlineData(null, 3)]
    public void It_lands_on_the_level_it_keeps_to_and_on_the_highest_without_one(double? level, double z) =>
        Assert.Equal(new Point3(20, 20, z), Land(Fx.Model(10, 20), new(20, 20), level, terrain: Deck));

    [Fact]
    public void Where_its_level_is_closed_it_takes_the_nearest_open_one()
    {
        Assert.Equal(3, Land(Fx.Model(10, 20, height: 2.8), new(20, 20), 0, terrain: Deck).Z);
        Assert.Equal(0, Land(Fx.Model(20, 20, 3), new(10, 20), 3, terrain: Deck).Z);
    }

    [Fact]
    public void It_never_lands_partly_off_a_floor()
    {
        var end = Land(Fx.Model(20, 20, 3), new(23.2, 20), 3, terrain: Deck);
        Assert.Equal(3, end.Z);
        Assert.InRange(end.X, 22.5, 22.9);
    }

    [Fact]
    public void A_floor_over_a_wall_holds_it_and_the_wall_still_keeps_it_out_below()
    {
        var wall = Fx.Box(20, 20, 0.5, 4, 0, 2.75, d: TerrainDeclarations.Impassable);
        Assert.Equal(new Point3(20, 20, 3), Land(Fx.Model(20, 17.5, 3), new(20, 20), 3, [wall], null, Deck, wall));
        var below = Land(Fx.Model(15, 20), new(19.6, 20), 0, [wall], null, Deck, wall);
        Assert.Equal(0, below.Z);
        Assert.True(Math.Abs(below.X - 20) >= 0.25 + 0.5 - 1e-6);
    }

    [Fact]
    public void Over_a_crate_too_tall_to_share_with_the_deck_it_takes_the_open_surface_nearest_it()
    {
        var crate = Fx.Box(20, 20, 2, 2, 0, 2);
        Assert.Equal(3, Land(Fx.Model(15, 20), new(20, 20), 0, [], null, Deck, crate).Z);
    }

    [Fact]
    public void A_model_stands_on_the_highest_level_that_holds_its_whole_base()
    {
        Assert.Equal([3d, 0d, 0d], new[] { 20, 23.5, 40 }.Select(x => Levels.StandAt(Fx.Model(x, 20), [Deck])));
        Assert.Equal(0, Levels.StandAt(Fx.Model(20, 20), [Deck], 0));
    }

    [Fact]
    public void A_model_on_the_deck_does_not_keep_one_out_from_beneath() =>
        Assert.Equal(new Point3(20, 20, 0), Land(Fx.Model(10, 20), new(20, 20), 0, models: [Fx.Model(20, 20, 3)], terrain: Deck));

    [Fact]
    public void It_is_drawn_beneath_the_deck_it_lands_beneath()
    {
        var at = Fx.Model(20, 20, height: 1.5);
        Assert.Equal(0.5, Collision.Hover(at, [Deck], [Fx.Model(20, 20, 3)], 0));
        Assert.Equal(0.25, Collision.Hover(Fx.Model(20, 20, height: 2.5), [Deck], [], 0), 9);
        Assert.Equal(3.5, Collision.Hover(at, [Deck], [], 3));
        Assert.Equal(3.5, Collision.Hover(at, [Deck], []));
    }
}
