using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

public static partial class Bunker
{
    /// <summary>The walls' and roof's concrete: every vertex on it is on a prism's skin or inside it.</summary>
    public static readonly Material Concrete = new("concrete", 0.9f), Slab = new("roof-concrete", 0.92f);
    public static readonly Material Floor = new("floor-screed", 0.95f), Earth = new("trodden-earth", 0.97f), Broken = new("fallen-concrete", 0.92f), Door = new("steel-door", 0.6f, Metallic: 0.35f),
        Rods = new("rebar", 0.7f, Metallic: 0.3f), Grass = new("grass-tuft", 0.9f, DoubleSided: true);

    public static Model Build() => new Pour(Short, 2101).Model;
    public static Model BuildLong() => new Pour(Long, 2102).Model;

    /// <summary>How far the walls' outer faces stand in from the footprint, under the roof's eave.</summary>
    const float Inset = 0.12f;
    /// <summary>A slit's embrasure: how much wider it is at the face, stepping in to the opening.</summary>
    const float Splay = 0.1f;
    /// <summary>A formwork board's height, and how long a run of boards is.</summary>
    const float Board = 0.25f, Shutter = 2.25f;

    /// <summary>A place where the concrete has burst off: its middle, its radius, how deep, and which way the face looks (zero on an arris, which it takes off whole).</summary>
    readonly record struct Burst(Vector3 At, float Radius, float Depth, Vector3 Face);

    /// <summary>One bunker being poured.</summary>
    sealed partial class Pour
    {
        public readonly Model Model;
        readonly Plan _plan; readonly Random _rng; readonly int _seed;
        readonly float _x, _cell;
        readonly List<Burst> _bursts = [];
        /// <summary>Where arrises end against another face, and are not worn.</summary>
        readonly List<Vector3> _ends = [];

        const float Z = Deep / 2;
        float R() => (float)_rng.NextDouble();

        public Pour(Plan plan, int seed)
        {
            (_plan, _seed, _rng, _x) = (plan, seed, new Random(seed), plan.Length / 2);
            _cell = plan.Length > 8 ? 0.17f : 0.115f;
            Model = new Model(plan.Name, round: false, plan.Size);
            foreach (var sx in new[] { -1, 1 })
                foreach (var sz in new[] { -1, 1 })
                { _ends.Add(new(sx * _x, Head, sz * Z)); _ends.Add(new(sx * (_x - Inset), Head, sz * (Z - Inset))); }
            foreach (var wall in plan.Walls)
                foreach (var o in wall.Openings)
                    foreach (var s in new[] { o.S0, o.S1 })
                    {
                        var e = o.Bottom > 0 ? Splay * MathF.Sign((float)(s - (o.S0 + o.S1) / 2)) : 0;
                        _ends.Add(wall.At((float)s + e, (float)o.Top + (o.Bottom > 0 ? Splay : 0), Thick / 2 - Inset));
                        if (o.Bottom > 0) _ends.Add(wall.At((float)s + e, (float)o.Bottom - Splay, Thick / 2 - Inset));
                    }
            Damage();
            foreach (var wall in plan.Walls) Wall(wall);
            RoofSlab();
            Inside();
            Foot();
            foreach (var wall in plan.Walls.Where(w => w.Name == "back")) { foreach (var o in wall.Openings) Doors(wall, o); Rungs(wall); }
        }

        /// <summary>The bursts: a few on the front and the ends, and bites out of the roof's edge and the walls' corners.</summary>
        void Damage()
        {
            var front = _plan.Walls[0];
            foreach (var pier in Piers(front).Where((_, k) => k % 2 == 0)) _bursts.Add(new(front.At(pier + 0.12f, 1.75f, Thick / 2 - Inset), 0.34f, 0.07f, front.Outward));
            _bursts.Add(new(front.At(_x * 0.62f, 0.2f, Thick / 2 - Inset), 0.32f, 0.055f, front.Outward));
            _bursts.Add(new(new(-(_x - Inset), 2.1f, 0.35f), 0.36f, 0.07f, -Vector3.UnitX));
            _bursts.Add(new(new(_x - Inset, 0.25f, -0.9f), 0.3f, 0.055f, Vector3.UnitX));
            _bursts.Add(new(new(_x, Roof, Z), 0.4f, 0.13f, Vector3.Zero));
            _bursts.Add(new(new(-_x * 0.45f, Roof, Z), 0.3f, 0.1f, Vector3.Zero));
            _bursts.Add(new(new(-_x, Roof, -Z * 0.3f), 0.32f, 0.1f, Vector3.Zero));
            _bursts.Add(new(new(_x * 0.7f, Roof, -Z), 0.28f, 0.09f, Vector3.Zero));
            _bursts.Add(new(new(-(_x - Inset), 1.05f, Z - Inset), 0.34f, 0.1f, Vector3.Zero));
            _bursts.Add(new(new(_x - Inset, 0.35f, Z - Inset), 0.3f, 0.08f, Vector3.Zero));
        }

