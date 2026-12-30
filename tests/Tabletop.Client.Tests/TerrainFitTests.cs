using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Client.Tests;

public class TerrainFitTests
{
    static Volume Box(double a, double b, double bottom, double top) => new(VolumeKind.Solid, Footprint.Rect(a, b), new Point2(0, 0), new Yaw(0), bottom, top, TerrainDeclarations.None, null);
    static TerrainSize Rect(double a, double b, double top, double bottom = 0) => new(Footprint.Rect(a, b), top, bottom);

    /// <summary>A deck whose mesh stands on posts under it, a piece of several volumes, and today's single-volume pieces.</summary>
    static readonly Dictionary<string, BuiltinTerrain> Catalog = new()
    {
        ["walkway"] = new("walkway", "Walkway", [Box(7, 3.5, 2.75, 3)], "m", Rect(7, 3.5, 3)),
        ["two-floors"] = LevelPieces.Catalog.Terrain["two-floors"],
        ["barricade"] = BuiltinContent.Packed.Terrain["barricade"],
        ["hill"] = BuiltinContent.Packed.Terrain["hill"],
    };

    static TerrainPlacement Piece(string mesh, params Volume[] volumes) => new(Guid.CreateVersion7(), VisualRef.OfBuiltin(mesh), new Point3(0, 0, 0), new Yaw(0), 1,
        volumes.Select(v => new TerrainVolume(Guid.CreateVersion7(), v)).ToList());
    static TerrainSize? Fit(string mesh, params Volume[] volumes) => TerrainFit.Of(Piece(mesh, volumes), Catalog);

    [Fact]
    public void A_piece_as_the_catalog_has_it_fills_its_entrys_size()
    {
        foreach (var t in Catalog.Values) Assert.Equal(t.Size, Fit(t.Name, [.. t.Volumes]));
        foreach (var t in BuiltinContent.Packed.Terrain.Values) Assert.Equal(TerrainSize.Of(t.Volumes[0]), TerrainFit.Of(Piece(t.Name, t.Volumes[0]), BuiltinContent.Packed.Terrain));
    }

    [Fact]
    public void A_piece_whose_single_volume_the_player_edited_is_fitted_to_it()
    {
        Assert.Equal(Rect(5, 2, 4, 1), Fit("barricade", Box(5, 2, 1, 4)));
        Assert.Equal(new TerrainSize(Footprint.Circle(5), 2), Fit("hill", Catalog["hill"].Volumes[0] with { Footprint = Footprint.Circle(5), Top = 2 }));
        Assert.Equal(Rect(14, 3.5, 6), Fit("walkway", Box(14, 3.5, 5.75, 6)));   // the posts reach the higher deck
    }

    [Fact]
    public void An_edited_volume_among_several_leaves_the_mesh_at_its_entrys_size()
    {
        var volumes = Catalog["two-floors"].Volumes;
        Assert.Equal(Catalog["two-floors"].Size, Fit("two-floors", volumes[0] with { Top = 2.9 }, volumes[1]));
    }

    [Fact]
    public void A_swapped_mesh_covers_the_volumes_that_stayed()
    {
        Assert.Equal(Rect(3, 1, 1), Fit("two-floors", Box(3, 1, 0, 1)));
        var around = Fit("barricade", [.. Catalog["two-floors"].Volumes])!;   // the deck 3 × 4 at (1, -0.5) and the hut 2 across
        Assert.Equal((5.0, 5.0, 3.0, 0.0), (Math.Round(around.Footprint.A, 9), Math.Round(around.Footprint.B, 9), around.Top, around.Bottom));
    }

    [Fact]
    public void A_piece_without_a_volume_has_no_fit_and_a_name_the_catalog_lacks_is_fitted_to_its_volume()
    {
        Assert.Null(Fit("barricade"));
        Assert.Equal(Rect(3, 1, 1), Fit("gone", Box(3, 1, 0, 1)));
    }
}
