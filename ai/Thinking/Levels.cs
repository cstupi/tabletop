namespace Tabletop.Ai.Thinking;

/// <summary>What a level does with the ranked plans: Medium and Hard take the best; Easy often one of the next few, never one worse than the unit holding still.</summary>
static class Levels
{
    public static Plan Pick(IReadOnlyList<Plan> ranked, ComputerLevel level, Weights weights, Random random)
    {
        var best = ranked[0];
        if (level != ComputerLevel.Easy || random.NextDouble() >= weights.Slips) return best;
        var still = ranked.Where(p => !p.Moves).GroupBy(p => p.Unit.Id).ToDictionary(g => g.Key, g => g.Max(p => p.Score));
        // One plan of each unit, action and target, the best: the same move an inch to the side is no other choice.
        var next = ranked.DistinctBy(p => (p.Unit.Id, p.Action, p.Target?.Id)).Skip(1).Where(p => p.Score >= still.GetValueOrDefault(p.Unit.Id, double.MinValue)).Take(weights.SlipChoices).ToList();
        return next.Count == 0 ? best : next[random.Next(next.Count)];
    }
}
