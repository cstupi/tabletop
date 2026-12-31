using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

public static partial class Bunker
{
    sealed partial class Pour
    {
        /// <summary>The joints across the roof, x and z.</summary>
        (float[] X, float[] Z) Joints() => ([.. Enumerable.Range(1, (int)MathF.Round(_x / 1.2f) - 1).Select(k => -_x + 2 * _x * k / (int)MathF.Round(_x / 1.2f))], [0.15f]);

        /// <summary>The roof: a slab over the whole footprint, flat at 3" but for its worn rim, poured in bays with tarred joints, stained where the rain
        /// lies, with a steel hatch let in flush.</summary>
        void RoofSlab()
        {
            var part = Model[Slab];
            var (jx, jz) = Joints();
            var top = new Cast.Frame(new(0, Roof, 0), Vector3.UnitX, -Vector3.UnitZ);
            float Joint(float s, float t) => MathF.Min(jx.Min(x => MathF.Abs(x - s)), jz.Min(z => MathF.Abs(-z - t)));
            // The cracks: from a bitten edge in, wandering.
            float Crack(float s, float t)
            {
                var near = 9f;
                foreach (var (from, way, length) in new[] { (new Vector2(_x, -Z), Vector2.Normalize(new(-1, 0.62f)), 2.3f), (new Vector2(-_x * 0.45f, -Z), Vector2.Normalize(new(-0.3f, 1)), 1.8f), (new Vector2(-_x, Z * 0.3f), Vector2.Normalize(new(1, 0.25f)), 1.5f) })
                {
                    var d = new Vector2(s, t) - from; var along = Vector2.Dot(d, way);
                    if (along < 0 || along > length) continue;
                    near = MathF.Min(near, MathF.Abs(d.X * way.Y - d.Y * way.X + 0.35f * (Noise(along * 3.1f, 0, 0, _seed + 31) - 0.5f)) + 0.03f * along / length);
                }
                return near;
            }
            var at = new Vector2(jx[^1] + (_x - jx[^1]) / 2, 1.05f);
            var hatch = new Cast.Rect(at.X - HatchHalf, at.X + HatchHalf, at.Y - HatchHalf, at.Y + HatchHalf, default);
            var lines = (X: new[] { -_x, -_x + Cast.Round, _x - Cast.Round, _x, hatch.U0 - Cast.Round, hatch.U0, hatch.U1, hatch.U1 + Cast.Round }.Concat(jx.SelectMany(x => new[] { x - 0.02f, x, x + 0.02f })), Z: jz.SelectMany(z => new[] { -z - 0.02f, -z, -z + 0.02f }).Concat([hatch.V0 - Cast.Round, hatch.V0, hatch.V1, hatch.V1 + Cast.Round]));
            var cell = _cell * 1.05f;
            Cast.Face(part, top, new(-_x, _x, -Z, Z, (true, true, true, true)), [hatch], cell, lines.X, lines.Z, Wear, (s, t) => 0.018f * Smooth(0.014f, 0.004f, Joint(s, t)), p => Bite(p, Vector3.UnitY), (s, t, edge) =>
            {
                var p = top.At(s, t); var bay = Noise(jx.Count(x => x < s) * 3.7f, t > -0.15f ? 5 : 1, 0, _seed + 32);
                var c = Paint(p, bay, edge, Bite(p, Vector3.UnitY), 0);
                var pool = Fbm(s * 0.8f, 0, t * 0.8f, _seed + 33);
                c = Mix(c, Rgb(0.3f, 0.28f, 0.24f), 0.55f * Smooth(0.52f, 0.68f, pool));
                c = Shade(c, 1 + 0.18f * Smooth(0.025f, 0, MathF.Abs(pool - 0.53f)));                                    // the tide mark round a dried pool
                c = Mix(c, Rgb(0.33f, 0.37f, 0.19f), 0.75f * Smooth(0.57f, 0.7f, Fbm(s * 2.6f, 3, t * 2.6f, _seed + 34)) * Smooth(1.1f, 0.2f, MathF.Min(edge, Joint(s, t) * 3)));   // moss
                c = Mix(c, Rgb(0.16f, 0.15f, 0.14f), 0.8f * Smooth(0.03f, 0.008f, Joint(s, t)));
                return Mix(c, Rgb(0.2f, 0.18f, 0.16f), 0.8f * Smooth(0.045f, 0.012f, Crack(s, t)));
            });
            // Its edge, a board deep, on the same stations.
            foreach (var (normal, half, stations) in new[] { (Vector3.UnitZ, _x, lines.X), (-Vector3.UnitZ, _x, lines.X), (Vector3.UnitX, Z, lines.Z), (-Vector3.UnitX, Z, lines.Z) })
            {
                var along = Vector3.Cross(Vector3.UnitY, normal);
                // The top's second direction is the mesh's −z: an end's stations run with it or against it, the long edges' with x.
                var with = normal.Z != 0 ? along.X : -along.Z;
                var frame = new Cast.Frame(normal * (normal.Z != 0 ? Z : _x), along, Vector3.UnitY);
                Cast.Face(part, frame, new(-half, half, Head, Roof, (true, true, false, true)), [], cell, stations.Select(s => s * with), [], Wear, (_, _) => 0, p => Bite(p, normal), (s, v, edge) =>
                {
                    var p = frame.At(s, v);
                    return Paint(p, 0.6f, edge, Bite(p, normal), 0.7f * Smooth(0.45f, 0.75f, Noise(s * 6, v * 0.8f, normal.X * 3 + normal.Z, _seed + 35)));
                });
            }
            // The soffit: the ceiling inside and the eave.
            var soffit = new Cast.Frame(new(0, Head, 0), Vector3.UnitX, Vector3.UnitZ);
            Cast.Face(part, soffit, new(-_x, _x, -Z, Z, default), [], 0.4f, [], [], _ => 0, (_, _) => 0, _ => 0, (s, t, _) => Paint(soffit.At(s, t), BoardAt(s, t, 77), 9, 0, 0.25f));
            Hatch(new(at.X, Roof, -at.Y));
        }

