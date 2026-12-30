using System.Numerics;
using static Tabletop.TerrainMeshes.OrkTimber;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The ork kit's buildings (group "Ork village"), each an inches model at its catalog entry's size: the hut, the watchtower,
/// the palisade and the gate, of <see cref="OrkTimber"/>'s scrap and <see cref="Timber"/>'s planks, with horns and a bare skull for trim.</summary>
public static class OrkBuildings
{
    /// <summary>The hut (4" × 3", 3" high, Solid): a lean-to of planks and scrap plates on corner posts, a plank door at the
    /// front, a barred window on one side, and a roof of corrugated sheets falling to the front from the piece's top.</summary>
    public static Model Hut()
    {
        var model = new Model("ork-hut", round: false, new Vector3(4, 3, 3));
        var rng = new Random(1301);
        float R() => (float)rng.NextDouble();
        var wood = model[Timber.Wood];
        const float hx = 1.8f, front = 1.28f, back = -1.32f;
        float Roof(float z) => 2.9f - (z + 1.5f) * 0.2f;   // the roof's underside
        // The dark inside, behind the gaps between the boards.
        Vector3[] Section(float x) => [new(x, 0, back + 0.05f), new(x, 0, front - 0.05f), new(x, Roof(front) - 0.05f, front - 0.05f), new(x, Roof(back) - 0.05f, back + 0.05f)];
        Timber.Loft(wood, [Section(-hx + 0.05f), Section(hx - 0.05f)], (_, _) => Rgb(0.09f, 0.075f, 0.06f));
        // The walls: boards and plates side by side, each its own width, up under the roof.
        void Wall(Vector3 from, Vector3 to, Func<float, bool> gap, Vector4[] paints)
        {
            var length = Vector3.Distance(from, to); var across = (to - from) / length; var outward = Vector3.Cross(across, Vector3.UnitY);
            var plate = 0;
            for (var s = 0f; s < length - 0.02f;)
            {
                var metal = R() < 0.42f;
                var width = MathF.Min(metal ? 0.55f + 0.25f * R() : 0.3f + 0.12f * R(), length - s);
                if (length - s - width < 0.2f) width = length - s;
                var mid = from + across * (s + width / 2);
                s += width;
                if (gap(s - width / 2)) continue;
                var high = Roof(mid.Z) - 0.03f - 0.06f * R();
                if (metal)
                    Sheet(model, rng, new(mid + Vector3.UnitY * high / 2 + outward * 0.05f, across, Vector3.UnitY), width + 0.05f, high, paints[plate++ % paints.Length], dent: 0.025f, flutes: R() < 0.35f ? (int)(width / 0.13f) : 0);
                else
                {
                    var foot = mid + outward * (0.045f + 0.015f * R());
                    Timber.Plank(wood, rng, foot, foot + Vector3.UnitY * high, outward, width - 0.02f, 0.07f, Timber.Tone(rng), 0.05f);
                    foreach (var y in new[] { 0.25f, high - 0.3f }) Timber.Nail(model[Timber.Nails], foot + Vector3.UnitY * y + across * 0.05f * (R() - 0.5f), outward);
                }
            }
        }
        const float door = 0.52f;
        Wall(new(-hx, 0, front), new(-door, 0, front), _ => false, [Red, Rust]);
        Wall(new(door, 0, front), new(hx, 0, front), _ => false, [Rust, Blue]);
        Wall(new(hx, 0, front), new(hx, 0, back), _ => false, [Red, Rust, Yellow]);
        Wall(new(hx, 0, back), new(-hx, 0, back), _ => false, [Rust, Blue, Red]);
        Wall(new(-hx, 0, back), new(-hx, 0, front), _ => false, [Yellow, Rust, Blue]);
        foreach (var x in new[] { -hx, hx })
            foreach (var z in new[] { front, back })
            {
                Timber.Beam(wood, rng, new(x, 0, z), new(x, Roof(z) + 0.02f, z), Vector3.UnitZ, 0.24f, 0.24f, Shade(Timber.Tone(rng), 0.85f));
                foreach (var y in new[] { 0.5f, Roof(z) - 0.35f }) Lashing(model, rng, new(x, y, z), Vector3.UnitY, Vector3.UnitX, new(0.12f, 0.12f), 3);
            }
        Door(model, rng, front, door);
        Window(model, rng, new Vector3(hx + 0.1f, 1.45f, 0.1f));
        // The roof: a beam under each long edge, corrugated sheets lapped side by side, the last one a patch across two.
        Timber.Beam(wood, rng, new(-1.98f, Roof(front + 0.12f) - 0.03f, front + 0.12f), new(1.98f, Roof(front + 0.12f) - 0.03f, front + 0.12f), Vector3.UnitY, 0.14f, 0.14f, Timber.Tone(rng));
        Timber.Beam(wood, rng, new(-1.98f, Roof(back - 0.08f) - 0.06f, back - 0.08f), new(1.98f, Roof(back - 0.08f) - 0.06f, back - 0.08f), Vector3.UnitY, 0.14f, 0.14f, Timber.Tone(rng));
        var fall = Vector3.Normalize(new Vector3(0, 0.2f, -1)); var lift = Vector3.Cross(Vector3.UnitX, fall);
        var tones = new[] { Blue, Rust, Red, Shade(Rust, 1.15f), Yellow };
        for (var k = 0; k < 5; k++)
        {
            var x = -1.6f + 0.8f * k;
            var middle = new Vector3(x, Roof(0) + 0.045f + 0.03f * (k % 2), 0.0f);
            Sheet(model, rng, new(middle, Vector3.UnitX, fall), k is 0 or 4 ? 0.8f : 0.88f, 3.04f - 0.1f * R(), tones[k], dent: 0.012f, flutes: 6, rivets: false, ragged: 0.03f);
            foreach (var v in new[] { -1.25f, 1.25f }) foreach (var u in new[] { -0.26f, 0.26f }) Timber.Nail(model[Plate], middle + Vector3.UnitX * u + fall * v + lift * 0.028f, lift, 0.034f);
        }
        Sheet(model, rng, new(new Vector3(0.75f, Roof(-0.35f) + 0.12f, -0.35f), Vector3.Transform(Vector3.UnitX, Matrix4x4.CreateFromAxisAngle(lift, 0.25f)), Vector3.Transform(fall, Matrix4x4.CreateFromAxisAngle(lift, 0.25f))),
            0.85f, 0.7f, Shade(Iron, 1.2f), dent: 0.012f);
        foreach (var s in new[] { -1f, 1f })
            Horn(model, Bend(new(1.8f * s, 2.28f, 1.38f), new(1.97f * s, 2.45f, 1.5f), new(1.86f * s, 2.93f, 1.42f), 9), 0.085f);
        return model;
    }

