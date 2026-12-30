using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>What the ork kit is knocked together from besides <see cref="Timber"/>'s planks and beams, authored in inches: dented scrap
/// plate and corrugated sheet in worn paint, rope lashings, horns, a skull and painted cloth.</summary>
public static class OrkTimber
{
    public static readonly Material Plate = new("rusted-metal", 0.62f, Metallic: 0.25f), Rope = new("rope", 0.95f), Bone = new("split-bone", 0.7f), Cloth = new("cloth-sign", 0.95f, DoubleSided: true);
    public static readonly Vector4 Red = Rgb(0.56f, 0.12f, 0.08f), Yellow = Rgb(0.72f, 0.51f, 0.13f), Blue = Rgb(0.29f, 0.36f, 0.42f), Rust = Rgb(0.42f, 0.23f, 0.13f),
        Iron = Rgb(0.33f, 0.31f, 0.3f), Ivory = Rgb(0.8f, 0.74f, 0.6f);

    /// <summary>A sheet's place: its middle, its width and height directions, and its front, which they turn to counter-clockwise.</summary>
    public readonly record struct Frame(Vector3 Middle, Vector3 Across, Vector3 Up)
    {
        public Vector3 Front => Vector3.Cross(Across, Up);
        public Vector3 At(float u, float v, float d = 0) => Middle + Across * u + Up * v + Front * d;
    }

    /// <summary>Paint on metal: rust eating in from the edges and through it in patches, run down below them.</summary>
    static Vector4 Worn(Vector4 paint, float u, float v, float edge, int seed)
    {
        var patch = Fbm(u * 2.7f, v * 2f, 0, seed) + 0.2f * Smooth(0.1f, 0, edge) + 0.13f * (Noise(u * 12, v * 1.3f, 3, seed) - 0.5f) + 0.1f * (Noise(u * 9, v * 9, 4, seed) - 0.5f);
        var o = Mix(paint, Mix(Rust, Shade(Rust, 0.55f), Noise(u * 7, v * 7, 5, seed)), Smooth(0.585f, 0.625f, patch));
        return Shade(o, 0.84f + 0.3f * Fbm(u * 4, v * 4, 7, seed));
    }

    /// <summary>A sheet of scrap <paramref name="width"/> × <paramref name="height"/>: beaten out of flat by <paramref name="dent"/>, its cut edges
    /// wandering inside its size, or <paramref name="flutes"/> corrugations run up it. Riveted near its corners unless <paramref name="rivets"/> is false.</summary>
    public static void Sheet(Model model, Random rng, Frame frame, float width, float height, Vector4 paint, float dent = 0.03f, int flutes = 0, bool rivets = true, float ragged = 0.04f)
    {
        float R() => (float)rng.NextDouble();
        var part = model[Plate];
        var seed = rng.Next(10_000);
        const float thick = 0.03f;
        var columns = flutes > 0 ? flutes * 4 + 1 : Math.Clamp((int)(width / 0.07f), 4, 26) + 1;
        var rows = flutes > 0 ? Math.Clamp((int)(height / 0.14f), 3, 22) + 1 : Math.Clamp((int)(height / 0.07f), 4, 26) + 1;
        // The four edges wander inward; a corner may be bent up.
        float Edge(float along, int side) => ragged * Noise(along * 3.3f, side * 7, 0, seed);
        var bent = rng.Next(4); var bend = flutes > 0 ? 0 : 0.05f * R();
        Vector3 At(int i, int j, float back)
        {
            var (s, t) = (j / (columns - 1f), i / (rows - 1f));
            var u = float.Lerp(-width / 2 + Edge(t * height, 0), width / 2 - Edge(t * height, 1), s);
            var v = float.Lerp(-height / 2 + Edge(s * width, 2), height / 2 - Edge(s * width, 3), t);
            var corner = Vector2.Distance(new(s, t), new(bent & 1, bent >> 1));
            var d = dent * (Fbm(u * 2.3f, v * 2.3f, 2, seed) - 0.5f) * 2 + bend * Smooth(0.45f, 0, corner);
            if (flutes > 0) d += 0.028f * MathF.Sin(j * MathF.PI / 2);
            return frame.At(u, v, d - back);
        }
        Vector4 Colour(Vector3 unit, float shade)
        {
            var p = model.Inch(unit) - frame.Middle;
            var (u, v) = (Vector3.Dot(p, frame.Across), Vector3.Dot(p, frame.Up));
            var edge = MathF.Min(width / 2 - MathF.Abs(u), height / 2 - MathF.Abs(v));
            var trough = flutes > 0 ? 0.88f + 4 * Vector3.Dot(p, frame.Front) : 1;
            return Shade(Worn(paint, u, v, edge, seed), shade * Math.Clamp(trough, 0.7f, 1.1f));
        }
        part.Grid(rows, columns, wrap: false, (i, j) => At(i, j, 0), (p, _) => Colour(p, 1));
        part.Grid(rows, columns, wrap: false, (i, j) => At(i, j, thick), (p, _) => Shade(Rust, 0.6f + 0.3f * Fbm(p * 9, seed)), flipped: true);
        void Rim((int I, int J) a, (int I, int J) b, Vector3 outward) =>
            Masonry.Face(part, [At(a.I, a.J, 0), At(b.I, b.J, 0), At(b.I, b.J, thick), At(a.I, a.J, thick)], outward, _ => Shade(Rust, 1.15f));
        for (var i = 0; i + 1 < rows; i++) { Rim((i, 0), (i + 1, 0), -frame.Across); Rim((i, columns - 1), (i + 1, columns - 1), frame.Across); }
        for (var j = 0; j + 1 < columns; j++) { Rim((0, j), (0, j + 1), -frame.Up); Rim((rows - 1, j), (rows - 1, j + 1), frame.Up); }
        if (!rivets) return;
        var (inI, inJ) = (Math.Min(flutes > 0 ? 1 : 2, rows / 3), Math.Min(2, columns / 4));
        foreach (var i in new[] { inI, rows - 1 - inI })
            foreach (var j in new[] { inJ, columns - 1 - inJ })
                Timber.Nail(part, At(i, j, 0) - frame.Front * 0.002f, frame.Front, 0.032f);
    }

