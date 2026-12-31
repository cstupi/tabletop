using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>A planted piece's ground: bare earth, moss, straw and litter in patches, and the earth rim of its base.</summary>
public sealed record Soil(Vector4 Loam, Vector4 Moss, Vector4 Straw, Vector4 Litter, Vector4 Rim);

/// <summary>A round piece of planted ground in the making, authored in inches at 6" across and 6" high: the flocked base, where its
/// trunks stand, and what is strewn between them. The woods, the jungle looks and the spore growth are each a <see cref="Stand"/>
/// with their own soil, trunks and undergrowth.</summary>
public sealed class Stand
{
    public const float R = 3, Top = 6;
    public static readonly Vector3 Drawn = new(6, 6, 6);

    public readonly Model Model;
    public readonly Random Rng;
    public readonly int Seed;
    /// <summary>Where trunks stand; <see cref="Clear"/> keeps the undergrowth off them.</summary>
    public readonly List<Vector2> Trunks = [];
    public readonly Func<Vector3, Vector3> Confine = Foliage.Within(R - 0.08f, Top - 0.04f);
    public Quill Floor { get; }
    public Quill Bark { get; }
    public Quill Leaves { get; }
    public Quill Needles { get; }
    public Quill Fern { get; }
    public Quill Stone { get; }
    Vector4 _barkDark = Rgb(0.32f, 0.25f, 0.19f), _barkLight = Rgb(0.44f, 0.4f, 0.35f);

    /// <summary>The base: an irregular flocked slab with a bevelled earth rim, <paramref name="rings"/> × <paramref name="segments"/> facets.</summary>
    public Stand(Model model, int seed, Soil soil, int rings = 10, int segments = 42)
    {
        (Model, Seed, Rng) = (model, seed, new Random(seed));
        Floor = Pen(Woods.Floor); Bark = Pen(Woods.Bark); Leaves = Pen(Woods.Leaves); Needles = Pen(Woods.Needles); Fern = Pen(Woods.Fern); Stone = Pen(Woods.Stone);
        float Outline(float t) => R - 0.05f - 0.22f * Fbm(MathF.Cos(t) * 1.3f + 5, MathF.Sin(t) * 1.3f, 0, seed);
        Foliage.Disc(Floor, rings, segments, Outline, (x, z, u) => Ground(x, z) * Smooth(1, 0.86f, u), (p, n) =>
        {
            if (p.Y < 0.1f && n.Y < 0.9f) return Shade(soil.Rim, 0.85f + 0.3f * Noise(p.X * 5, p.Z * 5, 0, 9));
            var c = Mix(Mix(soil.Loam, soil.Moss, Smooth(0.35f, 0.6f, Fbm(p.X * 1.4f, p.Z * 1.4f, 0, seed + 1))), soil.Straw, Smooth(0.55f, 0.75f, Fbm(p.X * 2.3f + 4, p.Z * 2.3f, 1, seed + 2)) * 0.6f);
            c = Mix(c, soil.Litter, Smooth(0.6f, 0.8f, Fbm(p.X * 3.1f, p.Z * 3.1f + 2, 3, seed + 5)) * 0.7f);
            return Shade(c, 0.78f + 0.4f * Noise(p.X * 14, p.Z * 14, p.Y, seed + 6));
        }, seed);
    }

    public Quill Pen(Material m) => Quill.Of(Model, m, Drawn);
    public float U() => (float)Rng.NextDouble();
    public float Ground(float x, float z) => 0.12f + 0.06f * Fbm(x * 0.9f, z * 0.9f, 2, Seed + 3) + 0.015f * Noise(x * 6, z * 6, 1, Seed + 4);
    public Vector3 On(Vector2 p) => new(p.X, Ground(p.X, p.Y), p.Y);
    public bool Clear(Vector2 p, float room) => Trunks.All(t => Vector2.Distance(t, p) > room);
    public Vector2 Spot(float max) { var a = U() * 6.28f; var d = max * MathF.Sqrt(U()); return new Vector2(MathF.Cos(a), MathF.Sin(a)) * d; }

    /// <summary>The bark's two tones from here on.</summary>
    public void BarkTones(Vector4 dark, Vector4 light) => (_barkDark, _barkLight) = (dark, light);
    public Func<Vector3, Vector4> BarkPaint(int k)
    {
        var (dark, light) = (_barkDark, _barkLight);
        return p => Shade(Mix(dark, light, Smooth(0.3f, 0.75f, Fbm(p.X * 3, p.Y * 5, p.Z * 3, k))), 0.75f + 0.4f * Noise(p.X * 18, p.Y * 9, p.Z * 18, k + 1));
    }