    /// <summary>The hut's door: dark boards set back between two jambs, ledged with iron, under a lintel.</summary>
    static void Door(Model model, Random rng, float front, float half)
    {
        var wood = model[Timber.Wood];
        const float high = 1.72f;
        for (var k = 0; k < 3; k++)
        {
            var x = -half + 2 * half * (k + 0.5f) / 3;
            Timber.Plank(wood, rng, new(x, 0.02f, front), new(x, high, front), Vector3.UnitZ, 2 * half / 3 - 0.02f, 0.05f, Shade(Timber.Tone(rng), 0.55f), 0.03f);
        }
        foreach (var y in new[] { 0.4f, 1.3f })
        {
            Masonry.Block(model[Plate], new(-0.06f, y, front + 0.015f), new(0.82f, 0.11f, 0.03f), Matrix4x4.Identity, 0.008f, p => Mix(Iron, Rust, Smooth(0.4f, 0.6f, Fbm(p * 6, 9))), rng);
            foreach (var x in new[] { -0.36f, -0.04f, 0.26f }) Timber.Nail(model[Plate], new(x, y, front + 0.03f), Vector3.UnitZ, 0.032f);
        }
        Shapes.Chain(model[Plate], Enumerable.Range(0, 9).Select(k => new Vector3(0.36f + 0.06f * MathF.Sin(k * MathF.Tau / 8), 0.86f + 0.06f * MathF.Cos(k * MathF.Tau / 8), front + 0.04f)).ToList(), 0.014f, 0.014f, 5, Iron);
        foreach (var s in new[] { -1f, 1f })
            Timber.Beam(wood, rng, new(s * (half + 0.06f), 0, front + 0.07f), new(s * (half + 0.05f), high + 0.06f, front + 0.07f), Vector3.UnitZ, 0.14f, 0.13f, Timber.Tone(rng));
        Timber.Beam(wood, rng, new(-half - 0.3f, high + 0.1f, front + 0.09f), new(half + 0.32f, high + 0.13f, front + 0.09f), Vector3.UnitY, 0.15f, 0.16f, Shade(Timber.Tone(rng), 1.1f));
        // Boards over the lintel, up under the roof.
        for (var k = 0; k < 3; k++) { var x = -0.35f + 0.35f * k; Timber.Plank(wood, rng, new(x, high + 0.1f, front + 0.05f), new(x, 2.3f, front + 0.05f), Vector3.UnitZ, 0.33f, 0.07f, Timber.Tone(rng), 0.03f); }
    }

