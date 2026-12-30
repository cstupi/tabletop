using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>Rough carpentry, authored in inches: sawn planks with a flat top, a painted grain, a shake down their length, wandering
/// edges and broken or split ends; hewn beams; round poles; nails; rope.</summary>
public static class Timber
{
    public static readonly Material Wood = new("split-timber", 0.88f), Nails = new("iron-nails", 0.6f, Metallic: 0.35f);
    public static readonly Vector4 Brown = Rgb(0.39f, 0.275f, 0.185f), Grey = Rgb(0.42f, 0.375f, 0.315f);

    /// <summary>One timber's own colour: brown weathering to grey.</summary>
    public static Vector4 Tone(Random rng, float light = 1) =>
        Shade(Mix(Brown, Grey, 0.75f * (float)rng.NextDouble()), light * (0.78f + 0.4f * (float)rng.NextDouble()));

    /// <summary>A skin over rings of as many points each (the rings in turn along an axis, each ring in turn round it), flat-shaded,
    /// its two ends closed.</summary>
    public static void Loft(Part part, IReadOnlyList<Vector3[]> rings, Func<int, int, Vector4> colour, bool capped = true)
    {
        var mids = rings.Select(r => (r.Aggregate(Vector3.Min) + r.Aggregate(Vector3.Max)) / 2).ToArray();   // the middle of the section, however its points bunch
        var n = rings[0].Length;
        for (var i = 0; i + 1 < rings.Count; i++)
        {
            Vector3[] Quad(int j) => [rings[i][j], rings[i][(j + 1) % n], rings[i + 1][(j + 1) % n], rings[i + 1][j]];
            static Vector3 Winding(Vector3[] q) => Vector3.Cross(q[2] - q[0], q[3] - q[1]);
            // One way round for the whole stretch: a crack's sides face inward and still belong to the outside.
            var way = MathF.Sign(Enumerable.Range(0, n).Sum(j => { var q = Quad(j); return Vector3.Dot(Winding(q), (q[0] + q[1] + q[2] + q[3]) / 4 - (mids[i] + mids[i + 1]) / 2); }));
            for (var j = 0; j < n; j++)
            {
                var q = Quad(j);
                if (q.All(p => p.Y < 1e-4f)) continue;
                var k = (j + 1) % n;
                var c = new[] { colour(i, j), colour(i, k), colour(i + 1, k), colour(i + 1, j) };
                Masonry.Face(part, q, Winding(q) * way, p => c[Array.IndexOf(q, p)]);
            }
        }
        if (!capped) return;
        foreach (var (i, inward) in new[] { (0, rings.Count > 1 ? mids[1] : mids[0]), (rings.Count - 1, mids[^2]) })
            for (var j = 0; j < n; j++)
            {
                var (a, b) = (rings[i][j], rings[i][(j + 1) % n]);
                if (Vector3.Cross(a - mids[i], b - mids[i]).LengthSquared() < 1e-10f) continue;
                var end = Shade(Mix(colour(i, j), Grey, 0.4f), 0.8f);
                Masonry.Face(part, [mids[i], a, b], mids[i] - inward, _ => end);
            }
    }

