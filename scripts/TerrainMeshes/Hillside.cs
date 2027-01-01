using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The hillside set: 2" blocks of hill that stand flush against each other and on top of each other, a path up one of them, and a cliff. A block is turf,
/// level right out to its edge, and a steep grown bank under it with rock breaking through, all inside the footprint, so two blocks side by side make one level top. Authored in inches.</summary>
public static class Hillside
{
    const float Tier = 2, CliffTop = 4;
    /// <summary>How far the bank's face and the turf's edge keep inside the footprint.</summary>
    const float Edge = 0.02f;

    /// <summary>The level top: its edge is no edge where another block stands against it.</summary>
    static readonly Material Top = new("mat", 0.92f, Brushed: false);

    public static Model Block() => Build("hillside", new(24, Tier, 12), Rect(12, 6), 2101);
    public static Model Half() => Build("hillside-half", new(12, Tier, 12), Rect(6, 6), 2102);
    /// <summary>A square with one corner rounded to a 6" radius: the one at +x, −z (the table's +x, +y).</summary>
    public static Model Corner() => Build("hillside-corner", new(12, Tier, 12), [.. Rect(6, 6, except: 3), .. Arc(Vector2.Zero, 6, -MathF.PI / 2, 0)], 2103);
    public static Model Summit() => Build("hillside-summit", new(12, Tier, 12), Arc(Vector2.Zero, 6, 0, MathF.Tau), 2104);

    /// <summary>Points round a rectangle (x, z), by angle from +x toward +z, its corners eased; <paramref name="except"/> leaves one quadrant out.</summary>
    static List<Vector2> Rect(float x, float z, int except = -1)
    {
        Vector2[] corners = [new(x, z), new(-x, z), new(-x, -z), new(x, -z)];
        var points = new List<Vector2>();
        const float step = 0.2f;
        for (var k = 0; k < 4; k++)
        {
            if (k == except) continue;
            Vector2 c = corners[k], before = k == 0 ? new(x, 0) : k == 2 ? new(-x, 0) : new(0, c.Y), after = k is 0 or 2 ? new(0, c.Y) : new(c.X, 0);
            void Line(Vector2 a, Vector2 b) { var n = (int)MathF.Round(Vector2.Distance(a, b) / step); for (var i = 0; i < n; i++) points.Add(Vector2.Lerp(a, b, (float)i / n)); }
            Line(before, c); Line(c, after);
        }
        return points;
    }

    static List<Vector2> Arc(Vector2 centre, float radius, float from, float to)
    {
        var n = (int)(radius * (to - from) / 0.2f);
        return [.. Enumerable.Range(0, n).Select(i => from + (to - from) * i / n).Select(t => centre + radius * new Vector2(MathF.Cos(t), MathF.Sin(t)))];
    }

    static Model Build(string name, Vector3 inches, List<Vector2> outline, int seed)
    {
        var model = new Model(name, round: false, inches);
        var rng = new Random(seed);
        var rim = Inward(outline);
        Turf(model[Top], model.Inch, outline, rim, inches.Y, seed);
        Grown(model, rng, outline, rim, inches.Y, seed);
        Dress(model, rng, outline, rim, inches.Y, seed);
        return model;
    }

    /// <summary>The way in from each point: square to the edge, and within `reach` of a sharp corner turning along it too, more the nearer, so a bank set in
    /// there closes round the corner and does not fold over itself.</summary>
    static Vector2[] Inward(List<Vector2> o, float reach = 1)
    {
        var n = o.Count;
        Vector2 Along(int i) => Vector2.Normalize(o[(i + 1) % n] - o[(i + n) % n]);
        static Vector2 In(Vector2 d) => new(-d.Y, d.X);
        var rim = Enumerable.Range(0, n).Select(i => In(Vector2.Normalize(o[(i + 1) % n] - o[(i + n - 1) % n]))).ToArray();
        for (var k = 0; k < n; k++)
        {
            var (before, after) = (Along(k - 1), Along(k));
            if (Vector2.Dot(before, after) > 0.5f) continue;
            rim[k] = In(before) + In(after);
            foreach (var side in new[] { -1, 1 })
                for (var m = 1; m < 8; m++)
                {
                    var at = (k + side * m + n) % n;
                    var near = 1 - Vector2.Distance(o[at], o[k]) / reach;
                    if (near <= 0) break;
                    rim[at] = side < 0 ? In(before) + In(after) * near : In(after) + In(before) * near;
                }
        }
        return rim;
    }

