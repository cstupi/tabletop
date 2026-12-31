using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The palisades (0.5" deep, 2" high, Solid; 6" and 12" long): straight, close-set logs, peeled here and there and cut to even
/// points, roped to two squared rails at the back, standing in a bank of dug earth. A whole log ends each side, so two run on.</summary>
public static class Palisade
{
    public static readonly Material Earth = new("dug-earth", 0.97f), Stone = new("field-stone", 0.92f), Grass = new("grass-tuft", 0.9f, DoubleSided: true);
    const float High = 2, Deep = 0.5f, Pitch = 0.3f, Radius = 0.153f, Forward = 0.05f;

    public static Model Build() => Of("palisade", 6, 1401);
    public static Model BuildLong() => Of("palisade-long", 12, 1402);

    static Model Of(string name, float length, int seed)
    {
        var model = new Model(name, round: false, new Vector3(length, High, Deep));
        var rng = new Random(seed);
        float R() => (float)rng.NextDouble();
        var wood = model[Timber.Wood];
        var logs = (int)MathF.Round(length / Pitch);
        float At(int k) => -length / 2 + Pitch * (k + 0.5f);
        for (var k = 0; k < logs; k++)
        {
            var end = k == 0 || k == logs - 1;
            Log(wood, rng, new(At(k), 0, Forward + (end ? 0 : 0.012f * (R() - 0.5f))), k % 9 == 4 ? High : High - 0.02f - 0.1f * R(), Radius * (end ? 1 : 0.98f + 0.04f * R()), end ? 0 : 0.018f);
        }
        // The rails, spliced on the long one, each length its own timber.
        const float back = Forward - Radius - 0.045f;
        float[] heights = [0.62f, 1.33f];
        foreach (var y in heights)
        {
            var spans = length > 8 ? new[] { (-length / 2 + 0.02f, y > 1 ? 1.3f : -1.1f), (y > 1 ? 0.95f : -1.45f, length / 2 - 0.02f) } : [(-length / 2 + 0.02f, length / 2 - 0.02f)];
            var lap = 0f;
            foreach (var (a, b) in spans) { Timber.Beam(wood, rng, new(a, y + lap, back), new(b, y + lap + 0.012f, back), Vector3.UnitY, 0.085f, 0.13f, Shade(Timber.Tone(rng), 1.12f)); lap += 0.13f; }
        }
        // Every third log is roped to both rails, round and across.
        for (var k = 1; k < logs; k += 3)
            foreach (var y in heights)
                OrkTimber.Lashing(model, rng, new(At(k), y, Forward - 0.045f), Vector3.Normalize(new Vector3(k % 2 == 0 ? 0.16f : -0.16f, 1, 0)), Vector3.UnitX,
                    new(Radius + 0.004f, 0.197f), 3, 0.018f);
        Bank(model, rng, length, seed);
        return model;
    }

