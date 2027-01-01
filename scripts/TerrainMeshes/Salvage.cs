using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>What a makeshift barricade is thrown together from, authored in inches: turned shapes (<see cref="Lathe"/>) for drums, tyres and barrels, and
/// planked crates.</summary>
public static class Salvage
{
    public static readonly Material DrumMetal = new("painted-drum", 0.55f, Metallic: 0.35f), Rubber = new("split-tyre", 0.92f), Hoop = new("barrel-iron", 0.6f, Metallic: 0.4f);

    /// <summary>A shape turned about <paramref name="axis"/> from <paramref name="foot"/>: <paramref name="profile"/> gives radius and place along the axis (times
    /// <paramref name="along"/>), going up the outside and back in; <paramref name="colour"/> is asked with the point, its band and its side,
    /// <paramref name="bump"/> moves a point out by band and side.</summary>
    public static void Lathe(Part part, Vector3 foot, Vector3 axis, IReadOnlyList<Vector2> profile, int sides, Func<Vector3, int, int, Vector4> colour, float along = 1, Func<int, int, float>? bump = null, float spin = 0)
    {
        axis = Vector3.Normalize(axis);
        var frame = Masonry.Along(axis, spin);
        Vector3 Out(float j) => Vector3.TransformNormal(new Vector3(MathF.Cos(MathF.Tau * j / sides), 0, MathF.Sin(MathF.Tau * j / sides)), frame);
        Vector3 P(int k, int j) => foot + axis * profile[k].Y * along + Out(j) * MathF.Max(0, profile[k].X + (bump?.Invoke(k, j % sides) ?? 0));
        for (var k = 0; k + 1 < profile.Count; k++)
            for (var j = 0; j < sides; j++)
            {
                var (band, side) = (k, j);
                var outward = Out(j + 0.5f) * (profile[k + 1].Y - profile[k].Y) * along - axis * (profile[k + 1].X - profile[k].X);
                Vector3[] q = [P(k, j), P(k, j + 1), P(k + 1, j + 1), P(k + 1, j)];
                if (q.All(p => p.Y < 1e-4f)) continue;
                Masonry.Face(part, q, outward, p => colour(p, band, side));
            }
    }

    /// <summary>An oil drum <paramref name="height"/> tall, ribbed and dented, its paint worn through to rust, a bung in its lid.</summary>
    public static void Drum(Model model, Random rng, Vector3 foot, Vector3 axis, float radius, float height, Vector4 paint)
    {
        var seed = rng.Next(10_000); var dent = rng.Next(16);
        Vector2[] profile = [new(0, 0.02f), new(0.93f, 0.02f), new(0.94f, 0), new(1.03f, 0), new(1.03f, 0.03f), new(0.98f, 0.045f), new(0.98f, 0.31f), new(1.045f, 0.335f), new(0.98f, 0.36f), new(0.98f, 0.64f),
            new(1.045f, 0.665f), new(0.98f, 0.69f), new(0.98f, 0.955f), new(1.03f, 0.97f), new(1.03f, 1), new(0.94f, 1), new(0.93f, 0.97f), new(0, 0.97f)];
        Lathe(model[DrumMetal], foot, axis, profile.Select(p => p with { X = p.X * radius }).ToArray(), 16, (p, k, _) =>
        {
            var wear = Fbm(p * 5.5f, seed) + (k is 3 or 7 or 10 or 14 ? 0.1f : 0) + 0.16f * Smooth(0.14f, 0, p.Y);
            return Shade(Mix(paint, Mix(OrkTimber.Rust, Shade(OrkTimber.Rust, 0.5f), Noise(p.X * 14, p.Y * 14, p.Z * 14, seed)), Smooth(0.52f, 0.6f, wear)), 0.85f + 0.25f * Fbm(p * 9, seed + 1));
        }, height, (k, j) => k is > 4 and < 13 ? -0.1f * radius * Smooth(3, 0, MathF.Abs(j - dent)) * Smooth(5, 0, MathF.Abs(k - 8)) : 0, rng.Next(6));
        axis = Vector3.Normalize(axis);
        var across = Vector3.TransformNormal(Vector3.UnitX, Masonry.Along(axis));
        Lathe(model[DrumMetal], foot + axis * height * 0.96f + across * radius * 0.6f, axis, [new(0.032f, 0), new(0.032f, 0.03f), new(0, 0.03f)], 7, (_, _, _) => Shade(OrkTimber.Iron, 0.8f));
    }

    /// <summary>A tyre lying about <paramref name="axis"/>, its underside's middle at <paramref name="foot"/>: a treaded band, bulging walls and the hole through it.</summary>
    public static void Tyre(Model model, Random rng, Vector3 foot, Vector3 axis, float radius, float width)
    {
        var seed = rng.Next(10_000);
        Vector2[] profile = [new(0.52f, 0.2f), new(0.6f, 0.04f), new(0.78f, 0), new(0.94f, 0.08f), new(1, 0.24f), new(1, 0.5f), new(1, 0.76f), new(0.94f, 0.92f), new(0.78f, 1), new(0.6f, 0.96f), new(0.52f, 0.8f), new(0.52f, 0.2f)];
        var rubber = Rgb(0.17f, 0.165f, 0.16f); var dust = Rgb(0.42f, 0.36f, 0.27f);
        Lathe(model[Rubber], foot, axis, profile.Select(p => p with { X = p.X * radius }).ToArray(), 26, (p, k, j) =>
            Shade(Mix(rubber, dust, 0.5f * Smooth(0.42f, 0.68f, Fbm(p * 6, seed)) + (k is 3 or 7 ? 0.12f : 0)), (k is >= 3 and <= 6 && j % 2 == 0 ? 0.62f : 1) * (k == 10 ? 0.55f : 1) * (0.9f + 0.2f * Noise(j, k, 0, seed))),
            width, (k, j) => k is >= 3 and <= 7 && (j + (k > 5 ? 1 : 0)) % 2 == 0 ? -0.05f * radius : 0, rng.Next(6));
    }

