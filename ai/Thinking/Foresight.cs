namespace Tabletop.Ai.Thinking;

/// <summary>What looking ahead does with the ranked plans: the best of them are each followed by the rest of the game in rough, many times over, and the one that comes
/// out ahead most is taken. The plans that do worst drop out as it goes, so the time goes to telling the good ones apart.</summary>
static class Foresight
{
    /// <summary>The plans weighed first, the pick at their head; the ranking as it came when there is nothing to tell apart or no time.</summary>
    public static IReadOnlyList<Plan> Rank(Battle battle, Weights weights, IReadOnlyList<Plan> ranked, int seed, Deadline deadline)
    {
        // The same move an inch to the side tells nothing new, but at another marker it does.
        var plans = ranked.GroupBy(p => (p.Unit.Id, p.Action, p.Target?.Id, p.Marker)).SelectMany(g => g.Take(2)).Take(weights.Foresees).ToList();
        if (plans.Count < 2 || battle.Situation.Round < weights.LooksFrom || deadline.Past) return ranked;
        var skirmish = new Skirmish(battle, weights, new Terrain(battle, deadline), deadline);
        if (deadline.Past) return ranked;
        var best = ranked[0].Score;
        var tried = plans.Select(p => new Tried(p, weights.Instinct * Math.Max(-1, (p.Score - best) / 200))).ToList();
        var (left, plays) = (tried.ToList(), weights.Plays);
        while (true)
        {
            // Every plan meets the same swings of luck, play for play.
            var from = left[0].Plays;
            for (var i = 0; i < plays; i++)
                foreach (var t in left)
                {
                    if (deadline.Past) return Order(left.All(x => x.Plays >= weights.Plays) ? tried : [], ranked);
                    t.Sum += skirmish.Play(t.Plan, new Random(unchecked(seed * 397 + (from + i) * 7919)));
                    t.Plays++;
                }
            if (left.Count <= 2) return Order(tried, ranked);
            left = [.. left.OrderByDescending(t => t.Worth).Take((left.Count + 1) / 2)];
            plays *= 2;
        }
    }

    static IReadOnlyList<Plan> Order(IReadOnlyList<Tried> tried, IReadOnlyList<Plan> ranked)
    {
        if (tried.Count == 0) return ranked;
        // One that went further was better at each step than one that fell out.
        var first = tried.OrderByDescending(t => t.Plays).ThenByDescending(t => t.Worth).Select(t => t.Plan).ToList();
        return [.. first, .. ranked.Except(first)];
    }

    sealed class Tried(Plan plan, double instinct)
    {
        public Plan Plan => plan;
        public double Sum;
        public int Plays;
        public double Worth => (Plays == 0 ? 0 : Sum / Plays) + instinct;
    }
}