    /// <summary>An upright log: bark in long plates, bare pale wood where it has come away, the odd knot, and a point of six even cuts.</summary>
    static void Log(Part wood, Random rng, Vector3 foot, float top, float radius, float lean)
    {
        float R() => (float)rng.NextDouble();
        const int sides = 12, rows = 6;
        var seed = rng.Next(10_000);
        var (lx, lz, turn) = (lean * (R() - 0.5f), 0.4f * lean * (R() - 0.5f), R() * MathF.Tau / 6);
        var bark = Shade(Mix(Rgb(0.36f, 0.265f, 0.18f), Rgb(0.42f, 0.36f, 0.29f), R()), 0.85f + 0.25f * R());
        var bare = Shade(Mix(Rgb(0.6f, 0.46f, 0.3f), Rgb(0.53f, 0.46f, 0.36f), R()), 0.88f + 0.18f * R());
        var peel = 0.5f + 0.18f * R();
        var shoulder = top - 0.36f - 0.05f * R();
        bool Bare(int i, int j) => Noise(j * 0.55f, i * 0.4f, 0, seed + 1) > peel;
        Vector3[] Ring(float y, Func<int, float> r) => [.. Enumerable.Range(0, sides).Select(j =>
        { var a = MathF.Tau * j / sides + turn; return foot + new Vector3(lx * y + MathF.Cos(a) * r(j), y, lz * y + MathF.Sin(a) * r(j)); })];
        var body = Enumerable.Range(0, rows + 1).Select(i => Ring(shoulder * i / rows, j => radius * (Bare(i, j) ? 0.94f : 0.965f + 0.035f * (j % 2)) * (0.985f + 0.015f * Noise(i, j, 0, seed)))).ToList();
        Timber.Loft(wood, body, (i, j) =>
        {
            var grain = 0.8f + 0.36f * Noise(j * 1.9f, i * 0.3f, 2, seed);
            var c = Bare(i, j) ? Shade(bare, 0.88f * grain) : Shade(bark, (j % 2 == 0 ? 0.74f : 1.06f) * grain);
            return Mix(c, Rgb(0.24f, 0.2f, 0.15f), 0.55f * Smooth(0.75f, 0.15f, shoulder * i / rows));
        }, capped: false);
        // The point: six flats, each two of the log's sides, meeting in a blunt tip.
        var neck = Ring(shoulder + 0.05f, j => radius * (j % 2 == 0 ? 0.93f : 0.9f));
        var tip = Ring(top, j => 0.024f * (j % 2 == 0 ? 1 : 0.87f));
        var waist = Enumerable.Range(0, sides).Select(j => Vector3.Lerp(neck[j], tip[j], 0.5f)).ToArray();
        Timber.Loft(wood, [body[^1], neck, waist, tip], (i, j) => Shade(bare, (i == 0 ? 0.8f : 1.05f - 0.05f * i) * (0.86f + 0.22f * Noise(j / 2 * 3.1f, i * 0.5f, 7, seed))));
    }

    /// <summary>The bank the logs were stamped into: spoil from a ditch, lumpy, with stones and tufts in it.</summary>
    static void Bank(Model model, Random rng, float length, int seed)
    {
        float R() => (float)rng.NextDouble();
        float Height(float x, float z)
        {
            var across = MathF.Abs(z) / (Deep / 2);
            return (0.15f + 0.13f * Fbm(x * 1.3f, 0, 0, seed)) * (1 - 0.75f * across) * (0.85f + 0.3f * Noise(x * 7, z * 12, 0, seed + 1));
        }
        Shapes.Ground(model, Earth, (int)(length * 9), 10, Height, (p, _) =>
            Shade(Mix(Mix(Rgb(0.4f, 0.31f, 0.21f), Rgb(0.31f, 0.24f, 0.16f), Fbm(p.X * 2.1f, p.Z * 4, 0, seed + 2)), Rgb(0.33f, 0.35f, 0.17f), 0.7f * Smooth(0.52f, 0.66f, Fbm(p.X * 1.6f, p.Z * 3, 5, seed + 3))),
                0.78f + 0.4f * Noise(p.X * 11, p.Z * 11, 0, seed + 4)));
        for (var k = 0; k < length * 7; k++)
        {
            var size = 0.035f + 0.045f * R() * R();
            var (x, z) = ((length / 2 - 0.12f) * (2 * R() - 1), (k % 2 == 0 ? 1 : -1) * MathF.Min(0.17f + 0.05f * R(), Deep / 2 - size));
            var at = new Vector3(x, Height(x, z) + size * 0.15f, z);
            if (k % 7 < 3)
            {
                var tone = Shade(Rgb(0.52f, 0.49f, 0.44f), 0.7f + 0.4f * R());
                Hewn.Block(model[Stone], rng, at, new(size * 1.5f, size, size * 1.1f), Masonry.Turn(R() * 6, 0.4f * R(), 0.4f * R()), size * 0.18f, 3, size * 0.4f, _ => tone);
            }
            else Shapes.Tuft(model[Grass], rng, at - Vector3.UnitY * 0.02f, 7, 0.13f + 0.12f * R(), 0.022f, 0.25f, Rgb(0.25f, 0.28f, 0.12f), Rgb(0.55f, 0.56f, 0.27f));
        }
    }
}