    /// <summary>A wooden barrel: bulging staves, each its own tone, three pairs of iron hoops, a head set down inside the rim.</summary>
    public static void Barrel(Model model, Random rng, Vector3 foot, Vector3 axis, float radius, float height)
    {
        const int staves = 15;
        var tones = Enumerable.Range(0, staves).Select(_ => Timber.Tone(rng, 1.15f)).ToArray(); var spin = rng.Next(6); var seed = rng.Next(10_000);
        float Bulge(float y) => radius * (0.8f + 0.2f * MathF.Sin(MathF.PI * (0.1f + 0.8f * y)) / 1f);
        float[] ys = [0, 0.14f, 0.32f, 0.5f, 0.68f, 0.86f, 1];
        var profile = new List<Vector2> { new(0, 0.04f), new(Bulge(0) * 0.88f, 0.04f), new(Bulge(0) * 0.88f, 0) };
        profile.AddRange(ys.Select(y => new Vector2(Bulge(y), y)));
        profile.AddRange([new(Bulge(1) * 0.88f, 1), new(Bulge(1) * 0.88f, 0.95f), new(0, 0.95f)]);
        Lathe(model[Timber.Wood], foot, axis, profile, staves, (p, k, j) => Shade(tones[j], (k is < 3 or > 8 ? 0.8f : 1) * (0.78f + 0.4f * Noise(p.X * 9, p.Y * 5, p.Z * 9, seed))), height, spin: spin);
        foreach (var (lo, hi) in new[] { (0.03f, 0.1f), (0.26f, 0.33f), (0.67f, 0.74f), (0.9f, 0.97f) })
            Lathe(model[Hoop], foot, axis, [new(Bulge(lo) * 0.98f, lo), new(Bulge(lo) + 0.012f, lo), new(Bulge(hi) + 0.012f, hi), new(Bulge(hi) * 0.98f, hi)], staves,
                (p, _, _) => Mix(OrkTimber.Iron, OrkTimber.Rust, Smooth(0.4f, 0.62f, Fbm(p * 8, seed + 1))), height, spin: spin);
    }

    /// <summary>A packing crate standing on <paramref name="foot"/>, <paramref name="size"/> over its battens: planks on its sides and lid with dark gaps between them, a
    /// batten round every edge, a brace across two sides.</summary>
    public static void Crate(Model model, Random rng, Vector3 foot, Vector3 size, float yaw, float light = 1, float roll = 0)
    {
        const float batten = 0.032f, thick = 0.022f;
        var turn = Masonry.Turn(yaw, 0, roll); var middle = foot + Vector3.UnitY * size.Y / 2;
        Vector3 W(Vector3 p) => middle + Vector3.TransformNormal(p, turn);
        var wood = model[Timber.Wood]; var half = size / 2 - new Vector3(batten);
        var tone = Timber.Tone(rng, light);
        Vector4 Tone() => Mix(tone, Timber.Tone(rng, light), 0.5f);
        Masonry.Block(wood, middle, half * 2 - new Vector3(thick), turn, 0, Rgb(0.13f, 0.1f, 0.075f), corners: false);
        (Vector3 Out, Vector3 Along, Vector3 Across)[] faces = [(Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY), (-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY), (Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY),
            (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY), (Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ)];
        var wide = size.Y * 0.16f;
        foreach (var (o, a, c) in faces)
        {
            float Of(Vector3 v) => MathF.Abs(Vector3.Dot(half, v));
            var (reach, span) = (Of(a), 2 * Of(c)); var rows = Math.Max(3, (int)MathF.Round(span / 0.135f)); var pitch = span / rows;
            for (var k = 0; k < rows; k++)
            {
                var at = o * Of(o) + c * (-span / 2 + (k + 0.5f) * pitch);
                Timber.Plank(wood, rng, W(at - a * reach), W(at + a * reach), Vector3.TransformNormal(o, turn), pitch - 0.012f, thick, Tone(), 0.008f, 0.006f);
            }
            // The face's battens, over the planks' ends and along its edges.
            void Batten(Vector3 at, Vector3 along, float length) =>
                Masonry.Block(wood, W(at + o * (Of(o) + batten / 2)), new(length, batten, wide), Masonry.Basis(along, o, Vector3.Cross(along, o)) * turn, 0.008f, Shade(Tone(), 1.08f), corners: false);
            foreach (var s in new[] { -1f, 1f })
            {
                Batten(a * s * (reach - wide / 2 + batten * (o.X == 0 ? 1 : 0)), c, span);
                Batten(c * s * (span / 2 - wide / 2), a, 2 * reach - 2 * wide + batten);
            }
            if (o.Z != 0) { var d = a * (reach - wide) * 2 + c * (span - 2 * wide) * (o.Z > 0 ? 1 : -1); Batten(Vector3.Zero, Vector3.Normalize(d), d.Length()); }
            foreach (var (s, r) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
                Timber.Nail(model[Timber.Nails], W(o * (Of(o) + batten) + a * s * (reach - wide / 2) + c * r * (span / 2 - wide / 2)), Vector3.TransformNormal(o, turn), 0.014f);
        }
    }
}
