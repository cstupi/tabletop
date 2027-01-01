namespace Tabletop.TerrainMeshes.Tests;

/// <summary>The hillside set: what stands on a block stands on its turf, and blocks side by side make one top.</summary>
public class HillsideTests
{
    [Theory]
    [InlineData("hillside", 12, 6, 2), InlineData("hillside-half", 6, 6, 2), InlineData("hillside-cliff", 6, 0.75f, 4)]
    public void Its_turf_is_level_right_out_to_the_footprints_edge(string name, float hx, float hz, float top)
    {
        var triangles = MeshProbe.Build(name).Triangles();
        foreach (var x in new[] { -hx + 0.03f, -hx / 2 + 0.1f, 0.07f, hx - 0.03f })
            foreach (var z in new[] { -hz + 0.03f, 0.04f, hz - 0.03f })
            {
                var drawn = MeshProbe.Down(triangles, x, z, top + 1);
                Assert.NotNull(drawn);
                Assert.InRange(drawn.Value, top - 0.03f, top + 0.15f);   // tufts at the brink stand a little over it
            }
    }

    [Theory]
    [InlineData("hillside"), InlineData("hillside-half"), InlineData("hillside-corner"), InlineData("hillside-summit"), InlineData("hillside-path"), InlineData("hillside-cliff")]
    public void It_keeps_inside_its_footprint_so_two_stand_flush(string name)
    {
        var model = MeshProbe.Build(name);
        Assert.All(model.Inches(), p =>
        {
            Assert.InRange(Math.Abs(p.X), 0, model.Inches.X / 2 + 0.01f);
            Assert.InRange(Math.Abs(p.Z), 0, model.Inches.Z / 2 + 0.01f);
        });
    }

    [Fact]
    public void The_path_climbs_from_the_table_to_a_tiers_top_at_its_back()
    {
        var triangles = MeshProbe.Build("hillside-path").Triangles();
        var heights = new[] { 2.8f, 1.5f, 0, -1.5f, -2.8f }.Select(z => MeshProbe.Down(triangles, 0.9f, z, 3)!.Value).ToArray();
        Assert.Equal(heights.Order(), heights);
        Assert.InRange(heights[0], 0, 0.4f);
        Assert.InRange(heights[^1], 1.8f, 2.1f);
    }
}
