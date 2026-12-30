using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Geometry;
using static Tabletop.Geometry.TerrainDeclarations;

namespace Tabletop.Client.Tests;

public class TerrainFadeTests
{
    static PlacedModel M(double x, double y, double z = 0) => new(new ModelBody(Base.Circle(1), 1.5), new Placement(new Point3(x, y, z), new Yaw(0)));
    static TerrainPlacement Piece(double x, TerrainDeclarations d, double top = 6, VolumeKind kind = VolumeKind.Area) => new(Guid.CreateVersion7(), VisualRef.OfBuiltin("forest"),
        new Point3(x, 10, 0), new Yaw(0), 1, [new TerrainVolume(Guid.CreateVersion7(), new Volume(kind, Footprint.Circle(4), new Point2(0, 0), new Yaw(0), 0, top, d, null))]);

    [Fact]
    public void A_piece_that_hides_a_model_standing_in_it_fades()
    {
        var forest = Piece(10, TerrainDeclarations.Cover | Difficult);
        var empty = Piece(30, TerrainDeclarations.Cover | Difficult);
        Assert.Equal([forest.Id], TerrainFade.Occupied([forest, empty], [M(11, 10), M(50, 40)]));
    }

    [Fact]
    public void Only_cover_and_sight_blocking_terrain_hides_a_model()
    {
        var ruin = Piece(10, BlocksLineOfSight);
        var hill = Piece(30, Steep, top: 2, kind: VolumeKind.Solid);
        var swamp = Piece(50, Dangerous);
        Assert.Equal([ruin.Id], TerrainFade.Occupied([ruin, hill, swamp], [M(10, 10), M(30, 10, 2), M(50, 10)]));
    }

    [Fact]
    public void A_model_beside_the_piece_or_above_it_does_not_fade_it()
    {
        var forest = Piece(10, TerrainDeclarations.Cover, top: 4);
        Assert.Empty(TerrainFade.Occupied([forest], [M(16, 10), M(10, 10, 6)]));
    }

    [Fact]
    public void Nothing_fades_with_no_models() => Assert.Empty(TerrainFade.Occupied([Piece(10, TerrainDeclarations.Cover)], []));

    [Fact]
    public void A_deck_a_model_stands_beneath_fades_and_one_it_stands_on_or_beside_does_not()
    {
        var deck = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("ork-platform"), new Point3(10, 10, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(7, 7), new Point2(0, 0), new Yaw(0), 2.75, 3, BlocksLineOfSight, null))]);
        Assert.Equal([deck.Id], TerrainFade.Occupied([deck], [M(10, 10)]));
        Assert.Equal([deck.Id], TerrainFade.Occupied([deck], [M(13.8, 10)]));
        Assert.Empty(TerrainFade.Occupied([deck], [M(10, 10, 3), M(16, 10)]));
    }
}
