using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>Poured concrete's skin, authored in inches: faces over uneven grids of points fine enough to paint on, whose arrises
/// are worn round and chipped. What wears an arris is a function of where it is, so the faces either side of it meet.</summary>
public static class Cast
{
    /// <summary>A face's place: a point on it and its two directions, which turn counter-clockwise seen from its front.</summary>
    public readonly record struct Frame(Vector3 Origin, Vector3 U, Vector3 V)
    {
        public Vector3 Front => Vector3.Cross(U, V);
        public Vector3 At(float u, float v, float depth = 0) => Origin + U * u + V * v - Front * depth;
    }

    /// <summary>A rect on a face; <paramref name="Arris"/> says which of its sides (left, right, bottom, top) are worn edges.</summary>
    public readonly record struct Rect(float U0, float U1, float V0, float V1, (bool L, bool R, bool B, bool T) Arris);

    /// <summary>Stations along a line: every one of <paramref name="at"/>, and between them more, no further apart than <paramref name="cell"/>.</summary>
    public static float[] Lines(float cell, IEnumerable<float> at)
    {
        var kept = new List<float>();
        foreach (var s in at.Order()) if (kept.Count == 0 || s - kept[^1] > 0.006f) kept.Add(s);
        var lines = new List<float> { kept[0] };
        for (var i = 1; i < kept.Count; i++)
        {
            var n = Math.Max(1, (int)MathF.Ceiling((kept[i] - kept[i - 1]) / cell - 0.05f));
            for (var k = 1; k <= n; k++) lines.Add(k == n ? kept[i] : float.Lerp(kept[i - 1], kept[i], k / (float)n));
        }
        return [.. lines];
    }