    /// <summary>The window in the hut's right wall: a dark hole in a frame, barred, under a bent sheet propped open.</summary>
    static void Window(Model model, Random rng, Vector3 at)
    {
        var wood = model[Timber.Wood];
        Masonry.Block(wood, at, new(0.03f, 0.46f, 0.72f), Matrix4x4.Identity, 0, Rgb(0.06f, 0.05f, 0.045f));
        foreach (var y in new[] { -0.27f, 0.27f }) Timber.Beam(wood, rng, at + new Vector3(0.02f, y, -0.46f), at + new Vector3(0.02f, y, 0.46f), Vector3.UnitY, 0.08f, 0.1f, Timber.Tone(rng));
        foreach (var z in new[] { -0.4f, 0.4f }) Timber.Beam(wood, rng, at + new Vector3(0.015f, -0.26f, z), at + new Vector3(0.015f, 0.26f, z), Vector3.UnitZ, 0.08f, 0.1f, Timber.Tone(rng));
        foreach (var z in new[] { -0.2f, 0f, 0.2f }) Shapes.Limb(model[Plate], at + new Vector3(0.04f, -0.25f, z), at + new Vector3(0.04f, 0.25f, z + 0.02f), 0.022f, 1, 6, Mix(Iron, Rust, 0.5f));
    }

