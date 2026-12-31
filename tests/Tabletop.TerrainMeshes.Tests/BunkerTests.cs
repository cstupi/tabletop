using System.Numerics;

namespace Tabletop.TerrainMeshes.Tests;

/// <summary>The bunkers: their volumes, and their concrete against the prisms they collide as.</summary>
public class BunkerTests
{
    public static TheoryData<string> Names => ["bunker", "bunker-long"];

    static Bunker.Plan PlanOf(string name) => name == "bunker" ? Bunker.Short : Bunker.Long;

    static readonly Dictionary<string, List<(Vector3 A, Vector3 B, Vector3 C)>> Triangles = ((string[])["bunker", "bunker-long"]).ToDictionary(n => n, n => MeshProbe.Build(n).Triangles());

    [Theory, InlineData("bunker", 7f, 2, 1), InlineData("bunker-long", 12f, 4, 2)]
    public void It_has_its_size_its_slits_and_its_doorways(string name, float length, int slits, int doors)
    {
        var plan = PlanOf(name);
        Assert.Equal(new Vector3(length, 3, 4.5f), MeshProbe.Build(name).Inches);
        Assert.Equal([slits, doors, 1, 1], plan.Walls.Select(w => w.Openings.Count));
        foreach (var o in plan.Walls.SelectMany(w => w.Openings))
            if (o.Bottom > 0) Assert.Equal((0.6, 1.4), (o.Bottom, o.Top));
            else Assert.True(o.S1 - o.S0 >= 2 && o.Top >= 2.5, $"{o}");   // a 40 mm base passes
    }

    [Theory, MemberData(nameof(Names))]
    public void Its_volumes_are_the_walls_the_roof_and_the_ground_inside_the_size(string name)
    {
        var plan = PlanOf(name);
        Assert.InRange(plan.Volumes.Count, 3, 20);
        Assert.All(plan.Volumes, v => Assert.True(Math.Abs(v.X) + v.A / 2 <= plan.Length / 2 + 1e-6 && Math.Abs(v.Y) + v.B / 2 <= 2.25 + 1e-6 && v.Bottom >= 0 && v.Bottom < v.Top && v.Top <= 3, $"{v}"));
        var roof = Assert.Single(plan.Volumes, v => v.Kind == "solid" && !v.Declarations.Contains("impassable"));
        Assert.Equal(((double)plan.Length, 4.5, 0.0, 0.0, 2.75, 3.0), (roof.A, roof.B, roof.X, roof.Y, roof.Bottom, roof.Top));
        Assert.Equal(["blocks_line_of_sight"], roof.Declarations);
        var ground = Assert.Single(plan.Volumes, v => v.Kind == "area");
        Assert.Equal(((double)plan.Length, 4.5, 0.0, 2.75), (ground.A, ground.B, ground.Bottom, ground.Top));
        Assert.Equal(["cover"], ground.Declarations);
        Assert.All(Walls(plan), v => Assert.Equal(0.5, Math.Min(v.A, v.B)));
    }

    [Theory, MemberData(nameof(Names))]
    public void Every_wall_prism_is_filled_with_concrete(string name)
    {
        foreach (var v in Walls(PlanOf(name)))
        {
            var alongX = v.B == 0.5;
            var length = alongX ? v.A : v.B;
            for (var s = -length / 2 + 0.15; s < length / 2 - 0.1; s += 0.2)
                for (var y = v.Bottom + 0.12; y < v.Top - 0.1; y += 0.15)
                {
                    var from = alongX ? new Vector3((float)(v.X + s), (float)y, (float)-v.Y - 0.5f) : new Vector3((float)v.X - 0.5f, (float)y, (float)(-v.Y + s));
                    Assert.True(MeshProbe.Hit(Triangles[name], from, alongX ? Vector3.UnitZ : Vector3.UnitX, 1) is not null, $"a hole in {v} at {from}");
                }
        }
    }

    [Theory, MemberData(nameof(Names))]
    public void The_concrete_stays_inside_the_walls_and_the_roof(string name)
    {
        var (plan, model) = (PlanOf(name), MeshProbe.Build(name));
        var prisms = plan.Volumes.Where(v => v.Kind == "solid").ToList();
        foreach (var material in new[] { Bunker.Concrete, Bunker.Slab })
            Assert.All(model[material].Inches(model), p => Assert.True(prisms.Any(v =>
                Math.Abs(p.X - v.X) <= v.A / 2 + 0.01 && Math.Abs(-p.Z - v.Y) <= v.B / 2 + 0.01 && p.Y >= v.Bottom - 0.01 && p.Y <= v.Top + 0.01), $"{material.Name} at {p}"));
    }

    [Theory, MemberData(nameof(Names))]
    public void Every_slit_and_doorway_is_clear(string name)
    {
        foreach (var wall in PlanOf(name).Walls)
            foreach (var o in wall.Openings)
                for (var i = 0; i <= 12; i++)
                    for (var j = 0; j <= 8; j++)
                    {
                        var s = (float)(o.S0 + (o.S1 - o.S0) * (0.01 + 0.98 * i / 12)); var y = (float)(Math.Max(o.Bottom, 0.1) + 0.01 + (o.Top - Math.Max(o.Bottom, 0.1) - 0.02) * j / 8);
                        Assert.True(MeshProbe.Hit(Triangles[name], wall.At(s, y, 0.4f), -wall.Outward, 0.8f) is null, $"{wall.Name} {o}: something at s {s}, y {y}");
                    }
    }

    [Theory, MemberData(nameof(Names))]
    public void The_roof_is_flat_at_three_inches_with_nothing_on_it(string name)
    {
        var plan = PlanOf(name);
        for (var x = -plan.Length / 2 + 0.45f; x < plan.Length / 2 - 0.4f; x += 0.173f)
            for (var z = -1.8f; z < 1.85f; z += 0.131f)
                Assert.InRange(MeshProbe.Down(Triangles[name], x, z, 4) ?? 0, 2.95f, 3.0001f);
    }

    [Theory, MemberData(nameof(Names))]
    public void The_inside_is_clear_from_the_floor_to_the_roof(string name)
    {
        var half = PlanOf(name).Length / 2 - 0.5f;
        Assert.DoesNotContain(MeshProbe.Build(name).Inches(), p => MathF.Abs(p.X) < half - 0.01f && MathF.Abs(p.Z) < 1.74f && p.Y > 0.07f && p.Y < 2.74f);
    }

    static IEnumerable<StoreyRuin.Prism> Walls(Bunker.Plan plan) => plan.Volumes.Where(v => v.Declarations.Contains("impassable"));
}