        const float HatchHalf = 0.42f;

        /// <summary>A steel hatch let into the roof, its plate flush and its frame's bolts countersunk.</summary>
        void Hatch(Vector3 at)
        {
            var part = Model[Door];
            const float half = HatchHalf;
            var frame = new Cast.Frame(at, Vector3.UnitX, -Vector3.UnitZ);
            var lines = Cast.Lines(0.06f, [-half, -half + 0.07f, -half + 0.085f, half - 0.085f, half - 0.07f, half]);
            Cast.Skin(part, lines.Length, lines.Length, (i, j) => frame.At(lines[j], lines[i], MathF.Abs(half - MathF.Max(MathF.Abs(lines[j]), MathF.Abs(lines[i])) - 0.0775f) < 0.012f ? 0.02f : 0), (i, j) =>
            {
                var (s, t) = (lines[j], lines[i]); var rim = half - MathF.Max(MathF.Abs(s), MathF.Abs(t));
                var steel = Steel(frame.At(s, t));
                var tread = rim > 0.09f && ((int)MathF.Floor((s + 5) / 0.12f) + (int)MathF.Floor((t + 5) / 0.12f)) % 2 == 0 ? 1.12f : 0.95f;
                return rim is > 0.06f and < 0.088f ? Rgb(0.11f, 0.1f, 0.09f) : Shade(steel, rim < 0.06f ? 1.15f : tread);
            });
        }

        Vector4 Steel(Vector3 p) => Shade(Mix(Rgb(0.27f, 0.31f, 0.27f), Mix(Rgb(0.42f, 0.23f, 0.13f), Rgb(0.26f, 0.15f, 0.1f), Noise(p.X * 9, p.Y * 9, p.Z * 9, _seed + 41)), Smooth(0.5f, 0.6f, Fbm(p * 3.1f, _seed + 40))), 0.85f + 0.3f * Fbm(p * 6, _seed + 42));

