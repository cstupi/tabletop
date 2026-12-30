using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

public static partial class StoreyRuin
{
    /// <summary>The walls' materials: every vertex on them stands by a prism. What fell from the walls is <see cref="Fallen"/>.</summary>
    public static readonly Material Stone = new("masonry", 0.88f), Dressed = new("dressed-stone", 0.85f), Mortar = new("mortar", 0.95f);
    public static readonly Material Fallen = new("fallen-masonry", 0.9f), Grit = new("rubble-dust", 0.95f), Flags = new("flagstones", 0.9f);

    const int Seed = 911;
    const float Joint = 0.03f;

    /// <summary>The courses' beds, the same on every wall: they meet the sills, the heads of the openings, the floors and the prisms' tops.</summary>
    static readonly float[] Beds = [0, 0.4f, 0.75f, 1.1f, 1.45f, 1.8f, 2.15f, 2.5f, 2.8f, 3.1f, 3.5f, 3.9f, 4.3f, 4.7f, 5.1f, 5.5f, 5.8f, 6.2f, 6.6f, 7];

    static readonly Vector4 Pale = Rgb(0.66f, 0.63f, 0.57f), Grey = Rgb(0.54f, 0.52f, 0.49f), Damp = Rgb(0.3f, 0.27f, 0.22f), Brick = Rgb(0.44f, 0.27f, 0.21f);

    /// <summary>A stone's colour where it is: damp and grime climbing from the ground and under the floor's edge, soot and rain in patches.</summary>
    static Vector4 Weather(Vector4 c, Vector3 p)
    {
        var o = Mix(c, Damp, 0.5f * Smooth(0.8f, 0, p.Y) + 0.3f * Smooth(0.56f, 0.72f, Fbm(p * 1.1f, Seed)));
        return Shade(o, 0.86f + 0.26f * Fbm(p * 3.7f, Seed + 1));
    }

    static Vector4 StoneTone(Random rng)
    {
        var (shade, warm) = (0.8f + 0.34f * (float)rng.NextDouble(), (float)rng.NextDouble() - 0.5f);
        return Shade(Grey, shade) + new Vector4(0.05f * warm, 0.015f * warm, -0.035f * warm, 0);
    }

    public static Model Build()
    {
        var model = new Model("two-storey-ruin", round: false, Size);
        var rng = new Random(Seed);
        foreach (var wall in Walls) Lay(model, rng, wall);
        foreach (var wall in Walls) foreach (var o in wall.Openings) Trim(model, rng, wall, o);
        UpperFloor(model, rng);
        Ladder(model, rng);
        Ground(model, rng);
        return model;
    }

    /// <summary>A wall's stretches at one height, joined where they touch.</summary>
    static List<(float S0, float S1)> Standing(WallPlan wall, float y)
    {
        var runs = new List<(float S0, float S1)>();
        foreach (var s in wall.Spans.Where(s => s.Bottom <= y && y <= s.Top).OrderBy(s => s.S0))
            if (runs.Count > 0 && s.S0 - runs[^1].S1 < 1e-4) runs[^1] = (runs[^1].S0, (float)s.S1); else runs.Add(((float)s.S0, (float)s.S1));
        return runs;
    }

