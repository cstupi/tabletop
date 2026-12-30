using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Client.Tests;

public class FloorPickTests
{
    static TerrainPlacement Piece(string id, double x, double y) => new(Guid.NewGuid(), VisualRef.OfBuiltin(id), new Point3(x, y, 0), new Yaw(0), 1,
        [.. BuiltinContent.Terrain[id].Volumes.Select(v => new TerrainVolume(Guid.NewGuid(), v))]);

    /// <summary>A camera ray that comes down one inch along +Y for each inch it drops, and meets the table at (x, y).</summary>
    static Func<double, Point3?> Ray(double x, double y) => z => new Point3(x, y - z, z);

    [Fact]
    public void A_click_on_a_deck_is_on_the_deck_and_one_past_its_edge_is_on_the_table()
    {
        TerrainPlacement[] table = [Piece("ork-platform", 20, 20)];                          // 16.5..23.5, its top at 3"
        Assert.Equal(new Point3(20, 20, 3), FloorPick.At(table, Ray(20, 23)));
        Assert.Null(FloorPick.At(table, Ray(20, 19)));                                       // on the table under the deck, seen from its side
        Assert.Null(FloorPick.At(table, Ray(40, 23)));
    }

    [Fact]
    public void The_higher_floor_wins_and_a_wall_is_no_floor()
    {
        Assert.Equal(6, FloorPick.At([Piece("ork-watchtower", 20, 20)], _ => new Point3(20, 21, 0))!.Value.Z);
        Assert.Equal(3, FloorPick.At([Piece("two-storey-ruin", 20, 20)], _ => new Point3(20, 21, 0))!.Value.Z);
        Assert.Null(FloorPick.At([Piece("ork-gate", 20, 20)], _ => new Point3(20, 20, 0)));
    }

    [Fact]
    public void Held_models_go_onto_the_deck_the_pointer_is_on_and_off_it_onto_the_table()
    {
        TerrainPlacement[] table = [Piece("ork-platform", 20, 20)];
        foreach (var pickedUpAt in new[] { 0.0, 3 })
        {
            Assert.Equal(new Point3(20, 20, 3), FloorPick.Carry(table, Ray(20, 23), pickedUpAt));
            Assert.Equal(new Point3(20, 19, 0), FloorPick.Carry(table, Ray(20, 19), pickedUpAt));   // the ground seen beneath the deck
            Assert.Equal(new Point3(40, 23, 0), FloorPick.Carry(table, Ray(40, 23), pickedUpAt));
        }
        Assert.Equal(new Point3(40, 21.5, 1.5), FloorPick.Carry(table, Ray(40, 23), 1.5));           // picked up on a hill: the drag keeps its plane
    }
}
