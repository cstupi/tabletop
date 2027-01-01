using System.Numerics;
using System.Text.Json;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.TerrainMeshes.Tests;

public class TerrainMeshTests
{
    public static TheoryData<string> Names => new(Catalog.All.Select(m => m.Name));
    static Model Build(string name) => Catalog.All.Single(m => m.Name == name).Build();
    static IEnumerable<Vector3> Points(Model m) => m.Parts.SelectMany(p => p.Positions);

    static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client/content/builtin"));

    /// <summary>The client's catalog: its mesh list and, per terrain entry, the mesh, the size it is fitted to (round or not, a, b, top) and whether a Solid reaches that top.</summary>
    static (List<string> Meshes, List<(string Id, string Mesh, bool Circle, float A, float B, float Top, bool Solid)> Terrain) Client()
    {
        var text = File.ReadAllText(Path.Combine(Root, "catalog.json"));
        using var json = JsonDocument.Parse(text);
        var meshes = json.RootElement.GetProperty("meshes").EnumerateArray().Select(m => m.GetString()!).ToList();
        var terrain = BuiltinTerrain.FromCatalog(text).Values.Select(t => (t.Name, t.Mesh, t.Size.Footprint.Kind == FootprintKind.Circle, (float)t.Size.Footprint.A, (float)t.Size.Footprint.B,
            (float)t.Size.Top, t.Volumes.Any(v => v.Kind == VolumeKind.Solid && v.Top == t.Size.Top))).ToList();
        return (meshes, terrain);
    }

    [Fact]
    public void The_catalog_writes_every_mesh_the_client_lists_and_each_is_drawn_by_an_entry()
    {
        var (meshes, terrain) = Client();
        Assert.Equal(meshes, Catalog.All.Select(m => m.Name));
        Assert.Equal(meshes.Order(), terrain.Select(t => t.Mesh).Distinct().Order());
    }

    /// <summary>A mesh is shared only by entries that are the same thing at another size; every other entry has its own.</summary>
    [Fact]
    public void Only_the_same_terrain_at_other_sizes_shares_a_mesh()
    {
        var catalog = BuiltinTerrain.FromCatalog(File.ReadAllText(Path.Combine(Root, "catalog.json")));
        // Looks share a mesh only where their pieces share theirs, and no look draws its piece's own.
        foreach (var g in catalog.Values.Where(t => t.LookOf is not null).GroupBy(t => t.Mesh))
        {
            var own = Assert.Single(g.Select(l => catalog[l.LookOf!].Mesh).Distinct());
            Assert.NotEqual(own, g.Key);
            Assert.Equal(catalog.Values.Where(t => t.LookOf is null && t.Mesh == own).Select(t => t.Name).Order(), g.Select(l => l.LookOf!).Order());
        }
        var shared = Client().Terrain.Where(t => catalog[t.Id].LookOf is null).GroupBy(t => t.Mesh).Where(g => g.Count() > 1).ToDictionary(g => g.Key, g => g.Select(t => t.Id).Order().ToList());
        Assert.Equal(new Dictionary<string, List<string>>
        {
            ["hill"] = ["hill", "large-hill", "steep-hill"],
            ["woods"] = ["forest", "large-forest"],
            ["ruins"] = ["large-ruins", "ruin", "ruins"],
        }, shared);
    }

    /// <summary>Each entry's mesh fills that entry's footprint: round meshes for circles, and a mesh authored in inches is authored
    /// at its entry's footprint and top, so it is fitted without distortion.</summary>
    [Fact]
    public void Each_entry_draws_a_mesh_shaped_for_its_footprint_and_height()
    {
        foreach (var t in Client().Terrain)
        {
            var m = Build(t.Mesh);
            Assert.True(m.Round == t.Circle, $"{t.Id}: {t.Mesh} round = {m.Round}");
            if (m.Inches == Vector3.One) continue;
            var span = t.Circle ? new Vector3(2 * t.A, t.Top, 2 * t.A) : new Vector3(t.A, t.Top, t.B);
            Assert.True(Vector3.Distance(span, m.Inches) < 1e-4f, $"{t.Id}: {t.Mesh} is authored at {m.Inches}, the entry is {span}");
        }
    }

