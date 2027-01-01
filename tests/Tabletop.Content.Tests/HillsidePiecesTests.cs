using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Content.Tests;

/// <summary>The hillside set: blocks that join flush and stack, a path between tiers and a cliff. None is laid by the random table.</summary>
public class HillsidePiecesTests
{
    static WorldVolume[] Put(string id, double x, double y, double z) =>
        [.. RepoCatalog.Terrain[id].Volumes.Select(v => new WorldVolume(Guid.CreateVersion7(), v, new TerrainTransform(new Point3(x, y, z), new Yaw(0), 1)))];

    [Theory]
    [InlineData("hillside", "Hillside", 24, 12, 2), InlineData("hillside-half", "Hillside, Half", 12, 12, 2), InlineData("hillside-corner", "Hillside, Corner", 12, 12, 2)]
    [InlineData("hillside-summit", "Hillside, Summit", 12, 12, 2), InlineData("hillside-path", "Hill Path", 4, 6, 2), InlineData("hillside-cliff", "Cliff", 12, 1.5, 4)]
    public void Each_has_its_size_and_group(string id, string label, double a, double b, double top)
    {
        var piece = RepoCatalog.Terrain[id];
        Assert.Equal((label, id, "Hillside"), (piece.Label, piece.Mesh, piece.Group));
        Assert.Equal(new TerrainSize(Footprint.Rect(a, b), top), piece.Size);
    }

    [Fact]
    public void The_set_is_these_six() => Assert.Equal(6, RepoCatalog.Terrain.Values.Count(t => t.Group == "Hillside"));

    [Fact]
    public void The_random_table_never_lays_one()
    {
        foreach (var planet in Enum.GetValues<Planet>())
            for (var seed = 0; seed < 20; seed++)
                Assert.DoesNotContain(PlanetTerrain.Roll(planet, new Random(seed)), n => RepoCatalog.Terrain[n].Group == "Hillside");
    }

    /// <summary>Dropped on a block a piece goes up a tier; dropped against it, in by no more than half an inch, it stands beside it.</summary>
    [Theory]
    [InlineData("hillside", 20, 0, 2), InlineData("hillside-summit", 0, 0, 2), InlineData("hillside", 23.6, 0, 0), InlineData("hillside-half", 17.7, 0, 0), InlineData("hillside-path", 0, -8.7, 0)]
    public void It_stacks_and_it_butts_up(string id, double x, double y, double rest)
    {
        Assert.Equal(rest, Collision.RestNear(Put(id, x, y, 0), Put("hillside", 0, 0, 0), double.PositiveInfinity), 6);
    }
}
