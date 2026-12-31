using Tabletop.Ai.Thinking;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Answers;

/// <summary>Which unit goes down next, and where: soonest at the markers with <see cref="Weights.Reaches"/>, else across from the marker fewest of its units are set
/// against; off difficult ground, a long-ranged unit back in cover.</summary>
static class Deployment
{
    const double LongRange = 24, Room = 3;

    /// <summary>The cheapest first: what matters most is set down seeing most of the enemy. With <see cref="Weights.Reaches"/> the dearest first, while the best places are
    /// free. A long-ranged unit after the others either way.</summary>
    public static AskAnswer? Pick(Ask ask, PieceSelection p, Situation s, Weights weights) => ask.Question is not (AskQuestions.Deploy or AskQuestions.DeployScouts) || p.Eligible.Count == 0 ? null
        : new SelectedPieces([p.Eligible.MinBy(id => (Longest(s.Units[id]) >= LongRange ? 10_000 : 0) + (weights.Reaches ? -1 : 1) * (s.Units[id].Definition.Points ?? 0))]);

    public static Command? Place(Battle battle, Weights weights, OwedPlacement owed)
    {
        var s = battle.Situation;
        var unit = s.Units[owed.Unit];
        var goal = Goal(battle);
        var far = Longest(unit) >= LongRange;
        var (across, deep) = (Math.Min(unit.Models.Count, Deploying.PerRow(unit.Models.Count)) * (unit.Models.Max(m => Math.Max(m.Slot.Base.A, m.Slot.Base.B)) + 0.25) / 2, unit.Models.Max(m => m.Slot.Base.A) / 2);
        // The block as a few points: its middle, ends and corners.
        var block = new[] { -1, -0.5, 0, 0.5, 1 }.SelectMany(x => new[] { -1, 0, 1 }.Select(y => new Point2(x * across, y * deep))).ToList();
        var near = weights.Reaches && s.Markers.Count > 0 ? new Nearness(battle, unit, across) : null;
        double Worth(Point2 at)
        {
            bool Any(IReadOnlyList<WorldVolume> volumes) => volumes.Count > 0 && block.Any(b => Containment.VolumesContaining(Dot(at + b), volumes).Count > 0);
            var worth = (near?.At(at) ?? -at.DistanceTo(goal)) * (far ? 0.4 : 1);
            if (Any(near is null ? battle.BadGround : battle.Dangerous)) worth -= 25;
            else if (near is not null && Any(battle.Difficult)) worth -= 8;
            if (Containment.VolumesContaining(Dot(at), battle.Cover).Count > 0) worth += far ? 8 : 4;
            if (near is not { Lasts: true }) foreach (var enemy in battle.Theirs) if (enemy.EdgeFrom(at, 1) <= Math.Max(enemy.Rush, enemy.Advance + enemy.Longest)) worth -= 3;
            foreach (var friend in battle.Mine) if (friend.EdgeFrom(at, across) < Room) worth -= 4;
            return worth;
        }
        return Deploying.Place(s, owed, Worth) is { Count: > 0 } moves ? new MoveModels(moves) : null;
    }

    /// <summary>How soon a unit is at the markers from a spot, each counting for half as much for every full move it is away.</summary>
    sealed class Nearness
    {
        /// <summary>What standing at a marker no other unit is near is worth, in the inches the rest is told in: about one for each inch, a move away from it.</summary>
        const double Scale = 35;

        readonly List<(Point2 At, double Open)> _markers;
        readonly double _rush, _across, _range;
        /// <summary>The enemy does not shift it quickly: it goes where the most markers are, whoever else is there, and minds no enemy that reaches it.</summary>
        public bool Lasts { get; }

        public Nearness(Battle battle, UnitView unit, double across)
        {
            var s = battle.Situation;
            var force = Force.Waiting(unit, s.Rules);
            (_rush, _across, _range) = (force.Rush, across, s.MarkerRange);
            Lasts = Lasting.Is(force, [.. s.Units.Values.Where(u => u.Team != s.Team && u.Models.Count > 0).Select(u => battle.Find(u.Id) ?? Force.Waiting(u, s.Rules))]);
            _markers = [.. s.Markers.Select(m => m.Position.Horizontal).Select(m => (m, Lasts ? 1 : Math.Pow(0.5, battle.Mine.Sum(f => Share((Markers.Edge(f, f.Places, m) - _range) / f.Rush)))))];
        }

        public double At(Point2 at) => Scale * _markers.Sum(m => m.Open * Share((at.DistanceTo(m.At) - _across - _range) / _rush));

        static double Share(double moves) => Math.Pow(0.5, Math.Max(0, moves));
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