    /// <summary>Rope wound round a timber of <paramref name="half"/>-sizes (across, along) about <paramref name="middle"/>: <paramref name="turns"/>
    /// turns up its <paramref name="axis"/>, the last end tucked under.</summary>
    public static void Lashing(Model model, Random rng, Vector3 middle, Vector3 axis, Vector3 across, Vector2 half, int turns, float radius = 0.022f)
    {
        axis = Vector3.Normalize(axis); across = Vector3.Normalize(across - axis * Vector3.Dot(across, axis));
        var other = Vector3.Cross(axis, across);
        const int steps = 8;
        var path = new List<Vector3>();
        for (var k = 0; k <= turns * steps; k++)
        {
            var a = MathF.Tau * (k + 0.5f) / steps;
            var (c, s) = (MathF.Cos(a), MathF.Sin(a));
            // Round a squared section: out to the timber's faces, cut across at its corners.
            var reach = 1 / MathF.Pow(MathF.Pow(MathF.Abs(c), 5) + MathF.Pow(MathF.Abs(s), 5), 0.2f);
            path.Add(middle + (across * c * (half.X + radius * 0.6f) + other * s * (half.Y + radius * 0.6f)) * reach
                + axis * ((k / (float)steps - turns / 2f) * radius * 2.1f + 0.3f * radius * ((float)rng.NextDouble() - 0.5f)));
        }
        var tone = Shade(Rgb(0.4f, 0.32f, 0.21f), 0.8f + 0.3f * (float)rng.NextDouble());
        Timber.Loft(model[Rope], Timber.Rings(path, 4, (_, _) => radius), (i, j) => Shade(tone, 0.8f + 0.3f * ((i + j) % 2)));
    }

    /// <summary>A horn or tusk along a path from its root, ringed near the root and drawn to a point, dark to pale.</summary>
    public static void Horn(Model model, IReadOnlyList<Vector3> path, float radius, bool dark = false)
    {
        var n = path.Count - 1;
        var (root, tip) = dark ? (Rgb(0.24f, 0.19f, 0.15f), Rgb(0.62f, 0.55f, 0.43f)) : (Rgb(0.56f, 0.47f, 0.33f), Rgb(0.88f, 0.83f, 0.71f));
        Timber.Loft(model[Bone], Timber.Rings(path, 9, (i, _) => MathF.Max(0.012f, radius * MathF.Pow(1 - i / (float)n, 0.75f) * (i % 2 == 0 && i < n * 0.6f ? 1.09f : 1))),
            (i, j) => Shade(Mix(root, tip, i / (float)n), 0.86f + 0.2f * Noise(i, j * 1.7f, 0, 31)));
    }

    /// <summary>A bend of <paramref name="points"/> points from <paramref name="a"/> to <paramref name="b"/>, drawn out toward <paramref name="through"/>.</summary>
    public static List<Vector3> Bend(Vector3 a, Vector3 through, Vector3 b, int points) =>
        Enumerable.Range(0, points).Select(k => { var t = k / (points - 1f); return Vector3.Lerp(Vector3.Lerp(a, through, t), Vector3.Lerp(through, b, t), t); }).ToList();

