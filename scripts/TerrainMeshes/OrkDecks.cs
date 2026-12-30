using System.Numerics;
using static Tabletop.TerrainMeshes.OrkTimber;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The ork kit's decks and what goes with them (group "Ork village"), each an inches model at its catalog entry's size:
/// walkways and the platform at 3", the ramp, the ladder and the railing. A deck is flat on top with its beams inside the 0.25" it
/// collides as; below it only the corner posts and their braces, all within <see cref="Corner"/> of a corner. Its outermost planks
/// have straight edges, so two decks butted together read as one.</summary>
public static class OrkDecks
{
    public const float Top = 3, Thick = 0.25f, Corner = 0.4f;
    /// <summary>The boards lie this much under the piece's top, which the scrap spiked over them reaches.</summary>
    const float Proud = 0.02f;
    const float Board = 0.09f, PostIn = 0.16f, PostSize = 0.2f;

    public static Model ShortWalkway() => Deck("ork-walkway-short", 3.5f, 3.5f, 1201, 1);
    public static Model Walkway() => Deck("ork-walkway", 7, 3.5f, 1202, 1);
    public static Model Platform() => Deck("ork-platform", 7, 7, 1203, 2);

    static Model Deck(string name, float a, float b, int seed, int patches)
    {
        var model = new Model(name, round: false, new Vector3(a, Top, b));
        var rng = new Random(seed);
        Floor(model, rng, new(-a / 2, -b / 2), new(a / 2, b / 2), Top - Proud);
        foreach (var x in new[] { -1, 1 })
            foreach (var z in new[] { -1, 1 })
                Post(model, rng, new(x * a / 2, z * b / 2), 0, Top);
        // Scrap nailed flat over a hole in the boards.
        Vector2[] at = [new(a * 0.24f, -b * 0.2f), new(-a * 0.27f, b * 0.22f)];
        for (var k = 0; k < patches; k++)
            Sheet(model, rng, new(new(at[k].X, Top - 0.01f, at[k].Y), Vector3.Transform(Vector3.UnitX, Matrix4x4.CreateRotationY(0.12f - 0.3f * k)), Vector3.Transform(-Vector3.UnitZ, Matrix4x4.CreateRotationY(0.12f - 0.3f * k))),
                (k == 0 ? 0.95f : 1.15f) * (a < 5 ? 0.8f : 1), k == 0 ? 0.7f : 0.8f, k == 0 ? Shade(Rust, 1.05f) : Blue, dent: 0.003f, ragged: 0.07f);
        return model;
    }

    /// <summary>Planks laid across two or three beams between two corners (x, z), their tops flat at <paramref name="top"/>; along x when
    /// <paramref name="alongX"/>. Planks, beams and ties fill the deck's own depth and no more.</summary>
    internal static void Floor(Model model, Random rng, Vector2 min, Vector2 max, float top, bool alongX = false)
    {
        float R() => (float)rng.NextDouble();
        var wood = model[Timber.Wood]; var nails = model[Timber.Nails];
        // u runs along the beams (the way the planks are counted), v along the planks.
        var (u0, u1, v0, v1) = alongX ? (min.Y, max.Y, min.X, max.X) : (min.X, max.X, min.Y, max.Y);
        Vector3 P(float u, float v, float y) => alongX ? new(v, y, u) : new(u, y, v);
        const float depth = Thick - Board - 0.03f;
        var middle = top - Board - depth / 2;
        List<float> beams = [v0 + PostIn, v1 - PostIn];
        if (v1 - v0 > 5) beams.InsertRange(1, [(v0 + v1) / 2 - 1.15f, (v0 + v1) / 2 + 1.15f]);
        foreach (var v in beams) Timber.Beam(wood, rng, P(u0 + 0.01f, v, middle), P(u1 - 0.01f, v, middle), Vector3.UnitY, 0.2f, depth, Shade(Timber.Tone(rng), 0.8f));
        foreach (var u in new[] { u0 + PostIn, u1 - PostIn }) Timber.Beam(wood, rng, P(u, v0 + 0.03f, middle - 0.004f), P(u, v1 - 0.03f, middle - 0.004f), Vector3.UnitY, 0.18f, depth - 0.01f, Shade(Timber.Tone(rng), 0.8f));
        var count = (int)MathF.Round((u1 - u0) / 0.4375f);
        var pitch = (u1 - u0) / count;
        for (var k = 0; k < count; k++)
        {
            var u = u0 + pitch * (k + 0.5f);
            var tone = Timber.Tone(rng);
            if (R() < 0.1f) tone = Shade(tone, 0.72f);
            var edge = k == 0 || k == count - 1;
            var ragged = 0.05f;
            // A long deck has some boards in two lengths, butted over a beam.
            var cut = v1 - v0 > 5 && k % 3 == 1 ? beams[1 + rng.Next(2)] : v1;
            foreach (var (a, b) in cut < v1 ? new[] { (v0, cut - 0.006f), (cut + 0.006f, v1) } : [(v0, v1)])
            {
                var (from, to) = R() < 0.5f ? (a, b) : (b, a);
                Timber.Plank(wood, rng, P(u, from, top), P(u, to, top), Vector3.UnitY, pitch - 0.022f, Board, a == v0 ? tone : Timber.Tone(rng), ragged, edge ? 0.004f : 0.02f, R() < 0.18f ? 0.3f : 0);
            }
            foreach (var v in beams)
                foreach (var side in new[] { -0.27f, 0.27f })
                    Timber.Nail(nails, P(u + (side + 0.1f * (R() - 0.5f)) * pitch, v + (cut < v1 && v == cut ? 0.05f * MathF.Sign(side) : 0.05f * (R() - 0.5f)), top - 0.001f), Vector3.UnitY);
        }
    }