    /// <summary>Lays a wall's courses: staggered stones a joint apart on a recessed core of mortar. A course ends square at an opening
    /// or a lintel and toothed where the wall broke; the walls' stones pass over each other in turn at their corners.</summary>
    static void Lay(Model model, Random rng, WallPlan wall)
    {
        for (var k = 0; k + 1 < Beds.Length; k++)
        {
            Core(model, wall, Beds[k], Beds[k + 1]);
            foreach (var (s0, s1) in Standing(wall, (Beds[k] + Beds[k + 1]) / 2))
            {
                var (from, to) = (s0, s1);
                // The corners: a course's stones run through on one wall and butt on the other, the next course the other way.
                if (wall.AlongX && k % 2 == 1)
                {
                    if (from <= -3.99f) from += Thick;
                    if (to >= 3.99f && Standing(Walls[2], (Beds[k] + Beds[k + 1]) / 2).Count > 0) to -= Thick;
                }
                if (!wall.AlongX && k % 2 == 1 && from <= -2.59f) from -= Thick;
                // The lintels lying in the course take their place in it.
                var next = from;
                foreach (var o in wall.Openings.Where(o => Lintelled(o) && MathF.Abs((float)o.Top - Beds[k]) < 1e-3f && o.S0 > s0 - 0.01 && o.S1 < s1 + 0.01).OrderBy(o => o.S0))
                {
                    if (o.S0 - Bearing - next > 0.1) Course(model, rng, wall, k, next, (float)o.S0 - Bearing);
                    next = (float)o.S1 + Bearing;
                }
                if (to - next > 0.1f) Course(model, rng, wall, k, next, to);
            }
        }
    }

    /// <summary>The mortar behind a course's joints, recessed, lower under a sill, and none where the course is the top of the wall.</summary>
    static void Core(Model model, WallPlan wall, float y0, float y1)
    {
        var turn = wall.AlongX ? Matrix4x4.Identity : Matrix4x4.CreateRotationY(MathF.PI / 2);
        foreach (var span in wall.Spans.Where(s => s.Bottom < y1 - 0.01 && s.Top > y0 + 0.01))
        {
            var (a, b) = ((float)span.S0, (float)span.S1);
            var top = SillTop(wall, (a + b) / 2, y1) - 0.01f;
            if (top > y1 - 0.05f)
            {
                var over = Standing(wall, y1 + 0.05f).Where(r => r.S0 < b - 0.05f && r.S1 > a + 0.05f).ToList();
                if (over.Count == 0) continue;
                (a, b) = (MathF.Max(a, over[0].S0), MathF.Min(b, over[^1].S1));
            }
            // Set back from the wall's ends and its openings' jambs, run on into the stretch beside it.
            bool Joins(float s) => Standing(wall, (y0 + y1) / 2).Any(r => r.S0 < s - 0.05f && r.S1 > s + 0.05f);
            a += Joins(a) ? 0 : 0.09f; b -= Joins(b) ? 0 : 0.09f;
            Masonry.Block(model[Mortar], wall.At((a + b) / 2, (y0 + top) / 2, 0), new(b - a, top - y0, Thick - 0.12f), turn, 0, p => Weather(Rgb(0.32f, 0.3f, 0.27f), p), corners: false);
        }
    }

