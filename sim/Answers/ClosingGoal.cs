using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Sim.Answers;

/// <summary>
/// The teleport timing game's goal: the centre of the nearest enemy model on the table, so the armies close and the table's middle
/// crowds, where a jump costs the server most. Null when the model or every enemy is off the table, or the view has no GameInfo.
/// </summary>
public static class ClosingGoal
{
    public static Point2? NearestEnemy(Guid modelId, PolicyView view)
    {
        if (view.PlacedOf(modelId) is not { } placed) return null;
        if (view.TeamOf(view.ModelOf(modelId).UnitId) is not { } team) return null;
        var at = placed.Placement.Position.Horizontal;
        return view.Projection.Models.Values
            .Where(m => m.Location is OnTable && view.TeamOf(m.UnitId) != team)
            .Select(m => (Point2?)((OnTable)m.Location).Placement.Position.Horizontal)
            .MinBy(p => p!.Value.DistanceTo(at));
    }
}
