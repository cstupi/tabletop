using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>Broken paving, authored in inches: convex panels split along cracks (<see cref="Split"/>) and laid as bevelled plates (<see cref="Plate"/>).
/// <see cref="Blown"/> is the crater blown through a concrete street.</summary>
public static class Paving
{
    public static readonly Material Concrete = new("concrete-paving", 0.9f), Iron = new("rebar", 0.6f, Metallic: 0.5f), Line = new("road-marking", 0.85f);

    /// <summary>A convex panel cut by the line through <paramref name="at"/> across <paramref name="normal"/>: what lies behind it and in front; either may be empty.</summary>
    public static (List<Vector2> Behind, List<Vector2> Front) Split(IReadOnlyList<Vector2> panel, Vector2 at, Vector2 normal)
    {
        var (behind, front) = (new List<Vector2>(), new List<Vector2>());
        for (var i = 0; i < panel.Count; i++)
        {
            var (a, b) = (panel[i], panel[(i + 1) % panel.Count]);
            var (da, db) = (Vector2.Dot(a - at, normal), Vector2.Dot(b - at, normal));
            if (da <= 0) behind.Add(a);
            if (da >= 0) front.Add(a);
            if (da * db < 0) { var c = Vector2.Lerp(a, b, da / (da - db)); behind.Add(c); front.Add(c); }
        }
        return (behind.Count > 2 ? behind : [], front.Count > 2 ? front : []);
    }

    public static Vector2 Middle(IReadOnlyList<Vector2> panel) => panel.Aggregate(Vector2.Zero, (s, p) => s + p) / panel.Count;

    static float Area(IReadOnlyList<Vector2> p) => MathF.Abs(Enumerable.Range(0, p.Count).Sum(i => p[i].X * p[(i + 1) % p.Count].Y - p[i].Y * p[(i + 1) % p.Count].X)) / 2;

    /// <summary>A plate over a convex <paramref name="outline"/> (x, z about its own middle), its top at y = 0 and <paramref name="thick"/> deep, every upper
    /// arris bevelled, moved by <paramref name="pose"/>; <paramref name="colour"/> is asked with the point as laid and whether it is on the top.</summary>
    public static void Plate(Part part, IReadOnlyList<Vector2> outline, float thick, float bevel, Matrix4x4 pose, Func<Vector3, bool, Vector4> colour)
    {
        var shrink = outline.Select(p => p * (1 - bevel / MathF.Max(p.Length(), bevel * 2))).ToArray();
        Vector3 P(Vector2 p, float y) => Vector3.Transform(new Vector3(p.X, y, p.Y), pose);
        var middle = P(Vector2.Zero, -thick / 2); var up = Vector3.TransformNormal(Vector3.UnitY, pose);
        for (var i = 0; i < outline.Count; i++)
        {
            var k = (i + 1) % outline.Count;
            Vector3[] top = [P(Vector2.Zero, 0), P(shrink[i], 0), P(shrink[k], 0)], arris = [P(shrink[i], 0), P(shrink[k], 0), P(outline[k], -bevel), P(outline[i], -bevel)],
                side = [P(outline[i], -bevel), P(outline[k], -bevel), P(outline[k] * 0.97f, -thick), P(outline[i] * 0.97f, -thick)], under = [P(Vector2.Zero, -thick), P(outline[i] * 0.97f, -thick), P(outline[k] * 0.97f, -thick)];
            Masonry.Face(part, top, up, p => colour(p, true));
            Masonry.Face(part, arris, (arris[0] + arris[2]) / 2 - middle, p => colour(p, true));
            Masonry.Face(part, side, (side[0] + side[2]) / 2 - middle, p => colour(p, false));
            if (up.Y < 0.97f) Masonry.Face(part, under, -up, p => colour(p, false));
        }
    }

