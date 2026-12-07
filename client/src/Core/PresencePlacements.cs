using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>
/// The pieces presence shows the other players: every piece in hand (Proposed for a model of the open move or deployment, else Held), then
/// each ghost of that move or deployment put down and not yet committed, where it stands, so the others watch the placement as it is adjusted
/// and not only once it is committed. A ghost still where its model stands, facing as it does, is left out.
/// </summary>
public static class PresencePlacements
{
    /// <summary>The server's cap (PresenceLimits.Placements): a presence over it is dropped whole.</summary>
    public const int Max = 64;
    /// <summary>A ghost's node holds its placement in single precision: a thousandth of an inch, a hundredth of a degree.</summary>
    const double Inches = 1e-3, Degrees = 1e-2;

    public static IReadOnlyList<PresencePlacement> Of(IReadOnlyDictionary<Guid, Placement> inHand, IReadOnlySet<Guid> proposing,
        IReadOnlyDictionary<Guid, Placement> ghosts, Func<Guid, Placement?> committed)
    {
        var list = new List<PresencePlacement>();
        foreach (var (id, at) in inHand)
            list.Add(new(id, at.Position, at.Yaw, proposing.Contains(id) ? PlacementKind.Proposed : PlacementKind.Held));
        foreach (var (id, at) in ghosts)
        {
            if (!proposing.Contains(id) || inHand.ContainsKey(id) || Stands(at, committed(id))) continue;
            list.Add(new(id, at.Position, at.Yaw, PlacementKind.Proposed));
        }
        return list.Count > Max ? list.GetRange(0, Max) : list;
    }

    static bool Stands(Placement ghost, Placement? model) => model is { } m
        && Math.Abs(ghost.Position.X - m.Position.X) < Inches && Math.Abs(ghost.Position.Y - m.Position.Y) < Inches
        && Math.Abs(ghost.Position.Z - m.Position.Z) < Inches && Math.Abs(Turn(ghost.Yaw.Degrees - m.Yaw.Degrees)) < Degrees;

    /// <summary>A difference of headings in [-180, 180): 359.999 and 0 are the same facing.</summary>
    static double Turn(double d) => ((d % 360) + 540) % 360 - 180;
}
