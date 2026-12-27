namespace Tabletop.Protocol;

/// <summary>What the round end would decide for one objective marker (objective standing spec). Unreached: no unit that may seize or contest
/// is within range, and the marker keeps its controller. Taken: the units of exactly one team are, and that team takes or keeps it. Contested:
/// the units of two or more teams are, and it becomes neutral. Destroyed: a team seizes the marker of its opponent under a scoring that
/// destroys it, and it leaves the table.</summary>
public enum ObjectiveOutcome { Unreached, Taken, Contested, Destroyed }

/// <summary>The round end's decision for one marker if the round ended now: TeamId names the team for Taken and Destroyed, null otherwise. Counting: the
/// units within range that may seize or contest, each with its closest base edge to the marker's centre. NotCounting: the units within range
/// that may not, each with the rules' reason (Shaken, Aircraft…). A forecast: later activations in the round can change it.</summary>
public sealed record ObjectiveStanding(Guid MarkerId, ObjectiveOutcome Outcome, Guid? TeamId, IReadOnlyList<UnitReach> Counting,
    IReadOnlyList<UnitExcluded> NotCounting);

/// <summary>A unit within an objective's range: its closest base edge to the marker's centre, in inches.</summary>
public sealed record UnitReach(Guid UnitId, double Inches);

/// <summary>A unit within an objective's range that may not seize or contest it, with the rules' reason in their words.</summary>
public sealed record UnitExcluded(Guid UnitId, string Reason);

/// <summary>One marker's round-end outcome after a move: Reached if any of the moving unit's models ends within range, Missed if none does.
/// The client measures its ghosts against MarkerRange and shows the one that applies; the server decides both.</summary>
public sealed record ObjectiveIfMoved(Guid MarkerId, ObjectiveOutcome ReachedOutcome, Guid? ReachedTeamId, ObjectiveOutcome MissedOutcome, Guid? MissedTeamId);

/// <summary>What each team's score reads now under the game's scoring: Word is what the numbers count ("VP", "held", "destroyed"), Teams each team's number.</summary>
public sealed record ScoreLine(string Word, IReadOnlyDictionary<Guid, int> Teams);
