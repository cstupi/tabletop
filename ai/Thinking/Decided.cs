namespace Tabletop.Ai.Thinking;

/// <summary>How an activation was decided, for whoever measures the AI: play never reads it. Ranked is how many plans the weighing ordered and Tried how many of them it
/// looked ahead at, none where it did not look. Place is the taken plan's place in that ranking, 0 its first. Score and Action are the taken plan's, BestScore and
/// BestAction those of the ranking's first; SameMove says the two are one move, or the same thing done an inch to the side. Taken and Best are what looking ahead made
/// of the two, null for a plan it did not play out. EachRound says the game scores its markers each round.</summary>
public sealed record Decided(int Round, long Seq, int Ranked, int Tried, int Place, double Score, double BestScore, string Action, string BestAction, bool SameUnit, bool SameMove,
    Glance? Taken, Glance? Best, Standing Mine, Standing Theirs, bool EachRound)
{
    /// <summary>Of the plan taken, among the plans as the weighing ranked them and what looking ahead saw of them.</summary>
    internal static Decided By(Battle battle, IReadOnlyList<Plan> ranked, Plan taken, IReadOnlyList<(Plan Plan, Glance Glance)> seen)
    {
        var s = battle.Situation;
        var first = ranked[0];
        var place = 0;
        while (!ReferenceEquals(ranked[place], taken)) place++;
        Glance? Of(Plan plan) => seen.FirstOrDefault(g => ReferenceEquals(g.Plan, plan)).Glance;
        return new(s.Round, s.Seq, ranked.Count, seen.Count, place, taken.Score, first.Score, taken.Action, first.Action, taken.Unit.Id == first.Unit.Id,
            (taken.Unit.Id, taken.Action, taken.Target?.Id, taken.Marker) == (first.Unit.Id, first.Action, first.Target?.Id, first.Marker),
            Of(taken), Of(first), Standing.Of(battle, mine: true), Standing.Of(battle, mine: false), s.Facts?.Scores?.Word == "VP");
    }
}

/// <summary>What looking ahead made of one plan: how often it was played out, how that came out on average, and the share of plays won, a draw a half.</summary>
public sealed record Glance(int Plays, double Mean, double Won);

/// <summary>One side as it stands: markers held, points left on the table and waiting off it, units on the table and those of them still to act, and its score so far.</summary>
public sealed record Standing(int Markers, double Points, double Waiting, int Units, int ToAct, int Score)
{
    internal static Standing Of(Battle battle, bool mine)
    {
        var s = battle.Situation;
        var forces = mine ? battle.Mine : battle.Theirs;
        return new(s.Markers.Count(m => s.Control.TryGetValue(m.Id, out var by) && by == s.Team == mine), forces.Sum(f => f.Points),
            s.Units.Values.Where(u => u.Team == s.Team == mine && u.Standing.Count == 0 && u.Conditions.Contains(Force.SetAsideCondition) && u.Models.All(m => m.Location is Protocol.OnShelf)).Sum(u => (double)(u.Definition.Points ?? 0)),
            forces.Count, forces.Count(f => !f.Acted), s.Facts?.Scores?.Teams.Where(t => t.Key == s.Team == mine).Sum(t => t.Value) ?? 0);
    }
}