    /// <summary>Up to <paramref name="count"/> ferns where the trunks leave room.</summary>
    public void Ferns(int count, Vector4 dark, Vector4 light, float length = 0.45f, float vary = 0.25f, float width = 0.11f)
    {
        for (var k = 0; k < count; k++)
        {
            var p = Spot(2.5f);
            if (Clear(p, 0.45f)) Foliage.Fern(Fern, Rng, On(p), 6 + Rng.Next(3), 7, length, vary, 0.75f, width, 0.15f, 0.25f, dark, light);
        }
    }

    /// <summary>Up to <paramref name="count"/> low bushes, each in the greens of the next of <paramref name="canopies"/>.</summary>
    public void Bushes(int count, Vector4[][] canopies, Vector4 yellow, Vector4 dark, int leaves = 40, float leafSize = 0.14f)
    {
        for (var k = 0; k < count; k++)
        {
            var p = Spot(2.5f);
            if (!Clear(p, 0.4f)) continue;
            var s = 0.18f + 0.12f * U();
            var greens = canopies[(k + 1) % canopies.Length];
            Foliage.Clump(Leaves, Rng, On(p) + Foliage.Up * s * 0.6f, new Vector3(s * 1.3f, s, s * 1.3f), leaves, leafSize, (_, r) => Foliage.LeafColour(r, greens, yellow, dark), Confine);
        }
    }

    public void Grass(int tufts, Vector4 foot, Vector4 tip, float height = 0.16f)
    {
        for (var k = 0; k < tufts; k++)
        {
            var p = Spot(2.75f);
            Foliage.Tuft(Fern, Rng, On(p) - Foliage.Up * 0.01f, 6, height + 0.12f * U(), 0.025f, 0.45f, foot, Mix(tip, foot, U() * 0.5f));
        }
    }

    public void Stones(int count, Vector4 grey, Vector4 lichen, float size = 0.06f, float vary = 0.1f)
    {
        for (var k = 0; k < count; k++)
        {
            var p = Spot(2.7f);
            if (!Clear(p, 0.3f)) continue;
            var s = size + vary * U();
            var tone = k;
            Foliage.Stone(Stone, On(p), new Vector3(s * 1.3f, s * 0.8f, s), Seed + 50 + k, U() * 3,
                (q, n) => Shade(Mix(grey, lichen, Smooth(0.5f, 0.95f, n.Y) * 0.6f), 0.75f + 0.35f * Noise(q.X * 20, q.Y * 20, q.Z * 20, tone)), k % 3 == 0 ? 1 : 0);
        }
    }

    public void Litter(int count, Vector4[] fallen, float size = 0.09f)
    {
        for (var k = 0; k < count; k++)
        {
            var p = Spot(2.8f);
            Foliage.Litter(Fern, Rng, On(p) + Foliage.Up * 0.012f, size + 0.05f * U(), Shade(fallen[Rng.Next(fallen.Length)], 0.8f + 0.3f * U()));
        }
    }

    /// <summary>A fallen log from <paramref name="a"/> to <paramref name="b"/>, broken at both ends, with a branch stub and moss on its top.</summary>
    public void Log(Vector2 a, Vector2 b, Vector4 mossy)
    {
        var logA = new Vector3(a.X, 0, a.Y); var logB = new Vector3(b.X, 0, b.Y);
        var log = Enumerable.Range(0, 5).Select(i => { var u = i / 4f; var p = Vector3.Lerp(logA, logB, u); return new Vector3(p.X, Ground(p.X, p.Z) + 0.09f - 0.02f * u, p.Z) + Foliage.Flat(1.2f) * 0.06f * MathF.Sin(u * 5); }).ToList();
        Foliage.Tube(Bark, log, [0.12f, 0.115f, 0.11f, 0.1f, 0.09f], 7, p => Mix(BarkPaint(91)(p), mossy, Smooth(0.15f, 0.24f, p.Y) * 0.6f), Seed + 90, 0.25f, cap: true);
        Foliage.Tube(Bark, [log[0] + Vector3.Normalize(logA - logB) * 0.02f, log[0]], [0.12f, 0.12f], 7, _ => Rgb(0.6f, 0.48f, 0.32f), Seed + 90, 0.25f, cap: true);
        Foliage.Tube(Bark, [log[2], log[2] + new Vector3(0.12f, 0.12f, 0.2f), log[2] + new Vector3(0.18f, 0.2f, 0.36f)], [0.04f, 0.03f, 0.01f], 4, BarkPaint(92), Seed + 93);
    }
}