    /// <summary>A level top, rings from the middle out to the edge, and the sod's lip turning down over the stone.</summary>
    static void Turf(Part part, Func<Vector3, Vector3> Inch, List<Vector2> o, Vector2[] rim, float top, int seed)
    {
        var n = o.Count;
        const int rings = 24;
        part.Grid(rings + 1, n, wrap: true, (i, j) => new Vector3(o[j].X * i / rings, top, o[j].Y * i / rings), (p, normal) => Sod(Inch(p), normal, seed), flipped: Flip);
    }

    /// <summary>How far in the grown bank's face is, by the point along the edge and the height: out at the brink, undercut and lumpy below it, out again at the foot.</summary>
    static float Hollow(Vector2 p, float y, float top, int seed)
    {
        var down = top - y;
        var lumps = 0.42f * Fbm(p.X * 0.9f, y * 1.3f, p.Y * 0.9f, seed + 31) + 0.16f * Fbm(p.X * 3.1f, y * 3.1f, p.Y * 3.1f, seed + 32);
        return Smooth(0, 0.3f, down) * (0.06f + 0.85f * lumps) * (1 - 0.8f * Smooth(0.45f, 0, y));
    }

    /// <summary>The bank of a hill block: turf running down over earth, and rock breaking through it in outcrops.</summary>
    static void Grown(Model model, Random rng, List<Vector2> o, Vector2[] rim, float top, int seed)
    {
        var n = o.Count;
        const int rows = 14;
        Skins(model, rows + 1, n, true, (i, j) => (o[j], rim[j], top * (1 - i / (float)rows), top), seed, flipped: Flip);
        // Outcrops: a few blocks of one bed side by side, a second bed over some.
        float R() => (float)rng.NextDouble();
        for (var k = rng.Next(4); k < n; k += 9 + rng.Next(14))
        {
            var y = 0.1f + (top - 1.0f) * R();
            for (var b = 0; b < 1 + rng.Next(3) && y < top - 0.4f; b++)
            {
                var at = k + rng.Next(3);
                for (var c = 0; c < 1 + rng.Next(3); c++)
                {
                    var m = at % n;
                    var size = new Vector3(1.0f + 0.9f * R(), 0.6f + 0.4f * R(), 0.75f);
                    var q = o[m] + rim[m] * (Hollow(o[m], y, top, seed) * 0.35f + 0.34f);
                    var along = MathF.Atan2(-rim[m].X, -rim[m].Y);
                    Crag.Chunk(new Pen(model[Hill.Stone]), rng, new Vector3(q.X, y, q.Y), size, along + 0.25f * (R() - 0.5f), 0.1f, 0.07f, (p, _) => Hill.Loose(p, seed), 20);
                    at += 4 + rng.Next(3);
                }
                y += 0.5f;
            }
        }
    }

    /// <summary>A bank in two skins: earth, and turf over it that runs a little proud where it has grown, hanging from the brink and climbing from the foot, and
    /// behind the earth where it has not, so the line between is ragged. `at`: the edge's point, the way in from it, the height, and the brink's there; `behind`: how much farther in
    /// it all is, behind the rocks of a cliff.</summary>
    static void Skins(Model model, int rows, int columns, bool wrap, Func<int, int, (Vector2 Edge, Vector2 In, float Y, float Top)> at, int seed, bool flipped, float behind = 0)
    {
        Vector3 Point(int i, int j, bool turf)
        {
            var (edge, inward, y, top) = at(i, j);
            var hollow = Hollow(edge, y, top, seed) + behind * Smooth(0, 0.35f, top - y);
            if (behind > 0) hollow = MathF.Min(hollow, 0.42f);
            if (turf)
            {
                var p = new Vector3(edge.X, y, edge.Y);
                var hanging = Smooth(0.95f, 0.25f, top - y + 1.1f * (Fbm(p.X * 1.3f, p.Z * 1.3f, 7, seed + 12) - 0.5f));
                var grown = MathF.Max(MathF.Max(hanging, Smooth(0.6f, 0.1f, y)), Smooth(0.45f, 0.56f, Fbm(p * 0.8f, seed + 14)));
                hollow = MathF.Max(0, hollow + 0.06f - 0.12f * grown);
            }
            var q = edge + inward * hollow;
            return new Vector3(q.X, y, q.Y);
        }
        model[Hill.Ground].Grid(rows, columns, wrap, (i, j) => Point(i, j, false), (u, _) => Shade(Rgb(0.4f, 0.31f, 0.21f), 1 + 0.45f * Fbm(model.Inch(u) * 2.6f, seed + 4)), flipped);
        model[Hill.Grass].Grid(rows, columns, wrap, (i, j) => Point(i, j, true), (u, n) => Shade(Sod(model.Inch(u), n, seed), 0.5f + 0.3f * Fbm(model.Inch(u) * 3.2f, seed + 16)), flipped);
    }

