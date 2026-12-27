using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>What the enemy could do to a unit standing at a spot, in points: each enemy unit's better of shooting after its move and charging, one that
/// has acted this round counted for less.</summary>
sealed class DangerMap(Battle battle, Weights weights)
{
    readonly record struct Shot(Fighter From, double Range, double Wounds);
    readonly Dictionary<Guid, IReadOnlyList<(Guid Unit, double Worth)>> _others = [];
    readonly Dictionary<(Guid, Guid, bool), (double Melee, IReadOnlyList<Shot> Shots)> _known = [];

    /// <summary>With the unit moved so that its lead stands at a point. spared: how much of one enemy unit the plan removes first, as a share of it.</summary>
    public double At(Force mine, Point2 at, bool cover, (Guid Unit, double Share)? spared = null) => Over(mine, mine.Shifted(at), cover, spared);

    public double Over(Force mine, IReadOnlyList<Point2> places, bool cover, (Guid Unit, double Share)? spared = null)
    {
        var total = 0.0;
        foreach (var enemy in battle.Theirs)
        {
            var acted = enemy.Acted ? battle.LastRound ? 0 : weights.ActedThreat : 1;
            if (acted <= 0) continue;
            var wounds = From(enemy, mine, places, cover);
            if (wounds <= 0) continue;
            var left = spared is { } s && s.Unit == enemy.Id ? 1 - s.Share : 1;
            var worth = mine.WorthOf(wounds, weights);
            total += ((1 - weights.Shared) * mine.WorthOf(wounds * left, weights) + weights.Shared * left * Joining(enemy, mine.Id, worth)) * acted;
        }
        // Below nothing: it draws an attack that would have cost another unit more.
        return Math.Min(total * weights.Attention, mine.Points * (1 + weights.Destroyed));
    }

    /// <summary>What the enemy's one attack costs more with this unit in its reach than without: it falls on one of the units there, the likelier the more it costs.</summary>
    double Joining(Force enemy, Guid mine, double worth)
    {
        if (!_others.TryGetValue(enemy.Id, out var there))
            _others[enemy.Id] = there = [.. battle.Mine.Select(f => (f.Id, f.WorthOf(From(enemy, f, f.Places, battle.InCover.Contains(f.Id)), weights))).Where(x => x.Item2 > 0)];
        var (sum, squares) = (0.0, 0.0);
        foreach (var (unit, w) in there) if (unit != mine) { sum += w; squares += w * w; }
        return (squares + worth * worth) / (sum + worth) - (sum > 0 ? squares / sum : 0);
    }

    /// <summary>The wounds one enemy unit deals to the unit there in its next activation.</summary>
    double From(Force enemy, Force mine, IReadOnlyList<Point2> places, bool cover)
    {
        if (enemy.Shaken) return 0;
        // Nothing of theirs comes near: told without measuring each pair of models.
        if (places[0].DistanceTo(enemy.Lead.At) - 2 * mine.Radius - enemy.Radius > Math.Max(enemy.Rush, enemy.Advance + enemy.Longest) + enemy.Rules.Pace.Free) return 0;
        if (!_known.TryGetValue((enemy.Id, mine.Id, cover), out var known)) _known[(enemy.Id, mine.Id, cover)] = known = Read(enemy, mine, cover);
        var (shooting, nearest) = (0.0, double.MaxValue);
        var edges = new Dictionary<Guid, double>(enemy.Bodies.Count);
        foreach (var from in enemy.Bodies)
        {
            var least = double.MaxValue;
            for (var i = 0; i < places.Count; i++) least = Math.Min(least, from.At.DistanceTo(places[i]) - from.Radius - mine.Bodies[i].Radius);
            edges[from.Model.Id] = least;
            nearest = Math.Min(nearest, least);
        }
        if (enemy.CanShoot)
            foreach (var shot in known.Shots) if (edges[shot.From.Model.Id] <= enemy.Advance + enemy.Rules.Pace.Free + shot.Range) shooting += shot.Wounds;
        return Wounds.Of(Math.Max(shooting, enemy.CanCharge && nearest <= enemy.Charges(mine) + enemy.Rules.Pace.Free ? known.Melee : 0), mine.WoundsLeft).Share * mine.WoundsLeft;
    }

    static (double, IReadOnlyList<Shot>) Read(Force enemy, Force mine, bool cover)
    {
        var target = mine.AsTarget(cover);
        return (Wounds.Melee(enemy, mine, charging: true),
            [.. enemy.Bodies.SelectMany(b => b.Arms.Where(a => a.Range is not null).Select(a => new Shot(b, target.Reach(a.Range!.Value), Wounds.Expect(a, target, distance: a.Range!.Value))))]);
    }
}