        static IEnumerable<float> Piers(WallPlan w) => w.Openings.Zip(w.Openings.Skip(1), (a, b) => (float)(a.S1 + b.S0) / 2);

        float Wear(Vector3 p)
        {
            var end = _ends.Min(e => Vector3.Distance(e, p));
            return (0.024f + 0.07f * Smooth(0.56f, 0.76f, Noise(p.X * 4.3f, p.Y * 4.3f, p.Z * 4.3f, _seed)) + 0.012f * Noise(p.X * 17, p.Y * 17, p.Z * 17, _seed + 1)) * Smooth(0.01f, 0.13f, end);
        }

        float Bite(Vector3 p, Vector3 face)
        {
            var lost = 0f;
            foreach (var b in _bursts)
            {
                if (b.Face != Vector3.Zero && Vector3.Dot(b.Face, face) < 0.9f) continue;
                var far = Vector3.Distance(p, b.At) / b.Radius * (0.75f + 0.6f * Noise(p.X * 5, p.Y * 5, p.Z * 5, _seed + 3));
                lost = MathF.Max(lost, b.Depth * Smooth(1, 0.62f, far) * (0.7f + 0.5f * Noise(p.X * 11, p.Y * 11, p.Z * 11, _seed + 4)));
            }
            return lost;
        }

        /// <summary>Fresh concrete, weathered where it is: a tone per board, rain run down from the edges above, damp and earth at the foot, algae in
        /// patches, pale on the arrises, and where it has burst, the darker stones of the mix.</summary>
        Vector4 Paint(Vector3 p, float board, float edge, float lost, float run)
        {
            var c = Mix(Rgb(0.6f, 0.58f, 0.535f), Rgb(0.5f, 0.485f, 0.46f), Smooth(0.35f, 0.65f, Fbm(p * 0.9f, _seed + 10)));
            c = Shade(c, (0.92f + 0.16f * board) * (0.88f + 0.24f * Fbm(p * 5, _seed + 11)));
            c = Mix(c, Rgb(0.33f, 0.33f, 0.24f), 0.45f * Smooth(0.55f, 0.72f, Fbm(p * 1.4f, _seed + 12)));
            c = Mix(c, Rgb(0.25f, 0.225f, 0.19f), 0.62f * run);
            c = Mix(c, Rgb(0.31f, 0.26f, 0.19f), 0.65f * Smooth(0.55f, 0.05f, p.Y + 0.35f * (Noise(p.X * 2.3f, 0, p.Z * 2.3f, _seed + 13) - 0.5f)));
            c = Shade(c, 1 + 0.32f * Smooth(0.06f, 0, edge));
            if (lost <= 0.004f) return c;
            var stone = Noise(p.X * 15, p.Y * 15, p.Z * 15, _seed + 14);
            var raw = Shade(Mix(Rgb(0.47f, 0.42f, 0.36f), Rgb(0.33f, 0.31f, 0.29f), Smooth(0.45f, 0.6f, stone)), 0.8f + 0.35f * Noise(p.X * 9, p.Y * 9, p.Z * 9, _seed + 15));
            var rim = Smooth(0.004f, 0.02f, lost) * Smooth(0.045f, 0.022f, lost);
            return Mix(Mix(c, raw, Smooth(0.004f, 0.03f, lost)), Rgb(0.74f, 0.71f, 0.65f), 0.55f * rim);
        }

