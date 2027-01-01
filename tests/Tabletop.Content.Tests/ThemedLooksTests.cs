using System.Text.Json;
using Tabletop.Geometry;

namespace Tabletop.Content.Tests;

/// <summary>A piece's looks name the boards they suit, and the pieces on a board keep to them.</summary>
public class ThemedLooksTests
{
    static IReadOnlyDictionary<string, BuiltinTerrain> Catalog(string boards = "[\"grass\"]") => BuiltinTerrain.Parse(JsonDocument.Parse($$"""
        [{ "id": "wood", "label": "Wood", "mesh": "m", "boards": {{boards}}, "kind": "area", "footprint": { "kind": "circle", "a": 3 }, "top": 6,
           "looks": [{ "id": "wood-dead", "label": "Dead", "mesh": "m", "boards": ["desert", "ash"] }, { "id": "wood-cactus", "label": "Cacti", "mesh": "m", "boards": ["desert"] }] }]
        """).RootElement, ["m"]);

    static TerrainPlacement At(string name) => new(Guid.NewGuid(), VisualRef.OfBuiltin(name), new Point3(0, 0, 0), new Yaw(0), 1, []);

    [Fact]
    public void Pieces_take_the_looks_that_suit_the_board_in_turn()
    {
        var c = Catalog(); var table = new List<TerrainPlacement>();
        for (var i = 0; i < 3; i++) table.Add(At(BuiltinTerrain.NextLook("wood", "desert", table, c)));
        Assert.Equal(["wood-dead", "wood-cactus", "wood-dead"], table.Select(t => t.Mesh.Builtin));
        Assert.Equal("wood", BuiltinTerrain.NextLook("wood", "grass", [At("wood")], c));
        Assert.Equal(3, BuiltinTerrain.LooksFor("wood", "snow", c).Count);   // none suits it: all of them
        Assert.Equal(3, BuiltinTerrain.LooksFor("wood", null, c).Count);
    }

    [Fact]
    public void Another_board_changes_only_the_looks_that_do_not_suit_it()
    {
        var c = Catalog(); TerrainPlacement[] table = [At("wood"), At("wood-cactus"), At("unknown"), At("wood")];
        var desert = BuiltinTerrain.Themed(table, "desert", c);
        Assert.Equal(["wood-dead", "wood-cactus", "unknown", "wood-dead"], desert.Select(t => t.Mesh.Builtin));
        Assert.Equal(table.Select(t => t.Id), desert.Select(t => t.Id));
        Assert.Equal(table, BuiltinTerrain.Themed(table, null, c));
    }

    [Fact]
    public void A_boards_list_is_checked()
    {
        Assert.Equal("Terrain 'wood' suits no board.", Assert.Throws<FormatException>(() => Catalog("[]")).Message);
        Assert.Throws<FormatException>(() => Catalog("[\"Not a name\"]"));
    }

    /// <summary>In the shipped catalog every board named is a texture, and every piece with looks has one for every board.</summary>
    [Fact]
    public void Every_piece_suits_every_board_in_some_look()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../../client/content/builtin/catalog.json")));
        var boards = json.RootElement.GetProperty("textures").EnumerateArray().Select(t => t.GetString()!).ToList();
        foreach (var piece in RepoCatalog.Terrain.Values)
        {
            Assert.All(piece.Boards ?? [], b => Assert.Contains(b, boards));
            Assert.All(boards, b => Assert.True(BuiltinTerrain.LooksFor(piece.Name, b, RepoCatalog.Terrain).All(l => l.Suits(b)), $"{piece.Name} on {b}"));
        }
    }
}