    /// <summary>The outlines run from +x toward +z, clockwise seen from above.</summary>
    const bool Flip = false;

    static Vector4 Sod(Vector3 q, Vector3 n, int seed)
    {
        var grass = Rgb(0.4f, 0.49f, 0.22f); var dry = Rgb(0.58f, 0.56f, 0.32f); var earth = Rgb(0.4f, 0.31f, 0.21f);
        var c = Mix(Shade(grass, 0.78f + 0.3f * Fbm(q.X * 1.2f, q.Z * 1.2f, q.Y, seed) + 0.16f * Fbm(q.X * 4, q.Z * 4, 2, seed + 5)), dry, Smooth(0.52f, 0.72f, Fbm(q.X * 0.8f, q.Z * 0.8f, 5, seed + 3)) * 0.75f);
        return Mix(c, earth, Smooth(0.66f, 0.76f, Fbm(q.X * 1.1f, q.Z * 1.1f, 9, seed + 6)) * 0.6f);
    }

    /// <summary>Tufts at the brink and the foot, stones fallen against the bank's foot and a few lying on the grass, all inside the footprint and no higher than the top
    /// a base rests on but for the grass.</summary>
    static void Dress(Model model, Random rng, List<Vector2> o, Vector2[] rim, float top, int seed)
    {
        var tufts = (int)(o.Count * 1.1f);
        Crag.Tufts(model[Hill.Grass], Vector3.One, rng, tufts, r =>
        {
            var k = r.Next(o.Count);
            var y = r.Next(4) == 0 ? 0.02f : 0.1f + (top - 0.25f) * (float)r.NextDouble();
            var q = o[k] + rim[k] * (0.05f + Hollow(o[k], y, top, seed));
            return new Vector3(q.X, y, q.Y);
        }, 0.14f, Rgb(0.3f, 0.38f, 0.15f), Rgb(0.6f, 0.62f, 0.34f));
    }

    /// <summary>A trodden ramp, 4" wide, from the ground at the near end (+z) to a tier's top at the far one: the turf banked up either side of bare earth set with flat
    /// stones, over the same stone.</summary>
    public static Model Path()
    {
        var inches = new Vector3(4, Tier, 6);
        var model = new Model("hillside-path", round: false, inches);
        const int seed = 2105, rows = 60, cols = 40;
        float Rise(float z) => Tier * Math.Clamp((3 - z) / 5.7f, 0, 1);
        float Trodden(float x, float z) => Smooth(1.55f, 1.1f, MathF.Abs(x + 0.22f * MathF.Sin(z * 1.1f)) + 0.3f * (Fbm(x * 2, z * 2, 0, seed) - 0.5f));
        float Height(float x, float z) => Math.Clamp(Rise(z) - 0.05f * Trodden(x, z) * Smooth(3, 2.4f, z) * Smooth(-3, -2.4f, z) + 0.02f, 0, Tier);
        Vector4 Colour(Vector3 p, Vector3 n)
        {
            var mud = Shade(Rgb(0.44f, 0.35f, 0.24f), 0.8f + 0.4f * Fbm(p.X * 2.5f, p.Z * 2.5f, 3, seed));
            return Mix(Sod(p, n, seed), mud, Trodden(p.X, p.Z));
        }
        const float hx = 2 - Edge, hz = 3;
        model[Hill.Ground].Grid(rows + 1, cols + 1, wrap: false, (i, j) =>
        {
            float x = -hx + 2 * hx * j / cols, z = -hz + 2 * hz * i / rows;
            return new Vector3(x, Height(x, z), z);
        }, (p, n) => Colour(model.Inch(p), n), flipped: true);
        // The trodden way: bare earth laid over the turf, wandering and ragged.
        model[Palisade.Earth].Grid(rows + 1, 13, wrap: false, (i, j) =>
        {
            var z = -hz + 2 * hz * i / rows;
            var half = 0.95f + 0.35f * (Fbm(z * 1.4f, j < 6 ? 2 : 5, 0, seed + 3) - 0.5f);
            var x = -0.22f * MathF.Sin(z * 1.1f) + half * (j / 6f - 1);
            return new Vector3(x, MathF.Min(Height(x, z) + (j is 0 or 12 ? -0.03f : 0.025f), Tier), z);
        }, (u, _) => { var p = model.Inch(u); return Shade(Rgb(0.36f, 0.28f, 0.19f), 0.85f + 0.3f * Fbm(p.X * 2.5f, p.Z * 2.5f, 3, seed)); }, flipped: true);
        // The sides: grown over as the hill's banks are, with stones showing.
        var rng = new Random(seed);
        foreach (var side in new[] { -1, 1 })
        {
            Skins(model, 9, rows + 1, false, (i, j) =>
            {
                var z = -hz + 2 * hz * j / rows;
                var high = Height(side * hx, z);
                return (new(side * hx, z), new(-side * MathF.Min(1, high), 0), high * (1 - i / 8f), high);
            }, seed, flipped: side > 0);
            for (var k = 0; k < 7; k++)
            {
                float z = 0.9f - 3.5f * (float)rng.NextDouble(), high = Height(side * hx, z);
                Crag.Chunk(new Pen(model[Hill.Stone]), rng, new Vector3(side * (hx - 0.28f), 0.15f + (high - 0.5f) * (float)rng.NextDouble(), z), new Vector3(0.5f, 0.4f, 0.9f), 0.2f * (float)rng.NextDouble(), 0.14f, 0.09f, (p, _) => Hill.Loose(p, seed), 16);
            }
        }
        model[Hill.Stone].Quad(new(hx, 0, -hz), new(-hx, 0, -hz), new(-hx, Tier - 0.02f, -hz), new(hx, Tier - 0.02f, -hz), Rgb(0.42f, 0.4f, 0.37f));
        // Flat stones trodden into it.
        for (var k = 0; k < 13; k++)
        {
            float z = 2.5f - 0.42f * k, x = 0.7f * ((float)rng.NextDouble() - 0.5f) + (k % 2 == 0 ? 0.35f : -0.35f) - 0.22f * MathF.Sin(z * 1.1f);
            Crag.Chunk(new Pen(model[Hill.Stone]), rng, new Vector3(x, Height(x, z) - 0.03f, z), new Vector3(0.62f, 0.12f, 0.44f), (float)rng.NextDouble() * 6, 0.3f, 0.05f, (p, _) => Hill.Loose(p, seed), 12);
        }
        Crag.Tufts(model[Hill.Grass], Vector3.One, rng, 46, r =>
        {
            float x = (r.Next(2) * 2 - 1) * (1.45f + 0.4f * (float)r.NextDouble()), z = -2.8f + 5.4f * (float)r.NextDouble();
            return new Vector3(x, Height(x, z), z);
        }, 0.2f, Rgb(0.3f, 0.38f, 0.15f), Rgb(0.6f, 0.62f, 0.34f));
        return model;
    }