    /// <summary>A post under a deck's corner (<paramref name="corner"/>, in x and z), its middle <see cref="PostIn"/> in from both edges: a hewn
    /// timber on a scrap of plate, a brace each way up to the beams, lashed under the deck.</summary>
    internal static void Post(Model model, Random rng, Vector2 corner, float foot, float top)
    {
        float R() => (float)rng.NextDouble();
        var wood = model[Timber.Wood];
        var (sx, sz) = (-MathF.Sign(corner.X), -MathF.Sign(corner.Y));
        var at = new Vector3(corner.X + sx * PostIn, 0, corner.Y + sz * PostIn);
        var head = top - Thick + 0.06f;
        var tone = Shade(Timber.Tone(rng), 0.9f);
        Timber.Beam(wood, rng, at with { Y = foot }, at with { Y = head }, Vector3.UnitZ, PostSize, PostSize, tone);
        Masonry.Block(model[Plate], at with { Y = foot + 0.02f }, new(0.29f, 0.04f, 0.29f), Matrix4x4.Identity, 0.008f, p => Shade(Mix(Iron, Rust, 0.6f), 0.5f + 0.4f * Fbm(p * 7, 3)), rng);
        foreach (var way in new[] { Vector3.UnitX * sx, Vector3.UnitZ * sz })
        {
            var low = at + way * 0.07f + Vector3.UnitY * (head - 0.34f); var high = at + way * 0.2f + Vector3.UnitY * (head - 0.03f);
            Timber.Beam(wood, rng, low, high, way, 0.07f, 0.07f, Shade(tone, 1.15f), 0);
        }
        Lashing(model, rng, at with { Y = head - 0.42f - 0.1f * R() }, Vector3.UnitY, Vector3.UnitX, new(PostSize / 2, PostSize / 2), 3 + rng.Next(2));
        if (R() < 0.6f)   // a strip of scrap spiked round it lower down
        {
            var y = foot + 0.35f + 0.9f * R();
            Masonry.Block(model[Plate], at with { Y = y }, new(PostSize + 0.03f, 0.13f, PostSize + 0.03f), Matrix4x4.Identity, 0.01f, p => Mix(Iron, Rust, Smooth(0.4f, 0.6f, Fbm(p * 6, 4))), rng);
            foreach (var d in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ }) Timber.Nail(model[Plate], at with { Y = y } + d * (PostSize / 2 + 0.015f), d, 0.028f);
        }
    }

    /// <summary>The ramp (3" wide, 6" long, up to 3" at the back): boards across three stringers, their tops one plane from the ground at the
    /// front edge to a deck's height at the back, on posts with crossed braces.</summary>
    public static Model Ramp()
    {
        const float a = 3, b = 6;
        var model = new Model("ork-ramp", round: false, new Vector3(a, Top, b));
        var rng = new Random(1204);
        float R() => (float)rng.NextDouble();
        var wood = model[Timber.Wood];
        var foot = new Vector3(0, 0, b / 2); var head = new Vector3(0, Top, -b / 2);
        var along = Vector3.Normalize(head - foot); var up = Vector3.Cross(along, Vector3.UnitX) * -1;
        if (up.Y < 0) up = -up;
        var length = Vector3.Distance(foot, head);
        foreach (var x in new[] { -a / 2 + 0.13f, 0, a / 2 - 0.13f })
            Timber.Beam(wood, rng, foot + Vector3.UnitX * x - up * (Board + 0.1f) + along * 0.02f, head + Vector3.UnitX * x - up * (Board + 0.1f) - along * 0.12f, up, 0.17f, 0.2f, Shade(Timber.Tone(rng), 0.8f));
        const int count = 16;
        var pitch = length / count;
        for (var k = 0; k < count; k++)
        {
            var at = foot + along * (pitch * (k + 0.5f));
            var end = a / 2;
            var (from, to) = R() < 0.5f ? (-end, end) : (end, -end);
            var tone = Shade(Timber.Tone(rng), R() < 0.12f ? 0.72f : 1);
            Timber.Plank(wood, rng, at + Vector3.UnitX * from, at + Vector3.UnitX * to, up, pitch - 0.022f, Board, tone, 0.06f, k is 0 or count - 1 ? 0.004f : 0.02f, R() < 0.2f ? 0.3f : 0);
            foreach (var x in new[] { -a / 2 + 0.13f, 0, a / 2 - 0.13f })
                foreach (var side in new[] { -0.27f, 0.27f })
                    Timber.Nail(model[Timber.Nails], at + Vector3.UnitX * (x + 0.05f * (R() - 0.5f)) + along * side * pitch - up * 0.001f, up);
        }
        // Posts in pairs under the outer stringers, taller toward the back, with a tie across and a brace down each side.
        float Under(float z) => (b / 2 - z) / b * Top - 0.32f;
        float[] rows = [-b / 2 + 0.18f, -0.9f, 1.0f];
        foreach (var z in rows)
        {
            foreach (var x in new[] { -a / 2 + 0.14f, a / 2 - 0.14f })
            {
                Timber.Beam(wood, rng, new(x, 0, z), new(x, Under(z), z), Vector3.UnitZ, 0.19f, 0.19f, Shade(Timber.Tone(rng), 0.9f));
                Lashing(model, rng, new(x, Under(z) - 0.1f, z), Vector3.UnitY, Vector3.UnitX, new(0.095f, 0.095f), 3);
            }
            if (z < 0.5f) Timber.Beam(wood, rng, new(-a / 2 + 0.08f, Under(z) * 0.45f, z + 0.12f), new(a / 2 - 0.08f, Under(z) * 0.5f, z + 0.12f), Vector3.UnitY, 0.06f, 0.13f, Timber.Tone(rng));
        }
        foreach (var x in new[] { -1f, 1f })
        {
            var side = x * (a / 2 - 0.035f);
            Timber.Beam(wood, rng, new(side, 0.2f, rows[0] + 0.02f), new(side, Under(rows[1]) - 0.12f, rows[1] + 0.05f), Vector3.UnitX, 0.12f, 0.05f, Timber.Tone(rng));
            Timber.Beam(wood, rng, new(side, 0.15f, rows[1]), new(side, Under(rows[2]) - 0.1f, rows[2] + 0.05f), Vector3.UnitX, 0.12f, 0.05f, Timber.Tone(rng));
        }
        // A sheet of scrap spiked over worn boards.
        Sheet(model, rng, new(foot + along * 3.9f + Vector3.UnitX * 0.45f + up * 0.02f, Vector3.Transform(Vector3.UnitX, Matrix4x4.CreateFromAxisAngle(up, 0.08f)), Vector3.Transform(along, Matrix4x4.CreateFromAxisAngle(up, 0.08f))),
            1.25f, 0.9f, Shade(Rust, 1.05f), dent: 0.006f, ragged: 0.07f);
        return model;
    }

    /// <summary>The ladder (1" × 0.5", 3" high): two crooked poles leaning to the back, rungs lashed across them.</summary>
    public static Model Ladder()
    {
        var model = new Model("ork-ladder", round: false, new Vector3(1, Top, 0.5f));
        var rng = new Random(1205);
        float R() => (float)rng.NextDouble();
        var wood = model[Timber.Wood];
        Vector3 Rail(float s, float y) => new(s * (0.36f - 0.012f * y) + 0.018f * MathF.Sin(y * 2.3f + s), y, 0.185f - 0.13f * y);
        foreach (var s in new[] { -1f, 1f })
            Timber.Pole(wood, rng, Enumerable.Range(0, 10).Select(k => Rail(s, k / 9f * Top)).ToList(), 0.06f, 0.05f, 9, Shade(Timber.Tone(rng), 1.05f));
        for (var k = 0; k < 8; k++)
        {
            var y = 0.27f + 0.355f * k; var lean = 0.05f * (R() - 0.5f);
            var (l, r) = (Rail(-1, y - lean) + new Vector3(-0.125f, 0, 0.055f), Rail(1, y + lean) + new Vector3(0.125f, 0, 0.055f));
            Timber.Pole(wood, rng, [l, Vector3.Lerp(l, r, 0.25f), (l + r) / 2 + new Vector3(0, 0.012f * (R() - 0.5f), 0), Vector3.Lerp(l, r, 0.75f), r], 0.04f, 0.036f, 8, Shade(Timber.Tone(rng), 1.1f));
            foreach (var s in new[] { -1f, 1f })
                Lashing(model, rng, Rail(s, y + s * lean) + new Vector3(0, 0, 0.026f), Vector3.Normalize(new Vector3(0.8f * s, 1, 0)), Vector3.UnitZ, new(0.075f, 0.052f), 2, 0.014f);
        }
        return model;
    }

    /// <summary>The railing (3.5" long, 0.25" deep, 0.6" high, stood on a deck's edge): four stumps lashed to two rough rails that end square
    /// at both ends, and a scrap of painted plate wired to it.</summary>
    public static Model Railing()
    {
        const float a = 3.5f, high = 0.6f;
        var model = new Model("ork-railing", round: false, new Vector3(a, high, 0.25f));
        var rng = new Random(1206);
        float R() => (float)rng.NextDouble();
        var wood = model[Timber.Wood];
        foreach (var (y, z) in new[] { (0.5f, 0.045f), (0.25f, 0.045f) })
            Timber.Beam(wood, rng, new(-a / 2, y, z), new(a / 2, y - 0.015f, z), Vector3.UnitY, 0.06f, 0.095f, Shade(Timber.Tone(rng), 1.05f), 0);
        foreach (var x in new[] { -1.62f, -0.56f, 0.52f, 1.62f })
        {
            var tall = high - 0.03f * R();
            Timber.Beam(wood, rng, new(x, 0, -0.045f), new(x + 0.02f * (R() - 0.5f), x == 0.52f ? high : tall, -0.045f), Vector3.UnitZ, 0.13f, 0.12f, Timber.Tone(rng), 0);
            Masonry.Block(model[Plate], new(x, 0.015f, -0.005f), new(0.2f, 0.03f, 0.22f), Matrix4x4.Identity, 0.006f, p => Shade(Mix(Iron, Rust, 0.6f), 0.5f + 0.4f * Fbm(p * 7, 3)), rng);
            foreach (var y in new[] { 0.495f, 0.245f })
                Lashing(model, rng, new(x, y, -0.01f), Vector3.Normalize(new Vector3(0.7f, 1, 0)), Vector3.UnitX, new(0.075f, 0.09f), 2, 0.015f);
        }
        Sheet(model, rng, new(new(-0.02f, 0.34f, 0.095f), Vector3.Normalize(new Vector3(1, 0.05f, 0)), Vector3.Normalize(new Vector3(-0.05f, 1, 0))), 0.62f, 0.42f, Red, dent: 0.012f);
        return model;
    }
}
