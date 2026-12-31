using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The jungle's other looks, each a <see cref="Stand"/> 6" across and 6" high. <see cref="Palms"/>: an open palm grove on sandy
/// ground, tall palms over fan palms and banana plants. <see cref="Ferns"/>: tree ferns with flat crowns of lacy fronds on shaggy trunks,
/// over a floor of ferns, horsetails and mossy boulders.</summary>
public static class JungleLooks
{
    static readonly Vector3 Inches = new(6, 6, 6);

    public static readonly (Vector2 At, float Height)[] PalmTrunks =
        [(new(0.1f, -0.35f), 6.5f), (new(1.65f, 0.85f), 5.0f), (new(-1.5f, 1.2f), 5.7f), (new(-1.65f, -1.2f), 4.2f), (new(1.15f, -1.9f), 5.9f), (new(0.2f, 2.0f), 3.1f)];

    public static readonly (Vector2 At, float Height)[] FernTrunks =
        [(new(0.55f, -1.35f), 5.0f), (new(-1.45f, -0.5f), 5.8f), (new(1.6f, 0.65f), 3.7f), (new(-0.35f, 1.55f), 4.4f), (new(-2.1f, 1.45f), 2.3f)];

    public static Model Palms()
    {
        var model = new Model("jungle-palms", round: true, Inches);
        var stand = new Stand(model, 321, new(Rgb(0.52f, 0.43f, 0.28f), Rgb(0.4f, 0.42f, 0.2f), Rgb(0.7f, 0.61f, 0.42f), Rgb(0.4f, 0.31f, 0.19f), Rgb(0.36f, 0.28f, 0.18f)));
        var rng = stand.Rng; var flesh = stand.Pen(Vegetation.Flesh); var leaf = stand.Pen(Vegetation.Leaf);
        Vector4[] greens = [Rgb(0.3f, 0.5f, 0.16f), Rgb(0.38f, 0.56f, 0.18f), Rgb(0.24f, 0.44f, 0.15f), Rgb(0.46f, 0.58f, 0.2f)];
        var yellow = Rgb(0.72f, 0.64f, 0.24f);
        stand.Trunks.AddRange(PalmTrunks.Select(t => t.At));
        for (var k = 0; k < PalmTrunks.Length; k++)
        {
            var (at, h) = PalmTrunks[k];
            var lean = new Vector3(at.X - at.Y * 1.6f, 0, at.Y + at.X * 1.6f) * (k == 0 ? 0.9f : k % 2 == 0 ? -0.12f : 0.12f) + new Vector3(at.X, 0, at.Y) * 0.06f;
            Vegetation.Palm(stand.Bark, leaf, rng, stand.Confine, stand.On(at), lean, h, k, greens, yellow);
        }
        // Fan palms: stiff pleated fans on stems from one root.
        foreach (var at in new Vector2[] { new(0.95f, 0.05f), new(-0.55f, 0.75f), new(-0.6f, -2.15f), new(2.35f, -0.65f), new(-2.4f, 0.1f) })
        {
            stand.Trunks.Add(at);
            FanPalm(flesh, leaf, rng, stand.On(at), greens, yellow);
        }
        // Banana plants: broad torn paddles arching off a short stem.
        foreach (var at in new Vector2[] { new(0.95f, 1.75f), new(-0.75f, -1.2f), new(1.95f, -1.35f) })
        {
            stand.Trunks.Add(at);
            Banana(flesh, leaf, rng, stand.On(at), 1.1f + 0.4f * stand.U(), greens);
        }
        stand.Grass(75, Rgb(0.34f, 0.42f, 0.16f), Rgb(0.7f, 0.68f, 0.34f), 0.2f);
        stand.Stones(16, Rgb(0.6f, 0.55f, 0.46f), Rgb(0.5f, 0.5f, 0.3f));
        stand.Litter(60, [Rgb(0.62f, 0.5f, 0.28f), Rgb(0.5f, 0.38f, 0.2f), Rgb(0.7f, 0.6f, 0.36f)], 0.13f);
        for (var k = 0; k < 7; k++)   // fallen nuts
            Foliage.Stone(stand.Bark, stand.On(stand.Spot(2.4f)) + Foliage.Up * 0.05f, new Vector3(0.085f, 0.075f, 0.07f), 700 + k, stand.U() * 3, (_, n) => Shade(Rgb(0.42f, 0.28f, 0.14f), 0.85f + 0.2f * n.Y), 1, 0.12f);
        return model;
    }

