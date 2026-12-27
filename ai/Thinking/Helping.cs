using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>Units in each other's way, two at a time: what a unit still to act would gain toward its marker were one unit gone, which is credited in part
/// to the plan that clears it: the friend that steps aside, or whoever removes the enemy.</summary>
sealed class Helping
{
    const double LeastGain = 5;
    sealed record Blocked(Force Unit, Guid By, Point2 To, double Gain);

    readonly List<Blocked> _blocked = [];

    public Helping(Battle battle, Markers markers, IReadOnlySet<Guid> waiting, Deadline deadline)
    {
        foreach (var unit in battle.Mine.Where(f => waiting.Contains(f.Id) && !f.Flying))
        {
            if (deadline.Past) return;
            var goals = battle.Situation.Markers.Select(m => m.Position.Horizontal).Where(m => Markers.Edge(unit, unit.Places, m) <= unit.Rush + battle.Situation.MarkerRange)
                .OrderBy(m => m.DistanceTo(unit.Lead.At)).Take(2).ToList();
            if (goals.Count == 0) continue;
            var reach = new Reach(battle, unit);
            foreach (var goal in goals)
            {
                var now = markers.At(unit, unit.Shifted(reach.Toward(goal))).Worth;
                foreach (var other in battle.All)
                {
                    if (other.Id == unit.Id || Aside(unit.Lead.At, goal, other.Places) > other.Lead.Radius + unit.Lead.Radius + 1) continue;
                    if (deadline.Past) return;
                    var to = new Reach(battle, unit, without: other.Id).Toward(goal);
                    var gain = markers.At(unit, unit.Shifted(to)).Worth - now;
                    if (gain > LeastGain) _blocked.Add(new Blocked(unit, other.Id, to, gain));
                }
            }
        }
    }

    /// <summary>What this plan opens for another unit, and for which.</summary>
    public (double Gain, Force? For) By(Force unit, IReadOnlyList<Point2> places, Force? target, double kills)
    {
        var (best, whom) = (0.0, (Force?)null);
        foreach (var b in _blocked)
        {
            var gain = b.By == unit.Id && b.Unit.Id != unit.Id && Aside(b.Unit.Lead.At, b.To, places) > b.Unit.Radius + unit.Lead.Radius ? b.Gain
                : b.By == target?.Id ? b.Gain * kills : 0;
            if (gain > best) (best, whom) = (gain, b.Unit);
        }
        return (best, whom);
    }

    /// <summary>How far the nearest of these places is from the straight way between two points.</summary>
    static double Aside(Point2 from, Point2 to, IReadOnlyList<Point2> places)
    {
        var way = to - from;
        var length = way.Dot(way);
        return places.Min(p => p.DistanceTo(length <= 0 ? from : from + way * Math.Clamp((p - from).Dot(way) / length, 0, 1)));
    }
}