    /// <summary>The stones of course <paramref name="k"/> between <paramref name="from"/> and <paramref name="to"/>.</summary>
    static void Course(Model model, Random rng, WallPlan wall, int k, float from, float to)
    {
        float R() => (float)rng.NextDouble();
        var turn = wall.AlongX ? Matrix4x4.Identity : Matrix4x4.CreateRotationY(MathF.PI / 2);
        var (y0, y1) = (Beds[k], Beds[k + 1]);
        var y = (y0 + y1) / 2;
        // An end is square at an opening, a lintel or a corner, and broken anywhere else.
        bool Square(float s) => MathF.Abs(s) > 3.55f || !wall.AlongX && (s < -2.5f || s > 2.99f)
            || wall.Openings.Any(o => o.Bottom < y && y < o.Top + (Lintelled(o) ? 0.3 : 0) && Math.Min(Math.Abs(o.S0 - s), Math.Abs(o.S1 - s)) < Bearing + 0.01);
        var corner = wall.AlongX ? (Start: from < -3.99f, End: to > 3.99f) : (Start: from < -2.99f, End: false);
        for (var (s0, first) = (from, true); s0 < to - 1e-3f; first = false)
        {
            var length = corner.Start && first ? 0.62f + 0.12f * R() : first && k % 2 == 1 ? 0.34f + 0.14f * R() : 0.5f + 0.34f * R();
            var rest = to - s0;
            var s1 = rest - length < 0.3f ? (rest > 0.95f ? s0 + rest / 2 : to) : s0 + length;
            var (a, b) = (s0, s1);
            bool brokenStart = first && !Square(from), brokenEnd = s1 == to && !Square(to);
            if (brokenStart) a += k % 2 == 0 ? -0.05f - 0.13f * R() : 0.02f + 0.14f * R();   // toothed: every other stone stands out of the break
            if (brokenEnd) b += k % 2 == 0 ? 0.05f + 0.13f * R() : -0.02f - 0.14f * R();
            s0 = s1;
            var mid = (a + b) / 2;
            var quoin = corner.Start && first || corner.End && s1 == to;
            var open = !quoin && !Standing(wall, y1 + 0.05f).Any(r => r.S0 < mid && mid < r.S1);
            if (open && y1 < 6.9f && R() < 0.1f) continue;   // a loose stone gone from the top of a break
            var worn = (open || brokenStart || brokenEnd) && !quoin;
            var tone = StoneTone(rng);
            if (quoin) tone = Mix(tone, Pale, 0.45f);
            var depth = Thick + 0.03f * R() + (quoin ? 0.03f : 0);
            var loose = worn && y1 < 6.9f ? Masonry.Turn(0.1f * (R() - 0.5f), 0.05f * (R() - 0.5f), 0.05f * (R() - 0.5f)) : Matrix4x4.Identity;
            var height = SillTop(wall, mid, y1) - y0 - Joint - (open && y1 < 6.9f ? 0.05f * R() : 0) + (y1 < 6.9f ? 0 : 0.05f);   // the wall's head, dressed off level at the piece's top
            var small = MathF.Min(1, (b - a) / 0.5f) * MathF.Min(1, height / 0.33f);
            Hewn.Block(model[Stone], rng, wall.At(mid, y0 + Joint / 2 + height / 2, 0.03f * (R() - 0.5f)), new(b - a - Joint, height, depth), loose * turn, 0.035f * small,
                quoin ? rng.Next(2) : worn ? 2 + rng.Next(3) : rng.Next(3), (worn ? 0.13f : 0.06f) * small, p => Weather(tone, p));
            if (worn || b - a < 0.45f || R() > 0.09f) continue;
            var face = R() < 0.7f ? 1 : -1;
            Hewn.Scar(model[Stone], rng, wall.At(mid + (b - a) * 0.4f * (R() - 0.5f), y + 0.08f * (R() - 0.5f), face * (depth / 2 + 0.012f)), wall.Outward * face, 0.05f + 0.05f * R(), tone);
        }
    }

    /// <summary>A window high in a broken wall has lost its lintel; every other opening has one.</summary>
    static bool Lintelled(Opening o) => !(o.Bottom > 3 && o.S0 > 1);

    /// <summary>How far a lintel lies on the wall each side of its opening.</summary>
    const float Bearing = 0.26f;

    /// <summary>The top of a stone in a course under <paramref name="top"/>: lower where a window's sill lies on it.</summary>
    static float SillTop(WallPlan wall, float s, float top) =>
        wall.Openings.Any(o => o.Bottom > 0 && MathF.Abs((float)o.Bottom - top) < 1e-3f && o.S0 < s && s < o.S1) ? top - 0.1f : top;

