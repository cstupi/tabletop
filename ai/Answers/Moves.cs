using Tabletop.Ai.Thinking;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Answers;

/// <summary>A move question: the way the activation was planned to go, or for any other move the best of a few places in reach.</summary>
static class Moves
{
    static readonly double[] Shares = [1, 0.85, 0.7, 0.5, 0.25];

    public static AskAnswer? For(Ask ask, MoveRegion m, Battle battle, Weights weights, Plan? plan, Deadline deadline)
    {
        var s = battle.Situation;
        if (m.ModelIds.Count == 0 || battle.Find(s.Models[m.ModelIds[0]].Unit) is not { } unit || m.Containment?.ExitingId is not null) return null;
        if (Moving.Contact(m, s, weights.Crowds) is { } contact) return contact;
        if (m.ContactWith is { Count: > 0 } || unit.Team != s.Team || m.Allowance <= 0) return null;
        var movers = m.ModelIds.ToHashSet();
        var lead = movers.Contains(unit.Lead.Model.Id) ? unit.Lead : unit.Bodies.First(b => movers.Contains(b.Model.Id));
        if (plan is { Moves: true } && plan.Unit.Id == unit.Id && m.MinDistance is null)
            foreach (var share in Shares)
                if (Moving.Towards(m, s, lead.Model.Id, lead.At + (plan.Lead - unit.Lead.At) * share) is { } there) return there;
        return Best(m, battle, weights, unit, lead, deadline);
    }

    /// <summary>The best place round the unit for its markers and its safety; null when standing still is as good.</summary>
    static Destinations? Best(MoveRegion m, Battle battle, Weights weights, Force unit, Fighter lead, Deadline deadline)
    {
        var (danger, markers) = (new DangerMap(battle, weights), new Markers(battle, weights));
        double Worth(IReadOnlyList<Point2> places) => markers.At(unit, places).Worth - weights.Taken * danger.Over(unit, places, battle.Covered(unit, places))
            - (battle.OnBadGround(unit, places) ? weights.BadGround : 0);
        var spots = new List<Point2>();
        foreach (var inches in new[] { m.Allowance, Math.Max(m.MinDistance ?? 0, m.Allowance / 2) }.Distinct())
        {
            for (var i = 0; i < 12; i++) spots.Add(lead.At + new Point2(Math.Cos(i * Math.PI / 6), Math.Sin(i * Math.PI / 6)) * inches);
            foreach (var marker in battle.Situation.Markers)
                if (marker.Position.Horizontal - lead.At is var way && way.Length > 0.1) spots.Add(lead.At + way * (Math.Min(inches, Math.Max(way.Length, m.MinDistance ?? 0)) / way.Length));
        }
        var least = m.MinDistance is null ? Worth(unit.Places) + 1 : double.MinValue;
        foreach (var (at, _) in spots.Select(p => (At: p, Worth: Worth(unit.Shifted(unit.Lead.At + (p - lead.At))))).Where(x => x.Worth > least).OrderByDescending(x => x.Worth))
        {
            if (deadline.Past) return null;
            if (Moving.Towards(m, battle.Situation, lead.Model.Id, at) is { } there) return there;
        }
        return null;
    }
}