    /// <summary>A bare skull <paramref name="size"/> tall about <paramref name="middle"/>, looking along <paramref name="forward"/>: a heavy brow over
    /// two sockets, a nose hole, a row of teeth, and a jaw with two tusks.</summary>
    public static void Skull(Model model, Vector3 middle, Vector3 forward, Vector3 up, float size)
    {
        var part = model[Bone];
        var side = Vector3.Normalize(Vector3.Cross(up, forward)); up = Vector3.Normalize(Vector3.Cross(forward, side));
        Vector3 W(Vector3 p) => middle + (side * p.X + up * p.Y + forward * p.Z) * size;
        var (unit, faces) = Shapes.Icosphere(3);
        var dark = new float[unit.Length];
        var points = unit.Select((u, k) =>
        {
            var p = u * new Vector3(0.4f, 0.4f, 0.42f) + new Vector3(0, 0.12f, 0);
            p.Z = MathF.Max(p.Z, 0);   // flat behind, where it is nailed up
            var low = Smooth(0.08f, -0.25f, p.Y);
            p.X *= 1 - 0.34f * low;
            if (p.Z > 0) p.Z = float.Lerp(p.Z, MathF.Min(p.Z * 1.25f, 0.36f), low);                                   // the face, flat below the brow
            var brow = MathF.Exp(-MathF.Pow((p.Y - 0.14f) / 0.06f, 2)) * Smooth(0.12f, 0.3f, p.Z) * Smooth(0.36f, 0.2f, MathF.Abs(p.X));
            p.Z += 0.07f * brow;
            var cheek = MathF.Exp(-(MathF.Pow((MathF.Abs(p.X) - 0.26f) / 0.08f, 2) + MathF.Pow((p.Y + 0.08f) / 0.06f, 2))) * Smooth(0, 0.2f, p.Z);
            p += new Vector3(MathF.Sign(p.X) * 0.05f, 0, 0.05f) * cheek;
            foreach (var s in new[] { -1f, 1f })
            {
                var d = new Vector2((p.X - 0.15f * s) / 0.115f, (p.Y - 0.02f - 0.12f * (MathF.Abs(p.X) - 0.15f)) / 0.095f).Length();
                if (p.Z > 0 && d < 1.15f) { var deep = Smooth(1.15f, 0.5f, d); p.Z -= 0.17f * deep; dark[k] = MathF.Max(dark[k], deep); }
            }
            var nose = new Vector2(p.X / (0.03f + 0.35f * Math.Clamp(-0.06f - p.Y, 0, 0.12f)), (p.Y + 0.13f) / 0.075f).Length();
            if (p.Z > 0 && nose < 1.2f) { var deep = Smooth(1.2f, 0.4f, nose); p.Z -= 0.09f * deep; dark[k] = MathF.Max(dark[k], deep); }
            return p;
        }).ToArray();
        var world = points.Select(p => part.Clamp(W(p))).ToArray();
        var normals = new Vector3[world.Length];
        for (var i = 0; i < faces.Length; i += 3)
        {
            var n = Vector3.Cross((world[faces[i + 1]] - world[faces[i]]) * model.Inches, (world[faces[i + 2]] - world[faces[i]]) * model.Inches);
            foreach (var v in new[] { 0, 1, 2 }) normals[faces[i + v]] += n;
        }
        var first = part.Positions.Count;
        for (var k = 0; k < world.Length; k++)
        {
            var stain = Smooth(0.45f, 0.7f, Fbm(points[k] * 6, 71));
            var n = normals[k] / (Vector3.One / model.Inches);   // the drawn normal, in the unit box
            part.Vertex(world[k], Vector3.Normalize(normals[k].LengthSquared() > 0 ? n : Vector3.UnitY), Mix(Mix(Ivory, Rgb(0.5f, 0.38f, 0.24f), 0.5f * stain), Rgb(0.07f, 0.05f, 0.04f), dark[k]));
        }
        part.Indices.AddRange(faces.Select(f => f + first));
        void Bit(Vector3 at, Vector3 dims, float shade, float cut) => Masonry.Block(part, W(at), dims * size, Masonry.Basis(side, up, forward), cut * size, Shade(Ivory, shade));
        Bit(new(0, -0.21f, 0.18f), new(0.34f, 0.2f, 0.29f), 0.9f, 0.05f);
        for (var k = -2; k <= 2; k++) Bit(new(0.056f * k, -0.325f, 0.3f - 0.008f * k * k), new(0.048f, 0.1f, 0.05f), 1.05f, 0.014f);
        Bit(new(0, -0.405f, 0.18f), new(0.34f, 0.1f, 0.3f), 0.85f, 0.035f);
        foreach (var s in new[] { -1f, 1f })
        {
            Bit(new(0.185f * s, -0.28f, 0.06f), new(0.07f, 0.32f, 0.16f), 0.75f, 0.025f);
            Horn(model, Bend(W(new(0.13f * s, -0.39f, 0.3f)), W(new(0.17f * s, -0.29f, 0.42f)), W(new(0.19f * s, -0.12f, 0.4f)), 5), 0.045f * size);
        }
    }
}
