namespace Tabletop.Protocol;

/// <summary>The computer opponent a server seats: its levels, easiest first, the game rules this offer is for, the names of
/// every rule set it plays, and the armies it may bring, one drawn for each seat (ComputerSeats.ArmyOf).</summary>
public sealed record ComputerOffer(IReadOnlyList<string> Levels, string GameRules, string RuleSet, IReadOnlyList<ComputerArmy> Armies)
{
    /// <summary>The points of each army's large version, which a seat brings when it is told to (Participant.ComputerLarge); null when there is none.
    /// Armies says the usual size's.</summary>
    public int? LargePoints { get; init; }
}

/// <summary>An army the computer brings, and how it plays it, in a word ("Aggressive").</summary>
public sealed record ComputerArmy(string Name, string Style, int Points);

/// <summary>Where a computer player may sit (AI opponent spec → In the lobby), read alike by the server and both clients.</summary>
public static class ComputerSeats
{
    public const string Easy = "easy", Medium = "medium", Hard = "hard";
    /// <summary>The most characters an answer's reason keeps.</summary>
    public const int LongestReason = 160;

    /// <summary>"Easy" for "easy".</summary>
    public static string Word(string level) => level.Length == 0 ? level : char.ToUpperInvariant(level[0]) + level[1..];
    /// <summary>The name of its seat wherever a player's name shows.</summary>
    public static string NameOf(string level) => $"AI · {Word(level)}";

    /// <summary>The army a seat brings: its id's last eight digits, which are random, say which. Null when the offer names none.</summary>
    public static ComputerArmy? ArmyOf(ComputerOffer offer, Guid seat) =>
        offer.Armies.Count == 0 ? null : offer.Armies[(int)(Convert.ToUInt32(seat.ToString("N")[24..], 16) % (uint)offer.Armies.Count)];

    /// <summary>The army the seat brings, at the size it is set to.</summary>
    public static ComputerArmy? ArmyOf(ComputerOffer offer, Participant seat) =>
        ArmyOf(offer, seat.Id) is not { } army ? null : seat.ComputerLarge && offer.LargePoints is { } points ? army with { Points = points } : army;

    /// <summary>Why no computer may sit in this game as it is set up; null when one may. A game changed until this holds loses its computer.</summary>
    public static string? Problem(GameInfo game, ComputerOffer offer) =>
        game.GameRules != offer.GameRules ? $"Needs {offer.RuleSet}"
        : game.SchedulerShape != SchedulerShape.AlternatingActivation ? "Needs alternating activation"
        : game.Teams.Count != 2 ? "Needs two teams"
        : null;

    /// <summary>Why none may sit down on this team now, a team no one holds: the game's problem, or no person on the other team.</summary>
    public static string? ProblemOn(GameInfo game, ComputerOffer offer, Guid teamId) =>
        Problem(game, offer) ?? (game.Participants.Any(p => p.TeamId is { } t && t != teamId && p.Computer is null && !p.Left) ? null : "Take the other team first");
}
