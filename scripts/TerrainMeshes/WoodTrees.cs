using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The trees only one look of the woods has: the birch, the bare dead tree, the snag (a dead trunk snapped off) and the cactus.</summary>
public static class WoodTrees
{
    /// <summary>A slim birch: a white trunk crossed by dark marks and black at the foot, thin limbs rising off its upper half, their
    /// ends hanging, small clumps of leaves along them.</summary>
    public static void Birch(Stand stand, Vector3 foot, float height, int k, Func<Vector3, Random, Vector4> leaf)
    {
        const int marks = 9;
        var rng = stand.Rng;
        var lean = Foliage.Flat(stand.U() * 6.28f) * 0.22f;
        Vector3 Axis(float u) => foot + Foliage.Up * (height * 0.95f * u) + lean * MathF.Sin(u * 2.6f);
        float Girth(float u) => 0.105f * (1 - 0.82f * u);
        var heights = new List<float> { 0, 0.03f, 0.075f };
        var dark = new List<float>();
        for (var i = 0; i < marks; i++)
        {
            var u = 0.12f + 0.62f * (i + 0.7f * stand.U()) / marks;
            heights.AddRange([u - 0.007f, u, u + 0.008f]); dark.Add(Axis(u).Y);
        }
        heights.AddRange([0.86f, 1]);
        var white = Rgb(0.88f, 0.87f, 0.82f); var cream = Rgb(0.76f, 0.72f, 0.64f); var black = Rgb(0.13f, 0.12f, 0.11f);
        Foliage.Tube(stand.Bark, heights.Select(Axis).ToList(), heights.Select((u, i) => i == 0 ? 0.17f : i == heights.Count - 1 ? 0 : Girth(u)).ToList(), 6, p =>
        {
            var axis = Axis((p.Y - foot.Y) / (height * 0.95f)); var o = Vector3.Normalize(p - axis + new Vector3(1e-4f, 0, 0));
            var c = Mix(white, cream, Noise(p.X * 9, p.Y * 2, p.Z * 9, k));
            if (dark.Any(y => MathF.Abs(y - p.Y) < 0.013f) && Noise(o.X * 2 + 7, p.Y * 5, o.Z * 2 + 7, k + 5) > 0.42f) c = black;
            return Mix(c, black, Smooth(foot.Y + 0.5f, foot.Y + 0.1f, p.Y) * 0.8f);
        }, stand.Seed + k, 0.1f);
        Foliage.Roots(stand.Bark, rng, foot, 0.09f, 4, _ => Shade(black, 1.5f), stand.Seed + 100 + k, 3f);
        var limbs = 9 + rng.Next(3);
        for (var i = 0; i < limbs; i++)
        {
            var u = 0.42f + 0.52f * i / (limbs - 1);
            var o = Foliage.Flat(i * 2.4f + stand.U() * 0.6f);
            var l = height * 0.17f * (1.05f - 0.75f * MathF.Abs(u - 0.55f) / 0.45f) * (0.85f + 0.3f * stand.U());
            var root = Axis(u);
            var elbow = stand.Confine(root + o * l * 0.6f + Foliage.Up * l * 0.6f); var tip = stand.Confine(root + o * l * 1.05f + Foliage.Up * l * 0.45f);
            Foliage.Tube(stand.Bark, [root, elbow, tip], [Girth(u) * 0.5f, Girth(u) * 0.3f, 0.006f], 3, stand.BarkPaint(k), stand.Seed + 200 + i, 0.1f);
            foreach (var (at, s) in new[] { (elbow, 0.3f), (tip, 0.34f) })
                Foliage.Clump(stand.Leaves, rng, at, new Vector3(s, s * 1.1f, s), 18, 0.17f, leaf, stand.Confine, single: true);
        }
        Foliage.Clump(stand.Leaves, rng, stand.Confine(Axis(0.97f)), new Vector3(0.2f, 0.34f, 0.2f), 22, 0.15f, leaf, stand.Confine, single: true);
    }