    static void FanPalm(Quill flesh, Quill leaf, Random rng, Vector3 root, Vector4[] greens, Vector4 yellow)
    {
        var fans = 6 + rng.Next(3);
        for (var f = 0; f < fans; f++)
        {
            var o = Foliage.Flat(f * 6.28f / fans + (float)rng.NextDouble() * 0.5f); var h = 0.35f + 0.7f * (float)rng.NextDouble();
            var hub = root + o * (0.32f + 0.15f * (float)rng.NextDouble()) + Foliage.Up * h;
            Foliage.Tube(flesh, [root - Foliage.Up * 0.02f, root + o * 0.12f + Foliage.Up * h * 0.6f, hub], [0.03f, 0.024f, 0.018f], 3, _ => Rgb(0.4f, 0.46f, 0.18f), 710 + f, 0.05f);
            var axis = Vector3.Normalize(o + Foliage.Up * 0.35f); var side = Vector3.Normalize(Vector3.Cross(Foliage.Up, o)); var normal = Vector3.Normalize(Vector3.Cross(axis, side));
            if (normal.Y < 0) normal = -normal;
            var size = 0.42f + 0.16f * (float)rng.NextDouble();
            var green = Shade(greens[rng.Next(greens.Length)], 0.8f + 0.3f * (float)rng.NextDouble());
            const int rays = 11;
            Vector3 Ray(float a, float l) => hub + (axis * MathF.Cos(a) + side * MathF.Sin(a)) * l;
            for (var r = 0; r < rays; r++)   // each ray a blade folded down its middle, its neighbours' edges meeting halfway out
            {
                var a = -2.1f + 4.2f * r / (rays - 1); const float half = 0.21f;
                var l = size * (1 - 0.12f * MathF.Abs(a)); var tip = Ray(a, l) - Foliage.Up * l * 0.16f; var ridge = Ray(a, l * 0.55f) + normal * 0.03f;
                var tone = Shade(green, 0.9f + 0.2f * (r & 1));
                leaf.Face(hub, Ray(a - half, l * 0.55f), ridge, normal, Shade(green, 0.7f), tone, tone); leaf.Face(hub, ridge, Ray(a + half, l * 0.55f), normal, Shade(green, 0.7f), tone, tone);
                leaf.Face(Ray(a - half, l * 0.55f), tip, ridge, normal, tone, Mix(tone, yellow, 0.45f), tone); leaf.Face(ridge, tip, Ray(a + half, l * 0.55f), normal, tone, Mix(tone, yellow, 0.45f), tone);
            }
        }
    }

