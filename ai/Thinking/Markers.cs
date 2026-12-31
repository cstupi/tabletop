using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>What standing at each marker, or being on the way to it, is worth to a unit: the round's end as it would stand with the unit there, beside
/// without it, and what the enemy may still do about it.</summary>
sealed class Markers
{
    sealed record One(Marker Marker, Point2 At, double Worth, double Held, IReadOnlySet<Guid> Mine, IReadOnlySet<Guid> Theirs, double Comes);

    readonly Battle _battle;
    readonly Weights _weights;
    readonly List<One> _all;
    readonly Dictionary<(Guid Unit, Guid Marker), double> _near = [];

    public Markers(Battle battle, Weights weights)
    {
        (_battle, _weights) = (battle, weights);
        var s = battle.Situation;
        var round = Math.Clamp(s.Round, 1, weights.Marker.Count);
        // Scored round by round, a marker pays now; else only at the end, and worth more the nearer that is.
        var worth = s.Facts?.Scores?.Word == "VP" ? weights.MarkerEachRound : weights.Marker[round - 1];
        _all = [.. s.Markers.Select(m =>
        {
            var at = m.Position.Horizontal;
            IReadOnlySet<Guid> On(IEnumerable<Force> forces) => forces.Where(f => !f.Shaken && Edge(f, f.Places, at) <= s.MarkerRange).Select(f => f.Id).ToHashSet();
            var theirs = On(battle.Theirs);
            var stays = 1.0;
            foreach (var e in battle.Theirs)
                if (!theirs.Contains(e.Id) && !(e.Acted && battle.LastRound) && Edge(e, e.Places, at) <= s.MarkerRange + e.Rush) stays *= 1 - (e.Acted ? weights.ComesLater : weights.Comes);
            var held = s.Control.TryGetValue(m.Id, out var holder) ? holder == s.Team ? 1 : -1 : 0;
            return new One(m, at, worth, held, On(battle.Mine), theirs, 1 - stays);
        })];
        // Each marker's own unit: the pairs nearest first, one marker a unit, so two units do not run at one while another goes free.
        var pairs = battle.Mine.Where(f => !f.Shaken).SelectMany(f => _all.Select(m => (Unit: f.Id, Marker: m.Marker.Id, Turns: Math.Max(0, Edge(f, f.Places, m.At) - s.MarkerRange) / f.Rush)))
            .OrderBy(x => x.Turns).ToList();
        var (units, markers) = (new HashSet<Guid>(), new HashSet<Guid>());
        foreach (var p in pairs) if (!units.Contains(p.Unit) && !markers.Contains(p.Marker)) { units.Add(p.Unit); markers.Add(p.Marker); _near[(p.Unit, p.Marker)] = 1; }
        // A unit with no marker of its own backs up the nearest.
        foreach (var p in pairs) if (units.Add(p.Unit)) _near[(p.Unit, p.Marker)] = weights.Crowded * 2;
    }

    /// <summary>From a marker's centre to the nearest edge of the unit's bases at these places: what the server holds against the range of a marker.</summary>
    public static double Edge(Force f, IReadOnlyList<Point2> places, Point2 at)
    {
        var least = double.MaxValue;
        for (var i = 0; i < places.Count; i++)
            if (f.Bodies[i] is var b && (b.Outline is null || places[i].DistanceTo(at) - b.Outline.Outer < least)) least = Math.Min(least, b.EdgeFrom(places[i], at));
        return least;
    }

    /// <summary>The best a unit does for the markers from these places, what that is, and at which. killed: how surely its attack removes an enemy unit.</summary>
    public (double Worth, Aim Aim, Guid? Marker) At(Force f, IReadOnlyList<Point2> places, (Guid Unit, double Chance)? killed = null)
    {
        var (on, way, aim, marker, best) = (0.0, 0.0, Aim.Stay, (Guid?)null, 0.0);
        foreach (var m in _all)
        {
            var edge = Edge(f, places, m.At);
            var there = !f.Shaken && edge <= _battle.Situation.MarkerRange;
            var gain = Gain(m, f, there, killed);
            on += gain;
            if (there && gain > best) (best, aim, marker) = (gain, m.Held > 0 ? Aim.Hold : Aim.Take, m.Marker.Id);
            if (there) continue;
            var turns = (edge - _battle.Situation.MarkerRange) / f.Rush;
            if (turns > Battle.Rounds - _battle.Situation.Round) continue;
            var worth = Gain(m, f, true, killed) * _weights.Approach * Math.Pow(_weights.Farther, turns) * _near.GetValueOrDefault((f.Id, m.Marker.Id), _weights.Crowded);
            if (worth <= way) continue;
            way = worth;
            if (best <= 0) (aim, marker) = (Aim.Approach, m.Marker.Id);
        }
        // A unit on one marker is no nearer to another for it.
        return (best > 0 ? on : on + way, aim, marker);
    }

    /// <summary>What the unit adds at one marker by being there (or takes away by an attack from elsewhere).</summary>
    double Gain(One m, Force f, bool there, (Guid Unit, double Chance)? killed)
    {
        var mine = m.Mine.Any(id => id != f.Id);
        var theirs = m.Theirs.Count == 0 ? 0 : m.Theirs.Count == 1 && killed is { } k && m.Theirs.Contains(k.Unit) ? 1 - k.Chance : 1;
        double Ends(bool withMe, double withThem) => withThem * Outcome(m.Held, withMe || mine, true) + (1 - withThem) * Outcome(m.Held, withMe || mine, false);
        double Expected(bool withMe, double now) => (1 - m.Comes) * Ends(withMe, now) + m.Comes * Ends(withMe, 1);
        return m.Worth * (Expected(there, theirs) - Expected(false, m.Theirs.Count > 0 ? 1 : 0));
    }

    static double Outcome(double held, bool mine, bool theirs) => (mine, theirs) switch { (true, true) => 0, (true, false) => 1, (false, true) => -1, _ => held };
}