    [Theory, MemberData(nameof(Names))]
    public void Stays_in_the_unit_box_and_reaches_up_from_the_ground(string name)
    {
        var m = Build(name);
        const float e = 1e-4f;
        Assert.All(Points(m), p =>
        {
            Assert.InRange(p.Y, 0, 1 + e);
            Assert.InRange(p.X, -0.5f - e, 0.5f + e); Assert.InRange(p.Z, -0.5f - e, 0.5f + e);
            if (m.Round) Assert.True(p.X * p.X + p.Z * p.Z <= 0.25f + e);
        });
        Assert.True(Points(m).Max(p => p.Y) > 0.05f);
        Assert.True(Points(m).Max(p => p.X) > 0.45f && Points(m).Min(p => p.Z) < -0.45f, "fills its footprint");
    }

    /// <summary>The Solid built-ins' tops are their volume's top: a model rests on the volume (Collision.RestHeight), so the
    /// drawn surface reaches it, within 0.02".</summary>
    [Fact]
    public void A_solid_piece_reaches_its_volumes_top()
    {
        foreach (var t in Client().Terrain.Where(t => t.Solid).DistinctBy(t => t.Mesh))
            Assert.True((1 - Points(Build(t.Mesh)).Max(p => p.Y)) * t.Top is > -0.01f and < 0.02f, $"{t.Mesh} stops short of its volume's top");
    }

    [Theory, MemberData(nameof(Names))]
    public void Stays_within_the_triangle_budget_with_coloured_unit_normals(string name)
    {
        var m = Build(name);
        Assert.InRange(m.Triangles, 500, Budget.Triangles);
        foreach (var part in m.Parts)
        {
            Assert.Equal(part.Positions.Count, part.Normals.Count); Assert.Equal(part.Positions.Count, part.Colours.Count);
            Assert.Equal(0, part.Indices.Count % 3);
            Assert.All(part.Indices, i => Assert.InRange(i, 0, part.Positions.Count - 1));
            Assert.All(part.Normals, n => Assert.Equal(1f, n.Length(), 3));
            Assert.All(part.Colours, c => Assert.True(c.X is >= 0 and <= 1 && c.Y is >= 0 and <= 1 && c.Z is >= 0 and <= 1 && c.W == 1));
        }
    }

    /// <summary>Front faces are counter-clockwise (glTF): every triangle faces the way its vertices' normals, summed, point. Judged
    /// where the mesh is drawn, scaled back to its authored inches (a 6" marsh 0.2" high is 30 times steeper in the unit box):
    /// under that scale a face normal and a vertex normal both divide by the inches, so the dot product weighs each axis by 1 / inches².</summary>
    [Fact]
    public void Triangles_face_their_normals()
    {
        foreach (var (name, build) in Catalog.All)
        {
            var model = build();
            var weight = Vector3.One / (model.Inches * model.Inches);
            foreach (var part in model.Parts)
                for (var i = 0; i < part.Indices.Count; i += 3)
                {
                    var (a, b, c) = (part.Positions[part.Indices[i]], part.Positions[part.Indices[i + 1]], part.Positions[part.Indices[i + 2]]);
                    var cross = Vector3.Cross(b - a, c - a);
                    if (cross.Length() < 1e-6f) continue;
                    var normal = part.Normals[part.Indices[i]] + part.Normals[part.Indices[i + 1]] + part.Normals[part.Indices[i + 2]];
                    Assert.True(Vector3.Dot(cross * weight, normal) > 0, $"{name}/{part.Material.Name} triangle {i / 3} is wound against its normals");
                }
        }
    }

