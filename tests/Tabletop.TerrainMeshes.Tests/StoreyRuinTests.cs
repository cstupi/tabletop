using System.Numerics;

namespace Tabletop.TerrainMeshes.Tests;

/// <summary>The two-storey ruin (spec 2026-12-29-terrain-with-levels-design.md → Pieces): its size, its masonry against the prisms it
/// collides as, its openings and its floor.</summary>
public class StoreyRuinTests
{
    static readonly Model Ruin = MeshProbe.Build("two-storey-ruin");
    static readonly List<(Vector3 A, Vector3 B, Vector3 C)> Triangles = Ruin.Triangles();

    static IEnumerable<StoreyRuin.Prism> WallPrisms => StoreyRuin.Volumes.Where(v => v.Declarations.Contains("impassable"));

    [Fact]
    public void Is_authored_at_its_size_and_reaches_its_top()
    {
        Assert.Equal(new Vector3(8.5f, 7, 6.5f), Ruin.Inches);
        Assert.Equal(7f, Ruin.Inches().Max(p => p.Y), 2);
    }

    [Fact]
    public void Its_volumes_are_the_walls_the_floor_and_the_ground_inside_the_size()
    {
        Assert.InRange(StoreyRuin.Volumes.Count, 3, 32);
        Assert.All(StoreyRuin.Volumes, v =>
        {
            Assert.True(Math.Abs(v.X) + v.A / 2 <= 4.25 + 1e-6 && Math.Abs(v.Y) + v.B / 2 <= 3.25 + 1e-6 && v.Bottom >= 0 && v.Bottom < v.Top && v.Top <= 7, $"{v}");
        });
        var floor = Assert.Single(StoreyRuin.Volumes, v => v.Kind == "solid" && !v.Declarations.Contains("impassable"));
        Assert.Equal((7.0, 3.0, 2.75, 3.0), (floor.A, floor.B, floor.Bottom, floor.Top));
        Assert.Contains("blocks_line_of_sight", floor.Declarations);
        var ground = Assert.Single(StoreyRuin.Volumes, v => v.Kind == "area");
        Assert.Equal((8.5, 6.5, 0.0, 7.0), (ground.A, ground.B, ground.Bottom, ground.Top));
        Assert.All(WallPrisms, v => Assert.True(Math.Min(v.A, v.B) <= 0.4 + 1e-9 || v.Top - v.Bottom <= 0.7, $"{v}"));
    }

    [Fact]
    public void The_masonry_stands_within_a_quarter_inch_of_the_prisms()
    {
        var prisms = WallPrisms.ToList();
        foreach (var material in new[] { StoreyRuin.Stone, StoreyRuin.Dressed, StoreyRuin.Mortar })
            Assert.All(Ruin[material].Inches(Ruin), p => Assert.True(prisms.Min(v => Outside(v, p)) <= 0.25, $"{material.Name} at {p}"));
    }

    /// <summary>Every prism is drawn: a ray through the middle of each half-inch of it, across the wall, meets stone.</summary>
    [Fact]
    public void Every_wall_prism_is_filled_with_masonry()
    {
        foreach (var v in WallPrisms)
        {
            var alongX = v.B <= 0.4 + 1e-9;
            var length = alongX ? v.A : v.B;
            for (var s = -length / 2 + 0.25; s < length / 2 - 0.2; s += 0.25)
                for (var y = v.Bottom + 0.1; y < v.Top - 0.45; y += 0.25)
                {
                    var from = alongX ? new Vector3((float)(v.X + s), (float)y, (float)-v.Y - 0.5f) : new Vector3((float)v.X - 0.5f, (float)y, (float)(-v.Y + s));
                    var across = alongX ? Vector3.UnitZ : Vector3.UnitX;   // beside the joint too, when the ray falls in one
                    Assert.True(new[] { 0, 0.05f }.Any(d => MeshProbe.Hit(Triangles, from + new Vector3(alongX ? d : 0, d, alongX ? 0 : d), across, 1) is not null), $"a hole in {v} at {from}");
                }
        }
    }

    [Fact]
    public void Every_opening_is_clear_to_see_through()
    {
        Assert.Equal([6, 3, 0], StoreyRuin.Walls.Select(w => w.Openings.Count));
        foreach (var wall in StoreyRuin.Walls)
            foreach (var o in wall.Openings)
                for (var i = 0; i <= 6; i++)
                    for (var j = 0; j <= 6; j++)
                    {
                        var s = (float)(o.S0 + (o.S1 - o.S0) * (0.08 + 0.84 * i / 6)); var y = (float)(Math.Max(o.Bottom, 0.1) + (o.Top - o.Bottom) * (0.04 + 0.9 * j / 6));
                        var hit = MeshProbe.Hit(Triangles, wall.At(s, y, 0.3f), -wall.Outward, 0.6f);
                        Assert.True(hit is null, $"{wall.Name} {o}: something at s {s}, y {y}");
                    }
    }

    [Fact]
    public void The_windows_and_the_doorway_are_the_specs()
    {
        foreach (var o in StoreyRuin.Walls.SelectMany(w => w.Openings))
        {
            var (width, storey) = (Math.Round(o.S1 - o.S0, 6), o.Bottom >= 3 ? 3 : 0);
            Assert.Equal(2.5, o.Top - storey, 6);
            Assert.True((width, Math.Round(o.Bottom - storey, 6)) is (1.2, 0.4) or (1.2, 0.1) or (2.0, 0.0), $"{o}");
        }
    }

    [Fact]
    public void The_upper_floor_is_flat_at_three_inches()
    {
        var (x0, x1, z0, z1) = StoreyRuin.Floor;
        for (var x = x0 + 0.2; x < x1 - 0.25; x += 0.23)
            for (var z = z0 + 0.2; z < z1 - 0.05; z += 0.19)
                if (MathF.Abs((float)x - 1) > 0.6f || z < 0.1)   // the ladder's head
                    Assert.InRange(Highest(x, z), 2.95f, 3.05f);
        static float Highest(double x, double z) =>   // over a crack between boards, the board beside it
            new[] { 0f, 0.04f, -0.04f }.Max(d => MeshProbe.Down(Triangles, (float)x + d / 2, (float)z + d, 3.4f) ?? 0);
    }

    [Fact]
    public void Nothing_hangs_below_the_floor_over_the_ground_inside()
    {
        for (var x = -3.4f; x < 3.2f; x += 0.21f)
            for (var z = -2.45f; z < 0.3f; z += 0.17f)
                Assert.True(MeshProbe.Hit(Triangles, new(x, 0.7f, z), Vector3.UnitY, 2.04f) is null, $"something hangs at {x}, {z}");
    }

    /// <summary>How far a point lies outside a prism.</summary>
    static double Outside(StoreyRuin.Prism v, Vector3 p)
    {
        var (dx, dy, dz) = (Math.Max(0, Math.Abs(p.X - v.X) - v.A / 2), Math.Max(0, Math.Max(v.Bottom - p.Y, p.Y - v.Top)), Math.Max(0, Math.Abs(-p.Z - v.Y) - v.B / 2));
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}
