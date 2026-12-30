namespace Tabletop.Geometry;

/// <summary>
/// A reach over terrain with levels (Climb): the same questions answered by LevelReach. `level`, on Route, Clamp, Reaches and BandAt, is the height asked for where the move ends:
/// the level nearest it there; null takes any. On any other table it changes nothing.
/// </summary>
public sealed partial class MoveReach
{
    readonly LevelReach? _up;
    /// <summary>The one level this reach's area is of (OnFloor); null for all of them.</summary>
    readonly int? _floor;
    readonly PlacedModel _start;
    readonly IReadOnlyList<WorldVolume> _surfaces;

    MoveReach(LevelReach up, PlacedModel start, IReadOnlyList<WorldVolume> surfaces, int? floor = null)
    {
        (_up, _start, _surfaces, _floor) = (up, start, surfaces, floor);
        (Origin, Allowance, _capLimit, _held) = (up.Origin, up.Allowance, up.Allowance, up.Allowance);
        (_space, _any, _levels) = (null!, null!, null!);
    }

    /// <summary>The move goes over terrain with levels.</summary>
    public bool Climbs => _up is not null;

    /// <summary>The heights the levels in reach stand at, the table's (0) first; the table's alone where none is raised.</summary>
    public IReadOnlyList<double> Floors => _up?.Space.Heights ?? [0];

    /// <summary>This reach with its area (Triangles, Bands, Union, JumpUnion) that of one of Floors alone; null when that floor is not in its reach. A reach with no levels
    /// is its own table's.</summary>
    public MoveReach? OnFloor(double height)
    {
        if (_up is null) return height <= Tolerance.Distance ? this : null;
        for (var l = 0; l < Floors.Count; l++) if (Math.Abs(Floors[l] - height) <= Tolerance.Distance) return new MoveReach(_up, _start, _surfaces, l);
        return null;
    }

    /// <summary>The heights the move may end at there, ascending; none where it does not get.</summary>
    public IReadOnlyList<double> LevelsAt(Point2 p) => _up?.LevelsAt(p)
        ?? (Reaches(p) ? [Collision.RestHeight(_start with { Placement = _start.Placement with { Position = new Point3(p.X, p.Y, 0) } }, _surfaces)] : []);
}