    /// <summary>An opening's dressed stones, paler than the wall and proud of it: a sill and, where the wall still stands over it, a
    /// lintel, a wide one cracked.</summary>
    static void Trim(Model model, Random rng, WallPlan wall, Opening o)
    {
        float R() => (float)rng.NextDouble();
        var part = model[Dressed];
        var turn = wall.AlongX ? Matrix4x4.Identity : Matrix4x4.CreateRotationY(MathF.PI / 2);
        void Dress(float s0, float s1, float y0, float y1, float proud, int chips, Matrix4x4? tilt = null)
        {
            var tone = Shade(Pale, 0.9f + 0.2f * R());
            Hewn.Block(part, rng, wall.At((s0 + s1) / 2, (y0 + y1) / 2, 0), new(s1 - s0, y1 - y0, Thick + 2 * proud), (tilt ?? Matrix4x4.Identity) * turn, 0.025f, chips, 0.08f, p => Weather(tone, p));
        }
        var (a, b) = ((float)o.S0, (float)o.S1);
        if (o.Bottom > 0) Dress(a - 0.005f, b + 0.005f, (float)o.Bottom - 0.1f, (float)o.Bottom, 0.09f, 2);
        if (!Lintelled(o)) return;
        var (y0, y1) = ((float)o.Top, Beds.First(y => y > o.Top + 0.01) - 0.02f);
        if (b - a < 1.5f) { Dress(a - Bearing + 0.02f, b + Bearing - 0.02f, y0, y1, 0.05f, 3); return; }
        var crack = a + (b - a) * 0.62f;
        Dress(a - Bearing + 0.02f, crack - 0.012f, y0, y1, 0.05f, 3);
        Dress(crack + 0.012f, b + Bearing - 0.02f, y0, y1, 0.05f, 3);
    }

    /// <summary>The upper floor: old boards along the long wall, butted over joists out of it, their broken ends to the right and one
    /// joist's end charred past them. Its top is flat at the storey's height and nothing hangs below the floor's own depth.</summary>
    static void UpperFloor(Model model, Random rng)
    {
        float R() => (float)rng.NextDouble();
        var wood = model[Timber.Wood]; var nails = model[Timber.Nails];
        var (x0, x1, z0, z1) = ((float)Floor.X0, (float)Floor.X1, (float)Floor.Z0, (float)Floor.Z1);
        var joists = new[] { x0 + 0.12f, -2.45f, -1.3f, -0.15f, 1.0f, 2.15f, x1 - 0.14f };
        foreach (var x in joists)
            Timber.Beam(wood, rng, new(x, 2.83f, z0 - 0.05f), new(x, 2.83f, z1 - 0.06f), Vector3.UnitY, 0.16f, 0.15f, Shade(Timber.Tone(rng), 0.7f));
        const int boards = 7;
        var pitch = (z1 - z0) / boards;
        for (var j = 0; j < boards; j++)
        {
            var z = z0 + pitch * (j + 0.5f);
            // Butted over a joist, never the same one as the board beside it.
            var cut = joists[1 + (j * 2 + 1) % 5];
            foreach (var (a, b, end) in new[] { (x0, cut - 0.008f, false), (cut + 0.008f, x1, true) })
            {
                var tone = Timber.Tone(rng, 0.95f);
                var split = end && b - a > 1 && R() < 0.4f ? 0.35f + 0.35f * R() : 0;
                Timber.Plank(wood, rng, new(a, Storey, z), new(b - (end ? 0.12f * R() : 0), Storey, z), Vector3.UnitY, pitch - 0.025f, 0.09f, tone, end ? 0.1f : 0.02f, 0.02f, split);
                foreach (var x in joists.Where(x => x > a - 0.05f && x < b - 0.02f))
                    foreach (var side in new[] { -0.3f, 0.3f })
                        Timber.Nail(nails, new(Math.Clamp(x, a + 0.05f, b - 0.2f), Storey, z + side * pitch), Vector3.UnitY, 0.02f);
            }
        }
    }

