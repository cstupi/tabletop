using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The deadly vegetation's other look, a <see cref="Stand"/> 6" across and 6" high: giant toadstools with warted caps, gills and
/// slime hanging from their rims, burst puffballs, glowing spore pods on bent stalks and small fungi on ground webbed with pale threads.</summary>
public static class SporeGrowth
{
    static readonly Material Caps = new("plant-cap", 0.78f), Stems = new("plant-stem", 0.75f);

    sealed record Skin(Vector4 Crown, Vector4 Rim, Vector4 Wart, Vector4 Gill);
    static readonly Skin Violet = new(Rgb(0.3f, 0.15f, 0.3f), Rgb(0.58f, 0.38f, 0.44f), Rgb(0.76f, 0.68f, 0.52f), Rgb(0.7f, 0.52f, 0.48f));
    static readonly Skin Sulphur = new(Rgb(0.5f, 0.24f, 0.09f), Rgb(0.76f, 0.56f, 0.2f), Rgb(0.82f, 0.74f, 0.5f), Rgb(0.56f, 0.38f, 0.22f));
    static readonly Skin Teal = new(Rgb(0.12f, 0.25f, 0.27f), Rgb(0.42f, 0.56f, 0.44f), Rgb(0.72f, 0.74f, 0.56f), Rgb(0.6f, 0.64f, 0.5f));

    /// <summary>The toadstools: where each stands, its height, its cap's radius and depth.</summary>
    public static readonly (Vector2 At, float Height, float Cap, float Depth)[] Toadstools =
        [(new(-0.55f, -0.65f), 5.9f, 1.45f, 1.15f), (new(1.55f, -0.95f), 4.3f, 1.05f, 0.55f), (new(1.0f, 1.45f), 5.0f, 1.0f, 1.45f), (new(-1.65f, 1.05f), 3.5f, 1.15f, 0.5f), (new(-0.4f, -2.2f), 2.5f, 0.7f, 0.65f)];

