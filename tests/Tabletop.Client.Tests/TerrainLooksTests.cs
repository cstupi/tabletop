using System.Text.Json.Nodes;
using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Client.Tests;

/// <summary>A piece's looks in setup: one tile for them all, and each piece added in the look fewest on the table have.</summary>
public class TerrainLooksTests
{
    static BuiltinCatalog Catalog()
    {
        var j = BuiltinCatalogTests.Catalog(version: null);
        j["terrain"]![0]!["looks"] = new JsonArray(
            new JsonObject { ["id"] = "hill-rocky", ["label"] = "Rocky", ["mesh"] = "hill" }, new JsonObject { ["id"] = "hill-bare", ["label"] = "Bare", ["mesh"] = "hill" });
        return BuiltinCatalog.Parse(j.ToJsonString());
    }

    static TerrainPlacement At(BuiltinCatalog c, string name) => c.Place(name, new Point3(0, 0, 0), new Yaw(0));

    static TableState On(IReadOnlyList<TerrainPlacement> terrain) => TableUx.Board.Table with { Terrain = terrain };

    [Fact]
    public void Pieces_added_one_after_another_take_the_looks_in_turn()
    {
        var c = Catalog(); var table = new List<TerrainPlacement>();
        for (var i = 0; i < 4; i++) table.Add(At(c, c.NextLook("hill", On(table))));
        Assert.Equal(["hill", "hill-rocky", "hill-bare", "hill"], table.Select(t => t.Mesh.Builtin));
        Assert.Equal("hill-rocky", c.NextLook("hill", On([At(c, "hill"), At(c, "hill-bare"), At(c, "pond")])));
        Assert.Equal("pond", c.NextLook("pond", On([At(c, "pond")])));
        Assert.Equal(c.Terrain["hill"].Volumes, At(c, "hill-bare").Volumes.Select(v => v.Volume));
    }

    [Fact]
    public void The_tiles_show_a_piece_once() =>
        Assert.Equal(["hill", "pond"], TerrainTiles.Of(Catalog().Terrain.Values).Select(t => t.Entry.Name).Order());

    [Fact]
    public void A_look_is_drawn_at_its_pieces_size()
    {
        var c = Catalog();
        Assert.Equal(TerrainFit.Of(At(c, "hill"), c.Terrain), TerrainFit.Of(At(c, "hill-rocky"), c.Terrain));
    }
}