        /// <summary>The floor inside and through the doorways: worn screed, dust and grit on it.</summary>
        void Inside()
        {
            const float lift = 0.018f;
            var frame = new Cast.Frame(new(0, lift, 0), Vector3.UnitX, -Vector3.UnitZ);
            Vector4 Screed(float s, float t)
            {
                var p = frame.At(s, t);
                var c = Shade(Mix(Rgb(0.43f, 0.41f, 0.37f), Rgb(0.36f, 0.31f, 0.24f), Smooth(0.4f, 0.65f, Fbm(p * 1.3f, _seed + 50))), 0.8f + 0.35f * Fbm(p * 5, _seed + 51));
                return Mix(c, Rgb(0.2f, 0.18f, 0.16f), 0.6f * Smooth(0.02f, 0, MathF.Abs(Noise(p.X * 1.3f, 0, p.Z * 1.3f, _seed + 52) - 0.5f)));
            }
            var (x, z) = (_x - Thick, Z - Thick);
            Cast.Face(Model[Floor], frame, new(-x, x, -z, z, default), [], 0.22f, [], [], _ => 0, (_, _) => 0, _ => 0, (s, t, _) => Screed(s, t));
            foreach (var o in _plan.Walls[1].Openings)
                Cast.Face(Model[Floor], frame, new((float)o.S0, (float)o.S1, z, Z - Inset, default), [], 0.22f, [], [], _ => 0, (_, _) => 0, _ => 0, (s, t, _) => Screed(s, t));
            for (var k = 0; k < 4 * _plan.Length; k++)   // grit, most of it swept against the walls
            {
                var s = 0.015f + 0.025f * R();
                var (a, b) = (x * (2 * R() - 1), z * (R() < 0.5f ? 1 - 0.3f * R() * R() : -1 + 0.3f * R()) - 0.02f);
                Masonry.Block(Model[Broken], new(a, lift + s * 0.3f, b), new(s * 1.6f, s, s * 1.2f), Masonry.Turn(R() * 6, 0.4f * R()), s * 0.2f, Shade(Rgb(0.55f, 0.52f, 0.47f), 0.7f + 0.4f * R()), _rng, 0.2f, corners: false);
            }
        }

        /// <summary>The foot of the walls: earth heaped against them out to the footprint's edge, trodden flat at the doorways, with broken concrete and
        /// grass in it.</summary>
        void Foot()
        {
            foreach (var wall in _plan.Walls)
            {
                var out_ = wall.Outward; var u = Vector3.Cross(Vector3.UnitY, out_); var half = wall.AlongX ? _x : Z;
                var origin = wall.At(0, 0, Thick / 2);
                float Height(float s)
                {
                    var h = 0.05f + 0.24f * Smooth(0.3f, 0.75f, Fbm(s * 1.1f, wall.Name[0], 0, _seed + 60)) + 0.05f * Noise(s * 6, 0, wall.Name[0], _seed + 61);
                    foreach (var o in wall.Openings.Where(o => o.Bottom == 0))
                    {
                        var at = s * (wall.AlongX ? u.X : u.Z);
                        h = MathF.Min(h, 0.02f + 0.3f * MathF.Max(0, MathF.Max((float)o.S0 - at, at - (float)o.S1)));
                    }
                    return float.Lerp(0.09f, h, Smooth(0, 0.5f, half - MathF.Abs(s)));   // the same at a corner from both sides
                }
                float[] rows = [0, 0.03f, 0.07f, Inset, Inset + 0.03f];
                var stations = Cast.Lines(0.1f, [-half, half]);
                Vector3 At(int i, int j)
                {
                    var s = stations[j]; var back = rows[i];
                    var y = Height(s) * Smooth(0, 1, back / Inset) + (i is 1 or 2 ? 0.02f * Noise(s * 9, back * 30, 0, _seed + 62) : 0);
                    // The ends turn the corner on the diagonal.
                    return origin + u * Math.Clamp(s, -half + back, half - back) - out_ * back + Vector3.UnitY * MathF.Max(y, i == 0 ? 0 : 0.004f);
                }
                Cast.Skin(Model[Earth], rows.Length, stations.Length, At, (i, j) =>
                    Shade(Mix(Rgb(0.4f, 0.33f, 0.23f), Rgb(0.33f, 0.31f, 0.18f), Smooth(0.45f, 0.6f, Fbm(stations[j] * 1.7f, i, 0, _seed + 63))), 0.75f + 0.45f * Noise(stations[j] * 8, i * 1.7f, wall.Name[0], _seed + 64)));
                for (var k = 0; k < half * 5.5f; k++)
                {
                    var s = (half - 0.12f) * (2 * R() - 1); var h = Height(s);
                    if (h < 0.05f) continue;
                    var size = 0.045f + 0.07f * R() * R(); var back = size * 0.4f + 0.04f * R();
                    var at = origin + u * s - out_ * (back + 0.02f) + Vector3.UnitY * (h * back / Inset + size * 0.2f);
                    if (R() < 0.62f)
                    {
                        var tone = Shade(Rgb(0.56f, 0.53f, 0.48f), 0.75f + 0.35f * R());
                        Hewn.Block(Model[Broken], _rng, at, new(size * 1.5f, size, size * 1.1f), Masonry.Turn(R() * 6, 0.5f * (R() - 0.5f), 0.5f * (R() - 0.5f)), size * 0.12f, 2, size * 0.4f, _ => tone);
                    }
                    else Shapes.Tuft(Model[Grass], _rng, at - Vector3.UnitY * size * 0.3f, 6, 0.13f + 0.1f * R(), 0.022f, 0.3f, Rgb(0.24f, 0.27f, 0.11f), Rgb(0.52f, 0.54f, 0.26f));
                }
            }
        }

