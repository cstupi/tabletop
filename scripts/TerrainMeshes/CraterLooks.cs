using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The crater's other looks, each in the same circle (6" across, 1" high): <see cref="Flooded"/>, a slumped old crater with a
/// muddy pool in it, and <see cref="Cluster"/>, several smaller blasts run into one another.</summary>
public static class CraterLooks
{
    public static readonly Material Murk = new("murky-water", 0.07f, Alpha: 0.9f), Reed = new("reeds", 0.85f, DoubleSided: true);
    const float R = 3;

    static float U(Random r) => (float)r.NextDouble();
    static Vector3 On(Func<float, float, float> height, float t, float r) { var (x, z) = (r * MathF.Cos(t), r * MathF.Sin(t)); return new(x, height(x, z), z); }

    /// <summary>A flooded crater: a wide bowl with a brown pool, its rim slumped low on one side and washed smooth, wet mud round the shore, reeds,
    /// stones, duckboards laid out over the water and the stumps of a fence standing in it.</summary>
    public static Model Flooded()
    {
        const float level = 0.2f; const int seed = 131;
        var model = new Model("crater-flooded", round: true, new Vector3(2 * R, 1, 2 * R));
        var rng = new Random(seed);
        float Rim(float t) => 2.12f + 0.35f * (Noise(MathF.Cos(t) * 1.8f + 5, MathF.Sin(t) * 1.8f + 5, 0, seed) - 0.5f);
        float Crest(float t) => float.Lerp(0.5f + 0.3f * Fbm(MathF.Cos(t) * 2 + 1, MathF.Sin(t) * 2 + 1, 0, seed + 1), 0.3f, Smooth(0.2f, 0.95f, MathF.Cos(t - 0.9f)));   // slumped toward the front
        float Height(float x, float z)
        {
            var (r, t) = (MathF.Sqrt(x * x + z * z), MathF.Atan2(z, x));
            var (rim, crest) = (Rim(t), Crest(t));
            var y = r >= rim ? crest * MathF.Pow(Smooth(R, rim, r), 1.3f) : 0.03f + (crest - 0.03f) * MathF.Pow(Smooth(0.7f, rim, r), 1.7f);
            return MathF.Max(0.02f, y + 0.09f * (Fbm(x * 1.7f, z * 1.7f, 0, seed + 2) - 0.5f) * Smooth(R, rim, r));
        }
        var mud = Rgb(0.42f, 0.33f, 0.22f); var wet = Rgb(0.27f, 0.21f, 0.14f);
        Shapes.Disc(model, Crater.Earth, 42, 128, Height, (p, _) =>
        {
            var r = MathF.Sqrt(p.X * p.X + p.Z * p.Z);
            var c = Mix(mud, Crater.Soil, Smooth(1.9f, 2.5f, r));
            c = Mix(c, Crater.Turf, Smooth(2.1f, 2.75f, r + 0.5f * (Fbm(p.X * 1.6f, p.Z * 1.6f, 2, seed + 3) - 0.5f)) * 0.9f);
            c = r < 2.3f ? Mix(c, wet, Smooth(level + 0.17f, level + 0.03f, p.Y)) : c;                     // the shore, still wet
            if (r < 2.3f) c = Mix(c, Rgb(0.46f, 0.38f, 0.26f), 0.5f * Smooth(0.012f, 0.004f, MathF.Abs(p.Y - level - 0.19f)));   // where the water stood
            return Shade(c, 0.84f + 0.3f * Fbm(p.X * 5, p.Z * 5, 0, seed + 4));
        });
        // The pool: to a little past where the bowl's side comes up through its surface.
        var shore = Enumerable.Range(0, 96).Select(j => { var r = 0.4f; while (r < 2.2f && Height(r * MathF.Cos(MathF.Tau * j / 96), r * MathF.Sin(MathF.Tau * j / 96)) < level + 0.012f) r += 0.02f; return r; }).ToArray();
        model[Murk].Grid(13, 96, wrap: true, (i, j) =>
        {
            var (t, r) = (MathF.Tau * j / 96, shore[j] * i / 12);
            var (x, z) = (r * MathF.Cos(t), r * MathF.Sin(t));
            return new Vector3(x, level + 0.012f * (Fbm(x * 3, z * 5, 0, seed + 5) - 0.5f), z);
        }, (p, _) =>
        {
            var q = model.Inch(p); var deep = Smooth(0.02f, 0.14f, level - Height(q.X, q.Z));
            return Mix(Mix(Rgb(0.54f, 0.45f, 0.28f), Rgb(0.33f, 0.32f, 0.19f), deep), Rgb(0.42f, 0.47f, 0.2f), 0.6f * Smooth(0.56f, 0.7f, Fbm(q.X * 2.2f, q.Z * 2.2f, 4, seed + 6)));
        });
        float Shore(float t) { var a = t / MathF.Tau * 96; return shore[((int)a % 96 + 96) % 96]; }
        var stone = new Pen(model[Crater.Stone]); var earth = new Pen(model[Crater.Earth]);
        Crater.Plates(earth, rng, 13, (t, r) => On(Height, t, Rim(t) + 0.15f * (U(r) - 0.3f)), 0.8f);
        Crag.Scree(stone, rng, 24, r => { var t = U(r) * MathF.Tau; return (On(Height, t, Shore(t) + 0.25f * (U(r) - 0.45f)), 0.12f + 0.2f * U(r)); }, (p, _) => Crater.Stones(p, Smooth(level + 0.08f, level, p.Y)));
        Crag.Scree(earth, rng, 90, r => { var t = U(r) * MathF.Tau; return (On(Height, t, Rim(t) - 0.35f + 1.1f * U(r)), 0.05f + 0.14f * MathF.Pow(U(r), 2)); }, Crater.Clod);
        // Duckboards: two runners under short cross planks, from the low side out over the water, the last boards sunk.
        var (from, to) = (new Vector3(1.62f, level + 0.12f, 1.75f), new Vector3(-0.25f, level + 0.035f, 0.35f));
        var along = Vector3.Normalize(to - from); var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, along)); var up = Vector3.Cross(along, side);
        foreach (var s in new[] { -0.17f, 0.17f })
            Timber.Beam(model[Timber.Wood], rng, from + side * s - up * 0.03f, to + side * s - up * 0.03f, up, 0.055f, 0.06f, Timber.Tone(rng, 0.85f));
        var length = Vector3.Distance(from, to);
        for (var d = 0.06f; d < length; d += 0.155f)
        {
            if (U(rng) < 0.1f) continue;
            var skew = along * 0.05f * (U(rng) - 0.5f); var at = from + along * d + up * 0.022f;
            Timber.Plank(model[Timber.Wood], rng, at - side * (0.25f + 0.03f * U(rng)) - skew, at + side * (0.25f + 0.03f * U(rng)) + skew, up, 0.125f, 0.03f, Timber.Tone(rng, 1.05f), 0.03f, 0.012f);
        }
        // What is left of a fence: posts leaning in the pool, slack wire between two of them.
        var posts = new (float X, float Z, float H)[] { (-1.75f, Z: 0.55f, H: 0.62f), (-1.05f, -0.35f, 0.72f), (-0.2f, -1.0f, 0.5f), (0.75f, -1.55f, 0.66f) };
        var heads = posts.Select(p =>
        {
            var foot = new Vector3(p.X, 0.02f, p.Z); var head = foot + new Vector3(0.22f * (U(rng) - 0.5f), p.H, 0.3f * (U(rng) - 0.5f));
            Timber.Pole(model[Timber.Wood], rng, [foot, Vector3.Lerp(foot, head, 0.5f), head], 0.055f, 0.045f, 7, Timber.Tone(rng, 0.8f));
            return Vector3.Lerp(foot, head, 0.86f);
        }).ToArray();
        for (var k = 0; k + 1 < heads.Length; k++)
        {
            var (a, b) = (heads[k], heads[k + 1]);
            var sag = Enumerable.Range(0, 7).Select(i => { var f = i / 6f; return Vector3.Lerp(a, b, f) - Vector3.UnitY * 0.5f * f * (1 - f); }).ToList();
            Shapes.Chain(model[Crater.Metal], sag, 0.011f, 0.011f, 3, Rgb(0.4f, 0.27f, 0.18f));
        }
        // Reeds in clumps at the water's edge, away from the boards; grass on the outer slope.
        var reeds = Quill.Of(model, Reed, model.Inches);
        foreach (var centre in new[] { 2.45f, 3.3f, 4.75f, 5.75f })
            for (var k = 0; k < 15; k++)
            {
                var t = centre + 0.5f * (U(rng) - 0.5f);
                Foliage.Tuft(reeds, rng, On(Height, t, Shore(t) + 0.3f * (U(rng) - 0.65f)), 7, 0.36f + 0.3f * U(rng), 0.035f, 0.35f, Rgb(0.24f, 0.29f, 0.11f), Rgb(0.6f, 0.58f, 0.3f), bent: true);
            }
        Crag.Tufts(model[Crater.Grass], Vector3.One, rng, 70, r => On(Height, U(r) * MathF.Tau, 2.35f + 0.55f * U(r)), 0.2f, Rgb(0.3f, 0.38f, 0.15f), Rgb(0.62f, 0.64f, 0.33f));
        return model;
    }

    /// <summary>One blast of the cluster: its middle, the radius of its crest and the crest's height.</summary>
    readonly record struct Blast(float X, float Z, float Rim, float Crest);

    /// <summary>A cluster: six smaller craters in the one circle, later ones cut through the rims of the earlier, each scorched at its middle, with
    /// torn turf along the crests between them.</summary>
    public static Model Cluster()
    {
        const int seed = 141;
        Blast[] blasts = [new(-1.7f, 1.0f, 0.62f, 0.42f), new(1.72f, 0.95f, 0.66f, 0.46f), new(0.55f, -1.8f, 0.6f, 0.42f), new(-1.05f, -0.95f, 1.0f, 0.62f), new(0.05f, 1.35f, 0.86f, 0.56f), new(0.95f, -0.45f, 0.8f, 0.54f)];
        var model = new Model("crater-cluster", round: true, new Vector3(2 * R, 1, 2 * R));
        var rng = new Random(seed);
        float RimAt(int k, float t) => blasts[k].Rim * (1 + 0.24f * (Noise(MathF.Cos(t) * 2 + k * 5, MathF.Sin(t) * 2, k, seed) - 0.5f));
        (float D, float T) To(int k, float x, float z) => (MathF.Sqrt((x - blasts[k].X) * (x - blasts[k].X) + (z - blasts[k].Z) * (z - blasts[k].Z)), MathF.Atan2(z - blasts[k].Z, x - blasts[k].X));
        float Height(float x, float z)
        {
            var y = 0.07f;
            for (var k = 0; k < blasts.Length; k++)
            {
                var (d, t) = To(k, x, z); var rim = RimAt(k, t);
                var crest = blasts[k].Crest * (0.75f + 0.5f * Fbm(MathF.Cos(t) * 2 + k, MathF.Sin(t) * 2, 0, seed + 1));
                if (d >= rim) { y = MathF.Max(y, crest * MathF.Pow(Smooth(rim * 1.75f, rim * 0.98f, d), 1.5f)); continue; }
                var top = MathF.Max(y, crest);
                y = 0.03f + (top - 0.03f) * MathF.Pow(Smooth(0.12f * rim, rim, d), 1.9f);
            }
            var r = MathF.Sqrt(x * x + z * z);
            return MathF.Max(0.02f, (y + 0.09f * (Fbm(x * 3, z * 3, 0, seed + 2) - 0.5f)) * Smooth(R, 2.55f, r));
        }
        // How near a blast's middle a point is: 0 there, 1 at its crest and beyond.
        float Out(float x, float z) => Enumerable.Range(0, blasts.Length).Min(k => { var (d, t) = To(k, x, z); return MathF.Min(1, d / RimAt(k, t)); });
        Shapes.Disc(model, Crater.Earth, 52, 150, Height, (p, _) =>
        {
            var r = MathF.Sqrt(p.X * p.X + p.Z * p.Z); var q = Out(p.X, p.Z);
            var c = Mix(Crater.Ash, Crater.Scorched, Smooth(0.15f, 0.55f, q));
            c = Mix(c, Crater.Churned, Smooth(0.55f, 0.95f, q));
            c = Mix(c, Crater.Turf, Smooth(0.2f, 0.12f, p.Y) * Smooth(0.98f, 1, q) * 0.8f);
            c = Mix(c, Crater.Turf, Smooth(2.4f, 2.9f, r) * Smooth(0.36f, 0.55f, Fbm(p.X * 1.5f, p.Z * 1.5f, 3, seed + 3)) * 0.85f);
            return Shade(c, 0.85f + 0.27f * Fbm(p.X * 6, p.Z * 6, p.Y * 4, seed + 4));
        });
        var stone = new Pen(model[Crater.Stone]); var earth = new Pen(model[Crater.Earth]);
        Vector3 Near(int k, float t, float share) { var d = RimAt(k, t) * share; var (x, z) = (blasts[k].X + d * MathF.Cos(t), blasts[k].Z + d * MathF.Sin(t)); return new(x, Height(x, z), z); }
        Vector4 Rubble(Vector3 p, Vector3 _) => Crater.Stones(p, Smooth(0.75f, 0.2f, Out(p.X, p.Z)));
        for (var k = 0; k < blasts.Length; k++)
        {
            var at = k; var size = blasts[k].Rim;
            // Torn plates only where this crest still stands: not where a later blast has taken it away.
            Crater.Plates(earth, rng, (int)(17 * size), (t, r) => Near(at, t, 1 + 0.08f * (U(r) - 0.3f)), 0.62f);
            Crag.Scree(stone, rng, (int)(34 * size), r => (Near(at, U(r) * MathF.Tau, 0.15f + 1.1f * U(r)), 0.05f + 0.15f * MathF.Pow(U(r), 2)), Rubble);
            Crag.Scree(earth, rng, (int)(38 * size), r => (Near(at, U(r) * MathF.Tau, 0.85f + 0.6f * U(r)), 0.05f + 0.13f * MathF.Pow(U(r), 2)), Crater.Clod);
        }
        Crater.Shards(model, rng, 5, (t, r) => Near(3 + r.Next(3), t, 0.5f * U(r)));
        Crag.Tufts(model[Crater.Grass], Vector3.One, rng, 70, r =>
        {
            var at = On(Height, U(r) * MathF.Tau, 0.3f + 2.6f * MathF.Sqrt(U(r)));
            return Out(at.X, at.Z) < 1 || at.Y > 0.3f ? null : at;
        }, 0.2f, Rgb(0.32f, 0.38f, 0.16f), Rgb(0.66f, 0.64f, 0.36f));
        return model;
    }
}