    /// <summary>A plank whose top's centre line runs from <paramref name="a"/> to <paramref name="b"/>, its top flat and facing
    /// <paramref name="up"/>. Its long edges wander by up to <paramref name="wander"/> inside its width, and its ends by up to
    /// <paramref name="ragged"/> inside its length; with <paramref name="split"/> a crack has opened the far end that far back.</summary>
    public static void Plank(Part part, Random rng, Vector3 a, Vector3 b, Vector3 up, float width, float thick, Vector4 tone,
        float ragged = 0.04f, float wander = 0.02f, float split = 0)
    {
        float R() => (float)rng.NextDouble();
        var length = Vector3.Distance(a, b); var along = (b - a) / length;
        var side = Vector3.Normalize(Vector3.Cross(along, up)); up = Vector3.Cross(side, along);
        var stations = Math.Clamp((int)MathF.Round(length / 0.6f), 2, 12) + 1;
        var seed = rng.Next(10_000);
        var shake = split > 0 || R() < 0.6f ? 3 + rng.Next(5) : -1;         // the column a drying crack runs along
        var (from2, to2) = (R() * 0.4f, 0.5f + 0.5f * R());
        var arris = MathF.Min(0.008f / width, 0.1f);           // steep, so the wash in the gap beside a plank stays off its top
        float[] columns = [-0.5f, -0.5f + arris, -0.37f, -0.28f, -0.17f, -0.06f, 0.04f, 0.16f, 0.27f, 0.38f, 0.5f - arris, 0.5f];
        var last = columns.Length - 1;
        var streak = columns.Select(_ => 0.86f + 0.24f * R()).ToArray();
        var ends = new[] { columns.Select(_ => ragged * R()).ToArray(), columns.Select(_ => ragged * R()).ToArray() };
        if (split > 0) (to2, ends[1][shake]) = (1, MathF.Min(split, 0.8f * length / (stations - 1)));
        var rings = new List<Vector3[]>(); var paint = new List<Vector4[]>();
        for (var i = 0; i < stations; i++)
        {
            var t = i / (stations - 1f);
            var (l, r) = (-width / 2 + wander * Noise(t * length * 1.3f, 0, 0, seed), width / 2 - wander * Noise(t * length * 1.3f, 5, 0, seed));
            var ring = new List<Vector3>(); var tones = new List<Vector4>();
            void Add(float s, float down, int column, float shade)
            {
                var x = i == 0 ? ends[0][column] : i == stations - 1 ? length - ends[1][column] : t * length;
                ring.Add(a + along * x + side * s - up * down);
                var grain = streak[column] * (0.84f + 0.3f * Noise(t * length * 0.7f, column * 0.6f, 1, seed));
                tones.Add(Shade(tone, grain * shade));
            }
            for (var c = 0; c < columns.Length; c++)
            {
                var crack = c == shake && t >= from2 && t <= to2;
                Add(l + (r - l) * (columns[c] + 0.5f), c == 0 || c == last ? MathF.Min(0.022f, thick * 0.3f) : crack ? MathF.Min(0.03f, thick * 0.5f) : 0, c, crack ? 0.35f : 1);
            }
            Add(r, thick, last, 0.7f); Add(l, thick, 0, 0.7f);
            rings.Add([.. ring]); paint.Add([.. tones]);
        }
        Loft(part, rings, (i, j) => paint[i][j], capped: false);
        // The broken ends: a strip down from each stretch of the top's edge to the straight edge beneath.
        foreach (var (ring, tones, out2) in new[] { (rings[0], paint[0], -along), (rings[^1], paint[^1], along) })
        {
            var (right, left) = (ring[^2], ring[^1]);
            Vector3 Under(int c) => Vector3.Lerp(left, right, columns[c] + 0.5f);
            for (var c = 0; c < last; c++)
            {
                var end = Shade(Mix(tones[c], Grey, 0.4f), 0.8f);
                Masonry.Face(part, [ring[c], ring[c + 1], Under(c + 1), Under(c)], out2, _ => end);
            }
        }
    }

