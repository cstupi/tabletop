using Tabletop.Ai.Thinking;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Answers;

/// <summary>Which unit goes down next, and where: across from the marker fewest of its units are set against, off difficult ground, a long-ranged unit back in cover.</summary>
static class Deployment
{
    const double LongRange = 24, Room = 3;

    /// <summary>The cheapest first: what matters most is set down seeing most of the enemy.</summary>
    public static AskAnswer? Pick(Ask ask, PieceSelection p, Situation s) => ask.Question is not (AskQuestions.Deploy or AskQuestions.DeployScouts) || p.Eligible.Count == 0 ? null
        : new SelectedPieces([p.Eligible.MinBy(id => (Longest(s.Units[id]) >= LongRange ? 10_000 : 0) + (s.Units[id].Definition.Points ?? 0))]);

    public static Command? Place(Battle battle, OwedPlacement owed)
    {
        var s = battle.Situation;
        var unit = s.Units[owed.Unit];
        var goal = Goal(battle);
        var far = Longest(unit) >= LongRange;
        var (across, deep) = (Math.Min(unit.Models.Count, Deploying.PerRow(unit.Models.Count)) * (unit.Models.Max(m => Math.Max(m.Slot.Base.A, m.Slot.Base.B)) + 0.25) / 2, unit.Models.Max(m => m.Slot.Base.A) / 2);
        // The block as a few points: its middle, ends and corners.
        var block = new[] { -1, -0.5, 0, 0.5, 1 }.SelectMany(x => new[] { -1, 0, 1 }.Select(y => new Point2(x * across, y * deep))).ToList();
        double Worth(Point2 at)
        {
            bool Any(IReadOnlyList<WorldVolume> volumes) => volumes.Count > 0 && block.Any(b => Containment.VolumesContaining(Dot(at + b), volumes).Count > 0);
            var worth = -at.DistanceTo(goal) * (far ? 0.4 : 1);
            if (Any(battle.BadGround)) worth -= 25;
            if (Containment.VolumesContaining(Dot(at), battle.Cover).Count > 0) worth += far ? 8 : 4;
            foreach (var enemy in battle.Theirs) if (enemy.EdgeFrom(at, 1) <= Math.Max(enemy.Rush, enemy.Advance + enemy.Longest)) worth -= 3;
            foreach (var friend in battle.Mine) if (friend.EdgeFrom(at, across) < Room) worth -= 4;
            return worth;
        }
        return Deploying.Place(s, owed, Worth) is { Count: > 0 } moves ? new MoveModels(moves) : null;
    }

    static PlacedModel Dot(Point2 at) => new(new ModelBody(Base.Circle(0.1), 0.1), new Placement(new Point3(at.X, at.Y, 0), new Yaw(0)));

    static double Longest(UnitView u) => u.Models.SelectMany(m => m.Slot.Weapons).Select(w => Arm.Of(w, 4, []).Range ?? 0).DefaultIfEmpty(0).Max();

    /// <summary>The marker with the fewest of its own units nearest to it, the one nearest its own side of those.</summary>
    static Point2 Goal(Battle battle)
    {
        var s = battle.Situation;
        var middle = new Point2(s.Size.Width / 2, s.Size.Length / 2);
        if (s.Markers.Count == 0) return middle;
        var claims = battle.Mine.GroupBy(f => s.Markers.MinBy(m => Markers.Edge(f, f.Places, m.Position.Horizontal))!.Id).ToDictionary(g => g.Key, g => g.Count());
        return s.Markers.OrderBy(m => claims.GetValueOrDefault(m.Id)).ThenBy(m => m.Position.Horizontal.DistanceTo(middle)).First().Position.Horizontal;
    }
}
