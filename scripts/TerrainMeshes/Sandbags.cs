using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The long sandbag wall (12" × 1", 1" high, Solid): filled bags in staggered courses, two abreast and drawn in toward the top,
/// where a course lies crosswise; each sags onto those under it. Timber stakes hold the foot on both sides.</summary>
public static class Sandbags
{
    public static readonly Material Bag = new("sandbag", 0.95f), Earth = new("spilt-earth", 0.96f);
    const float Length = 12, High = 1, Deep = 1;
    const int Seed = 1501;

    public static Model Build()
    {
        var model = new Model("sandbags-long", round: false, new Vector3(Length, High, Deep));
        var rng = new Random(Seed);
        float R() => (float)rng.NextDouble();
        Shapes.Ground(model, Earth, 90, 10, (x, z) => 0.07f * Smooth(0.5f, 0.3f, MathF.Abs(z)) * Smooth(6, 5.8f, MathF.Abs(x)) * (0.5f + Noise(x * 5, z * 6, 0, Seed)), (p, _) =>
            Shade(Mix(Rgb(0.44f, 0.36f, 0.25f), Rgb(0.36f, 0.35f, 0.2f), Smooth(0.48f, 0.64f, Fbm(p.X * 1.4f, p.Z * 2, 0, Seed + 1))), 0.78f + 0.4f * Noise(p.X * 9, p.Z * 9, 0, Seed + 2)));
        // The dark behind the bags, so no light shows through between two.
        Masonry.Block(model[Earth], new(0, 0.36f, 0), new(Length - 0.5f, 0.7f, 0.2f), Matrix4x4.Identity, 0.02f, Rgb(0.2f, 0.17f, 0.12f));
        (float Y, float Z, float Yaw)[] courses = [(0.015f, 0.235f, 0), (0.205f, 0.215f, 0), (0.395f, 0.19f, 0), (0.585f, 0.165f, 0)];
        const float pitch = 0.52f;
        for (var c = 0; c < courses.Length; c++)
            foreach (var side in new[] { -1f, 1f })
            {
                // Each course ends a little inside the one under it.
                var end = Length / 2 - 0.03f - 0.06f * c; var count = 23 - (c % 2);
                for (var k = 0; k < count; k++)
                {
                    var x = float.Lerp(-end + pitch / 2, end - pitch / 2, k / (count - 1f)) + 0.03f * (R() - 0.5f);
                    Lay(model[Bag], rng, new(x, courses[c].Y + 0.012f * R(), side * (courses[c].Z + 0.025f * (R() - 0.5f))), 0.1f * (R() - 0.5f), new(0.285f, 0.112f, 0.185f));
                }
            }
        for (var x = -Length / 2 + 0.5f; x < Length / 2 - 0.35f; x += 0.345f)   // the top course, headers
            Lay(model[Bag], rng, new(x, 0.775f + 0.01f * R(), 0.03f * (R() - 0.5f)), MathF.PI / 2 + 0.14f * (R() - 0.5f), new(0.29f, 0.112f, 0.185f));
        for (var k = 0; k < 11; k++)
            foreach (var side in new[] { -1f, 1f })
            {
                var x = -5.4f + 1.08f * k + 0.3f * (R() - 0.5f) + 0.25f * side; var tone = Timber.Tone(rng, 1.05f);
                var (foot, head) = (new Vector3(x, 0, side * 0.462f), new Vector3(x + 0.05f * (R() - 0.5f), 0.66f + 0.16f * R(), side * 0.4f));
                Timber.Pole(model[Timber.Wood], rng, [foot, Vector3.Lerp(foot, head, 0.5f), head], 0.036f, 0.034f, 7, tone);
            }
        return model;
    }

    /// <summary>A bag whose underside's middle is at <paramref name="at"/>, lying along x turned by <paramref name="yaw"/>: a squarish pillow of
    /// <paramref name="half"/>-sizes, slack between its ends, its mouth folded flat at each, dust on its top and damp under it.</summary>
    internal static void Lay(Part part, Random rng, Vector3 at, float yaw, Vector3 half)
    {
        const int rows = 9, columns = 12;
        float R() => (float)rng.NextDouble();
        var seed = rng.Next(10_000);
        var turn = Matrix4x4.CreateRotationY(yaw);
        var cloth = Shade(Mix(Mix(Rgb(0.65f, 0.57f, 0.4f), Rgb(0.53f, 0.49f, 0.35f), R()), Rgb(0.47f, 0.43f, 0.34f), 0.5f * R()), 0.84f + 0.24f * R());
        (float Along, float Fat)[] stations = [(-1, 0.02f), (-0.97f, 0.4f), (-0.86f, 0.74f), (-0.55f, 0.98f), (0, 1), (0.55f, 0.98f), (0.86f, 0.74f), (0.97f, 0.4f), (1, 0.02f)];
        Vector3 Local(int i, int j)
        {
            var a = MathF.Tau * j / columns;
            var (c, s) = (MathF.Cos(a), MathF.Sin(a));
            // A squared section, flat beneath, fuller at the sides; the ends flatten into a fold.
            var reach = 1 / MathF.Pow(MathF.Pow(MathF.Abs(c), 2.8f) + MathF.Pow(MathF.Abs(s), 2.8f), 1 / 2.8f);
            var (along, fat) = stations[i];
            var lump = 0.93f + 0.14f * Noise(i * 0.8f, c * 1.5f + 3, s * 1.5f + 3, seed);
            var wide = MathF.Sqrt(fat) * lump; var sag = 0.012f * MathF.Cos(along * MathF.PI);
            return new(along * half.X * (0.96f + 0.05f * Noise(c + 2, s + 2, i, seed + 1)), half.Y + s * reach * half.Y * fat * lump - sag, c * reach * half.Z * wide * 0.94f);
        }
        part.Grid(rows, columns, wrap: true, (i, j) => at + Vector3.Transform(Local(i, j), turn), (_, _) => cloth, flipped: true);
        // Paint what was just laid: a seam round the waist, creases at the mouths, dust above, damp below.
        var first = part.Positions.Count - rows * columns;
        for (var i = 0; i < rows; i++)
            for (var j = 0; j < columns; j++)
            {
                var up = MathF.Sin(MathF.Tau * j / columns);
                var mouth = i is 1 or 7 ? 0.72f : i is 0 or 8 ? 0.95f : 1;
                var c = Shade(cloth, mouth * (0.92f + 0.13f * up) * (0.88f + 0.24f * Noise(i * 1.7f, j * 1.3f, 0, seed + 2)));
                part.Colours[first + i * columns + j] = Mix(c, Rgb(0.33f, 0.27f, 0.19f), 0.4f * Smooth(0.32f, 0, at.Y + up * half.Y));
            }
    }
}