    /// <summary>A sheer face two tiers high, 12" long, flat-backed to stand against a hill: courses of great broken blocks under a strip of turf, rubble along its foot.</summary>
    public static Model Cliff()
    {
        var model = new Model("hillside-cliff", round: false, new Vector3(12, CliffTop, 1.5f));
        const int seed = 2106;
        var outline = Rect(6, 0.75f);
        var rim = Inward(outline, 0.7f);
        var rng = new Random(seed);
        float R() => (float)rng.NextDouble();
        Turf(model[Top], model.Inch, outline, rim, CliffTop, seed);
        Skins(model, 21, outline.Count, true, (i, j) => (outline[j], rim[j], CliffTop * (1 - i / 20f), CliffTop), seed, flipped: Flip, behind: 0.3f);
        var pen = new Pen(model[Hill.Stone]);
        for (var y = 0.3f; y < CliffTop - 0.35f;)
        {
            var high = 0.6f + 0.35f * R();
            for (var x = -5.9f + 0.8f * R(); x < 5.9f;)
            {
                var wide = 0.9f + 1.1f * R();
                if (R() > 0.07f)
                    Crag.Chunk(pen, rng, new Vector3(x + wide / 2, y, 0.36f - 0.2f * Fbm(x * 0.6f, y * 0.4f, 1, seed)), new Vector3(wide * 1.25f, high * 1.3f, 1.05f), 0.3f * (R() - 0.5f), 0.1f * (R() - 0.5f), 0.12f * (R() - 0.5f),
                        (p, _) => Hill.Loose(p, seed), 26);
                x += wide;
            }
            y += high * 0.82f;
        }
        Dress(model, rng, outline, rim, CliffTop, seed);
        for (var k = 0; k < 30; k++)
        {
            var size = 0.14f + 0.22f * R();
            Crag.Chunk(pen, rng, new Vector3(-5.7f + 11.4f * R(), size * 0.25f, 0.72f - size * 0.5f), new Vector3(size * 1.3f, size * 0.85f, size), R() * 6, 0.2f, 0.1f, (p, _) => Hill.Loose(p, seed), 14);
        }
        return model;
    }
}
