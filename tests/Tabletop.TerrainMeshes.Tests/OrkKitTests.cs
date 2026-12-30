using System.Numerics;

namespace Tabletop.TerrainMeshes.Tests;

/// <summary>The ork kit (spec 2026-12-29-terrain-with-levels-design.md → Pieces): each piece fills its size, its decks are flat at their
/// height and clear beneath, its ramp is a plane, and walkways meet square.</summary>
public class OrkKitTests
{
    /// <summary>Each piece's size: across, high, deep.</summary>
    public static readonly TheoryData<string, float, float, float> Sizes = new()
    {
        { "ork-walkway-short", 3.5f, 3, 3.5f }, { "ork-walkway", 7, 3, 3.5f }, { "ork-platform", 7, 3, 7 }, { "ork-ramp", 3, 3, 6 },
        { "ork-ladder", 1, 3, 0.5f }, { "ork-railing", 3.5f, 0.6f, 0.25f }, { "ork-hut", 4, 3, 3 }, { "ork-watchtower", 4.5f, 6.6f, 6.5f },
        { "ork-palisade", 6, 2, 0.5f }, { "ork-gate", 6, 4.5f, 0.5f },
    };

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Each_piece_fills_its_size(string name, float a, float top, float b)
    {
        var model = MeshProbe.Build(name);
        Assert.Equal(new Vector3(a, top, b), model.Inches);
        var points = model.Inches().ToList();
        var (min, max) = (points.Aggregate(Vector3.Min), points.Aggregate(Vector3.Max));
        Assert.InRange(min.Y, 0, 0.02f);
        Assert.InRange(max.Y, top - 0.02f, top + 1e-3f);
        foreach (var (reach, half) in new[] { (-min.X, a / 2), (max.X, a / 2), (-min.Z, b / 2), (max.Z, b / 2) }) Assert.InRange(reach, half - 0.06f, half + 1e-3f);
    }

    /// <summary>Every deck: its corner nearest the left and back, the far one, its height, and where to look down on it from.</summary>
    public static readonly TheoryData<string, float, float, float, float, float, float> Decks = new()
    {
        { "ork-walkway-short", -1.75f, -1.75f, 1.75f, 1.75f, 3, 9 }, { "ork-walkway", -3.5f, -1.75f, 3.5f, 1.75f, 3, 9 }, { "ork-platform", -3.5f, -3.5f, 3.5f, 3.5f, 3, 9 },
        { "ork-watchtower", -2.25f, -3.25f, 2.25f, 3.25f, 3, 5.6f }, { "ork-watchtower", -2.25f, -3.25f, 2.25f, 1.25f, 6, 9 },
    };

    [Theory]
    [MemberData(nameof(Decks))]
    public void Decks_are_flat_at_their_height(string name, float x0, float z0, float x1, float z1, float top, float from)
    {
        var triangles = MeshProbe.Build(name).Triangles();
        // Clear of the edges, where the posts and parapets of a deck stand.
        for (var x = x0 + 0.4f; x <= x1 - 0.39f; x += 0.137f)
            for (var z = z0 + 0.4f; z <= z1 - 0.39f; z += 0.211f)
            {
                if (name == "ork-watchtower" && top < 4 && MathF.Abs(x) > 1.85f && z is > 0.8f and < 1.3f) continue;   // the upper deck's front posts
                // A joint or a crack between boards is no hole: the board beside it is what a base stands on.
                var height = new[] { 0, -0.05f, 0.05f }.SelectMany(d => new[] { MeshProbe.Down(triangles, x + d, z, from), MeshProbe.Down(triangles, x, z + d, from) }).Max();
                Assert.NotNull(height);
                Assert.InRange(height.Value, top - 0.05f, top + 0.05f);
            }
    }

    [Theory]
    [MemberData(nameof(Decks))]
    public void Beneath_a_deck_only_the_corner_posts_stand(string name, float x0, float z0, float x1, float z1, float top, float _)
    {
        var floor = top > 4 ? 3.1f : 0;
        Assert.All(MeshProbe.Build(name).Triangles().Where(t => new[] { t.A, t.B, t.C }.Any(p => p.Y > floor && p.Y < top - 0.251f)
            && new[] { t.A, t.B, t.C }.All(p => p.Y >= floor - 0.2f)), t =>
        {
            foreach (var p in new[] { t.A, t.B, t.C })
                Assert.True(top > 4 && p.Z < z0 + 0.12f   // the banner hangs in the plane of the upper deck's back edge
                    || MathF.Min(p.X - x0, x1 - p.X) <= 0.4f && MathF.Min(p.Z - z0, z1 - p.Z) <= 0.4f, $"{p}");
        });
    }

    [Theory]
    [InlineData("ork-walkway-short", 3.5f)]
    [InlineData("ork-walkway", 7)]
    public void A_walkways_ends_are_straight_and_reach_its_edge(string name, float a)
    {
        var triangles = MeshProbe.Build(name).Triangles();
        foreach (var s in new[] { -1f, 1f })
            for (var z = -1.6f; z <= 1.61f; z += 0.2f)
                Assert.InRange(MeshProbe.Hit(triangles, new(s * (a / 2 + 1), 2.94f, z), new(-s, 0, 0), 2)!.Value, 0.999f, 1.03f);
    }

    [Fact]
    public void The_ramp_is_one_plane_from_the_ground_to_a_decks_height()
    {
        var triangles = MeshProbe.Build("ork-ramp").Triangles();
        for (var x = -1.3f; x <= 1.31f; x += 0.13f)
            for (var z = -2.9f; z <= 2.91f; z += 0.097f)
            {
                var height = new[] { 0, -0.05f, 0.05f }.Max(d => MeshProbe.Down(triangles, x, z + d, 6) is { } h ? h + d / 2 : float.MinValue);
                Assert.InRange(height, (3 - z) / 2 - 0.1f, (3 - z) / 2 + 0.1f);
            }
    }

    [Fact]
    public void The_gate_is_clear_between_its_posts_up_to_the_crossbar() =>
        Assert.All(MeshProbe.Build("ork-gate").Inches(), p => Assert.True(MathF.Abs(p.X) >= 2.5f - 1e-3f || p.Y >= 3.5f - 1e-3f, $"{p}"));

    [Fact]
    public void The_watchtowers_parapets_leave_the_front_open()
    {
        Assert.DoesNotContain(MeshProbe.Build("ork-watchtower").Inches(), p => p.Y > 6.06f && MathF.Abs(p.X) < 1.9f && p.Z > -2.9f);
        var triangles = MeshProbe.Build("ork-watchtower").Triangles();
        foreach (var (from, dir) in new[] { (new Vector3(-1, 6.25f, -1), -Vector3.UnitZ), (new(1, 6.25f, -1), Vector3.UnitX), (new(-1, 6.25f, -1), -Vector3.UnitX) })
            Assert.NotNull(MeshProbe.Hit(triangles, from, dir, 3));
    }
}