    /// <summary>The watchtower (4.5" × 6.5", 6.6" high): a deck at 3" over the whole piece and one at 6" over its back 4.5", so each is a 3"
    /// climb over an open edge; plates along the back and both sides of the upper deck, and a painted cloth on the outside of its back parapet.</summary>
    public static Model Watchtower()
    {
        const float a = 4.5f, b = 6.5f, high = 6.6f, upper = 6, split = b / 2 - 2;   // the upper deck's front edge
        var model = new Model("ork-watchtower", round: false, new Vector3(a, high, b));
        var rng = new Random(1302);
        float R() => (float)rng.NextDouble();
        OrkDecks.Floor(model, rng, new(-a / 2, -b / 2), new(a / 2, b / 2), OrkDecks.Top, alongX: true);
        OrkDecks.Floor(model, rng, new(-a / 2, -b / 2), new(a / 2, split), upper);
        foreach (var x in new[] { -a / 2, a / 2 })
        {
            foreach (var z in new[] { -b / 2, b / 2 }) OrkDecks.Post(model, rng, new(x, z), 0, OrkDecks.Top);
            foreach (var z in new[] { -b / 2, split }) Upright(x, z);
        }
        // The parapets: stakes with a rail inside them, and scrap plates of every height nailed to the rail.
        void Parapet(Vector3 from, Vector3 to, Vector3 outward, Vector4[] paints)
        {
            var length = Vector3.Distance(from, to); var across = (to - from) / length;
            Timber.Beam(model[Timber.Wood], rng, from + Vector3.UnitY * 0.36f - outward * 0.07f, to + Vector3.UnitY * 0.36f - outward * 0.07f, Vector3.UnitY, 0.06f, 0.1f, Timber.Tone(rng));
            var k = 0;
            for (var s = 0.02f; s < length - 0.05f; k++)
            {
                var width = MathF.Min(0.42f + 0.34f * R(), length - s);
                if (length - s - width < 0.3f) width = length - s;
                var tall = 0.6f - 0.14f * R();
                var middle = from + across * (s + width / 2);
                s += width;
                if (R() < 0.3f)
                    Timber.Plank(model[Timber.Wood], rng, middle - outward * 0.02f, middle + Vector3.UnitY * tall - outward * 0.02f, outward, width - 0.03f, 0.05f, Timber.Tone(rng), 0.06f);
                else
                    Sheet(model, rng, new(middle + Vector3.UnitY * tall / 2 - outward * (0.03f * (k % 2) + 0.005f), Vector3.Cross(Vector3.UnitY, outward), Vector3.UnitY), width + 0.04f, tall, paints[k % paints.Length], dent: 0.014f);
            }
        }
        const float edge = 0.045f, back = 0.115f;   // the back plates stand in by the thickness of the cloth hung on them
        Parapet(new(a / 2, upper, -b / 2 + back), new(-a / 2, upper, -b / 2 + back), -Vector3.UnitZ, [Blue, Rust, Red]);
        Parapet(new(a / 2 - edge, upper, split), new(a / 2 - edge, upper, -b / 2), Vector3.UnitX, [Red, Rust, Blue, Rust]);
        Parapet(new(-a / 2 + edge, upper, -b / 2), new(-a / 2 + edge, upper, split), -Vector3.UnitX, [Rust, Red, Blue]);
        foreach (var x in new[] { -a / 2 + 0.15f, a / 2 - 0.15f })
            foreach (var z in new[] { -b / 2 + 0.15f, split - 0.15f })
                Timber.Beam(model[Timber.Wood], rng, new(x, upper, z), new(x, high, z), Vector3.UnitZ, 0.15f, 0.15f, Timber.Tone(rng), 0);
        Banner(model, rng, new Vector3(0, high - 0.06f, -b / 2 + 0.006f), 1, 0.5f);
        return model;

        void Upright(float x, float z)
        {
            // The upper deck's posts stand on the lower one, each over a post or a beam of it.
            var (sx, sz) = (-MathF.Sign(x), z == split ? -1 : 1);
            var at = new Vector3(x + sx * 0.16f, 0, z + sz * 0.16f);
            var tone = Shade(Timber.Tone(rng), 0.9f); const float head = upper - OrkDecks.Thick + 0.06f;
            Timber.Beam(model[Timber.Wood], rng, at with { Y = OrkDecks.Top }, at with { Y = head }, Vector3.UnitZ, 0.2f, 0.2f, tone);
            Masonry.Block(model[Plate], at with { Y = OrkDecks.Top + 0.02f }, new(0.3f, 0.04f, 0.3f), Matrix4x4.Identity, 0.008f, p => Shade(Mix(Iron, Rust, 0.6f), 0.5f + 0.4f * Fbm(p * 7, 3)), rng);
            foreach (var way in new[] { Vector3.UnitX * sx, Vector3.UnitZ * sz })
                Timber.Beam(model[Timber.Wood], rng, at + way * 0.07f + Vector3.UnitY * (head - 0.34f), at + way * 0.2f + Vector3.UnitY * (head - 0.03f), way, 0.07f, 0.07f, Shade(tone, 1.15f), 0);
            Lashing(model, rng, at with { Y = head - 0.45f }, Vector3.UnitY, Vector3.UnitX, new(0.1f, 0.1f), 4);
        }
    }

