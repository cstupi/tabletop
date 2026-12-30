using System.Security.Cryptography;
using System.Text;
using Tabletop.Geometry;

namespace Tabletop.Content.Tests;

/// <summary>A seed's table is the same table from one build to the next: 20 seeds over every planet, ids and all, as one hash.</summary>
public class RandomTablesPinTests
{
    [Fact]
    public void Twenty_seeds_lay_the_tables_they_always_laid()
    {
        var text = new StringBuilder();
        foreach (var planet in Enum.GetValues<Planet>())
            for (var seed = 0; seed < 20; seed++)
                text.AppendLine(ContentJson.Serialize(RandomTables.Lay(planet, new TableSize(72, 48), TableSidesTests.Zones("frontline"), seed, RepoCatalog.Terrain)));
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
        Assert.True(hash == "e5724ac2d84e573c88db27b1c736dc3531ed75a9e02c55f86a37099ea54d9120", hash);
    }

    /// <summary>A piece of several volumes is laid by the box round them, dealt by what any of them declares, and placed with them all.</summary>
    [Fact]
    public void A_piece_of_several_volumes_is_laid_by_its_size()
    {
        var size = new TerrainSize(Footprint.Rect(8, 6), 6);
        Volume Post(double x, double y, TerrainDeclarations d) => new(VolumeKind.Solid, Footprint.Rect(1, 1), new Point2(x, y), new Yaw(0), 0, 6, d, null);
        IReadOnlyList<Volume> posts = [Post(-3.5, -2.5, TerrainDeclarations.Cover), Post(3.5, 2.5, TerrainDeclarations.Difficult)];
        var catalog = RepoCatalog.Terrain.ToDictionary(t => t.Key, t => t.Value with { Volumes = posts, Size = size });
        var boxes = RepoCatalog.Terrain.ToDictionary(t => t.Key, t => t.Value with
            { Volumes = [new Volume(VolumeKind.Solid, size.Footprint, new Point2(0, 0), new Yaw(0), 0, 6, TerrainDeclarations.Cover | TerrainDeclarations.Difficult, null)], Size = size });
        var table = new TableSize(72, 48);
        for (var seed = 0; seed < 5; seed++)
        {
            var laid = RandomTables.Lay(Planet.Ruins, table, TableSidesTests.Zones("frontline"), seed, catalog).Pieces;
            Assert.NotEmpty(laid);
            Assert.All(laid, p => Assert.Equal(posts, p.Placement.Volumes.Select(v => v.Volume)));
            Assert.Equal(laid.Count, laid.Select(p => p.Placement.Id).Concat(laid.SelectMany(p => p.Placement.Volumes.Select(v => v.Id))).Distinct().Count() - 2 * laid.Count);
            var footprints = laid.Select(p => p.Placement with { Volumes = [new TerrainVolume(Guid.NewGuid(), boxes.Values.First().Volumes[0])] }).Select(p => p.WorldVolumes()[0]).ToList();
            for (var i = 0; i < footprints.Count; i++)
            {
                Assert.True(Table.ContainsVolume(table, footprints[i]));
                for (var j = i + 1; j < footprints.Count; j++) Assert.True(Distance.Between(footprints[i], footprints[j]) >= 0.5 - 1e-6, $"{seed}: {i} and {j}");
            }
        }
    }
}