        /// <summary>One board of the formwork at a point of a face: a number of its own.</summary>
        float BoardAt(float u, float v, int face)
        {
            var row = (int)MathF.Floor(v / Board);
            return Noise(row * 3.37f, MathF.Floor((u + 40) / Shutter) * 1.91f + (row % 3) * 0.5f, face * 7.3f, _seed + 20);
        }

        /// <summary>The formwork's print: each board a little in or out, a fin of a groove between them, and a joint between the shutters.</summary>
        float Relief(float u, float v, int face)
        {
            var seam = MathF.Abs(v / Board - MathF.Round(v / Board)) * Board;
            var joint = MathF.Abs((u + 40) / Shutter - MathF.Round((u + 40) / Shutter)) * Shutter;
            return 0.014f * BoardAt(u, v, face) + 0.016f * Smooth(0.012f, 0.004f, seam) + 0.024f * Smooth(0.014f, 0.004f, joint);
        }

        static IEnumerable<float> Seams(float from, float to, float pitch, float phase)
        {
            for (var k = (int)MathF.Ceiling((from + phase) / pitch); k * pitch - phase < to; k++)
                foreach (var d in new[] { -0.014f, 0, 0.014f }) yield return k * pitch - phase + d;
        }

        /// <summary>A wall: its outer face with stepped embrasures or a doorway, and its inner face.</summary>
        void Wall(WallPlan wall)
        {
            var part = Model[Concrete];
            var out_ = wall.Outward;
            var u = Vector3.Cross(Vector3.UnitY, out_);
            var sign = wall.AlongX ? u.X : u.Z;
            var face = wall.Name[0];
            var half = wall.AlongX ? _x - Inset : Z - Inset;
            var outer = new Cast.Frame(wall.At(0, 0, Thick / 2 - Inset), u, Vector3.UnitY);
            Cast.Rect Hole(StoreyRuin.Opening o, float side, float wider)
            {
                var (a, b) = ((float)o.S0 * side, (float)o.S1 * side); var slit = o.Bottom > 0;
                return slit ? new(MathF.Min(a, b) - wider, MathF.Max(a, b) + wider, (float)o.Bottom - wider, (float)o.Top + wider, (true, true, true, true))
                    : new(MathF.Min(a, b), MathF.Max(a, b), 0, Head, (true, true, false, false));
            }
            var holes = wall.Openings.Select(o => Hole(o, sign, Splay)).ToList();
            float Lost(Vector3 p) => Bite(p, out_);
            float Run(float s, float v)
            {
                // Rain and soot: down from the eave everywhere a little, and in long runs under each slit.
                var streak = Smooth(0.42f, 0.74f, Noise(s * 7.5f, v * 0.35f, face, _seed + 21));
                var run = 0.75f * streak * Smooth(Head - 1.3f * Noise(s * 3.1f, 0, face, _seed + 22) - 0.2f, Head, v);
                foreach (var h in holes.Where(h => h.V0 > 0))
                    if (s > h.U0 - 0.06f && s < h.U1 + 0.06f)
                    {
                        if (v < h.V0) run = MathF.Max(run, (0.3f + 0.7f * streak) * Smooth(h.V0 - 0.75f, h.V0 + 0.1f, v));
                        else if (v > h.V1) run = MathF.Max(run, 0.7f * Noise(s * 3, v * 3, face, _seed + 23) * Smooth(h.V1 + 0.45f, h.V1, v));   // smoke
                    }
                return run;
            }
            var lines = Cast.Face(part, outer, new(-half, half, 0, Head, (true, true, false, false)), holes, _cell, Seams(-half, half, Shutter, 40), Seams(0, Head, Board, 0),
                Wear, (s, v) => Relief(s, v, face), Lost, (s, v, edge) => Paint(outer.At(s, v), BoardAt(s, v, face), edge, Lost(outer.At(s, v)), Run(s, v)));
            const float deep = Thick - Inset;
            foreach (var h in holes)
            {
                (float, float)[] steps = h.V0 > 0 ? [(0, 0), (0.12f, 0), (0.12f, Splay / 2), (0.24f, Splay / 2), (0.24f, Splay), (deep, Splay)] : [(0, 0), (deep, 0)];
                Cast.Reveal(part, outer, h, lines, steps, Wear, Lost, (p, d) => Shade(Paint(p, 0.4f, d, d < 0.05f ? Lost(p) : 0, h.V0 > 0 && p.Y < 0.7f ? 0.45f : 0.1f), 0.95f));
            }
            // Inside: boards again, seen through the openings; whitewashed once.
            var inner = new Cast.Frame(wall.At(0, 0, -Thick / 2), -u, Vector3.UnitY);
            var within = wall.AlongX ? _x - Thick : Z - Thick;
            Cast.Face(part, inner, new(-within, within, 0, Head, default), [.. wall.Openings.Select(o => Hole(o, -sign, 0) with { Arris = default })], 0.36f, [], Seams(0, Head, Board * 2, 0),
                _ => 0, (s, v) => 0, _ => 0, (s, v, _) => Mix(Paint(inner.At(s, v), BoardAt(s, v, face + 9), 9, 0, 0), Rgb(0.72f, 0.7f, 0.63f), 0.4f * Smooth(0.6f, 0.45f, Fbm(s * 1.6f, v * 1.6f, face, _seed + 24)) * Smooth(0.7f, 1, v)));

            // Tie holes of the formwork, two rows to a shutter; shot marks round the slits.
            foreach (var y in new[] { 0.35f, 2.2f })
                for (var s = -half + 0.38f; s < half - 0.2f; s += 0.75f)
                    if (!holes.Any(h => s > h.U0 - 0.15f && s < h.U1 + 0.15f && y > h.V0 - 0.1f && y < h.V1 + 0.1f) && Lost(outer.At(s, y)) < 0.01f) Tie(outer.At(s, y, -0.002f), out_);
            if (face == 'b') return;
            for (var k = 0; k < wall.Openings.Count * 6; k++)
            {
                var (s, y) = (-half + 0.2f + (2 * half - 0.4f) * R(), 0.45f + 2 * R());
                if (holes.Any(h => s > h.U0 - 0.14f && s < h.U1 + 0.14f && y > h.V0 - 0.14f && y < h.V1 + 0.14f) || Lost(outer.At(s, y)) > 0.004f) continue;
                Hewn.Scar(part, _rng, outer.At(s, y, -0.001f), out_, 0.045f + 0.055f * R(), Rgb(0.55f, 0.53f, 0.49f));
            }
            Rebar(wall);
        }

