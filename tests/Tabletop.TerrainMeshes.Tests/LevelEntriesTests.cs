using System.Numerics;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.TerrainMeshes.Tests;

/// <summary>The catalog's pieces with levels against their meshes: what is drawn is what blocks and what is stood on. A volume's y runs to the
/// piece's back, the mesh's −z.</summary>
public class LevelEntriesTests
{
    static readonly IReadOnlyDictionary<string, BuiltinTerrain> Entries =
        BuiltinTerrain.FromCatalog(File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client/content/builtin/catalog.json"))));

    static IReadOnlyList<Volume> Declared(IReadOnlyList<StoreyRuin.Prism> prisms) => [.. prisms.Select(p =>
        new Volume(p.Kind == "solid" ? VolumeKind.Solid : VolumeKind.Area, Footprint.Rect(p.A, p.B), new Point2(p.X, p.Y), new Yaw(0), p.Bottom, p.Top,
            p.Declarations.Aggregate(TerrainDeclarations.None, (d, name) => d | BuiltinTerrain.DeclarationNames[name]), null))];

    [Fact]
    public void The_ruins_entry_is_the_volumes_its_masonry_is_laid_in() => Assert.Equal(Declared(StoreyRuin.Volumes), Entries["two-storey-ruin"].Volumes);

    [Fact]
    public void The_bunkers_entries_are_the_volumes_their_concrete_is_cast_in()
    {
        foreach (var plan in new[] { Bunker.Short, Bunker.Long }) Assert.Equal(Declared(plan.Volumes), Entries[plan.Name].Volumes);
    }

    [Theory]
    [InlineData("ork-walkway-short", 0.05f)]
    [InlineData("ork-walkway", 0.05f)]
    [InlineData("ork-platform", 0.05f)]
    [InlineData("ork-watchtower", 0.05f)]
    [InlineData("ork-ramp", 0.3f)]   // half a slice, and the joints between boards
    public void A_surface_to_stand_on_is_drawn_at_its_volumes_top(string name, float within)
    {
        var triangles = MeshProbe.Build(name).Triangles();
        foreach (var v in Entries[name].Volumes.Where(v => v.Kind == VolumeKind.Solid))
            foreach (var x in new[] { -0.6f, 0.1f, 0.7f })
                foreach (var part in new[] { -0.3f, 0, 0.3f })
                {
                    var z = -(float)(v.Offset.Y + part * v.Footprint.B);
                    var drawn = new[] { 0, -0.05f, 0.05f }.Select(d => MeshProbe.Down(triangles, x + (float)v.Offset.X + d, z + d, (float)v.Top + 0.5f)).Max();
                    Assert.NotNull(drawn);
                    Assert.InRange(drawn.Value, v.Top - within, v.Top + within);
                }
    }

    [Fact]
    public void The_watchtowers_parapets_and_its_cloth_are_drawn_inside_their_areas()
    {
        var parapets = Entries["ork-watchtower"].Volumes.Where(v => v.Kind == VolumeKind.Area).ToList();
        Assert.All(MeshProbe.Build("ork-watchtower").Inches().Where(p => p.Y > 6.05f), p =>
            Assert.Contains(parapets, v => Math.Abs(p.X - v.Offset.X) <= v.Footprint.A / 2 + 0.02 && Math.Abs(-p.Z - v.Offset.Y) <= v.Footprint.B / 2 + 0.02));
    }
}
