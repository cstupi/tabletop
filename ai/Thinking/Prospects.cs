using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>What a unit could do in its next activation from a spot, in points: its best charge or shooting, less the farther it still has to come.
/// Nothing when no round is left to do it in. now: it has yet to act this round.</summary>
sealed class Prospects(Battle battle, Weights weights, bool now = false)
{
    readonly Dictionary<(Guid, Guid), (double Melee, double Shooting)> _known = [];

    /// <summary>spared: how much of one enemy unit the plan removes first, as a share of it.</summary>
    public (double Worth, Force? Enemy) From(Force mine, IReadOnlyList<Point2> places, (Guid Unit, double Share)? spared = null)
    {
        var left = Battle.Rounds - battle.Situation.Round - (now ? 0 : 1);
        var (best, whom) = (0.0, (Force?)null);
        if (left < 0) return (best, whom);
        foreach (var enemy in battle.Theirs)
        {
            if (!_known.TryGetValue((mine.Id, enemy.Id), out var known)) _known[(mine.Id, enemy.Id)] = known = Read(mine, enemy);
            var gap = double.MaxValue;
            for (var i = 0; i < places.Count; i++) gap = Math.Min(gap, enemy.EdgeFrom(places[i], mine.Bodies[i].Radius));
            double Worth(double worth, double reach)
            {
                var turns = Math.Max(0, gap - reach) / mine.Rush;
                return worth <= 0 || turns > left ? 0 : worth * Math.Pow(weights.Farther, turns);
            }
            var there = spared is { } s && s.Unit == enemy.Id ? 1 - s.Share : 1;
            var worth = there * Math.Max(Worth(known.Melee, mine.Charges(enemy)), Worth(known.Shooting, mine.Advance + mine.Longest));
            if (worth > best) (best, whom) = (worth, enemy);
        }
        return (best, whom);
    }

    (double, double) Read(Force mine, Force enemy)
    {
        var melee = 0.0;
        if (mine.CanCharge)
        {
            var wounds = Wounds.Melee(mine, enemy, charging: true);
            var share = Wounds.Of(wounds, enemy.WoundsLeft).Share;
            var back = enemy.Shaken ? 0 : Wounds.Melee(enemy, mine, charging: false, share: 1 - share) + share * enemy.WoundsLeft * Wounds.Spite(enemy, mine);
            melee = enemy.WorthOf(share * enemy.WoundsLeft, weights, melee: true) - weights.Taken * mine.WorthOf(back, weights, melee: back + enemy.Rules.Dread > wounds + mine.Rules.Dread);
        }
        if (!mine.CanShoot) return (melee, 0);
        var target = enemy.AsTarget(battle.InCover.Contains(enemy.Id));
        var shot = mine.Bodies.Sum(b => b.Arms.Where(a => a.Range is not null).Sum(a => Wounds.Expect(a, target, distance: a.Range!.Value)));
        return (melee, enemy.WorthOf(Wounds.Of(shot, enemy.WoundsLeft).Share * enemy.WoundsLeft, weights));
    }
}
