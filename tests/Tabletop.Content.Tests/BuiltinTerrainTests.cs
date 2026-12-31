using System.Text.Json;
using System.Text.Json.Nodes;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Content.Tests;

public class BuiltinTerrainTests
{
    static JsonObject Catalog() => JsonNode.Parse("""
        {
          "meshes": ["hill"],
          "terrain": [
            { "id": "hill", "label": "Hill", "mesh": "hill", "kind": "solid", "footprint": { "kind": "circle", "a": 3 }, "top": 2, "declarations": ["cover"], "notes": "On top" },
            { "id": "pond", "label": "Pond", "mesh": "hill", "kind": "area", "footprint": { "kind": "rect", "a": 4, "b": 6 }, "top": 0.5, "declarations": ["impassable", "dangerous"] }
          ]
        }
        """)!.AsObject();

    public static TheoryData<string, Action<JsonObject>> Faults => new()
    {
        { "names mesh 'tower'", j => j["terrain"]![0]!["mesh"] = "tower" },
        { "listed twice", j => j["terrain"]![1]!["id"] = "hill" },
        { "not solid or area", j => j["terrain"]![0]!["kind"] = "lava" },
        { "not a terrain declaration", j => j["terrain"]![0]!["declarations"] = new JsonArray("cover", "slippery") },
        { "footprint", j => j["terrain"]![0]!["footprint"]!["a"] = 0 },
        { "has top", j => j["terrain"]![0]!["top"] = -1 },
        { "no label", j => j["terrain"]![0]!["label"] = new string('x', 65) },
        { "notes over 500", j => j["terrain"]![0]!["notes"] = new string('x', 501) },
    };

    [Theory, MemberData(nameof(Faults))]
    public void A_faulty_entry_is_refused_naming_the_fault(string fault, Action<JsonObject> spoil)
    {
        var j = Catalog(); spoil(j);
        var terrain = JsonDocument.Parse(j["terrain"]!.ToJsonString()).RootElement;
        Assert.Contains(fault, Assert.Throws<FormatException>(() => BuiltinTerrain.Parse(terrain, ["hill"])).Message);
    }

    [Fact]
    public void Steep_is_the_eighth_declaration_and_a_catalog_entry_may_carry_it()
    {
        // 3.6.0 p.12 Steep; 3.5.1 p.12 Hills "Difficult when moving up".
        var flags = Enum.GetValues<TerrainDeclarations>().Where(f => f != TerrainDeclarations.None).ToList();
        Assert.Equal(8, flags.Count);
        Assert.Equal(flags.Order(), BuiltinTerrain.DeclarationNames.Values.Order());
        Assert.Equal(TerrainDeclarations.Steep, BuiltinTerrain.DeclarationNames["steep"]);
        var j = Catalog(); j["terrain"]![0]!["declarations"] = new JsonArray("cover", "steep");
        var terrain = BuiltinTerrain.Parse(JsonDocument.Parse(j["terrain"]!.ToJsonString()).RootElement, ["hill"]);
        Assert.Equal(TerrainDeclarations.Cover | TerrainDeclarations.Steep, terrain["hill"].Declarations);
    }

    [Fact]
    public void The_repo_catalog_parses()
    {
        var b = RepoCatalog.Terrain["barricade"];
        Assert.Equal(new Volume(VolumeKind.Solid, Footprint.Rect(3, 1), new Point2(0, 0), new Yaw(0), 0, 1, TerrainDeclarations.Cover | TerrainDeclarations.Difficult, null), Assert.Single(b.Volumes));
        Assert.Equal(new TerrainSize(Footprint.Rect(3, 1), 1), b.Size);
        Assert.Null(b.Group);
    }