    static void Banana(Quill flesh, Quill leaf, Random rng, Vector3 root, float height, Vector4[] greens)
    {
        var top = root + Foliage.Up * height;
        Foliage.Tube(flesh, [root - Foliage.Up * 0.03f, root + Foliage.Up * height * 0.5f, top], [0.13f, 0.1f, 0.06f], 7, p => Mix(Rgb(0.46f, 0.36f, 0.2f), Rgb(0.46f, 0.54f, 0.22f), Smooth(root.Y, top.Y, p.Y)), 730, 0.15f);
        for (var l = 0; l < 7; l++)
        {
            var o = Foliage.Flat(l * 2.4f + (float)rng.NextDouble() * 0.4f); var length = 0.95f + 0.4f * (float)rng.NextDouble(); var rise = 0.95f - 0.09f * l;
            var side = Vector3.Cross(o, Foliage.Up);
            var green = Shade(greens[(l + 1) % greens.Length], 0.9f + 0.2f * (float)rng.NextDouble());
            Vector3 Rib(float u) => top + o * length * u + Foliage.Up * length * (rise * u - 1.05f * u * u);
            float Wide(float u) => 0.24f * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * (0.06f + 0.94f * u))), 0.55f);
            const int cuts = 7;
            for (var i = 0; i < cuts; i++)
                foreach (var s in new[] { -1f, 1f })
                {
                    float u0 = (i + 0.4f) / (cuts + 0.4f), u1 = (i + 1.4f) / (cuts + 0.4f), torn = (i * 3 + l) % 4 == 0 ? 0.62f : 0.94f;
                    var (a, b) = (Rib(u0), Rib(u1)); var drop = Foliage.Up * 0.07f;
                    var (c, d) = (Rib(u0 + (u1 - u0) * torn) + side * s * Wide(u1) - drop, a + side * s * Wide(u0) - drop);
                    var up = Vector3.Cross(side, o); if (up.Y < 0) up = -up;
                    var edge = Shade(green, i % 2 == 0 ? 0.88f : 0.98f); var rib = Mix(green, Rgb(0.75f, 0.78f, 0.4f), 0.4f);
                    leaf.Face(a, b, c, up, rib, rib, edge); leaf.Face(a, c, d, up, rib, edge, edge);
                }
            Foliage.Tube(flesh, [top - Foliage.Up * 0.05f, Rib(0.057f)], [0.035f, 0.02f], 3, _ => Rgb(0.5f, 0.56f, 0.24f), 740 + l, 0);
        }
    }

    public static Model Ferns()
    {
        var model = new Model("jungle-ferns", round: true, Inches);
        var stand = new Stand(model, 341, new(Rgb(0.2f, 0.16f, 0.11f), Rgb(0.24f, 0.36f, 0.13f), Rgb(0.36f, 0.42f, 0.18f), Rgb(0.32f, 0.23f, 0.13f), Rgb(0.19f, 0.15f, 0.1f)));
        var rng = stand.Rng; var flesh = stand.Pen(Vegetation.Flesh);
        stand.BarkTones(Rgb(0.2f, 0.14f, 0.09f), Rgb(0.36f, 0.26f, 0.17f));
        stand.Trunks.AddRange(FernTrunks.Select(t => t.At));
        for (var k = 0; k < FernTrunks.Length; k++) TreeFern(stand, FernTrunks[k].At, FernTrunks[k].Height, k);
        // Mossy boulders at the edge and horsetails by them.
        foreach (var (at, s, k) in new[] { (new Vector2(2.1f, -1.05f), 0.42f, 0), (new Vector2(0.95f, 2.2f), 0.36f, 1), (new Vector2(-1.15f, -2.2f), 0.38f, 2), (new Vector2(2.45f, -0.4f), 0.22f, 3) })
        {
            Foliage.Stone(stand.Stone, stand.On(at) + Foliage.Up * s * 0.2f, new Vector3(s * 1.15f, s * 0.85f, s), 800 + k, k, (q, n) =>
                Shade(Mix(Rgb(0.4f, 0.41f, 0.38f), Rgb(0.3f, 0.42f, 0.15f), Smooth(0.25f, 0.6f, n.Y + 0.4f * Noise(q.X * 5, q.Y * 5, q.Z * 5, k))), 0.8f + 0.3f * Noise(q.X * 16, q.Y * 16, q.Z * 16, k)), 2, 0.4f);
            stand.Trunks.Add(at);
        }
        foreach (var at in new Vector2[] { new(1.75f, 1.75f), new(-0.35f, -2.35f), new(-2.6f, 0.35f), new(2.4f, 0.0f), new(0.35f, 0.4f) })
            for (var c = 0; c < 5; c++) Horsetail(flesh, stand, at + new Vector2(stand.U() - 0.5f, stand.U() - 0.5f) * 0.4f, 0.9f + 1.0f * stand.U(), c);
        stand.Ferns(13, Rgb(0.15f, 0.31f, 0.12f), Rgb(0.42f, 0.6f, 0.22f), 0.55f, 0.35f, 0.15f);
        stand.Grass(45, Rgb(0.18f, 0.3f, 0.11f), Rgb(0.44f, 0.56f, 0.22f));
        stand.Stones(10, Rgb(0.42f, 0.42f, 0.39f), Rgb(0.28f, 0.4f, 0.15f));
        stand.Litter(50, [Rgb(0.45f, 0.29f, 0.14f), Rgb(0.36f, 0.24f, 0.12f), Rgb(0.4f, 0.42f, 0.18f)], 0.1f);
        return model;
    }

    /// <summary>A tree fern: a thick shaggy trunk of old frond stubs, a flat wide crown of fronds cut twice over, coiled young ones in its middle.</summary>
    static void TreeFern(Stand stand, Vector2 at, float height, int k)
    {
        var rng = stand.Rng; var foot = stand.On(at); var fern = stand.Fern;
        var lean = Foliage.Flat(k * 2.1f) * 0.25f; var rise = height * 0.86f;
        Vector3 Axis(float u) => foot + Foliage.Up * rise * u + lean * u * u;
        var bark = stand.BarkPaint(k * 3);
        var spine = Enumerable.Range(0, 8).Select(i => Axis(i / 7f)).ToList(); spine[0] -= Foliage.Up * 0.05f;
        Foliage.Tube(stand.Bark, spine, [0.25f, 0.175f, 0.14f, 0.125f, 0.12f, 0.125f, 0.135f, 0.1f], 8, bark, 820 + k, 0.35f);
        var stubs = (int)(height * 9);
        for (var i = 0; i < stubs; i++)   // the stubs, hanging like thatch, thicker toward the crown
        {
            var u = 0.08f + 0.9f * MathF.Pow((i + 0.5f) / stubs, 0.8f); var o = Foliage.Flat(i * 2.4f); var c = Axis(u) + o * 0.1f;
            var l = 0.2f + 0.2f * u; var side = new Vector3(-o.Z, 0, o.X) * 0.055f;
            fern.Face(c - side, c + side, c + o * 0.11f - Foliage.Up * l, o, Rgb(0.3f, 0.2f, 0.12f), Rgb(0.3f, 0.2f, 0.12f), Shade(Rgb(0.56f, 0.4f, 0.22f), 0.8f + 0.4f * stand.U()));
        }
        var crown = Axis(0.99f); var reach = MathF.Min(1.75f, 0.75f + 0.2f * height);
        const int fronds = 10, pinnae = 7;
        for (var f = 0; f < fronds; f++)
        {
            var o = Foliage.Flat(6.28f * f / fronds + 0.35f * stand.U()); var l = reach * (0.85f + 0.3f * stand.U()); var arch = 0.5f + 0.25f * stand.U();
            Vector3 Rib(float u) => stand.Confine(crown + o * l * u + Foliage.Up * l * (arch * u - (arch + 0.22f) * u * u));
            var green = Shade(Mix(Rgb(0.2f, 0.4f, 0.13f), Rgb(0.3f, 0.5f, 0.15f), stand.U()), 0.9f + 0.2f * stand.U()); var light = Mix(green, Rgb(0.62f, 0.76f, 0.3f), 0.6f);
            Foliage.Tube(stand.Bark, [Rib(0), Rib(0.35f), Rib(0.75f), Rib(1)], [0.032f, 0.024f, 0.014f, 0.004f], 3, _ => Rgb(0.36f, 0.32f, 0.14f), 840 + f, 0);
            var side = Vector3.Cross(o, Foliage.Up);
            for (var i = 0; i <= pinnae; i++)
            {
                var u = 0.14f + 0.84f * i / pinnae; var root = Rib(u); var w = l * 0.34f * MathF.Pow(MathF.Sin(MathF.PI * (0.2f + 0.76f * u)), 0.8f);
                foreach (var s in new[] { -1f, 1f })
                {
                    var dir = side * s + o * 0.55f;
                    var pinna = Enumerable.Range(0, 4).Select(j => { var v = j / 3f; return root + dir * w * v - Foliage.Up * w * 0.28f * v * v; }).ToList();
                    Foliage.Frond(fern, pinna, v => l * 0.055f * (1.15f - v) + 0.012f, green, light, 0.4f, 0.1f, 0.1f);
                }
            }
        }
        for (var c = 0; c < 3; c++)   // young fronds, still coiled
        {
            var o = Foliage.Flat(c * 1.6f + k); var h = 0.3f + 0.2f * stand.U(); const float curl = 0.075f;
            var pts = new List<Vector3> { crown, crown + o * 0.05f + Foliage.Up * h * 0.6f, crown + o * 0.06f + Foliage.Up * h };
            var eye = pts[^1] + o * curl;
            for (var i = 1; i < 6; i++) { var a = MathF.PI - i * 1.0f; pts.Add(eye + (o * MathF.Cos(a) + Foliage.Up * MathF.Sin(a)) * curl * (1 - i * 0.14f)); }
            Foliage.Tube(stand.Bark, pts.Select(stand.Confine).ToList(), pts.Select((_, i) => 0.026f - 0.002f * i).ToList(), 3, _ => Rgb(0.36f, 0.42f, 0.16f), 860 + c, 0.05f);
        }
    }

    /// <summary>A horsetail: a jointed stem with a whorl of thin leaves at each joint and a cone at its tip.</summary>
    static void Horsetail(Quill flesh, Stand stand, Vector2 at, float height, int k)
    {
        var foot = stand.On(at); var lean = Foliage.Flat(stand.U() * 6.28f) * 0.1f * height;
        Vector3 Axis(float u) => foot + Foliage.Up * height * u + lean * u * u;
        Foliage.Tube(flesh, [Axis(0), Axis(0.5f), Axis(1), Axis(1) + Foliage.Up * 0.12f], [0.035f, 0.03f, 0.03f, 0], 4, p => Mix(Rgb(0.3f, 0.44f, 0.17f), Rgb(0.42f, 0.44f, 0.26f), Smooth(foot.Y + height * 0.9f, foot.Y + height, p.Y)), 880 + k, 0.1f);
        for (var j = 1; j < 6; j++)
            for (var l = 0; l < 5; l++)
            {
                var o = Foliage.Flat(l * 1.257f + j); var side = new Vector3(-o.Z, 0, o.X) * 0.018f; var c = Axis(j / 6f);
                stand.Fern.Face(c - side, c + side, c + o * 0.2f * (1.1f - 0.1f * j) + Foliage.Up * 0.12f, Foliage.Up - o, Rgb(0.26f, 0.42f, 0.16f), Rgb(0.26f, 0.42f, 0.16f), Rgb(0.52f, 0.66f, 0.28f));
            }
    }
}