    /// <summary>A cloth hung flat on a parapet from a pole at <paramref name="top"/>, facing the back: faded red, hanging in folds to a torn hem, a horned skull
    /// daubed on it in white.</summary>
    static void Banner(Model model, Random rng, Vector3 top, float width, float drop)
    {
        const int columns = 120, rows = 70;
        var seed = rng.Next(10_000);
        Vector3 At(int i, int j)
        {
            var (s, t) = (j / (columns - 1f) - 0.5f, i / (rows - 1f));
            var hem = 1 - (0.05f + 0.16f * Noise(s * 9, 0, 0, seed)) * Smooth(0.5f, 1, t);
            return top + new Vector3(-s * width * (1 - 0.06f * t), -t * drop * hem, 0.008f * (1 + MathF.Sin(s * 15 + 1.5f * t)));
        }
        Vector4 Daub(Vector3 unit, Vector3 _)
        {
            var p = (model.Inch(unit) - top) / 0.27f;
            var (x, y) = (MathF.Abs(p.X + 0.03f * (Noise(p.X * 6, p.Y * 6, 0, seed) - 0.5f)), p.Y + 0.95f + 0.03f * (Noise(p.X * 6, p.Y * 6, 5, seed) - 0.5f));
            var cloth = Shade(Red, 0.72f + 0.45f * Fbm(p.X * 5, p.Y * 2.2f, 0, seed));
            // Distances to the brush strokes' edges, inside below zero; the edge is blended over a vertex or two.
            static float Ball(float x, float y, float cx, float cy, float rx, float ry) => (new Vector2((x - cx) / rx, (y - cy) / ry).Length() - 1) * MathF.Min(rx, ry);
            static float Box(float x, float y, float cx, float cy, float hx, float hy) => MathF.Max(MathF.Abs(x - cx) - hx, MathF.Abs(y - cy) - hy);
            var skull = MathF.Min(Ball(x, y, 0, 0.08f, 0.32f, 0.29f), Box(x, y, 0, -0.18f, 0.17f, 0.14f));
            var holes = MathF.Min(Ball(x, y, 0.13f, 0.03f, 0.09f, 0.085f), MathF.Min(Ball(x, y, 0, -0.13f, 0.035f, 0.06f), Box(x, y, 0.07f, -0.29f, 0.012f, 0.07f)));
            var horn = MathF.Max(MathF.Max(MathF.Abs(new Vector2(x - 0.28f, y - 0.46f).Length() - 0.25f) - 0.06f * Smooth(0.52f, 0.2f, y) - 0.012f, y - 0.5f), 0.26f - x);
            var paint = Smooth(0.025f, -0.025f, MathF.Min(MathF.Max(skull, -holes), horn));
            return Mix(cloth, Shade(Rgb(0.82f, 0.78f, 0.68f), 0.85f + 0.2f * Noise(p.X * 9, p.Y * 3, 1, seed)), paint * (0.8f + 0.2f * Noise(p.X * 12, p.Y * 4, 3, seed)));
        }
        model[Cloth].Grid(rows, columns, wrap: false, At, Daub);
        Timber.Pole(model[Timber.Wood], rng, [top + new Vector3(-width / 2 - 0.12f, 0.02f, 0.035f), top + new Vector3(0, 0.025f, 0.035f), top + new Vector3(width / 2 + 0.12f, 0.02f, 0.035f)], 0.03f, 0.028f, 8, Timber.Tone(rng));
        foreach (var x in new[] { -0.42f, 0, 0.42f }) Lashing(model, rng, top + new Vector3(x * width, 0.02f, 0.035f), Vector3.UnitX, Vector3.UnitY, new(0.032f, 0.032f), 2, 0.009f);
    }

