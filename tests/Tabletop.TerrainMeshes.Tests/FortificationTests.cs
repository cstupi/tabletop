using System.Numerics;

namespace Tabletop.TerrainMeshes.Tests;

/// <summary>The palisades, the long sandbags and the long low wall: solid from end to end, as they collide, and in their own materials.</summary>
public class FortificationTests
{
    /// <summary>A ray across the piece at a height meets it all along, but for a chink between two logs and where the low wall is broken down.</summary>
    [Theory]
    [InlineData("palisade", 6f, 1.4f, 0.95f)]
    [InlineData("palisade-long", 12f, 1.4f, 0.95f)]
    [InlineData("sandbags-long", 12f, 0.8f, 0.9f)]
    [InlineData("low-wall-long", 12f, 0.72f, 0.88f)]
    public void It_stands_from_end_to_end(string name, float length, float height, float share)
    {
        var triangles = MeshProbe.Build(name).Triangles();
        foreach (var y in new[] { 0.3f, height / 2, height })
        {
            var rays = Enumerable.Range(0, 100).Select(k => MeshProbe.Hit(triangles, new(length * (-0.49f + 0.98f * k / 99), y, 1), -Vector3.UnitZ, 2) is not null).ToList();
            Assert.True(rays[3] && rays[^4], $"{name} stops more than half an inch short of its ends at {y}");
            Assert.True(rays.Count(hit => hit) >= share * rays.Count, $"{name}: {rays.Count(hit => hit)} of {rays.Count} at {y}");
        }
    }

    [Theory, InlineData("palisade"), InlineData("palisade-long")]
    public void A_palisade_has_logs_ropes_and_earth_and_no_scrap(string name)
    {
        var materials = MeshProbe.Build(name).Parts.Select(p => p.Material.Name).ToHashSet();
        Assert.Subset(new HashSet<string> { "split-timber", "rope", "dug-earth", "field-stone", "grass-tuft" }, materials);
        Assert.Contains("rope", materials);
    }
}