    /// <summary>A bare dead tree: a crooked grey trunk forking into crooked limbs that end in twigs, some snapped off short with pale wood at the break.</summary>
    public static void Dead(Stand stand, Vector3 foot, float height, int k)
    {
        var rng = stand.Rng; var girth = 0.07f + 0.024f * height; var bark = stand.BarkPaint(k * 3);
        var sway = Foliage.Flat(stand.U() * 6.28f); var across = new Vector3(-sway.Z, 0, sway.X);
        Vector3 Axis(float u) => foot + Foliage.Up * (height * 0.62f * u) + sway * 0.3f * MathF.Sin(u * 4.2f) + across * 0.18f * MathF.Sin(u * 6.5f);
        var spine = Enumerable.Range(0, 9).Select(i => Axis(i / 8f)).ToList(); spine.Insert(0, foot - Foliage.Up * 0.05f);
        Foliage.Tube(stand.Bark, spine, spine.Select((_, i) => girth * (i == 0 ? 1.9f : i == 1 ? 1.45f : 1.1f - 0.065f * i)).ToList(), 8, bark, stand.Seed + k, 0.3f);
        Foliage.Roots(stand.Bark, rng, foot, girth, 6, bark, stand.Seed + 100 + k * 9, 5.5f);
        for (var i = 0; i < 4; i++)   // the crown's limbs
        {
            var o = Foliage.Flat(i * 1.57f + stand.U() * 0.7f);
            Foliage.Branches(stand.Bark, rng, Axis(1 - 0.09f * i), Vector3.Normalize(Foliage.Up * (1.1f - 0.2f * i) + o * 0.9f), height * (0.17f + 0.01f * i), girth * 0.55f, 2 + (i < 2 ? 1 : 0), bark, stand.Confine,
                0.75f, 0.16f, 0.7f, stand.Seed + k * 40 + i, tip: 0.2f);
        }
        for (var i = 0; i < 3; i++)   // limbs snapped off
        {
            var u = 0.38f + 0.17f * i; var o = Foliage.Flat(i * 2.3f + k + 0.8f); var l = 0.35f + 0.3f * stand.U();
            var end = Axis(u) + o * l + Foliage.Up * l * 0.35f;
            Foliage.Tube(stand.Bark, [Axis(u), Axis(u) + o * l * 0.55f + Foliage.Up * l * 0.1f, end], [girth * 0.5f, girth * 0.38f, girth * 0.3f], 5, bark, stand.Seed + 300 + i, 0.25f);
            Splinters(stand, end, Vector3.Normalize(o + Foliage.Up * 0.5f), girth * 0.3f, 0.16f, 3, 310 + i);
        }
    }

