using System.Numerics;
using System.Text.Json;

namespace Tabletop.TerrainMeshes.Tests;

/// <summary>The other looks of the woods, the jungle and the deadly vegetation: the first look's size and room to stand, another outline.</summary>
public class PlantLooksTests
{
    static readonly string CatalogFile = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client/content/builtin/catalog.json"));

    /// <summary>Every look of a planted piece beside the mesh it stands in for.</summary>
    public static TheoryData<string, string> Looks => new()
    {
        { "woods", "woods-pine" }, { "woods", "woods-autumn" }, { "woods", "woods-dead" }, { "woods", "woods-birch" }, { "woods", "woods-cactus" },
        { "jungle", "jungle-ferns" }, { "jungle", "jungle-palms" }, { "deadly-vegetation", "deadly-vegetation-spore" },
    };

    [Fact]
    public void The_catalog_offers_each_look_under_its_entry()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(CatalogFile));
        var entries = json.RootElement.GetProperty("terrain").EnumerateArray().ToList();
        var ids = entries.Select(e => e.GetProperty("id").GetString()!).ToList();
        var offered = new HashSet<(string, string)>();
        foreach (var entry in entries.Where(e => e.TryGetProperty("looks", out _)))
            foreach (var look in entry.GetProperty("looks").EnumerateArray())
            {
                var id = look.GetProperty("id").GetString()!;
                Assert.StartsWith(entry.GetProperty("id").GetString() + "-", id);
                Assert.InRange(look.GetProperty("label").GetString()!.Split(' ').Length, 1, 3);
                ids.Add(id); offered.Add((entry.GetProperty("mesh").GetString()!, look.GetProperty("mesh").GetString()!));
            }
        Assert.Equal(ids.Count, ids.Distinct().Count());
        foreach (var row in Looks) Assert.Contains(((string)row[0], (string)row[1]), offered);
        string[] Meshes(string id) => entries.Single(e => e.GetProperty("id").GetString() == id).GetProperty("looks").EnumerateArray().Select(l => l.GetProperty("mesh").GetString()!).ToArray();
        Assert.Equal(Meshes("forest"), Meshes("large-forest"));
    }

    [Theory, MemberData(nameof(Looks))]
    public void A_look_is_the_first_meshs_size(string first, string look)
    {
        var (a, b) = (MeshProbe.Build(first), MeshProbe.Build(look));
        Assert.Equal((a.Round, a.Inches), (b.Round, b.Inches));
        Assert.True(Top(b) > Top(a) - 0.05f, $"{look} is {Top(b) * 6}\" tall, {first} {Top(a) * 6}\"");   // both block sight up to 6"
    }

    /// <summary>The highest point drawn over each half inch of the footprint, seen from above, differs by an inch and more on average.</summary>
    [Theory, MemberData(nameof(Looks))]
    public void A_look_has_its_own_outline(string first, string look)
    {
        var (a, b) = (Heights(first), Heights(look));
        var differs = a.Zip(b, (x, y) => MathF.Abs(x - y)).Average();
        Assert.True(differs > 1, $"{look} differs from {first} by {differs}\"");
    }

    [Fact]
    public void The_woods_trunks_stand_a_base_apart()
    {
        foreach (var look in new[] { Woods.Mixed, Woods.Pine, Woods.Autumn, Woods.Dead, Woods.Birch, Woods.Cactus })
            foreach (var (t, i) in look.Trees.Select((t, i) => (t, i)))
            {
                Assert.All(look.Trees.Skip(i + 1), u => Assert.True(Vector2.Distance(t.At, u.At) >= 1.4f, $"{look.Name}: {t.At} and {u.At}"));
                Assert.True(t.At.Length() < 2.5f && t.Height <= 6.2f, $"{look.Name}: {t}");
            }
    }

    /// <summary>A 32 mm base and a model 1.25" tall fit between the trunks, stems and stones in as many places as in the first woods, or nearly.</summary>
    [Theory, InlineData("woods-pine"), InlineData("woods-autumn"), InlineData("woods-dead"), InlineData("woods-birch"), InlineData("woods-cactus")]
    public void Models_stand_between_the_trunks(string look)
    {
        var (first, here) = (Room("woods"), Room(look));
        Assert.True(here >= 0.8f * first, $"{look}: {here} places, woods {first}");
    }

    static float Top(Model m) => m.Parts.SelectMany(p => p.Positions).Max(p => p.Y);

    static float[] Heights(string name)
    {
        const int n = 12;
        var top = new float[n * n];
        foreach (var p in MeshProbe.Build(name).Parts.SelectMany(p => p.Positions))
        {
            var cell = Math.Clamp((int)((p.X + 0.5f) * n), 0, n - 1) * n + Math.Clamp((int)((p.Z + 0.5f) * n), 0, n - 1);
            top[cell] = MathF.Max(top[cell], p.Y * 6);
        }
        return top;
    }

    /// <summary>The spots, a quarter inch apart, where nothing solid from 0.4" to 1.25" up comes within a 32 mm base.</summary>
    static int Room(string name)
    {
        var solid = new List<Vector2>();
        foreach (var part in MeshProbe.Build(name).Parts.Where(p => p.Material.Name is "bark" or "stone"))
            for (var i = 0; i < part.Indices.Count; i += 3)
            {
                var (a, b, c) = (part.Positions[part.Indices[i]] * 6, part.Positions[part.Indices[i + 1]] * 6, part.Positions[part.Indices[i + 2]] * 6);
                for (var u = 0f; u <= 1; u += 0.1f)
                    for (var v = 0f; u + v <= 1; v += 0.1f)
                        if (a + (b - a) * u + (c - a) * v is { Y: > 0.4f and < 1.25f } p) solid.Add(new(p.X, p.Z));
            }
        var spots = 0;
        for (var x = -2.25f; x <= 2.25f; x += 0.25f)
            for (var z = -2.25f; z <= 2.25f; z += 0.25f)
                if (x * x + z * z <= 2.3f * 2.3f && solid.All(p => Vector2.DistanceSquared(p, new(x, z)) > 0.63f * 0.63f)) spots++;
        return spots;
    }
}