    /// <summary>A smooth-shaded skin over the points, its cells those <paramref name="solid"/> takes, facing the way its rows and columns
    /// turn. The colour is asked for by row and column.</summary>
    public static void Skin(Part part, int rows, int columns, Func<int, int, Vector3> at, Func<int, int, Vector4> colour, Func<int, int, bool>? solid = null)
    {
        var p = new Vector3[rows, columns]; var n = new Vector3[rows, columns]; var index = new int[rows, columns];
        for (var i = 0; i < rows; i++) for (var j = 0; j < columns; j++) (p[i, j], index[i, j]) = (part.Clamp(at(i, j)), -1);
        var faces = new List<((int I, int J) A, (int I, int J) B, (int I, int J) C)>();
        for (var i = 0; i + 1 < rows; i++)
            for (var j = 0; j + 1 < columns; j++)
            {
                if (solid is not null && !solid(i, j)) continue;
                var (a, b, c, d) = ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j));
                foreach (var t in (i + j) % 2 == 0 ? new[] { (a, b, c), (a, c, d) } : [(a, b, d), (b, c, d)])
                {
                    Vector3 P((int I, int J) k) => p[k.I, k.J];
                    var cross = Vector3.Cross(P(t.Item2) - P(t.Item1), P(t.Item3) - P(t.Item1));
                    if (cross.LengthSquared() < 1e-15f) continue;
                    faces.Add(t);
                    foreach (var (vi, vj) in new[] { t.Item1, t.Item2, t.Item3 }) n[vi, vj] += cross;
                }
            }
        int Index((int I, int J) k)
        {
            if (index[k.I, k.J] < 0) index[k.I, k.J] = part.Vertex(p[k.I, k.J], Vector3.Normalize(n[k.I, k.J]), colour(k.I, k.J));
            return index[k.I, k.J];
        }
        // A sliver folded over by the wear faces against the skin round it, judged in the authored inches (their inverses are the clamp's scale): it is shaded flat.
        const float probe = 1e-3f;
        var scale = part.Clamp(new(probe)) / probe;
        foreach (var (a, b, c) in faces)
        {
            var (pa, pb, pc) = (p[a.I, a.J], p[b.I, b.J], p[c.I, c.J]);
            var shaded = Vector3.Normalize(n[a.I, a.J]) + Vector3.Normalize(n[b.I, b.J]) + Vector3.Normalize(n[c.I, c.J]);
            var facing = Vector3.Normalize(Vector3.Cross(pb - pa, pc - pa) * scale);
            if (Vector3.Dot(facing, Vector3.Normalize(shaded * scale)) > 0.05f) part.Indices.AddRange([Index(a), Index(b), Index(c)]);
            else part.Tri(pa / scale, pb / scale, pc / scale, colour(a.I, a.J), colour(b.I, b.J), colour(c.I, c.J));
        }
    }

    /// <summary>How an arris is worn: the depth it is rounded to at a point of it.</summary>
    public delegate float Wear(Vector3 at);

    /// <summary>How near a line of points runs along each arris: the worn edge lies between the two.</summary>
    public const float Round = 0.045f;

    /// <summary>A flat face over <paramref name="outline"/> with <paramref name="holes"/> through it: each arris cut back by <paramref name="wear"/>,
    /// the face between them sunk by <paramref name="relief"/> and lost by <paramref name="bite"/> (a depth by place, which the faces round an arris
    /// share). The colour is asked for at a point, with its distance to the nearest arris. Returns its stations, for what meets its edges.</summary>
    public static (float[] U, float[] V) Face(Part part, Frame frame, Rect outline, IReadOnlyList<Rect> holes, float cell, IEnumerable<float> us, IEnumerable<float> vs,
        Wear wear, Func<float, float, float> relief, Func<Vector3, float> bite, Func<float, float, float, Vector4> colour)
    {
        IEnumerable<float> Beside(float at, bool low, bool high) => [at, .. low ? new[] { at - Round } : [], .. high ? new[] { at + Round } : []];
        var u = Lines(cell, us.Where(s => s > outline.U0 && s < outline.U1)
            .Concat(Beside(outline.U0, false, outline.Arris.L)).Concat(Beside(outline.U1, outline.Arris.R, false))
            .Concat(holes.SelectMany(h => Beside(h.U0, true, false).Concat(Beside(h.U1, false, true)))));
        var v = Lines(cell, vs.Where(s => s > outline.V0 && s < outline.V1)
            .Concat(Beside(outline.V0, false, outline.Arris.B)).Concat(Beside(outline.V1, outline.Arris.T, false))
            .Concat(holes.SelectMany(h => Beside(h.V0, true, false).Concat(Beside(h.V1, false, true)))).Where(s => s >= outline.V0 && s <= outline.V1));

        // The way into the solid from each arris near a point, with the distance to it.
        IEnumerable<(Vector2 In, float Far)> Arrises(float s, float t)
        {
            if (outline.Arris.L) yield return (Vector2.UnitX, s - outline.U0);
            if (outline.Arris.R) yield return (-Vector2.UnitX, outline.U1 - s);
            if (outline.Arris.B) yield return (Vector2.UnitY, t - outline.V0);
            if (outline.Arris.T) yield return (-Vector2.UnitY, outline.V1 - t);
            foreach (var h in holes)
            {
                var (inU, inV) = (s >= h.U0 - 1e-5f && s <= h.U1 + 1e-5f, t >= h.V0 - 1e-5f && t <= h.V1 + 1e-5f);
                if (inV && h.Arris.L && s <= h.U0 + 1e-5f) yield return (-Vector2.UnitX, h.U0 - s);
                if (inV && h.Arris.R && s >= h.U1 - 1e-5f) yield return (Vector2.UnitX, s - h.U1);
                if (inU && h.Arris.B && t <= h.V0 + 1e-5f) yield return (-Vector2.UnitY, h.V0 - t);
                if (inU && h.Arris.T && t >= h.V1 - 1e-5f) yield return (Vector2.UnitY, t - h.V1);
            }
        }
        Vector3 At(int i, int j)
        {
            var (s, t) = (u[j], v[i]);
            var at = frame.At(s, t);
            var lost = bite(at);
            var slide = Vector2.Zero; var depth = lost; var near = float.MaxValue; var worn = 0f;
            foreach (var (into, far) in Arrises(s, t))
            {
                near = MathF.Min(near, far);
                slide += into * lost * MathF.Max(0, 1 - far / 0.3f);
                if (far > 1e-5f) continue;
                worn = 0.5f * wear(at);
                slide += into * worn;
            }
            depth += worn + relief(s, t) * Smooth(0, 0.1f, near);
            return frame.At(s + slide.X, t + slide.Y, depth);
        }
        Skin(part, v.Length, u.Length, At, (i, j) =>
        {
            var near = Arrises(u[j], v[i]).Select(a => a.Far).DefaultIfEmpty(9).Min();
            return colour(u[j], v[i], near);
        }, (i, j) =>
        {
            var (s, t) = ((u[j] + u[j + 1]) / 2, (v[i] + v[i + 1]) / 2);
            return !holes.Any(h => s > h.U0 && s < h.U1 && t > h.V0 && t < h.V1);
        });
        return (u, v);
    }

    /// <summary>The inside of an opening through a wall, from the face <paramref name="frame"/> back, round the hole <paramref name="r"/> cut in that
    /// face over the stations <paramref name="lines"/>: <paramref name="profile"/> gives the depths and how far the opening has narrowed there, in steps.
    /// Its front arris is worn as <see cref="Face"/> wears the hole's. The colour is asked for at a point, with its distance to that arris.</summary>
    public static void Reveal(Part part, Frame frame, Rect r, (float[] U, float[] V) lines, IReadOnlyList<(float Depth, float Narrower)> profile, Wear wear, Func<Vector3, float> bite, Func<Vector3, float, Vector4> colour)
    {
        static float[] Along(float[] lines, float from, float to) => [.. lines.Where(s => s >= from - 1e-5f && s <= to + 1e-5f)];
        var (us, vs) = (Along(lines.U, r.U0, r.U1), Along(lines.V, r.V0, r.V1));
        Vector2 In(float s, float t, float narrower) => new(
            float.Lerp(r.U0 + (r.Arris.L ? narrower : 0), r.U1 - (r.Arris.R ? narrower : 0), (s - r.U0) / (r.U1 - r.U0)),
            float.Lerp(r.V0 + (r.Arris.B ? narrower : 0), r.V1 - (r.Arris.T ? narrower : 0), (t - r.V0) / (r.V1 - r.V0)));
        // Its four sides in turn, counter-clockwise, each with the way into the solid.
        var sides = new List<(Vector2[] Rim, Vector2 Into)>();
        if (r.Arris.B) sides.Add(([.. us.Select(s => new Vector2(s, r.V0))], -Vector2.UnitY));
        if (r.Arris.R) sides.Add(([.. vs.Select(t => new Vector2(r.U1, t))], Vector2.UnitX));
        if (r.Arris.T) sides.Add(([.. us.Reverse().Select(s => new Vector2(s, r.V1))], Vector2.UnitY));
        if (r.Arris.L) sides.Add(([.. vs.Reverse().Select(t => new Vector2(r.U0, t))], -Vector2.UnitX));
        foreach (var (rim, into) in sides)
            for (var k = 0; k + 1 < profile.Count; k++)
            {
                var (a, b) = (profile[k], profile[k + 1]);
                var span = MathF.Max(b.Depth - a.Depth, MathF.Abs(b.Narrower - a.Narrower));
                var rows = Lines(0.12f / span, k == 0 ? [0, Round / span, 1] : [0, 1]);
                (Vector2 Q, float Depth) On(int i, int j) => (In(rim[j].X, rim[j].Y, float.Lerp(a.Narrower, b.Narrower, rows[i])), float.Lerp(a.Depth, b.Depth, rows[i]));
                Skin(part, rows.Length, rim.Length, (i, j) =>
                {
                    var (q, depth) = On(i, j);
                    var at = frame.At(rim[j].X, rim[j].Y);
                    var lost = k > 0 ? 0 : (1 - rows[i]) * bite(at) + (i == 0 ? 0.5f * wear(at) : 0);
                    q += into * lost;
                    return frame.At(q.X, q.Y, depth + lost);
                }, (i, j) => { var (q, depth) = On(i, j); return colour(frame.At(q.X, q.Y, depth), depth); });
            }
    }
}