    /// <summary>A thick dead trunk snapped off at <paramref name="height"/>, jagged round the break, with shelf fungus up one side.</summary>
    public static void Snag(Stand stand, Vector3 foot, float height, int k)
    {
        const float girth = 0.24f;
        var bark = stand.BarkPaint(k * 3);
        var lean = Foliage.Flat(stand.U() * 6.28f) * height * 0.07f;
        Vector3 Axis(float u) => foot + Foliage.Up * height * 0.85f * u + lean * u * u;
        // Rings up the trunk, the last one torn: each of its points at its own height, higher toward one side; pale torn wood inside.
        const int sides = 14;
        float[] girths = [1.6f, 1.12f, 1, 0.95f, 0.9f, 0.88f, 0.84f];
        var tear = Enumerable.Range(0, sides).Select(j => (0.08f + 0.1f * height) * (0.75f + 0.75f * MathF.Cos(6.2832f * j / sides + k) + (j % 2 == 0 ? 0.9f : 0) + 0.9f * stand.U())).ToArray();
        Vector3 P(int i, int j, float inset = 1)
        {
            j %= sides; var top = i == girths.Length - 1;
            var r = girth * girths[i] * inset * (1 + 0.32f * (Noise(j * 1.9f, i * 0.45f, 0, stand.Seed + k) - 0.5f) + (j % 2 == 0 ? 0.05f : -0.05f));
            return Axis(MathF.Min(i / (girths.Length - 2f), 1)) + Foliage.Flat(6.2832f * j / sides) * r + Foliage.Up * (top ? tear[j] : 0);
        }
        Vector4 Torn(Vector3 p) => Shade(Mix(Rgb(0.3f, 0.27f, 0.24f), Rgb(0.6f, 0.56f, 0.49f), Smooth(Axis(1).Y - 0.1f, Axis(1).Y + 0.3f, p.Y)), 0.8f + 0.3f * Noise(p.X * 22, p.Y * 4, p.Z * 22, k));
        for (var j = 0; j < sides; j++)
        {
            var o = Foliage.Flat(6.2832f * (j + 0.5f) / sides); var last = girths.Length - 1;
            for (var i = 0; i < last; i++) stand.Bark.Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), o, bark);
            stand.Bark.Face(P(last, j), P(last, j + 1), P(last - 1, j, 0.6f), -o, Torn); stand.Bark.Face(P(last, j + 1), P(last - 1, j + 1, 0.6f), P(last - 1, j, 0.6f), -o, Torn);
            stand.Bark.Face(P(last - 1, j, 0.6f), P(last - 1, j + 1, 0.6f), Axis(1) - Foliage.Up * 0.05f, Foliage.Up, _ => Rgb(0.2f, 0.17f, 0.14f));
        }
        Foliage.Roots(stand.Bark, stand.Rng, foot, girth * 0.8f, 6, bark, stand.Seed + 100 + k * 9, 4f);
        var side = stand.U() * 6.28f;
        for (var i = 0; i < 4; i++)
        {
            var o = Foliage.Flat(side + 1.1f * MathF.Sin(i * 2.1f)); var s = 0.08f + 0.07f * stand.U();
            Foliage.Stone(stand.Stone, Axis(0.22f + 0.15f * i + 0.1f * stand.U()) + o * girth * 1.0f, new Vector3(s * 1.3f, s * 0.35f, s * 1.3f), stand.Seed + 420 + i, 0,
                (_, n) => n.Y > 0.1f ? Rgb(0.5f, 0.45f, 0.38f) : Rgb(0.7f, 0.67f, 0.6f), 1, 0.15f);
        }
    }

    static readonly Material Flesh = new("cactus-plant", 0.8f);

    /// <summary>A ribbed column of a cactus with a domed top; over 3" it has arms that leave it level and turn up, and flowers on its crown.</summary>
    public static void Cactus(Stand stand, Vector3 foot, float height, int k)
    {
        var flesh = stand.Pen(Flesh); var girth = 0.15f + 0.03f * height;
        var lean = Foliage.Flat(stand.U() * 6.28f) * 0.03f * height;
        Vector3 Axis(float u) => foot + Foliage.Up * (height - 0.12f) * u + lean * u * u;
        Column(flesh, Enumerable.Range(0, 11).Select(i => Axis(i / 10f)).ToList(), girth, stand.Seed + k);
        var turn = stand.U() * 6.28f;
        for (var i = 0; i < (height > 4.5f ? 3 : height > 3 ? 2 : 0); i++)
        {
            var o = Foliage.Flat(turn + i * 2.4f); var u = 0.3f + 0.13f * i + 0.06f * stand.U(); var rise = height * (0.3f - 0.05f * i) * (0.85f + 0.3f * stand.U());
            var root = Axis(u); var reach = girth + 0.36f;
            Column(flesh, [root, root + o * reach * 0.6f + Foliage.Up * 0.03f, root + o * reach * 0.9f + Foliage.Up * 0.14f, root + o * reach + Foliage.Up * 0.34f,
                root + o * reach + Foliage.Up * (0.34f + rise * 0.5f), root + o * (reach - 0.03f) + Foliage.Up * (0.34f + rise)], girth * 0.66f, stand.Seed + 40 + k * 7 + i);
            Flowers(stand, root + o * (reach - 0.03f) + Foliage.Up * (0.34f + rise), girth * 0.4f, 3);
        }
        Flowers(stand, Axis(1), girth * 0.55f, 5);
    }

    /// <summary>A ribbed tube along a spine, each rib's crest pale with spines and its groove dark, closed by a dome.</summary>
    static void Column(Quill flesh, IReadOnlyList<Vector3> spine, float girth, int seed)
    {
        const int sides = 20;   // ten ribs
        var last = spine.Count - 1;
        var rings = new List<Vector3[]>();
        void Ring(Vector3 at, Vector3 along, float r)
        {
            along = Vector3.Normalize(along);
            var x = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.Z) > 0.9f ? Vector3.UnitX : Vector3.UnitZ)); var z = Vector3.Cross(x, along);
            rings.Add(Enumerable.Range(0, sides).Select(j => at + (x * MathF.Cos(6.2832f * j / sides) + z * MathF.Sin(6.2832f * j / sides)) * r * (j % 2 == 0 ? 1 : 0.8f)).ToArray());
        }
        for (var i = 0; i <= last; i++)
            Ring(spine[i], spine[Math.Min(i + 1, last)] - spine[Math.Max(i - 1, 0)], girth * (i == 0 ? 0.9f : 1 + 0.09f * (Noise(i * 1.7f, 0, 0, seed) - 0.5f)));
        var up = Vector3.Normalize(spine[last] - spine[last - 1]);
        Ring(spine[last] + up * girth * 0.28f, up, girth * 0.78f); Ring(spine[last] + up * girth * 0.46f, up, girth * 0.42f);
        var tip = spine[last] + up * girth * 0.5f;
        for (var i = 0; i + 1 < rings.Count; i++)
        {
            var middle = (rings[i].Aggregate((a, b) => a + b) + rings[i + 1].Aggregate((a, b) => a + b)) / (2 * sides);
            for (var j = 0; j < sides; j++)
            {
                var (a, b, c, d) = (rings[i][j], rings[i][(j + 1) % sides], rings[i + 1][(j + 1) % sides], rings[i + 1][j]);
                var (crestA, crestB) = j % 2 == 0 ? (a, d) : (b, c);
                flesh.Quad(a, b, c, d, (a + b + c + d) / 4 - middle, p => Paint(p, crestA, crestB));
            }
        }
        for (var j = 0; j < sides; j++) flesh.Face(rings[^1][j], rings[^1][(j + 1) % sides], tip, up, p => Paint(p, rings[^1][j - j % 2], tip));
        Vector4 Paint(Vector3 p, Vector3 from, Vector3 to)
        {
            var axis = to - from; var t = Math.Clamp(Vector3.Dot(p - from, axis) / MathF.Max(axis.LengthSquared(), 1e-6f), 0, 1);
            var crest = 1 - Smooth(0, girth * 0.3f, Vector3.Distance(p, from + axis * t));
            return Shade(Mix(Rgb(0.19f, 0.31f, 0.16f), Rgb(0.53f, 0.62f, 0.34f), crest), 0.85f + 0.3f * Noise(p.X * 7, p.Y * 3, p.Z * 7, seed));
        }
    }

    static void Flowers(Stand stand, Vector3 at, float spread, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var o = Foliage.Flat(6.28f * i / count + stand.U());
            Foliage.Stone(stand.Leaves, stand.Confine(at + o * spread + Foliage.Up * 0.03f), new Vector3(0.05f, 0.05f, 0.05f), stand.Seed + 600 + i, 0, (_, n) => n.Y > 0.4f ? Rgb(0.95f, 0.86f, 0.55f) : Rgb(0.86f, 0.34f, 0.4f), 0);
        }
    }

    /// <summary>Torn wood round a break: pale spikes along <paramref name="dir"/>, longest on one side.</summary>
    static void Splinters(Stand stand, Vector3 at, Vector3 dir, float radius, float length, int count, int seed)
    {
        var x = Vector3.Normalize(Vector3.Cross(dir, MathF.Abs(dir.Y) > 0.8f ? Vector3.UnitX : Foliage.Up)); var z = Vector3.Cross(dir, x);
        for (var i = 0; i < count; i++)
        {
            var a = 6.28f * i / count; var o = (x * MathF.Cos(a) + z * MathF.Sin(a)) * radius;
            Foliage.Tube(stand.Bark, [at + o * 0.85f, at + o * 0.95f + dir * length * (0.1f + 0.85f * MathF.Pow(MathF.Cos(a / 2), 2) + 0.5f * stand.U()) + o * 0.35f * (stand.U() - 0.6f)], [radius * (0.72f), 0], 4,
                p => Mix(Rgb(0.36f, 0.35f, 0.34f), Rgb(0.6f, 0.58f, 0.53f), Vector3.Dot(p - at, dir) / length), stand.Seed + seed + i, 0.2f);
        }
    }
}