    [Fact]
    public void The_hill_tops_are_flat_plateaus_inside_the_rim()
    {
        Assert.Equal((1f, 0f), (Hill.Slope(0), Hill.Slope(1)));
        for (var s = 0f; s < 1; s += 0.01f) Assert.True(Hill.Slope(s + 0.01f) <= Hill.Slope(s) + 1e-6f);
        foreach (var m in new[] { Hill.Round(), Hill.Square() })
        {
            var ground = m[Hill.Ground].Positions;
            var top = ground.Where(p => p.Y >= 1 - 1e-5f).ToList();
            Assert.Contains(top, p => p.X == 0 && p.Z == 0);
            Assert.All(top, p => Assert.True(MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Z)) <= Hill.Top / 2 + 1e-4f));
            Assert.All(ground.Where(p => p.X * p.X + p.Z * p.Z < 0.22f * 0.22f), p => Assert.Equal(1f, p.Y));   // a model stands on the drawn top
        }
    }

    [Fact]
    public void The_ruins_floor_is_at_ground_level()
    {
        var floor = Ruins.Build()[Ruins.Floor].Positions;
        Assert.True(floor.Max(p => p.Y) < 0.015f);   // ruins are walk-in ground (Area): models stand on the table inside
    }

    [Fact]
    public void The_ruin_pieces_floors_are_at_ground_level()
    {
        foreach (var m in new[] { RuinPieces.Corner(), RuinPieces.Field() })
            Assert.True(m[Ruins.Floor].Positions.Max(p => p.Y) * m.Inches.Y < 0.06f, $"{m.Name}: the floor stands off the table");
    }

    [Theory, MemberData(nameof(Names))]
    public void Writes_a_small_binary_gltf_with_one_material_per_primitive(string name)
    {
        var model = Build(name);
        var glb = Glb.Of(model);
        Assert.True(glb.Length < Budget.Bytes, $"{name}.glb is {glb.Length} bytes");
        Assert.Equal((0x46546C67u, 2u, (uint)glb.Length), (BitConverter.ToUInt32(glb, 0), BitConverter.ToUInt32(glb, 4), BitConverter.ToUInt32(glb, 8)));
        var jsonLength = (int)BitConverter.ToUInt32(glb, 12);
        Assert.Equal(0x4E4F534Au, BitConverter.ToUInt32(glb, 16));
        var binLength = (int)BitConverter.ToUInt32(glb, 20 + jsonLength);
        using var json = JsonDocument.Parse(glb.AsMemory(20, jsonLength));
        var root = json.RootElement;
        Assert.Equal(binLength, root.GetProperty("buffers")[0].GetProperty("byteLength").GetInt32());
        var accessors = root.GetProperty("accessors"); var views = root.GetProperty("bufferViews");
        foreach (var view in views.EnumerateArray())
            Assert.True(view.GetProperty("byteOffset").GetInt32() % 4 == 0 && view.GetProperty("byteOffset").GetInt32() + view.GetProperty("byteLength").GetInt32() <= binLength);
        var primitives = root.GetProperty("meshes").EnumerateArray().SelectMany(m => m.GetProperty("primitives").EnumerateArray()).ToList();
        Assert.Equal(model.Parts.Count(), primitives.Count);
        Assert.Equal(primitives.Count, root.GetProperty("materials").GetArrayLength());
        var triangles = 0;
        foreach (var p in primitives)
        {
            var attributes = p.GetProperty("attributes");
            var count = accessors[attributes.GetProperty("POSITION").GetInt32()].GetProperty("count").GetInt32();
            Assert.Equal(count, accessors[attributes.GetProperty("NORMAL").GetInt32()].GetProperty("count").GetInt32());
            Assert.Equal(count, accessors[attributes.GetProperty("COLOR_0").GetInt32()].GetProperty("count").GetInt32());
            triangles += accessors[p.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32() / 3;
            var material = root.GetProperty("materials")[p.GetProperty("material").GetInt32()];
            Assert.InRange(material.GetProperty("pbrMetallicRoughness").GetProperty("roughnessFactor").GetSingle(), 0, 1);
        }
        Assert.Equal(model.Triangles, triangles);
        // Translucent materials (smog, water) sit in their own node, so the client can keep them out of the shadow pass.
        var nodes = root.GetProperty("meshes").EnumerateArray().Select(m => m.GetProperty("primitives").EnumerateArray()
            .Select(p => root.GetProperty("materials")[p.GetProperty("material").GetInt32()].GetProperty("alphaMode").GetString()).Distinct().ToList()).ToList();
        Assert.All(nodes, modes => Assert.Single(modes));
        Assert.All(root.GetProperty("nodes").EnumerateArray(), n => Assert.False(n.TryGetProperty("matrix", out _) || n.TryGetProperty("translation", out _) || n.TryGetProperty("scale", out _)));
    }


    [Fact]
    public void The_shipped_meshes_fit_the_built_in_budget() =>
        Assert.InRange(Directory.GetFiles(Path.Combine(Root, "terrain"), "*.glb").Sum(f => new FileInfo(f).Length), 1, Budget.TotalBytes);

    /// <summary>The stamp names this source and these files (Stamp: a fresh build differs between C runtimes).</summary>
    [Fact]
    public void The_shipped_meshes_are_the_generators_output()
    {
        var dir = Path.Combine(Root, "terrain");
        var source = Path.GetFullPath(Path.Combine(Root, "../../../scripts/TerrainMeshes"));
        Assert.Equal(Catalog.All.Select(m => m.Name).Order(), Directory.GetFiles(dir, "*.glb").Select(Path.GetFileNameWithoutExtension).Order());
        var stamp = File.ReadAllText(Path.Combine(source, Stamp.FileName));
        Assert.True(stamp == Stamp.Of(source, Catalog.All.Select(m => (m.Name, File.ReadAllBytes(Path.Combine(dir, $"{m.Name}.glb"))))),
            "the shipped meshes are stale: run scripts/terrain-meshes");
    }

    /// <summary>Also the determinism check: the shipped files were written by another process on this machine's C runtime.</summary>
    [Fact]
    public void The_generator_is_deterministic()
    {
        foreach (var (name, build) in Catalog.All)
            Assert.True(SameGlb(Glb.Of(build()), Glb.Of(Catalog.Generate(name))), $"{name} differs between two builds");
    }

    /// <summary>Byte-identical, or the same file but for float rounding: MathF's results differ in the last bits between CPUs,
    /// so a mesh generated on one machine is checked on another. The same JSON but for numbers within 1e-4, absolute below 1 and relative above (its length may differ),
    /// and every 4-byte word of BIN equal or two normal floats within that tolerance (indices and other integers stay exact:
    /// as floats they are denormal or zero).</summary>
    static bool SameGlb(byte[] a, byte[] b)
    {
        if (a.AsSpan().SequenceEqual(b)) return true;
        if (a.Length < 28 || b.Length < 28) return false;
        int la = BitConverter.ToInt32(a, 12), lb = BitConverter.ToInt32(b, 12);   // the JSON chunk's length can differ with a float's printed digits
        using var ja = JsonDocument.Parse(a.AsMemory(20, la)); using var jb = JsonDocument.Parse(b.AsMemory(20, lb));
        if (!SameJson(ja.RootElement, jb.RootElement)) return false;
        var binA = a.AsSpan(20 + la + 8); var binB = b.AsSpan(20 + lb + 8);
        if (binA.Length != binB.Length) return false;
        for (var i = 0; i + 4 <= binA.Length; i += 4)
        {
            if (binA.Slice(i, 4).SequenceEqual(binB.Slice(i, 4))) continue;
            float x = BitConverter.ToSingle(binA.Slice(i, 4)), y = BitConverter.ToSingle(binB.Slice(i, 4));
            if (!float.IsNormal(x) || !float.IsNormal(y) || !Near(x, y)) return false;
        }
        return true;
    }

    static bool Near(double x, double y) => Math.Abs(x - y) <= 1e-4 * Math.Max(1, Math.Max(Math.Abs(x), Math.Abs(y)));   // absolute 1e-4 near zero (normals, colours), relative above 1

    static bool SameJson(JsonElement x, JsonElement y) => (x.ValueKind, y.ValueKind) switch
    {
        (JsonValueKind.Number, JsonValueKind.Number) => x.GetRawText() == y.GetRawText() || Near(x.GetDouble(), y.GetDouble()),
        (JsonValueKind.Object, JsonValueKind.Object) => x.EnumerateObject().Count() == y.EnumerateObject().Count()
            && x.EnumerateObject().All(p => y.TryGetProperty(p.Name, out var q) && SameJson(p.Value, q)),
        (JsonValueKind.Array, JsonValueKind.Array) => x.GetArrayLength() == y.GetArrayLength() && x.EnumerateArray().Zip(y.EnumerateArray()).All(t => SameJson(t.First, t.Second)),
        var (k, l) when k == l => x.GetRawText() == y.GetRawText(),
        _ => false,
    };
}
