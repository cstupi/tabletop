using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>Stone dressed by hand, authored in inches: a convex block cut by planes, so its faces lie a little out of true, every
/// arris is worn to its own width, and corners are knocked off in flat chips; and the scar a shot leaves on a face.</summary>
public static class Hewn
{
    /// <summary>A block of <paramref name="size"/> about <paramref name="centre"/>, turned by <paramref name="rotation"/>. Every arris is cut
    /// about <paramref name="bevel"/> deep, <paramref name="chips"/> corners are knocked off up to <paramref name="chip"/> deep, and nothing
    /// reaches past the size. A face on the ground is left out.</summary>
    public static void Block(Part part, Random rng, Vector3 centre, Vector3 size, Matrix4x4 rotation, float bevel, int chips, float chip, Func<Vector3, Vector4> colour)
    {
        float R() => (float)rng.NextDouble();
        var h = size / 2;
        var faces = new List<List<Vector3>>();
        for (var a = 0; a < 3; a++)
            foreach (var s in new[] { -1f, 1f })
                faces.Add(new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) }.Select(r => Axes(a, s, s * r.Item1, r.Item2) * h).ToList());
        // The faces, each a little out of true.
        for (var a = 0; a < 3; a++)
            foreach (var s in new[] { -1f, 1f })
            {
                var n = Vector3.Normalize(Axes(a, s, 0.05f * (R() - 0.5f), 0.05f * (R() - 0.5f)));
                Cut(faces, n, Support(h, n) - bevel * 0.3f * R());
            }
        // The arrises.
        for (var a = 0; a < 3; a++)
            foreach (var s in new[] { -1f, 1f })
                foreach (var t in new[] { -1f, 1f })
                {
                    var n = Vector3.Normalize(Axes(a, 0.16f * (R() - 0.5f), s * (0.75f + 0.5f * R()), t * (0.75f + 0.5f * R())));
                    Cut(faces, n, Support(h, n) - bevel * (0.55f + 0.9f * R()));
                }
        for (var k = 0; k < chips; k++)
        {
            var n = Vector3.Normalize(new Vector3(R() < 0.5f ? -1 : 1, R() < 0.5f ? -1 : 1, R() < 0.5f ? -1 : 1) * new Vector3(0.35f + R(), 0.35f + R(), 0.35f + R()));
            Cut(faces, n, Support(h, n) - bevel - chip * (0.35f + 0.65f * R()));
        }
        foreach (var f in faces.Where(f => f.Count > 2))
        {
            var q = f.Select(p => centre + Vector3.TransformNormal(p, rotation)).ToArray();
            if (q.All(p => p.Y < 1e-3f)) continue;
            Polygon(part, q, colour);
        }
    }

    /// <summary>A shot's scar on a face: a shallow star of broken stone about <paramref name="at"/>, dark in the middle and pale at its rim.</summary>
    public static void Scar(Part part, Random rng, Vector3 at, Vector3 normal, float radius, Vector4 stone)
    {
        var side = Vector3.Normalize(Vector3.Cross(MathF.Abs(normal.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, normal)); var up = Vector3.Cross(normal, side);
        const int points = 9;
        var rim = Enumerable.Range(0, points).Select(k =>
        {
            var a = k * MathF.Tau / points + 0.3f * (float)rng.NextDouble(); var r = radius * (0.6f + 0.5f * (float)rng.NextDouble());
            return at + (side * MathF.Cos(a) + up * MathF.Sin(a)) * r + normal * 0.002f;
        }).ToArray();
        var pit = at + normal * 0.006f; var (dark, pale) = (Shade(stone, 0.3f), Shade(stone, 1.25f));
        for (var k = 0; k < points; k++) part.Tri(pit, rim[k], rim[(k + 1) % points], dark, pale, pale);
    }

    /// <summary>A flat convex polygon, wound as given, its vertices shared, fanned from its middle when it is large, so the
    /// paint of its rim stays at the rim.</summary>
    static void Polygon(Part part, Vector3[] q, Func<Vector3, Vector4> colour)
    {
        var c = q.Select(part.Clamp).ToArray();
        var n = Vector3.Zero;
        for (var i = 0; i < c.Length; i++) n += Vector3.Cross(c[i] - c[0], c[(i + 1) % c.Length] - c[0]);
        if (n.LengthSquared() < 1e-14f) return;
        n = Vector3.Normalize(n);
        var area = 0f;
        for (var i = 1; i + 1 < q.Length; i++) area += Vector3.Cross(q[i] - q[0], q[i + 1] - q[0]).Length() / 2;
        var hub = q.Length > 4 && area > 0.05f;
        var first = part.Positions.Count;
        for (var i = 0; i < c.Length; i++) part.Vertex(c[i], n, colour(q[i]));
        if (hub) { var m = q.Aggregate(Vector3.Zero, (s, p) => s + p) / q.Length; part.Vertex(part.Clamp(m), n, colour(m)); }
        for (var i = hub ? 0 : 1; i < (hub ? c.Length : c.Length - 1); i++)
        {
            var (x, y, z) = (hub ? c.Length : 0, i, (i + 1) % c.Length);
            var (px, py, pz) = (part.Positions[first + x], part.Positions[first + y], part.Positions[first + z]);
            if (Vector3.Dot(Vector3.Cross(py - px, pz - px), n) > 1e-9f) part.Indices.AddRange([first + x, first + y, first + z]);
        }
    }

    /// <summary>A vector with its component along axis <paramref name="a"/>, then along the next two axes in turn.</summary>
    static Vector3 Axes(int a, float along, float next, float last) => a switch { 0 => new(along, next, last), 1 => new(last, along, next), _ => new(next, last, along) };

    static float Support(Vector3 h, Vector3 n) => Vector3.Dot(h, Vector3.Abs(n));

    /// <summary>Cuts a convex solid (its faces wound outward) by the plane n·p = d, keeping the inside, and closes it with the cut face.</summary>
    static void Cut(List<List<Vector3>> faces, Vector3 n, float d)
    {
        var rim = new List<Vector3>();
        for (var f = faces.Count - 1; f >= 0; f--)
        {
            var (from, kept) = (faces[f], new List<Vector3>());
            for (var i = 0; i < from.Count; i++)
            {
                var (p, q) = (from[i], from[(i + 1) % from.Count]);
                float dp = Vector3.Dot(n, p) - d, dq = Vector3.Dot(n, q) - d;
                if (dp <= 0) kept.Add(p);
                if (dp <= 0 != dq <= 0) { var x = Vector3.Lerp(p, q, dp / (dp - dq)); kept.Add(x); rim.Add(x); }
            }
            faces[f] = Distinct(kept);
            if (faces[f].Count < 3) faces.RemoveAt(f);
        }
        if (rim.Count < 3) return;
        var mid = rim.Aggregate(Vector3.Zero, (s, p) => s + p) / rim.Count;
        var u = Vector3.Normalize(Vector3.Cross(MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, n)); var v = Vector3.Cross(n, u);
        var cap = Distinct(rim.OrderBy(p => MathF.Atan2(Vector3.Dot(p - mid, v), Vector3.Dot(p - mid, u))).ToList());
        if (cap.Count >= 3) faces.Add(cap);
    }

    static List<Vector3> Distinct(List<Vector3> ring)
    {
        var kept = new List<Vector3>();
        foreach (var p in ring) if (kept.Count == 0 || Vector3.DistanceSquared(kept[^1], p) > 1e-7f) kept.Add(p);
        while (kept.Count > 1 && Vector3.DistanceSquared(kept[0], kept[^1]) <= 1e-7f) kept.RemoveAt(kept.Count - 1);
        return kept;
    }
}
