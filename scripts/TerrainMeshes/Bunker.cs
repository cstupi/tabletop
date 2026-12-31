using System.Numerics;
using static Tabletop.TerrainMeshes.StoreyRuin;

namespace Tabletop.TerrainMeshes;

/// <summary>The concrete bunkers (4.5" deep, 3" high; 7" and 12" long): walls with firing slits at the front and both ends and
/// doorways at the back, under a flat roof models stand on. <see cref="Plan"/> holds the walls and their openings once: its
/// <see cref="Plan.Volumes"/> are the prisms the piece collides as, and the concrete is cast inside the same ones. The front is the
/// mesh's +z (the table frame's −y).</summary>
public static partial class Bunker
{
    /// <summary>The walls' and the roof's thickness, and the heights of the roof and the walls under it.</summary>
    public const float Thick = 0.5f, Roof = 3, Head = 2.75f, Deep = 4.5f;
    /// <summary>A slit's sill and head: a 25 mm or 32 mm base's model fires out of it from the floor.</summary>
    public const double SlitBottom = 0.6, SlitTop = 1.4;

    /// <summary>A wall between <paramref name="Start"/> and <paramref name="End"/> whose middle lies at <paramref name="Middle"/>.
    /// <paramref name="AlongX"/>: s is x and the middle is at z; otherwise s is z and the middle is at x.</summary>
    public sealed record WallPlan(string Name, bool AlongX, double Middle, double Start, double End, IReadOnlyList<Opening> Openings)
    {
        /// <summary>The point s along the wall, y up, d out of its middle toward the outside.</summary>
        public Vector3 At(float s, float y, float d) => AlongX ? new(s, y, (float)Middle + MathF.Sign((float)Middle) * d) : new((float)Middle + MathF.Sign((float)Middle) * d, y, s);
        public Vector3 Outward => (AlongX ? Vector3.UnitZ : Vector3.UnitX) * MathF.Sign((float)Middle);

        /// <summary>The solid stretches: whole courses under the sills and over the heads, and the piers between the openings, all of one height.</summary>
        internal IEnumerable<(double S0, double S1, double Bottom, double Top)> Spans()
        {
            var (bottom, top) = (Openings[0].Bottom, Openings[0].Top);
            if (bottom > 0) yield return (Start, End, 0, bottom);
            if (top < Head) yield return (Start, End, top, Head);
            var from = Start;
            foreach (var o in Openings) { yield return (from, o.S0, bottom, top); from = o.S1; }
            yield return (from, End, bottom, top);
        }
    }

    /// <summary>One bunker: its mesh's name, its length and its walls.</summary>
    public sealed record Plan(string Name, float Length, IReadOnlyList<WallPlan> Walls)
    {
        public Vector3 Size => new(Length, Roof, Deep);

        /// <summary>The volumes the catalog's entry declares: the walls, the roof, and the ground area over the footprint.</summary>
        public IReadOnlyList<Prism> Volumes =>
        [
            .. Walls.SelectMany(w => w.Spans().Select(s =>
            {
                var (length, middle) = (R(s.S1 - s.S0), R((s.S0 + s.S1) / 2));
                return w.AlongX ? new Prism("solid", length, Thick, middle, -w.Middle, s.Bottom, s.Top, WallRules) : new Prism("solid", Thick, length, w.Middle, R(-middle), s.Bottom, s.Top, WallRules);
            })),
            new("solid", Length, Deep, 0, 0, Head, Roof, ["blocks_line_of_sight"]),
            new("area", Length, Deep, 0, 0, 0, Head, ["cover"]),
        ];
    }

    static readonly string[] WallRules = ["impassable", "blocks_line_of_sight"];

    static double R(double v) => Math.Round(v, 4) + 0.0;

    static Plan Of(string name, float length, (double S0, double S1)[] slits, (double S0, double S1)[] doors)
    {
        const double z = Deep / 2 - Thick / 2, inside = Deep / 2 - Thick;
        var x = length / 2 - Thick / 2;
        Opening[] end = [new(-1.15, 1.15, SlitBottom, SlitTop)];
        return new(name, length,
        [
            new("front", true, z, -length / 2, length / 2, [.. slits.Select(s => new Opening(s.S0, s.S1, SlitBottom, SlitTop))]),
            new("back", true, -z, -length / 2, length / 2, [.. doors.Select(d => new Opening(d.S0, d.S1, 0, Head))]),
            new("left", false, -x, -inside, inside, end),
            new("right", false, x, -inside, inside, end),
        ]);
    }

    /// <summary>The bunker and the long bunker. The doorways run up to the roof, so a model beside one may climb onto it.</summary>
    public static readonly Plan Short = Of("bunker", 7, [(-2.7, -0.35), (0.35, 2.7)], [(-2.2, 0)]),
        Long = Of("bunker-long", 12, [(-5.2, -3.2), (-2.35, -0.35), (0.35, 2.35), (3.2, 5.2)], [(-4.2, -2), (2, 4.2)]);
}