    /// <summary>The palisade (6" × 0.5", 2" high): sharpened logs side by side, their tops at odd heights up to the piece's, lashed to a rail
    /// front and back, with scrap nailed over a gap. It ends in a whole log each side, so two run on.</summary>
    public static Model Palisade()
    {
        const float a = 6, high = 2; const int logs = 17;
        var model = new Model("ork-palisade", round: false, new Vector3(a, high, 0.5f));
        var rng = new Random(1303);
        float R() => (float)rng.NextDouble();
        var wood = model[Timber.Wood];
        var pitch = a / logs;
        for (var k = 0; k < logs; k++)
        {
            var x = -a / 2 + pitch * (k + 0.5f);
            var top = k is 3 or 11 ? high : 1.6f + 0.36f * R();
            Log(wood, rng, new(x, 0, 0.02f * (R() - 0.5f)), top, pitch / 2 + 0.004f, 0.42f + 0.16f * R(), k is 0 or logs - 1 ? 0 : 0.03f);
        }
        foreach (var (y, side) in new[] { (0.55f, 1), (1.22f, 1), (0.5f, -1), (1.18f, -1) })
            Timber.Pole(wood, rng, Enumerable.Range(0, 9).Select(k => new Vector3(-a / 2 + a * k / 8, y + 0.03f * MathF.Sin(k * 1.7f + y), side * 0.172f)).ToList(), 0.046f, 0.046f, 7, Shade(Timber.Tone(rng), 1.1f));
        foreach (var k in new[] { 1, 4, 6, 9, 13, 15 })
            foreach (var y in new[] { 0.52f, 1.2f })
                Lashing(model, rng, new(-a / 2 + pitch * (k + 0.5f), y, 0), Vector3.Normalize(new Vector3(0.25f * (R() - 0.5f), 1, 0)), Vector3.UnitX, new(pitch / 2 + 0.005f, 0.216f), 3, 0.016f);
        Sheet(model, rng, new(new(0.95f, 0.92f, 0.222f), Vector3.Normalize(new Vector3(1, 0.06f, 0)), Vector3.Normalize(new Vector3(-0.06f, 1, 0))), 0.85f, 0.95f, Red, dent: 0.012f);
        Sheet(model, rng, new(new(-0.17f, 0.82f, -0.222f), Vector3.Normalize(new Vector3(-1, 0.05f, 0)), Vector3.Normalize(new Vector3(0.05f, 1, 0))), 0.68f, 0.85f, Rust, dent: 0.012f);
        return model;
    }

    /// <summary>An upright log with its bark on, sharpened with an axe: <paramref name="point"/> of pale cut wood at the top.</summary>
    static void Log(Part wood, Random rng, Vector3 foot, float top, float radius, float point, float lean)
    {
        float R() => (float)rng.NextDouble();
        const int sides = 11;
        var seed = rng.Next(10_000);
        var (lx, lz) = (lean * (R() - 0.5f), lean * (R() - 0.5f));
        var bark = Shade(Mix(Rgb(0.33f, 0.24f, 0.17f), Rgb(0.4f, 0.35f, 0.29f), R()), 0.85f + 0.3f * R());
        var cut = Shade(Mix(Rgb(0.52f, 0.4f, 0.27f), Rgb(0.45f, 0.4f, 0.33f), R()), 0.78f + 0.3f * R());
        Vector3[] Ring(float y, Func<int, float> r) => Enumerable.Range(0, sides).Select(j =>
        { var a = MathF.Tau * j / sides + seed; return foot + new Vector3(lx * y + MathF.Cos(a) * r(j), y, lz * y + MathF.Sin(a) * r(j)); }).ToArray();
        var rows = Math.Max(4, (int)(top / 0.28f));
        var shoulder = top - point;
        var body = Enumerable.Range(0, rows + 1).Select(i => Ring(shoulder * i / rows, j => radius * (0.9f + 0.1f * Noise(j * 1.7f, i * 0.45f, 0, seed)))).ToList();
        for (var j = 0; j < sides; j++) body[^1][j].Y += point * 0.55f * (Noise(j / 2 * 2.3f, 3, 0, seed) - 0.6f);   // each cut starts at its own height
        Timber.Loft(wood, body, (i, j) => Shade(bark, 0.62f + 0.65f * Noise(j * 1.9f, i * 0.55f, 2, seed)), capped: false);
        // The axe cuts: flats of uneven height from the shoulder to a blunt point.
        var hub = new Vector2(0.03f * (R() - 0.5f), 0.03f * (R() - 0.5f));
        var waist = Ring(shoulder + point * 0.5f, j => radius * (0.52f + 0.14f * (j % 3 == 0 ? 1 : 0)));
        var tip = Ring(top, _ => 0.022f).Select(p => p + new Vector3(hub.X, 0, hub.Y)).ToArray();
        Timber.Loft(wood, [body[^1], waist, tip], (i, j) => Shade(cut, (i == 0 ? 0.75f : 1) * (0.8f + 0.35f * Noise(j / 2 * 3.1f, i, 7, seed))));
    }