    public static Model Build()
    {
        var model = new Model("deadly-vegetation-spore", round: true, new Vector3(6, 6, 6));
        var stand = new Stand(model, 361, new(Rgb(0.23f, 0.23f, 0.25f), Rgb(0.31f, 0.36f, 0.33f), Rgb(0.55f, 0.55f, 0.46f), Rgb(0.32f, 0.2f, 0.3f), Rgb(0.17f, 0.16f, 0.18f)));
        var (caps, stems, glow) = (stand.Pen(Caps), stand.Pen(Stems), stand.Pen(Vegetation.Glow));
        stand.Trunks.AddRange(Toadstools.Select(t => t.At));
        Skin[] skins = [Violet, Sulphur, Teal, Violet, Sulphur];
        for (var k = 0; k < Toadstools.Length; k++)
        {
            var (at, h, r, depth) = Toadstools[k];
            Toadstool(caps, stems, stand, stand.On(at), h, r, depth, 0.13f + 0.03f * h, skins[k], k, k == 4 ? 14 : 22);
        }
        // Puffballs: pale leathery balls, burst open at the top, spores glowing in the hole.
        foreach (var (at, s, k) in new[] { (new Vector2(2.3f, 0.5f), 0.42f, 0), (new Vector2(1.75f, 0.75f), 0.27f, 1), (new Vector2(-2.2f, -0.75f), 0.4f, 2), (new Vector2(-1.85f, -1.3f), 0.24f, 3), (new Vector2(-0.3f, 2.4f), 0.34f, 4) })
        {
            stand.Trunks.Add(at);
            var foot = stand.On(at) - Foliage.Up * 0.04f;
            (float R, float Y)[] ball = [(0.55f, 0), (0.86f, 0.25f), (1, 0.65f), (0.96f, 1), (0.74f, 1.32f), (0.44f, 1.52f), (0.38f, 1.5f), (0.3f, 1.36f)];
            Vector4 Hide(Vector3 p) => Shade(Mix(Rgb(0.68f, 0.63f, 0.53f), Rgb(0.44f, 0.32f, 0.38f), Smooth(0.45f, 0.75f, Noise(p.X * 9, p.Y * 9, p.Z * 9, k)) + Smooth(1.2f, 1.5f, (p.Y - foot.Y) / s) * 0.6f), 0.82f + 0.3f * Noise(p.X * 18, p.Y * 18, p.Z * 18, k));
            model[Stems].Grid(ball.Length, 18, true, (i, j) =>
            {
                var o = Foliage.Flat(6.2832f * j / 18); var lump = 1 + 0.3f * (Noise(o.X * 2 + 3, ball[i].Y * 2, o.Z * 2 + 3, 900 + k) - 0.5f);
                return foot + (o * ball[i].R * lump + Foliage.Up * ball[i].Y) * s;
            }, (p, _) => Hide(model.Inch(p)), flipped: true);
            Foliage.Stone(glow, foot + Foliage.Up * s * 1.32f, new Vector3(s * 0.36f, s * 0.16f, s * 0.36f), 910 + k, 0, (_, n) => Shade(Rgb(0.82f, 0.95f, 0.4f), 0.85f + 0.15f * n.Y), 1, 0.2f);
        }
        // Spore pods: glowing drops hanging from stalks bent over by them.
        foreach (var (at, h, k) in new[] { (new Vector2(0.55f, 0.35f), 2.3f, 0), (new Vector2(0.4f, 0.6f), 1.5f, 1), (new Vector2(2.35f, -0.4f), 1.8f, 2), (new Vector2(-2.45f, 0.3f), 2.1f, 3), (new Vector2(-1.0f, 2.2f), 1.7f, 4),
            (new Vector2(0.75f, -1.95f), 1.6f, 5), (new Vector2(-1.55f, -2.05f), 2.2f, 6) })
        {
            var foot = stand.On(at) - Foliage.Up * 0.02f; var o = Foliage.Flat(k * 2.2f);
            var pts = Enumerable.Range(0, 9).Select(i => { var u = i / 8f; return stand.Confine(foot + o * h * 0.42f * u * u + Foliage.Up * h * (1.45f * u - 0.62f * MathF.Pow(u, 3.2f))); }).ToList();
            Foliage.Tube(stems, pts, pts.Select((_, i) => 0.065f - 0.005f * i).ToList(), 6, p => Mix(Rgb(0.3f, 0.2f, 0.3f), Rgb(0.56f, 0.6f, 0.4f), (p.Y - foot.Y) / h), 920 + k, 0.15f);
            Revolve(glow, pts[^1] + Foliage.Up * 0.03f, -Foliage.Up, [(0.1f, 0), (0.6f, 0.5f), (0.95f, 1.2f), (0.75f, 1.8f), (0, 2.2f)], 0.19f, 8, 930 + k, 0.08f, p => Shade(Rgb(0.78f, 0.94f, 0.36f), 0.8f + 0.2f * Noise(p.X * 12, p.Y * 6, p.Z * 12, k)));
            Revolve(stems, pts[^1] + Foliage.Up * 0.05f, -Foliage.Up, [(0.2f, 0), (0.8f, 0.45f), (1.12f, 0.95f)], 0.19f, 6, 940 + k, 0.2f, _ => Rgb(0.36f, 0.24f, 0.36f));
        }
        // Clusters of small toadstools.
        for (var c = 0; c < 7; c++)
        {
            var at = stand.Spot(2.5f);
            if (!stand.Clear(at, 0.45f)) continue;
            for (var i = 0; i < 4; i++)
            {
                var foot = stand.On(at + new Vector2(stand.U() - 0.5f, stand.U() - 0.5f) * 0.42f); var h = 0.2f + 0.35f * stand.U(); var r = 0.09f + 0.08f * stand.U(); var skin = skins[c % 3];
                Foliage.Tube(stems, [foot - Foliage.Up * 0.02f, foot + Foliage.Up * h], [0.035f, 0.025f], 4, _ => Rgb(0.78f, 0.72f, 0.62f), 950 + i, 0.1f);
                Revolve(caps, foot + Foliage.Up * (h - 0.02f), Foliage.Up, [(0.2f, 0), (1, 0), (0.7f, 0.55f), (0, 0.8f)], r, 8, 960 + i, 0.05f, p => Mix(skin.Rim, skin.Crown, (p.Y - foot.Y - h) / (r * 0.7f)));
            }
        }
        // Pale threads creeping out from the toadstools' feet.
        foreach (var (at, h, _, _) in Toadstools)
            for (var i = 0; i < 5; i++)
            {
                var a = i * 1.26f + h; var l = 0.55f + 0.5f * stand.U(); var wind = stand.U() * 2 - 1;
                var pts = Enumerable.Range(0, 6).Select(j => { var u = j / 5f; var q = at + new Vector2(MathF.Cos(a + wind * u), MathF.Sin(a + wind * u)) * (0.15f + l * u); return stand.Confine(stand.On(q)); }).ToList();
                Foliage.Tube(stems, pts, pts.Select((_, j) => 0.04f - 0.006f * j).ToList(), 3, _ => Rgb(0.76f, 0.72f, 0.66f), 970 + i, 0.2f);
            }
        stand.Grass(35, Rgb(0.24f, 0.24f, 0.26f), Rgb(0.5f, 0.56f, 0.46f), 0.13f);
        stand.Stones(12, Rgb(0.4f, 0.39f, 0.42f), Rgb(0.44f, 0.5f, 0.42f));
        return model;
    }