        /// <summary>The plugged hole a shutter's tie left: a dark dish with a pale lip.</summary>
        void Tie(Vector3 at, Vector3 normal)
        {
            var side = Vector3.Cross(Vector3.UnitY, normal);
            Vector3 P(int k, float r) => at + (side * MathF.Cos(k * MathF.Tau / 8) + Vector3.UnitY * MathF.Sin(k * MathF.Tau / 8)) * r;
            for (var k = 0; k < 8; k++) Model[Concrete].Tri(at + normal * 0.004f, P(k, 0.04f), P(k + 1, 0.04f), Rgb(0.2f, 0.18f, 0.16f), Rgb(0.42f, 0.4f, 0.37f), Rgb(0.42f, 0.4f, 0.37f));
        }

        /// <summary>The bars bared in a wall's bursts, their rust run down the face.</summary>
        void Rebar(WallPlan wall)
        {
            foreach (var b in _bursts.Where(b => b.Face == wall.Outward && b.At.Y > 1))
            {
                var side = Vector3.Cross(Vector3.UnitY, wall.Outward);
                var at = b.At - wall.Outward * 0.035f;
                Vector4 Rust(Vector3 p) => Mix(Rgb(0.45f, 0.24f, 0.12f), Rgb(0.27f, 0.17f, 0.12f), Fbm(p * 9, _seed));
                foreach (var d in new[] { -0.1f, 0.08f }) Shapes.Limb(Model[Rods], at + Vector3.UnitY * (d - 0.02f) - side * 0.24f, at + Vector3.UnitY * d + side * 0.24f, 0.017f, 1, 6, Rust);
                Shapes.Limb(Model[Rods], at - Vector3.UnitY * 0.24f + side * 0.05f + wall.Outward * 0.022f, at + Vector3.UnitY * 0.24f + side * 0.03f + wall.Outward * 0.022f, 0.017f, 1, 6, Rust);
            }
        }
    }
}