        /// <summary>A doorway's two steel leaves, swung back flat against the wall's outer face, on strap hinges.</summary>
        void Doors(WallPlan wall, StoreyRuin.Opening o)
        {
            var part = Model[Door];
            const float width = 0.98f, tall = 2.5f, low = 0.12f;
            foreach (var side in new[] { -1f, 1f })
            {
                var hinge = side < 0 ? (float)o.S0 : (float)o.S1;
                Vector3 At(float s, float y, float d) => wall.At(hinge + side * s, y, Thick / 2 - Inset + d);
                void Plate(float s0, float s1, float y0, float y1, float d0, float d1, float bevel, float light)
                {
                    var (a, b) = (At(s0, y0, d0), At(s1, y1, d1));
                    Masonry.Span(part, Vector3.Min(a, b), Vector3.Max(a, b), bevel, p => Shade(Steel(p), light * (0.8f + 0.25f * Smooth(0, 0.8f, p.Y))));
                }
                Plate(0.05f, 0.05f + width, low, low + tall, 0.012f, 0.05f, 0.008f, 1);
                foreach (var y in new[] { low + 0.02f, low + tall / 2 - 0.05f, low + tall - 0.12f }) Plate(0.06f, 0.04f + width, y, y + 0.1f, 0.05f, 0.072f, 0.007f, 1.12f);
                foreach (var s in new[] { 0.06f, width - 0.05f }) Plate(s, s + 0.09f, low + 0.1f, low + tall - 0.1f, 0.05f, 0.068f, 0.007f, 1.08f);
                foreach (var y in new[] { low + 0.35f, low + tall - 0.4f })
                {
                    Plate(-0.02f, 0.5f, y, y + 0.075f, 0.06f, 0.09f, 0.008f, 0.75f);
                    Shapes.Limb(part, At(0.02f, y - 0.05f, 0.05f), At(0.02f, y + 0.125f, 0.05f), 0.035f, 1, 8, p => Shade(Steel(p), 0.7f));
                    foreach (var s in new[] { 0.16f, 0.3f, 0.44f }) Timber.Nail(part, At(s, y + 0.037f, 0.09f), wall.Outward, 0.02f);
                }
                foreach (var y in new[] { 0.07f, tall / 2, tall - 0.07f })
                    foreach (var s in new[] { 0.105f, 0.35f, 0.65f, width - 0.005f }) Timber.Nail(part, At(s, low + y, 0.071f), wall.Outward, 0.018f);
            }
        }

        /// <summary>Iron rungs set in the back wall beside the doorway, the way up to the roof.</summary>
        void Rungs(WallPlan wall)
        {
            var part = Model[Door];
            var x = (float)wall.Openings[0].S1 + 1.42f;
            for (var y = 0.42f; y < Head - 0.1f; y += 0.37f)
            {
                Vector3 At(float s, float d) => wall.At(x + s, y, Thick / 2 - Inset + d);
                var bar = Timber.Rings([At(-0.2f, -0.02f), At(-0.2f, 0.065f), At(-0.17f, 0.085f), At(0.17f, 0.085f), At(0.2f, 0.065f), At(0.2f, -0.02f)], 6, (_, _) => 0.02f);
                Timber.Loft(part, bar, (i, j) => Shade(Mix(Rgb(0.43f, 0.25f, 0.15f), Rgb(0.33f, 0.31f, 0.29f), i is 2 or 3 ? 0.8f : 0.2f), 0.8f + 0.08f * j));
                foreach (var s0 in new[] { -0.2f, 0.2f })   // the rust it has run down the wall
                    Masonry.Face(Model[Concrete], [At(s0 - 0.022f, 0.004f), At(s0 + 0.022f, 0.004f), At(s0, 0.004f) - Vector3.UnitY * (0.14f + 0.1f * R())], wall.Outward, _ => Rgb(0.4f, 0.27f, 0.18f));
            }
        }
    }
}
