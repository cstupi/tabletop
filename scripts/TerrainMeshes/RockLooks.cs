using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The large rock's other looks (4" × 4", 4" high, Solid), on the same flocked base and in the same stone: <see cref="Spires"/>, a stand of
/// narrow towers, and <see cref="Boulders"/>, a pile of great rounded stones. Both are flat at 4".</summary>
public static class RockLooks
{
    static Model Blank(string name) => new(name, round: false, new Vector3(4, 4, 4));

    /// <summary>Spires: six towers of strata out of one foot with gaps between them, two of them flat at the top and the others broken off lower at a slant.</summary>
    public static Model Spires()
    {
        var model = Blank("rock-spires");
        var pen = new Pen(model[Rock.Stone]);
        var seed = 20;
        void Tower(float x, float z, float height, float rx, float rz, float yaw, float taper, float pitch = 0, float roll = 0) => Crag.Stack(pen, new Crag.Strata
        {
            Centre = new(x, z), Base = -0.25f, Height = height, Radii = new(rx, rz), Yaw = yaw, Pitch = pitch, Roll = roll, Layers = Math.Max(2, (int)(height * 1.9f)), Cuts = 6, LayerCuts = 2, Cracks = 3, Chips = (int)(4 * height),
            Columns = 44, RowStep = 0.2f, Taper = taper, Lumps = 0.1f, Inset = 0.08f, Groove = 0.06f, Dip = 0.12f, DipToward = 0.8f, Shift = 0.1f, Seed = seed++,
        }, Rock.Paint(seed));
        Tower(0, 0, 0.8f, 1.6f, 1.5f, 0.3f, 0.2f);   // the foot they share
        Tower(-0.55f, -0.38f, 4, 1.0f, 0.9f, 0.4f, 0.25f);
        Tower(0.76f, 0.4f, 4, 0.84f, 0.8f, 1.2f, 0.22f);
        Tower(-0.72f, 0.98f, 2.85f, 0.66f, 0.62f, 2.1f, 0.34f, 0.07f, -0.05f);
        Tower(0.88f, -0.95f, 2.3f, 0.7f, 0.6f, 0.2f, 0.3f, -0.06f, -0.08f);
        Tower(-1.4f, 0.2f, 1.55f, 0.46f, 0.48f, 1.7f, 0.28f, 0.08f, 0.1f);
        Tower(1.4f, -0.25f, 1.3f, 0.44f, 0.42f, 0.9f, 0.28f, -0.1f, 0.08f);
        Rock.Foot(model, new Random(63), [(0.15f, 1.5f, 0.5f), (-1.45f, -1.1f, 0.42f), (1.5f, 1.1f, 0.4f), (0.0f, -1.55f, 0.45f)], 90);
        return model;
    }

    /// <summary>Boulders: four great rounded stones shoulder to shoulder, two bedded on them, one flat on top of all, and smaller ones wedged between.</summary>
    public static Model Boulders()
    {
        var model = Blank("rock-boulders");
        var rng = new Random(67);
        foreach (var (x, y, z, rx, ry, rz, level) in new[]
        {
            (-0.85f, 0.85f, 0.78f, 1.1f, 1.08f, 1.05f, 4), (0.9f, 0.75f, 0.85f, 1.05f, 0.98f, 1.0f, 4), (0.85f, 0.9f, -0.88f, 1.1f, 1.12f, 1.05f, 4), (-0.88f, 0.75f, -0.85f, 1.05f, 0.98f, 1.05f, 4),
            (-0.5f, 2.1f, 0.3f, 1.12f, 0.95f, 1.0f, 4), (0.72f, 2.05f, -0.12f, 1.0f, 0.9f, 1.08f, 4), (-0.3f, 2.0f, -0.85f, 0.72f, 0.66f, 0.66f, 3),
            (0.1f, 3.35f, 0.0f, 1.18f, 1.25f, 1.08f, 4),
            (0.1f, 0.35f, 1.62f, 0.42f, 0.42f, 0.34f, 3), (1.68f, 0.28f, 0.05f, 0.3f, 0.36f, 0.36f, 3), (-1.7f, 0.26f, 0.0f, 0.28f, 0.34f, 0.36f, 3), (0.35f, 1.72f, 0.98f, 0.42f, 0.38f, 0.4f, 3),
        })
            Boulder(model[Rock.Stone], rng, new(x, y, z), new(rx, ry, rz), level);
        Rock.Foot(model, rng, [(-1.4f, 1.45f, 0.4f), (1.55f, 1.35f, 0.36f), (-0.2f, -1.7f, 0.36f)], 80);
        return model;
    }

