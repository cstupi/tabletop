using System.Numerics;

namespace Tabletop.TerrainMeshes.Tests;

/// <summary>Reads a model as it is drawn, in inches: its points, and what a ray meets.</summary>
static class MeshProbe
{
    public static Model Build(string name) => Catalog.All.Single(m => m.Name == name).Build();

    public static IEnumerable<Vector3> Inches(this Part part, Model model) => part.Positions.Select(p => p * model.Inches);

    public static IEnumerable<Vector3> Inches(this Model model) => model.Parts.SelectMany(p => p.Inches(model));

    public static List<(Vector3 A, Vector3 B, Vector3 C)> Triangles(this Model model) => model.Parts.SelectMany(p =>
        Enumerable.Range(0, p.Triangles).Select(i => (p.Positions[p.Indices[3 * i]] * model.Inches, p.Positions[p.Indices[3 * i + 1]] * model.Inches, p.Positions[p.Indices[3 * i + 2]] * model.Inches))).ToList();

    /// <summary>The distance to the first triangle a ray meets, or null.</summary>
    public static float? Hit(List<(Vector3 A, Vector3 B, Vector3 C)> triangles, Vector3 from, Vector3 dir, float reach)
    {
        float? best = null;
        foreach (var (a, b, c) in triangles)
        {
            var (e1, e2) = (b - a, c - a);
            var p = Vector3.Cross(dir, e2); var det = Vector3.Dot(e1, p);
            if (MathF.Abs(det) < 1e-10f) continue;
            var s = from - a; var u = Vector3.Dot(s, p) / det;
            if (u is < 0 or > 1) continue;
            var q = Vector3.Cross(s, e1); var v = Vector3.Dot(dir, q) / det;
            if (v < 0 || u + v > 1) continue;
            var t = Vector3.Dot(e2, q) / det;
            if (t >= 0 && t <= (best ?? reach)) best = t;
        }
        return best;
    }

    /// <summary>The height of what is drawn under a point, looking straight down from <paramref name="from"/>.</summary>
    public static float? Down(List<(Vector3 A, Vector3 B, Vector3 C)> triangles, float x, float z, float from) =>
        Hit(triangles, new(x, from, z), -Vector3.UnitY, from) is { } d ? from - d : null;
}