    /// <summary>A hewn beam from <paramref name="a"/> to <paramref name="b"/>, <paramref name="width"/> across and <paramref name="depth"/> along
    /// <paramref name="up"/> about its centre line: its arrises cut and its faces a little uneven inside that section.</summary>
    public static void Beam(Part part, Random rng, Vector3 a, Vector3 b, Vector3 up, float width, float depth, Vector4 tone, float ragged = 0.02f)
    {
        float R() => (float)rng.NextDouble();
        var length = Vector3.Distance(a, b); var along = (b - a) / length;
        var side = Vector3.Normalize(Vector3.Cross(along, up)); up = Vector3.Cross(side, along);
        var stations = Math.Clamp((int)MathF.Round(length / 0.6f), 1, 12) + 1;
        var seed = rng.Next(10_000); var bevel = MathF.Min(width, depth) * 0.16f;
        var rings = new List<Vector3[]>();
        for (var i = 0; i < stations; i++)
        {
            var t = i / (stations - 1f);
            var (w, d) = (width / 2 - 0.02f * width / 0.2f * R(), depth / 2 - 0.02f * depth / 0.2f * R());
            (float S, float U)[] section = [(-w, -d + bevel), (-w, d - bevel), (-w + bevel, d), (w - bevel, d), (w, d - bevel), (w, -d + bevel), (w - bevel, -d), (-w + bevel, -d)];
            rings.Add(section.Select(p => a + along * (t * length + (i == 0 ? 1 : i == stations - 1 ? -1 : 0) * ragged * R()) + side * p.S + up * p.U).ToArray());
        }
        Loft(part, rings, (i, j) => Shade(tone, 0.72f + 0.45f * Noise(i * 0.5f, j * 2.7f, 2, seed)));
    }

    /// <summary>A round pole through <paramref name="points"/>, <paramref name="sides"/> faceted, its radius from <paramref name="r0"/> to
    /// <paramref name="r1"/>, a little knobbly.</summary>
    public static void Pole(Part part, Random rng, IReadOnlyList<Vector3> points, float r0, float r1, int sides, Vector4 tone, float knobs = 0.12f)
    {
        var seed = rng.Next(10_000);
        Loft(part, Rings(points, sides, (i, j) => (r0 + (r1 - r0) * i / (points.Count - 1)) * (1 - knobs * Noise(i * 1.3f, j * 1.9f, 0, seed))),
            (i, j) => Shade(tone, 0.72f + 0.5f * Noise(i * 0.6f, j * 2.1f, 4, seed)));
    }

    /// <summary>Rings of <paramref name="sides"/> points round a path, their frame carried along it so the skin does not twist.</summary>
    public static List<Vector3[]> Rings(IReadOnlyList<Vector3> path, int sides, Func<int, int, float> radius)
    {
        var rings = new List<Vector3[]>();
        var x = Vector3.Zero;
        for (var i = 0; i < path.Count; i++)
        {
            var y = Vector3.Normalize(path[Math.Min(i + 1, path.Count - 1)] - path[Math.Max(i - 1, 0)]);
            if (i == 0) x = MathF.Abs(y.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            x = Vector3.Normalize(x - y * Vector3.Dot(x, y)); var z = Vector3.Cross(x, y);
            rings.Add(Enumerable.Range(0, sides).Select(j => { var a = MathF.Tau * j / sides; return path[i] + (x * MathF.Cos(a) + z * MathF.Sin(a)) * radius(i, j); }).ToArray());
        }
        return rings;
    }

    /// <summary>A nail's head on a face: a low four-sided stud, its rust run into the wood round it.</summary>
    public static void Nail(Part part, Vector3 at, Vector3 normal, float radius = 0.024f)
    {
        var side = Vector3.Normalize(Vector3.Cross(MathF.Abs(normal.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, normal)); var other = Vector3.Cross(normal, side);
        Vector3 P(int k, float r, float h) => at + (side * MathF.Cos(k * MathF.PI / 2 + 0.6f) + other * MathF.Sin(k * MathF.PI / 2 + 0.6f)) * r + normal * h;
        var iron = Rgb(0.23f, 0.2f, 0.19f);
        for (var k = 0; k < 4; k++) Masonry.Face(part, [P(k, radius, 0), P(k + 1, radius, 0), P(k + 1, radius * 0.7f, 0.012f), P(k, radius * 0.7f, 0.012f)], P(k, 1, 0) + P(k + 1, 1, 0) - 2 * at, _ => iron);
        Masonry.Face(part, [P(0, radius * 0.7f, 0.012f), P(1, radius * 0.7f, 0.012f), P(2, radius * 0.7f, 0.012f), P(3, radius * 0.7f, 0.012f)], normal, _ => Shade(iron, 1.5f));
    }
}