    /// <summary>A ladder of poles leant on the floor's open edge, its rungs lashed on.</summary>
    static void Ladder(Model model, Random rng)
    {
        var wood = model[Timber.Wood];
        var (foot, head) = (new Vector3(1.0f, 0, 1.22f), new Vector3(1.0f, 3.4f, 0.42f));
        foreach (var x in new[] { -0.33f, 0.33f })
            Timber.Pole(wood, rng, Enumerable.Range(0, 6).Select(k => Vector3.Lerp(foot, head, k / 5f) + new Vector3(x * (1 - 0.06f * k / 5f) + 0.02f * MathF.Sin(k * 2.1f + x), 0, 0)).ToList(), 0.058f, 0.048f, 7, Shade(Timber.Tone(rng), 1.1f));
        for (var y = 0.3f; y < 3.3f; y += 0.37f)
        {
            var at = Vector3.Lerp(foot, head, y / 3.4f) + new Vector3(0, 0, 0.05f);
            var lean = 0.05f * ((float)rng.NextDouble() - 0.5f);
            Timber.Pole(wood, rng, [at + new Vector3(-0.42f, -lean, 0), at, at + new Vector3(0.42f, lean, 0)], 0.036f, 0.036f, 6, Shade(Timber.Tone(rng), 1.1f));
        }
    }

    /// <summary>What lies on the ground: the last flagstones along the walls, and heaps of fallen stone and brick where the walls broke.</summary>
    static void Ground(Model model, Random rng)
    {
        float R() => (float)rng.NextDouble();
        var flags = model[Flags];
        const float size = 0.56f;
        for (var x = -3.3f; x < 3.5f; x += size)
            for (var z = -2.3f; z < 2.9f; z += size)
            {
                var wall = MathF.Min(MathF.Min(x + 3.6f, z + 2.6f), z < 1 ? 3.6f - x : 9);
                if (Fbm(x * 0.8f, 0, z * 0.8f, Seed + 7) + 0.11f * wall > 0.66f) continue;
                var tone = Shade(Rgb(0.48f, 0.46f, 0.43f), 0.75f + 0.3f * R());
                Hewn.Block(flags, rng, new(x, 0.018f, z), new(size - 0.04f, 0.044f, size - 0.04f), Masonry.Turn(0.06f * (R() - 0.5f)), 0.012f, rng.Next(4), 0.09f, p => Shade(tone, 0.85f + 0.25f * Fbm(p * 4, 5)));
            }
        Vector4 Broken(Random r) { var brick = r.NextDouble() < 0.3; return brick ? Shade(Brick, 0.8f + 0.4f * (float)r.NextDouble()) : Shade(StoneTone(r), 1.05f); }
        void Heap(float x, float z, float rx, float rz, float height, int stones, float yaw = 0, float size = 0.2f) =>
            Masonry.Rubble(model[Fallen], model[Grit], rng, new(x, 0, z), new(rx, rz), height, stones, size, Broken, Rgb(0.42f, 0.38f, 0.33f), yaw);
        Heap(3.45f, 1.75f, 0.68f, 0.85f, 0.5f, 46);
        Heap(3.0f, 0.75f, 0.45f, 0.5f, 0.25f, 14, 0.5f);
        Heap(-3.45f, 2.75f, 0.6f, 0.36f, 0.3f, 20, 0.1f);
        Heap(-2.95f, 2.5f, 0.35f, 0.3f, 0.22f, 9);
        Heap(2.6f, -2.2f, 0.7f, 0.36f, 0.34f, 20, 0.1f);
        Heap(-3.25f, -2.25f, 0.3f, 0.3f, 0.2f, 8);
        for (var k = 0; k < 34; k++)   // loose stones, most of them toward the breaks
        {
            var s = 0.06f + 0.11f * R() * R();
            var at = new Vector3(-3.3f + 7.2f * MathF.Sqrt(R()), s * 0.3f, -1.4f + 4.4f * R());
            Hewn.Block(model[Fallen], rng, at, new(s * 1.7f, s, s * 1.2f), Masonry.Turn(R() * 6, 0.3f * (R() - 0.5f), 0.3f * (R() - 0.5f)), s * 0.15f, 2, s * 0.4f, _ => default(Vector4) + Shade(Grey, 0.8f + 0.3f * Noise(at.X * 9, at.Z * 9, 0, 3)));
        }
    }
}