    /// <summary>Entries of several volumes, the volumes they read to and what each fault says; the browser's parser reads the same file (catalog.test.ts).</summary>
    static readonly JsonObject LevelPieces = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoCatalog.Root, "tests", "Tabletop.Content.Tests", "level-pieces.json")))!.AsObject();

    [Fact]
    public void An_entry_of_several_volumes_parses_to_them_with_offset_yaw_and_bottom_defaulting_to_0()
    {
        var terrain = BuiltinTerrain.FromCatalog(LevelPieces["catalog"]!.ToJsonString());
        var piece = terrain["two-floors"];
        Assert.Equal(ContentJson.Deserialize<List<Volume>>(LevelPieces["volumes"]!.ToJsonString()), piece.Volumes);
        Assert.Equal((new Point2(0, 0), new Yaw(0), 0.0), (piece.Volumes[1].Offset, piece.Volumes[1].Yaw, piece.Volumes[1].Bottom));
        Assert.Equal((new TerrainSize(Footprint.Rect(6, 5), 3), "Test village"), (piece.Size, piece.Group));
        Assert.Equal(TerrainDeclarations.BlocksLineOfSight | TerrainDeclarations.Impassable | TerrainDeclarations.Cover, piece.Declarations);
        Assert.Equal((1, (string?)null, new TerrainSize(Footprint.Rect(3.5, 0.25), 0.6)), (terrain["rail"].Volumes.Count, terrain["rail"].Group, terrain["rail"].Size));
    }

    [Fact]
    public void A_faulty_entry_of_several_volumes_is_refused_naming_the_fault() => Assert.All(LevelPieces["faults"]!.AsArray(), f =>
    {
        var terrain = JsonDocument.Parse(new JsonArray(f!["entry"]!.DeepClone()).ToJsonString()).RootElement;
        Assert.Equal(f["fault"]!.GetValue<string>(), Assert.Throws<FormatException>(() => BuiltinTerrain.Parse(terrain, ["deck"])).Message);
    });

    [Fact]
    public void Thirty_two_volumes_are_allowed_and_two_reads_of_one_entry_are_equal()
    {
        var j = LevelPieces["catalog"]!.DeepClone();
        var hut = j["terrain"]![0]!["volumes"]![1]!;
        j["terrain"]![0]!["volumes"] = new JsonArray(Enumerable.Range(0, 32).Select(_ => hut.DeepClone()).ToArray());
        var (a, b) = (BuiltinTerrain.FromCatalog(j.ToJsonString())["two-floors"], BuiltinTerrain.FromCatalog(j.ToJsonString())["two-floors"]);
        Assert.Equal(32, a.Volumes.Count);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b with { Volumes = [.. b.Volumes.Skip(1)] });
    }

    static IReadOnlyDictionary<string, BuiltinTerrain> WithLooks(string looks) => BuiltinTerrain.Parse(JsonDocument.Parse($$"""
        [{ "id": "wood", "label": "Wood", "mesh": "wood", "kind": "area", "footprint": { "kind": "circle", "a": 3 }, "top": 6, "declarations": ["cover"], "looks": {{looks}} },
         { "id": "hill", "label": "Hill", "mesh": "hill", "kind": "solid", "footprint": { "kind": "circle", "a": 3 }, "top": 2, "declarations": [] }]
        """).RootElement, ["wood", "wood-pine", "hill"]);

    [Fact]
    public void A_look_is_its_piece_with_another_mesh()
    {
        var terrain = WithLooks("""[{ "id": "wood-pine", "label": "Pines", "mesh": "wood-pine" }]""");
        Assert.Equal(["wood", "wood-pine", "hill"], terrain.Keys);
        Assert.Equal(terrain["wood"] with { Name = "wood-pine", Mesh = "wood-pine", LookOf = "wood", Look = "Pines" }, terrain["wood-pine"]);
        Assert.Equal(["wood", "wood-pine"], BuiltinTerrain.LooksOf("wood", terrain).Select(t => t.Name));
        Assert.Equal(["wood", "wood-pine"], BuiltinTerrain.LooksOf("wood-pine", terrain).Select(t => t.Name));
        Assert.Equal(["hill"], BuiltinTerrain.LooksOf("hill", terrain).Select(t => t.Name));
        Assert.Empty(BuiltinTerrain.LooksOf("nothing", terrain));
    }

    [Theory]
    [InlineData("""[{ "id": "No", "label": "Pines", "mesh": "wood" }]""", "Terrain 'wood' has a look whose id 'No' is not a name.")]
    [InlineData("[null]", "Terrain 'wood' has a look whose id '' is not a name.")]
    [InlineData("""[{ "id": "wood", "label": "Pines", "mesh": "wood" }]""", "Terrain 'wood' is listed twice.")]
    [InlineData("""[{ "id": "hill", "label": "Pines", "mesh": "wood" }]""", "Terrain 'hill' is listed twice.")]
    [InlineData("""[{ "id": "wood-pine", "label": " ", "mesh": "wood" }]""", "Terrain 'wood-pine' has no label, or one over 64 characters.")]
    [InlineData("""[{ "id": "wood-pine", "label": "Pines", "mesh": "oak" }]""", "Terrain 'wood-pine' names mesh 'oak', which the catalog does not list.")]
    public void A_faulty_look_is_named(string looks, string fault) => Assert.Equal(fault, Assert.Throws<FormatException>(() => WithLooks(looks)).Message);
}
