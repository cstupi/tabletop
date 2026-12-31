using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The long low wall (12" × 0.5", 1" high, Solid): old brick in running bond on a stone plinth between stone piers, the last of its
/// render still on it, under a coping of worn slabs; bricks out of it here and there, a coping stone cracked and one gone.</summary>
public static class LowWall
{
    public static readonly Material Stone = new("coping-stone", 0.88f), Brick = new("brickwork", 0.9f), Mortar = new("mortar", 0.95f), Render = new("old-render", 0.93f), Dust = new("brick-dust", 0.96f);
    const float Length = 12, High = 1, Deep = 0.5f, Plinth = 0.17f, Body = 0.3f, Bed = 0.83f, Course = 0.11f;
    const int Seed = 1601;

    static Vector4 Weather(Vector4 c, Vector3 p)
    {
        var damp = Mix(c, Rgb(0.27f, 0.25f, 0.19f), 0.6f * Smooth(0.42f, 0, p.Y + 0.2f * (Noise(p.X * 2, 0, 0, Seed) - 0.5f)));
        var moss = Mix(damp, Rgb(0.32f, 0.37f, 0.18f), 0.65f * Smooth(0.55f, 0.7f, Fbm(p * 2.2f, Seed + 1)));
        return Shade(moss, 0.86f + 0.28f * Fbm(p * 5, Seed + 2));
    }

    public static Model Build()
    {
        var model = new Model("low-wall-long", round: false, new Vector3(Length, High, Deep));
        var rng = new Random(Seed);
        float R() => (float)rng.NextDouble();
        Vector4 Pale() => Shade(Mix(Rgb(0.63f, 0.6f, 0.53f), Rgb(0.54f, 0.52f, 0.48f), R()), 0.88f + 0.2f * R());
        void Dressed(float x0, float x1, float y0, float y1, float deep, float bevel, int chips, float chip, float tilt = 0)
        {
            var tone = Pale();
            Hewn.Block(model[Stone], rng, new((x0 + x1) / 2, (y0 + y1) / 2, 0), new(x1 - x0, y1 - y0, deep), Masonry.Turn(0.01f * (R() - 0.5f), 0, tilt), bevel, chips, chip, p => Weather(tone, p));
        }
        for (var x = -Length / 2; x < Length / 2 - 0.01f;)   // the plinth
        {
            var to = Length / 2 - x < 1.4f ? Length / 2 : x + 0.7f + 0.35f * R();
            Dressed(x + 0.008f, to - 0.008f, 0, Plinth, 0.42f, 0.02f, rng.Next(4), 0.07f);
            x = to;
        }
        float[] piers = [-5.8f, -2.9f, 0, 2.9f, 5.8f];
        foreach (var x in piers)
        {
            for (var k = 0; k < 2; k++) Dressed(x - 0.2f, x + 0.2f, Plinth + 0.33f * k + 0.006f, Plinth + 0.33f * (k + 1) - 0.004f, 0.4f, 0.022f, 1 + rng.Next(3), 0.08f);
            Dressed(MathF.Max(x - 0.26f, -6), MathF.Min(x + 0.26f, 6), Bed, High, 0.5f, 0.028f, 2, 0.07f);
        }
        for (var bay = 0; bay + 1 < piers.Length; bay++)
        {
            var (x0, x1) = (piers[bay] + 0.2f, piers[bay + 1] - 0.2f);
            // Where the wall has lost bricks: from the top down, over a place of its own.
            var (gap, wide, low) = bay switch { 1 => (x0 + 1.25f, 0.55f, 0.42f), 3 => (x0 + 0.5f, 0.3f, 0.62f), _ => (x0, 0f, High) };
            bool Gone(float x, float y) => wide > 0 && y > low + (Bed - low) * MathF.Pow(MathF.Abs(x - gap) / MathF.Max(wide, 0.01f), 1.6f);
            for (var x = x0; x < x1 - 0.01f; x += 0.15f)   // the mortar, stopping short of a gap
            {
                var top = Plinth;
                while (top < Bed - 0.01f && !Gone(x + 0.075f, top + Course)) top += Course;
                if (top > Plinth + 0.01f) Masonry.Span(model[Mortar], new(x, Plinth - 0.01f, -Body / 2 + 0.018f), new(MathF.Min(x + 0.15f, x1), MathF.Min(top, Bed) - 0.004f, Body / 2 - 0.018f), 0, p => Weather(Rgb(0.5f, 0.47f, 0.4f), p));
            }
            for (var row = 0; row < 6; row++)
            {
                var y = Plinth + Course * row;
                for (var x = x0 - (row % 2) * 0.15f; x < x1 - 0.02f; x += 0.3f)
                {
                    var (a, b) = (MathF.Max(x, x0), MathF.Min(x + 0.3f, x1));
                    if (b - a < 0.05f || Gone((a + b) / 2, y + Course)) continue;
                    var tone = Shade(Mix(Mix(Rgb(0.52f, 0.27f, 0.19f), Rgb(0.42f, 0.24f, 0.19f), R()), Rgb(0.57f, 0.42f, 0.31f), 0.6f * R() * R()), 0.82f + 0.32f * R());
                    var loose = Gone((a + b) / 2, y + 2 * Course) && row < 5;
                    Masonry.Block(model[Brick], new((a + b) / 2, y + Course / 2, 0.012f * (R() - 0.5f)), new(b - a - 0.018f, Course - 0.016f, Body + 0.014f * R()),
                        loose ? Masonry.Turn(0.14f * (R() - 0.5f), 0, 0.06f * (R() - 0.5f)) : Matrix4x4.Identity, 0.013f, p => Weather(tone, p), rng, loose ? 0.1f : 0.03f, corners: false);
                }
            }
            // The render left on each face, in sheets with broken edges.
            foreach (var side in new[] { 1f, -1f }) Rendered(model, x0, x1, side, bay, (x, y) => Gone(x, y + 0.13f));
            // The coping: slabs bedded over the wall, but for one gone over the gap.
            var slabs = 3; var pitch = (x1 - x0 - 0.12f) / slabs;
            for (var k = 0; k < slabs; k++)
            {
                var (a, b) = (x0 + 0.06f + pitch * k + 0.008f, x0 + 0.06f + pitch * (k + 1) - 0.008f);
                if (bay == 1 && k == 1) continue;
                if (bay == 3 && k == 0)   // cracked across, one end sunk into the hole under it
                {
                    var crack = a + 0.46f * (b - a);
                    Dressed(a, crack - 0.012f, Bed - 0.01f, High - 0.025f, 0.47f, 0.026f, 3, 0.1f, -0.045f);
                    Dressed(crack + 0.012f, b, Bed, High - 0.012f, 0.47f, 0.026f, 2, 0.1f, 0.02f);
                    continue;
                }
                Dressed(a, b, Bed, High - 0.012f * R(), 0.47f, 0.028f, 1 + rng.Next(4), 0.1f);
            }
            // What fell from the gap, at the foot of both faces.
            if (wide > 0)
                for (var k = 0; k < wide * 46; k++)
                {
                    var s = 0.05f + 0.045f * R(); var side = k % 2 == 0 ? 1 : -1;
                    var at = new Vector3(gap + 1.5f * wide * (R() + R() - 1), s * 0.45f, side * (0.19f + 0.03f * R()));
                    var tone = R() < 0.7f ? Shade(Rgb(0.5f, 0.28f, 0.2f), 0.8f + 0.35f * R()) : Pale();
                    Masonry.Block(model[Brick], at, new(s * 1.7f, s, s * 1.1f), Masonry.Turn(R() * 6, 0.6f * (R() - 0.5f), 0.6f * (R() - 0.5f)), s * 0.14f, p => Weather(tone, p), rng, 0.2f, corners: false);
                }
        }
        Shapes.Ground(model, Dust, 100, 8, (x, z) => 0.012f + 0.06f * Smooth(0.25f, 0.18f, MathF.Abs(z)) * Fbm(x * 2.3f, z * 3, 0, Seed + 4), (p, _) =>
            Shade(Mix(Rgb(0.42f, 0.37f, 0.29f), Rgb(0.35f, 0.36f, 0.21f), Smooth(0.5f, 0.62f, Fbm(p.X * 1.7f, 0, p.Z * 2, Seed + 5))), 0.75f + 0.45f * Noise(p.X * 13, p.Z * 13, 0, Seed + 6)));
        return model;
    }

    /// <summary>Old render on one face of a bay: a thin coat over the bricks wherever a patchy field holds it, its broken edge thick and pale.</summary>
    static void Rendered(Model model, float x0, float x1, float side, int bay, Func<float, float, bool> gone)
    {
        const float cell = 0.05f, coat = 0.022f;
        var frame = new Cast.Frame(new(0, 0, side * (Body / 2 + coat)), Vector3.UnitX * side, Vector3.UnitY);
        var (from, to) = side > 0 ? (x0, x1) : (-x1, -x0);
        var us = Cast.Lines(cell, [from + 0.01f, to - 0.01f]); var vs = Cast.Lines(cell, [Plinth + 0.01f, Bed - 0.01f]);
        float Held(float u, float v) => Fbm(u * 1.15f + side * 9, v * 1.7f, bay * 3, Seed + 7) + 0.05f * Noise(u * 11, v * 11, bay, Seed + 8) - 0.05f * Smooth(0.4f, 0.2f, v);
        bool On(int i, int j) => i >= 0 && j >= 0 && i + 1 < vs.Length && j + 1 < us.Length && Held((us[j] + us[j + 1]) / 2, (vs[i] + vs[i + 1]) / 2) > 0.545f && !gone(side * (us[j] + us[j + 1]) / 2, vs[i]);
        // A point on the coat's edge lies back against the bricks.
        bool Edge(int i, int j) => !(On(i, j) && On(i - 1, j) && On(i, j - 1) && On(i - 1, j - 1));
        Cast.Skin(model[Render], vs.Length, us.Length, (i, j) =>
        {
            var wander = Edge(i, j) ? 0.02f : 0;
            return frame.At(us[j] + wander * (Noise(i * 3.1f, j * 2.3f, bay, Seed + 9) - 0.5f), vs[i] + wander * (Noise(i * 2.3f, j * 3.1f, bay, Seed + 10) - 0.5f), Edge(i, j) ? coat : 0.006f * Noise(us[j] * 6, vs[i] * 6, bay, Seed + 11));
        }, (i, j) => Weather(Shade(Rgb(0.7f, 0.65f, 0.54f), (Edge(i, j) ? 1.12f : 1) * (0.9f + 0.16f * Noise(us[j] * 7, vs[i] * 7, bay, Seed + 12))), frame.At(us[j], vs[i])), On);
    }
}