    static readonly Vector4 Granite = Rgb(0.52f, 0.5f, 0.47f), Warm = Rgb(0.53f, 0.48f, 0.41f), Low = Rgb(0.3f, 0.28f, 0.25f), Pale = Rgb(0.5f, 0.52f, 0.36f);

    /// <summary>A weathered boulder of <paramref name="radii"/> about <paramref name="centre"/>: a ball cut by a dozen planes whose arrises have worn round and pale,
    /// pitted; lichen on top, dark at the foot. Smooth-shaded.</summary>
    static void Boulder(Part part, Random rng, Vector3 centre, Vector3 radii, int level)
    {
        float U() => (float)rng.NextDouble();
        var seed = rng.Next(10_000);
        var planes = Enumerable.Range(0, 14).Select(_ => (Normal: Foliage.Sphere(rng), At: 0.66f + 0.26f * U())).ToArray();
        var stone = Mix(Granite, Warm, U()); var tone = 0.92f + 0.22f * U();
        var (unit, faces) = Shapes.Icosphere(level);
        var worn = new float[unit.Length];
        var points = unit.Select((u, k) =>
        {
            const float power = 22;
            var bites = planes.Select(p => MathF.Max(0, Vector3.Dot(u, p.Normal)) / p.At).OrderDescending().Take(2).ToArray();
            worn[k] = Smooth(0.09f, 0.01f, bites[0] - bites[1]) * Smooth(0.95f, 1.05f, bites[0]);   // where two faces meet
            var d = MathF.Pow(1 + planes.Sum(p => MathF.Pow(MathF.Max(0, Vector3.Dot(u, p.Normal)) / p.At, power)), -1 / power);
            d *= 1 + 0.06f * (Fbm(u * 2.3f + new Vector3(seed), seed) * 2 - 1) - 0.05f * Smooth(0.66f, 0.76f, Noise(u.X * 5, u.Y * 5, u.Z * 5, seed + 1));
            return part.Clamp(centre + u * d * radii);
        }).ToArray();
        var normals = new Vector3[points.Length];
        for (var i = 0; i < faces.Length; i += 3)
        {
            var n = Vector3.Cross(points[faces[i + 1]] - points[faces[i]], points[faces[i + 2]] - points[faces[i]]);
            for (var j = 0; j < 3; j++) normals[faces[i + j]] += n;
        }
        var first = part.Positions.Count;
        for (var k = 0; k < points.Length; k++)
        {
            var n = normals[k].LengthSquared() > 0 ? Vector3.Normalize(normals[k]) : Vector3.UnitY;
            var p = points[k] * 4;   // back in inches, the same on every axis
            var o = Mix(stone, Low, 0.55f * Smooth(0.7f, 0.05f, p.Y));
            o = Mix(o, Pale, 0.75f * Smooth(0.35f, 0.85f, n.Y) * Smooth(0.5f, 0.62f, Fbm(p * 2.2f, seed + 3)));
            part.Vertex(points[k], n, Shade(o, tone * (0.8f + 0.36f * Fbm(p * 3.4f, seed + 4) + 0.3f * worn[k])));
        }
        for (var i = 0; i < faces.Length; i += 3)
        {
            var (a, b, c) = (faces[i], faces[i + 1], faces[i + 2]);
            if (Vector3.Cross(points[b] - points[a], points[c] - points[a]).LengthSquared() > 1e-14f) part.Indices.AddRange([first + a, first + b, first + c]);
        }
    }
}
