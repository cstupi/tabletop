using System.Numerics;
using static Tabletop.TerrainMeshes.Paint;

namespace Tabletop.TerrainMeshes;

/// <summary>The two-storey ruin (8.5" × 6.5", 7" high): a long wall with three windows a storey, a side wall with a doorway and a
/// window under another window, and a stump of a third wall, their courses of hewn stone broken off in steps; a planked upper
/// floor on joists along the long wall, and a ladder at its open edge. The masonry is laid inside <see cref="Volumes"/>, the prisms the
/// piece collides as, so a stone is drawn where a wall blocks and a window is open where sight passes.</summary>
public static partial class StoreyRuin
{
    /// <summary>One volume of the piece as the catalog states it: a rect <paramref name="A"/> across x and <paramref name="B"/> along y about
    /// the offset (<paramref name="X"/>, <paramref name="Y"/>) in the table's frame (y runs to the back: the mesh's −z), between two heights.</summary>
    public sealed record Prism(string Kind, double A, double B, double X, double Y, double Bottom, double Top, IReadOnlyList<string> Declarations);

    public static readonly Vector3 Size = new(8.5f, 7, 6.5f);
    public const float Thick = 0.4f, Storey = 3, FloorThick = 0.25f;

    /// <summary>A stretch of a wall between two heights, <paramref name="S0"/> to <paramref name="S1"/> along it.</summary>
    internal readonly record struct Span(double S0, double S1, double Bottom, double Top);

    /// <summary>A window or doorway in a wall.</summary>
    public readonly record struct Opening(double S0, double S1, double Bottom, double Top);

    /// <summary>A wall <see cref="Thick"/> thick whose outer face lies on the building's outline. <paramref name="AlongX"/>: s is x and the
    /// wall's middle is at z = <paramref name="Middle"/>; otherwise s is z and its middle is at x.</summary>
    public sealed record WallPlan(string Name, bool AlongX, double Middle, double Start, double End, IReadOnlyList<Opening> Openings)
    {
        internal IReadOnlyList<Span> Spans { get; init; } = [];
        /// <summary>The point s along the wall, y up, d out of its middle toward the outside.</summary>
        public Vector3 At(float s, float y, float d) => AlongX ? new(s, y, (float)Middle - d) : new((float)Middle + MathF.Sign((float)Middle) * d, y, s);
        public Vector3 Outward => AlongX ? -Vector3.UnitZ : Vector3.UnitX * MathF.Sign((float)Middle);
    }

    /// <summary>The long wall at the back, the side wall on the left with the doorway, and the broken third wall on the right.</summary>
    public static readonly IReadOnlyList<WallPlan> Walls =
    [
        new("long", true, -2.8, -4, 4, [new(-3, -1.8, 0.4, 2.5), new(-0.6, 0.6, 0.4, 2.5), new(1.8, 3, 0.4, 2.5), new(-3, -1.8, 3.1, 5.5), new(-0.6, 0.6, 3.1, 5.5), new(1.8, 3, 3.1, 5.5)])
        {
            Spans =
            [
                new(-4, -3, 0, 7), new(-3, -1.8, 0, 0.4), new(-3, -1.8, 2.5, 3.1), new(-3, -1.8, 5.5, 7), new(-1.8, -0.6, 0, 7),
                new(-0.6, 0.6, 0, 0.4), new(-0.6, 0.6, 2.5, 3.1), new(-0.6, 0.6, 5.5, 7), new(0.6, 1.8, 0, 5.8), new(0.6, 1.4, 5.8, 6.6),
                new(1.8, 3, 0, 0.4), new(1.8, 3, 2.5, 3.1), new(3, 4, 0, 4.3), new(3.4, 4, 4.3, 4.7),
            ],
        },
        new("side", false, -3.8, -2.6, 3, [new(-1.8, -0.6, 0.4, 2.5), new(-1.8, -0.6, 3.1, 5.5), new(0.2, 2.2, 0, 2.5)])
        {
            Spans =
            [
                new(-2.6, -1.8, 0, 7), new(-1.8, -0.6, 0, 0.4), new(-1.8, -0.6, 2.5, 3.1), new(-1.8, -0.6, 5.5, 6.6), new(-0.6, 0.2, 0, 5.8),
                new(0.2, 1.1, 2.5, 5.1), new(1.1, 2.2, 2.5, 4.3), new(2.2, 3, 0, 3.5),
            ],
        },
        new("stump", false, 3.8, -2.6, 1, []) { Spans = [new(-2.6, -1.5, 0, 3.9), new(-1.5, -0.6, 0, 2.8), new(-0.6, 0.3, 0, 1.8), new(0.3, 1, 0, 0.75)] },
    ];

    static readonly string[] WallRules = ["impassable", "blocks_line_of_sight"], FloorRules = ["blocks_line_of_sight"], GroundRules = ["cover", "dangerous_on_rush_charge"];

    /// <summary>The upper floor's rect: x from and to, z from and to.</summary>
    public static readonly (double X0, double X1, double Z0, double Z1) Floor = (-3.6, 3.4, -2.6, 0.4);

    /// <summary>The volumes the catalog's `two-storey-ruin` entry declares: the walls, the upper floor, and the ground area over the footprint.</summary>
    public static readonly IReadOnlyList<Prism> Volumes =
    [
        .. Walls.SelectMany(w => w.Spans.Select(s =>
        {
            var (length, middle) = (R(s.S1 - s.S0), R((s.S0 + s.S1) / 2));
            return w.AlongX ? new Prism("solid", length, 0.4, middle, -w.Middle, s.Bottom, s.Top, WallRules) : new Prism("solid", 0.4, length, w.Middle, -middle, s.Bottom, s.Top, WallRules);
        })),
        new("solid", R(Floor.X1 - Floor.X0), R(Floor.Z1 - Floor.Z0), R((Floor.X0 + Floor.X1) / 2), R(-(Floor.Z0 + Floor.Z1) / 2), 2.75, 3, FloorRules),
        new("area", 8.5, 6.5, 0, 0, 0, 7, GroundRules),
    ];

    static double R(double v) => Math.Round(v, 4) + 0.0;
}
