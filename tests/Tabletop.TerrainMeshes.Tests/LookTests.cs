using System.Numerics;
using System.Text.Json;

namespace Tabletop.TerrainMeshes.Tests;

/// <summary>A look is another mesh for a terrain entry, with the entry's own rules and size: it keeps the box and the surfaces of the entry's first mesh.</summary>
public class LookTests
{
    sealed record Look(string Entry, string First, string Id, string Label, string Mesh);

    static readonly string CatalogFile = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client/content/builtin/catalog.json"));

    static (List<string> Entries, List<Look> Looks) Client()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(CatalogFile));
        var entries = json.RootElement.GetProperty("terrain").EnumerateArray().ToList();
        static string S(JsonElement e, string name) => e.GetProperty(name).GetString()!;
        return (entries.Select(e => S(e, "id")).ToList(), entries.Where(e => e.TryGetProperty("looks", out _))
            .SelectMany(e => e.GetProperty("looks").EnumerateArray().Select(l => new Look(S(e, "id"), S(e, "mesh"), S(l, "id"), S(l, "label"), S(l, "mesh")))).ToList());
    }

    [Fact]
    public void Every_look_has_its_own_id_a_short_label_and_a_mesh_of_the_generators()
    {
        var (entries, looks) = Client();
        Assert.NotEmpty(looks);
        var ids = entries.Concat(looks.Select(l => l.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(looks, l =>
        {
            Assert.StartsWith(l.Entry + "-", l.Id);
            Assert.InRange(l.Label.Split(' ').Length, 1, 3);
            Assert.NotEqual(l.First, l.Mesh);
            Assert.Contains(Catalog.All, m => m.Name == l.Mesh);
        });
    }

    /// <summary>Entries that share a mesh offer the same looks.</summary>
    [Fact]
    public void The_same_terrain_at_another_size_has_the_same_looks()
    {
        foreach (var first in Client().Looks.GroupBy(l => l.First))
            Assert.Single(first.GroupBy(l => l.Entry).Select(e => string.Join(",", e.Select(l => $"{l.Label}={l.Mesh}"))).Distinct());
    }

    [Fact]
    public void A_look_is_fitted_as_the_first_mesh_is()
    {
        foreach (var (first, mesh) in Client().Looks.Select(l => (l.First, l.Mesh)).Distinct())
        {
            var (a, b) = (MeshProbe.Build(first), MeshProbe.Build(mesh));
            Assert.True((a.Round, a.Inches) == (b.Round, b.Inches), $"{mesh}: round {b.Round}, {b.Inches}; {first}: round {a.Round}, {a.Inches}");
        }
    }

    public static TheoryData<string, string, float> SolidLooks => new()
    {
        { "rock", "rock-spires", 0.75f }, { "rock", "rock-boulders", 0.9f }, { "hill", "hill-rocky", 0.95f }, { "barricade", "barricade-scrap", 0.75f }, { "barricade", "barricade-crates", 0.9f },
    };

    /// <summary>A Solid's look reaches the volume's top and fills it about as the first mesh does, seen from above.</summary>
    [Theory, MemberData(nameof(SolidLooks))]
    public void A_solid_look_fills_its_volume_as_the_first_mesh_does(string first, string look, float share)
    {
        static float Filled(string name)
        {
            var triangles = MeshProbe.Build(name).Triangles(); var inches = MeshProbe.Build(name).Inches;
            var sum = 0f; const int n = 24;
            for (var i = 0; i < n; i++)
                for (var j = 0; j < n; j++) sum += MeshProbe.Down(triangles, inches.X * ((i + 0.5f) / n - 0.5f), inches.Z * ((j + 0.5f) / n - 0.5f), inches.Y * 2) ?? 0;
            return sum / (n * n * inches.Y);
        }
        Assert.InRange(MeshProbe.Build(look).Parts.SelectMany(p => p.Positions).Max(p => p.Y), 0.99f, 1.0001f);
        var (was, now) = (Filled(first), Filled(look));
        Assert.True(now >= share * was, $"{look} fills {now:0.000} of its box, {first} {was:0.000}");
    }

    [Theory, InlineData("rock-spires"), InlineData("rock-boulders")]
    public void The_rocks_are_flat_at_their_top(string name)
    {
        var level = MeshProbe.Build(name).Triangles().Where(t => MathF.Min(t.A.Y, MathF.Min(t.B.Y, t.C.Y)) > 3.98f).Sum(t => Vector3.Cross(t.B - t.A, t.C - t.A).Length() / 2);
        Assert.True(level > 0.2f, $"{name}: {level:0.00} square inches at the top");
    }

    [Fact]
    public void The_rocky_hill_is_a_flat_plateau_inside_the_same_rim()
    {
        var model = MeshProbe.Build("hill-rocky");
        var ground = model[Hill.Ground].Positions;
        Assert.All(ground.Where(p => p.Y >= 1 - 1e-5f), p => Assert.True(new Vector2(p.X, p.Z).Length() <= Hill.Top / 2 + 1e-4f));
        Assert.All(ground.Where(p => new Vector2(p.X, p.Z).Length() < 0.22f), p => Assert.Equal(1f, p.Y));
        // In the unit box, as the hill is built. Nothing stands proud of the plateau or cuts into it.
        var triangles = model.Triangles();
        for (var k = 0; k < 200; k++)
        {
            var (r, t) = ((Hill.Top - 0.06f) / 2 * MathF.Sqrt((k + 0.5f) / 200), 2.4f * k + 0.1f);   // off the grid's own lines
            var y = MeshProbe.Down(triangles, r * MathF.Cos(t), r * MathF.Sin(t), 2);
            Assert.True(y is >= 0.99f and <= 1.0001f, $"{y} at {r:0.00}, angle {t:0.0}");
        }
    }

    [Fact]
    public void The_collapsed_ruins_floor_is_at_ground_level() =>
        Assert.True(MeshProbe.Build("ruins-collapsed")[Ruins.Floor].Positions.Max(p => p.Y) < 0.015f);

    /// <summary>Barricades stand end to end: the drawn line has no gap a model could be seen through, up to half its height.</summary>
    [Theory, InlineData("barricade-scrap"), InlineData("barricade-crates")]
    public void The_barricades_close_their_whole_length(string name)
    {
        var triangles = MeshProbe.Build(name).Triangles();
        for (var x = -1.4f; x <= 1.4f; x += 0.1f)
            Assert.True(MeshProbe.Hit(triangles, new(x, 0.4f, 2), -Vector3.UnitZ, 4) is not null, $"{name} is open at {x:0.0}\"");
    }

    /// <summary>A model that stands inside a crater is seen: only the rim and what lies on it rise.</summary>
    [Theory, InlineData("crater-flooded"), InlineData("crater-paved")]
    public void The_craters_are_hollow(string name)
    {
        var triangles = MeshProbe.Build(name).Triangles();
        float Mean(float r) => Enumerable.Range(0, 40).Average(k => MeshProbe.Down(triangles, r * MathF.Cos(k * MathF.Tau / 40), r * MathF.Sin(k * MathF.Tau / 40), 2) ?? 0);
        Assert.True(Mean(0.5f) < Mean(2) - 0.15f, $"{name}: {Mean(0.5f):0.00}\" in the middle, {Mean(2):0.00}\" on the rim");
    }
}