    /// <summary>The gate (6" × 0.5", 4.5" high): two heavy sharpened posts, 5" clear between them, and a crossbar of red plates from 3.5" up
    /// with a horned skull in its middle.</summary>
    public static Model Gate()
    {
        const float a = 6, high = 4.5f, post = 0.5f, low = 3.5f;
        var model = new Model("ork-gate", round: false, new Vector3(a, high, 0.5f));
        var rng = new Random(1304);
        var wood = model[Timber.Wood];
        foreach (var s in new[] { -1f, 1f })
        {
            var x = s * (a / 2 - post / 2);
            Log(wood, rng, new(x, 0, 0), high, post / 2 - 0.01f, 0.42f, 0);
            foreach (var y in new[] { 0.32f, 1.9f, 3.4f })
                Lashing(model, rng, new(x, y, 0), Vector3.UnitY, Vector3.UnitX, new(0.2f, 0.2f), y > 3 ? 3 : 5, 0.024f);
            Sheet(model, rng, new(new(x, 1.15f, 0.225f), Vector3.UnitX, Vector3.UnitY), 0.4f, 0.75f, s < 0 ? Red : Rust, dent: 0.01f);
        }
        foreach (var (y, d) in new[] { (low + 0.17f, 0.15f), (low + 0.72f, 0.15f) })
            Timber.Beam(wood, rng, new(-a / 2 + 0.3f, y, -0.05f), new(a / 2 - 0.3f, y + 0.02f, -0.05f), Vector3.UnitY, 0.16f, d, Timber.Tone(rng));
        // The plates, front and back, lapped along the bar.
        foreach (var side in new[] { 1f, -1f })
        {
            var x = -a / 2 + post - 0.06f;
            foreach (var (width, paint) in new[] { (1.35f, Red), (1.1f, Shade(Red, 0.85f)), (1.4f, Red), (1.45f, Shade(Red, 0.92f)) })
            {
                var tilt = 0.035f * ((float)rng.NextDouble() - 0.5f);
                Sheet(model, rng, new(new(x + width / 2, low + 0.47f, side > 0 ? 0.07f + 0.012f * (width > 1.38f ? 1 : 0) : -0.16f), Vector3.Normalize(new Vector3(side, tilt, 0)), Vector3.Normalize(new Vector3(-tilt * side, 1, 0))),
                    width + 0.06f, 0.8f, paint, dent: 0.02f);
                x += width - 0.04f;
            }
        }
        Skull(model, new(0, low + 0.42f, -0.09f), Vector3.UnitZ, Vector3.UnitY, 0.8f);
        foreach (var s in new[] { -1f, 1f })
        {
            Horn(model, Bend(new(0.2f * s, low + 0.66f, 0.08f), new(1.05f * s, low + 0.42f, 0.16f), new(1.25f * s, high - 0.02f, 0.13f), 14), 0.105f, dark: true);
            Lashing(model, rng, new(0.36f * s, low + 0.62f, 0.093f), Vector3.UnitX, Vector3.UnitY, new(0.092f, 0.092f), 3, 0.016f);
        }
        return model;
    }
}