    /// <summary>A crater blown through a street (6" across, 1" high): slabs heaved up round the hole with their broken edges in the air and bent rebar out of
    /// them, cracked and settling flat toward the outside, a painted line across them, a severed pipe in the bowl's side, and rubble in the bottom.</summary>
    public static Model Blown()
    {
        const int seed = 151; const float R = 3, thick = 0.13f;
        var model = new Model("crater-paved", round: true, new Vector3(2 * R, 1, 2 * R));
        var rng = new Random(seed);
        float U() => (float)rng.NextDouble();
        float Hole(float t) => 1.42f + 0.4f * (Noise(MathF.Cos(t) * 1.6f + 4, MathF.Sin(t) * 1.6f, 0, seed) - 0.5f);
        float Heave(float x, float z) { var r = MathF.Sqrt(x * x + z * z); var t = MathF.Atan2(z, x); return (0.27f + 0.2f * Noise(MathF.Cos(t) * 2 + 9, MathF.Sin(t) * 2, 0, seed + 1)) * Smooth(2.75f, Hole(t), r); }
        float Ground(float x, float z)
        {
            var r = MathF.Sqrt(x * x + z * z); var t = MathF.Atan2(z, x); var hole = Hole(t);
            var y = r > hole ? 0.05f * Smooth(R, 2.7f, r) + Heave(x, z) : 0.03f + (0.02f + Heave(x, z)) * MathF.Pow(Smooth(0.35f, hole, r), 1.8f);
            return MathF.Max(0.015f, y + 0.07f * (Fbm(x * 4, z * 4, 0, seed + 2) - 0.5f) * Smooth(R, 2.6f, r));
        }
        Shapes.Disc(model, Crater.Earth, 36, 110, Ground, (p, _) =>
        {
            var r = MathF.Sqrt(p.X * p.X + p.Z * p.Z);
            var c = Mix(Crater.Ash, Crater.Scorched, Smooth(0.2f, 0.8f, r));
            c = Mix(c, Rgb(0.4f, 0.35f, 0.29f), Smooth(0.7f, 1.5f, r));
            c = Mix(c, Rgb(0.54f, 0.5f, 0.43f), Smooth(1.9f, 2.7f, r));   // grit and dust
            return Shade(c, 0.82f + 0.32f * Fbm(p.X * 6, p.Z * 6, 0, seed + 3));
        });

        // The street's panels, laid on a grid turned a little, each cracked: more often near the blast.
        var turn = Matrix3x2.CreateRotation(0.24f);
        var pieces = new Queue<List<Vector2>>(); var cells = new List<List<Vector2>>();
        const float pitch = 1.42f;
        for (var i = -3; i < 3; i++)
            for (var j = -3; j < 3; j++)
                pieces.Enqueue(new[] { (0, 0), (1, 0), (1, 1), (0, 1) }.Select(c => Vector2.Transform(new Vector2((i + c.Item1 + 0.42f) * pitch, (j + c.Item2 + 0.3f) * pitch), turn)).ToList());
        while (pieces.TryDequeue(out var panel))
        {
            var mid = Middle(panel); var r = mid.Length();
            if (Area(panel) > (r < 2 ? 0.2f : 0.42f) * (0.8f + 0.9f * U()))
            {
                // A crack across its longer way, so no piece is a sliver.
                var longest = panel.SelectMany(p => panel.Select(q => q - p)).MaxBy(d => d.Length());
                var (a, b) = Split(panel, mid + new Vector2(U() - 0.5f, U() - 0.5f) * 0.16f, Vector2.Transform(Vector2.Normalize(longest), Matrix3x2.CreateRotation(1.1f * (U() - 0.5f))));
                if (a.Count > 0 && b.Count > 0) { pieces.Enqueue(a); pieces.Enqueue(b); continue; }
            }
            cells.Add(panel);
        }
        // The slab breaks off along a ragged many-sided line just inside the footprint.
        for (var k = 0; k < 17; k++)
        {
            var away = new Vector2(MathF.Cos(MathF.Tau * k / 17), MathF.Sin(MathF.Tau * k / 17)); var at = away * (2.68f + 0.24f * U());
            cells = cells.Select(p => Split(p, at, away).Behind).Where(p => p.Count > 2 && Area(p) > 0.03f).ToList();
        }
        var road = Vector2.Transform(Vector2.UnitY, turn); var centreLine = Vector2.Transform(new Vector2(0.42f * pitch, 0), turn);   // the painted line, on a joint between panels
        var iron = model[Iron];
        foreach (var cell in cells)
        {
            var mid = Middle(cell); var r = mid.Length(); var t = MathF.Atan2(mid.Y, mid.X); var hole = Hole(t);
            if (r < hole * 1.02f) continue;
            var near = Smooth(2.35f, hole, r);                           // 1 at the hole's edge
            var outward = new Vector3(MathF.Cos(t), 0, MathF.Sin(t)); var axis = Vector3.Cross(outward, Vector3.UnitY);
            var tilt = near * (0.22f + 0.36f * U()) + 0.03f * (U() - 0.5f);         // its inner edge thrown up
            var reach = cell.Max(p => (p - mid).Length());
            var at = new Vector3(mid.X, 0, mid.Y) + outward * 0.1f * near;
            at.Y = Ground(at.X, at.Z) + 0.075f + MathF.Sin(tilt) * reach * 0.5f + 0.012f * U();
            var pose = Matrix4x4.CreateFromAxisAngle(-axis, -tilt) * Matrix4x4.CreateRotationY(0.08f * (U() - 0.5f) * (1 + 2 * near)) * Matrix4x4.CreateTranslation(at);
            var tone = 0.82f + 0.26f * U();
            Vector4 Skin(Vector3 p, bool top) => Mix(Shade(top ? Rgb(0.6f, 0.58f, 0.54f) : Rgb(0.48f, 0.44f, 0.39f), tone * (0.86f + 0.26f * Fbm(p * 3.1f, seed + 4))),
                Crater.Scorched, 0.65f * Smooth(2.1f, 1.2f, new Vector2(p.X, p.Z).Length() + 0.5f * (Fbm(p * 2, seed + 5) - 0.5f)));
            var local = cell.Select(p => (p - mid) * (1 - 0.018f / MathF.Max((p - mid).Length(), 0.05f))).ToList();
            Plate(model[Concrete], local, thick, 0.022f, pose, Skin);
            // The line's share of this piece, worn thin.
            foreach (var (lo, hi) in new[] { (0.07f, 0.17f), (-0.17f, -0.07f) })
            {
                var normal = new Vector2(road.Y, -road.X);
                var strip = Split(Split(local.Select(p => p * 0.93f).ToList(), centreLine - mid + normal * lo, normal).Front is { Count: > 0 } f ? f : [], centreLine - mid + normal * hi, normal).Behind;
                if (strip.Count < 3 || Area(strip) < 0.006f) continue;
                var c = Middle(strip); var flake = 0.6f * U();
                Plate(model[Line], strip.Select(p => p - c).ToList(), 0.02f, 0.004f, Matrix4x4.CreateTranslation(c.X, 0.005f, c.Y) * pose, (p, _) => Mix(Rgb(0.82f, 0.68f, 0.3f), Skin(p, true), 0.25f + 0.5f * flake * Fbm(p * 9, seed + 6)));
            }
            if (near < 0.35f) continue;
            for (var k = 0; k < 2 + (int)(2 * U()); k++)
            {
                // Out of the raised edge, bent back over it.
                var edge = local.OrderBy(p => (p + mid).Length()).Take(2).ToArray(); var root = Vector2.Lerp(edge[0], edge[1], U()) * 0.95f;
                Masonry.Rebar(iron, rng, Vector3.Transform(new Vector3(root.X, -thick / 2, root.Y), pose), -outward + Vector3.UnitY * (0.25f + 0.7f * U()) + axis * 0.5f * (U() - 0.5f), 0.28f + 0.3f * U(), 0.017f);
            }
        }
        // Pieces thrown clear: on the slabs, and down in the bowl.
        foreach (var (x, z, size, lift) in new[] { (2.2f, -0.6f, 0.34f, 0.2f), (-1.9f, 1.35f, 0.38f, 0.22f), (-0.55f, 0.35f, 0.46f, 0.1f), (0.45f, -0.5f, 0.4f, 0.1f), (0.35f, 0.7f, 0.3f, 0.08f), (-1.2f, -2.1f, 0.3f, 0.2f) })
        {
            var n = 5 + rng.Next(2);
            var outline = Enumerable.Range(0, n).Select(i => { var a = MathF.Tau * (i + 0.5f * U()) / n; return new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.75f) * size * (0.75f + 0.4f * U()); }).ToList();
            var pose = Masonry.Turn(U() * 6, 0.5f * (U() - 0.5f), 0.35f + 0.3f * U()) * Matrix4x4.CreateTranslation(x, Ground(x, z) + lift, z);
            Plate(model[Concrete], outline, thick, 0.022f, pose, (p, top) => Shade(top ? Rgb(0.56f, 0.54f, 0.5f) : Rgb(0.45f, 0.41f, 0.36f), 0.8f + 0.3f * Fbm(p * 4, seed + 7)));
            Masonry.Rebar(iron, rng, Vector3.Transform(new Vector3(outline[0].X * 0.9f, -thick / 2, outline[0].Y * 0.9f), pose), new(outline[0].X, 0.12f, outline[0].Y), 0.3f, 0.017f);
        }
        // A main cut through by the blast: its two ends out of the bowl's side.
        foreach (var (a, b) in new[] { (new Vector3(-1.75f, 0.24f, -0.75f), new Vector3(-0.85f, 0.2f, -0.42f)), (new Vector3(1.7f, 0.24f, 0.62f), new Vector3(1.12f, 0.2f, 0.4f)) })
            Salvage.Lathe(iron, a, b - a, [new(0.13f, 0), new(0.13f, 0.8f), new(0.155f, 0.8f), new(0.155f, 0.97f), new(0.1f, 1), new(0.1f, 0.5f), new(0, 0.5f)], 14,
                (p, k, _) => k > 3 ? Rgb(0.09f, 0.08f, 0.07f) : Shade(Mix(Rgb(0.34f, 0.33f, 0.32f), OrkTimber.Rust, Smooth(0.42f, 0.6f, Fbm(p * 6, seed + 8))), 0.9f), Vector3.Distance(a, b));
        var stone = new Pen(model[Crater.Stone]);
        Vector4 Rubble(Vector3 p, Vector3 _) => Crater.Stones(p, Smooth(1.1f, 0.3f, new Vector2(p.X, p.Z).Length()));
        Crag.Scree(stone, rng, 120, r => { var t = (float)r.NextDouble() * MathF.Tau; var d = Hole(t) * MathF.Sqrt((float)r.NextDouble()); var (x, z) = (d * MathF.Cos(t), d * MathF.Sin(t)); return (new(x, Ground(x, z), z), 0.05f + 0.2f * MathF.Pow((float)r.NextDouble(), 2)); }, Rubble);
        Crag.Scree(stone, rng, 110, r => { var t = (float)r.NextDouble() * MathF.Tau; var d = 1.7f + 1.2f * (float)r.NextDouble(); var (x, z) = (d * MathF.Cos(t), d * MathF.Sin(t)); return (new(x, Ground(x, z) + (d < 2.6f ? 0.1f : 0.02f), z), 0.04f + 0.1f * MathF.Pow((float)r.NextDouble(), 2)); }, Rubble);
        return model;
    }
}