    static void Toadstool(Quill caps, Quill stems, Stand stand, Vector3 foot, float height, float radius, float depth, float girth, Skin skin, int k, int sides)
    {
        var lean = Foliage.Flat(k * 2.6f + 0.5f) * 0.05f * height; var eave = height - depth;   // the cap's rim
        Vector3 Axis(float u) => foot + Foliage.Up * (eave + 0.15f * depth - foot.Y) * u + lean * MathF.Sin(u * 2.2f);
        var bone = Rgb(0.8f, 0.74f, 0.64f); var bruise = Rgb(0.5f, 0.38f, 0.44f);
        // The stem: bulbous at the foot, fluted, bruised where it leaves the ground.
        const int stemRows = 12, flutes = 18; float[] girths = [1.5f, 1.65f, 1.45f, 1.15f, 0.98f, 0.9f, 0.87f, 0.85f, 0.86f, 0.9f, 0.97f, 1.08f];
        Vector4 Stem(Vector3 p) => Shade(Mix(bruise, bone, Smooth(foot.Y, foot.Y + height * 0.35f, p.Y + 0.5f * Noise(p.X * 5, p.Y * 2, p.Z * 5, k))), 0.82f + 0.3f * Noise(p.X * 16, p.Y * 2.5f, p.Z * 16, k));
        stand.Model[Stems].Grid(stemRows, flutes, true, (i, j) =>
        {
            var o = Foliage.Flat(6.2832f * j / flutes);
            return Axis(i / (stemRows - 1f)) - Foliage.Up * (i == 0 ? 0.04f : 0) + o * girth * girths[i] * (1 + 0.05f * (j & 1) + 0.22f * (Noise(o.X * 1.6f + 4, i * 0.4f, o.Z * 1.6f + 4, k) - 0.5f));
        }, (p, _) => Stem(stand.Model.Inch(p)), flipped: true);
        var centre = Axis(1) with { Y = eave };
        // The frill left round the stem where the cap tore free.
        var collar = Axis(0.74f);
        Revolve(stems, collar, -Foliage.Up, [(0.85f, 0), (1.25f, 0.4f), (1.55f, 1.25f), (1.15f, 0.7f), (0.85f, 0.4f)], girth, 12, 1010 + k, 0.4f, p => Shade(Mix(bone, bruise, 0.45f), 0.85f + 0.25f * Noise(p.X * 12, p.Y * 5, p.Z * 12, k)));
        // The cap: a leathery dome with a rolled, torn rim, ridged from crown to rim, darker toward its crown.
        const int rows = 12;
        (float R, float Y) Dome(float v) { var a = v * MathF.PI / 2; return (MathF.Pow(MathF.Max(0, MathF.Cos(a)), 0.8f), MathF.Pow(MathF.Sin(a), 1.15f)); }
        float Wave(float a) => 1 + 0.07f * MathF.Sin(a * 3 + k) + 0.04f * MathF.Sin(a * 7 + k * 2) - 0.2f * MathF.Pow(MathF.Max(0, MathF.Cos((a - k * 1.7f - 0.8f) / 2)), 60);   // one split in the rim
        Vector3 On(float a, float r, float y, float lift = 0)
        {
            var o = Foliage.Flat(a); var wave = 1 + (Wave(a) - 1) * r * r; var ridge = 1 + 0.03f * r * MathF.Sin(a * 13 + k) + 0.07f * (Fbm(o.X * r * 2.2f + k, o.Z * r * 2.2f, y, k + 60) - 0.5f);
            return stand.Confine(centre + o * radius * r * wave * ridge + Foliage.Up * (depth * (y * ridge - 0.7f * (Wave(a) - 1) * r) + lift));
        }
        Vector4 Paint(Vector3 p)
        {
            var q = p - centre; var a = MathF.Atan2(q.Z, q.X); var u = Smooth(0.05f, 0.8f, q.Y / depth); var streak = Noise(MathF.Cos(a) * 9, MathF.Sin(a) * 9, 0, k + 8);
            var c = Mix(skin.Rim, skin.Crown, u + 0.55f * (Fbm(p.X * 2.2f, p.Y * 2.2f, p.Z * 2.2f, k) - 0.4f) + 0.3f * (streak - 0.5f));
            return Shade(Mix(c, skin.Wart, Smooth(0.1f, -0.04f, q.Y / depth) * 0.4f), 0.84f + 0.3f * Noise(p.X * 11, p.Y * 11, p.Z * 11, k + 3));
        }
        stand.Model[Caps].Grid(rows, sides * 2, true, (i, j) =>
        {
            var a = 6.2832f * j / (sides * 2);
            if (i == 0) return On(a, 0.93f, -0.05f);
            var (r, y) = Dome((i - 1f) / (rows - 2)); return On(a, r, y);
        }, (p, _) => Paint(stand.Model.Inch(p)), flipped: true);
        // The gills: thin ridges under the cap, from the rim in to the stem.
        var gills = sides * 2; var throat = stand.Confine(centre + Foliage.Up * depth * 0.12f);
        for (var j = 0; j < gills; j++)
        {
            float a0 = 6.2832f * j / gills, a1 = 6.2832f * (j + 1) / gills, mid = (a0 + a1) / 2;
            var (o0, o1, fold) = (On(a0, 0.93f, -0.05f), On(a1, 0.93f, -0.05f), On(mid, 0.6f, 0.12f)); var (i0, i1) = (throat + Foliage.Flat(a0) * girth * 0.8f, throat + Foliage.Flat(a1) * girth * 0.8f);
            var dark = Shade(skin.Gill, 0.5f);
            stems.Face(o0, i0, fold, -Foliage.Up, skin.Gill, Shade(skin.Gill, 0.8f), dark); stems.Face(o1, i1, fold, -Foliage.Up, skin.Gill, Shade(skin.Gill, 0.8f), dark);
            stems.Face(o0, o1, fold, -Foliage.Up, skin.Gill, skin.Gill, dark); stems.Face(i0, i1, fold, -Foliage.Up, dark, dark, dark);
        }
        // Warts, and slime running from the rim.
        for (var i = 0; i < sides; i++)
        {
            var a = i * 2.4f + stand.U(); var (r, y) = Dome(0.12f + 0.85f * MathF.Pow((i + 0.5f) / sides, 0.8f));
            var s = radius * (0.03f + 0.06f * stand.U());
            Foliage.Stone(caps, On(a, r, y), new Vector3(s, s * 0.45f, s), 1020 + i, i, (_, n) => Shade(skin.Wart, 0.8f + 0.2f * n.Y), 0, 0.5f);
        }
        for (var i = 0; i < 9; i++)
        {
            var from = On(i * 0.7f + 0.3f * stand.U(), 0.95f, -0.02f); var l = (0.2f + 0.5f * stand.U()) * MathF.Min(1, height * 0.25f);
            Foliage.Tube(caps, [from, from - Foliage.Up * l * 0.6f, from - Foliage.Up * l * 0.92f, from - Foliage.Up * l], [0.04f, 0.014f, 0.032f, 0], 4, _ => Mix(skin.Rim, skin.Wart, 0.35f), 1040 + i, 0.1f);
        }
    }

    /// <summary>A surface of revolution from <paramref name="foot"/> along <paramref name="axis"/>: <paramref name="profile"/> gives radius and
    /// height in units of <paramref name="size"/>, in order from the foot out, over and in; faceted, roughened by <paramref name="rough"/>.</summary>
    static void Revolve(Quill pen, Vector3 foot, Vector3 axis, (float R, float Y)[] profile, float size, int sides, int seed, float rough, Func<Vector3, Vector4> colour)
    {
        var turn = seed * 0.7f;
        Vector3 P(int i, int j) => foot + (Foliage.Flat(turn + 6.2832f * (j % sides) / sides) * profile[i].R * (1 + rough * (Noise(j % sides * 1.7f, i * 0.8f, 0, seed) * 2 - 1)) + axis * profile[i].Y) * size;
        for (var i = 0; i < profile.Length - 1; i++)
        {
            var slope = new Vector2(profile[i + 1].Y - profile[i].Y, profile[i].R - profile[i + 1].R);   // the profile's outward side: right of its run
            for (var j = 0; j < sides; j++)
            {
                var o = Foliage.Flat(turn + 6.2832f * (j + 0.5f) / sides);
                pen.Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), o * slope.X + axis * slope.Y, colour);
            }
        }
    }
}
