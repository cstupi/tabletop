using System.Text.Json.Serialization;
using Tabletop.Content;

namespace Tabletop.Protocol;

public enum GameStatus { Lobby, Setup, Playing, Ended }

public enum SchedulerShape
{
    [JsonStringEnumMemberName("player-turn")] PlayerTurn,
    [JsonStringEnumMemberName("alternating-activation")] AlternatingActivation,
}

public enum Enforcement { Silent, Warn, Strict }

public sealed record Team(Guid Id, int Ordinal);

/// <summary>A seat: one team and one army (game-flow spec → Participants). TeamId is null until the participant picks one; a participant with no
/// team is never Asked. ArmyId is the lobby pick; ArmyName its name (the snapshot's once play begins), null with no army or where the rows
/// do not carry it. AccountId is null on a seat whose account was deleted: the seat keeps its name and army, and counts as left.</summary>
public sealed record Participant(Guid Id, Guid? AccountId, string Name, Guid? TeamId, Guid? ArmyId, string? ArmyName = null)
{
    /// <summary>The seat left the game in play (participant.left_at) or lost its account: it stays listed with its name and army, and acts for nobody.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Left { get; init; }

    /// <summary>The level of the computer that plays this seat ("easy", "medium", "hard"; ComputerSeats); null on a person's seat. Such a seat has no account
    /// and has not left.</summary>
    public string? Computer { get; init; }

    /// <summary>The computer brings its large army (ComputerOffer.LargePoints), not the usual one. False on a person's seat.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ComputerLarge { get; init; }

    /// <summary>The seat brings an army: the one its player picked, or the computer's own.</summary>
    [JsonIgnore] public bool HasArmy => ArmyId is not null || Computer is not null;

    /// <summary>One holder: the same seat, or two seats of one account. A seat with no account is held with no other seat, another such seat included.</summary>
    public bool SameHolder(Participant other) => Id == other.Id || AccountId is { } a && a == other.AccountId;
}

/// <summary>
/// Teams, participants and configuration: what a lobby connect receives.
/// RngSeed is the game's stored dice seed, generated once when the game row is created and never changed —
/// which is what makes undo and replay exact. It is not derived from Id. It is server-only: every die is a pure function of it,
/// so it is never serialized, and a deserialized GameInfo carries 0. The game server reads it from the game row.
/// </summary>
public sealed record GameInfo(
    Guid Id, string Name, GameStatus Status, Guid CreatedBy,
    string GameRules, string PropertiesHash, SchedulerShape SchedulerShape, Enforcement Enforcement, bool WaitsBetweenSteps,
    [property: JsonIgnore] long RngSeed,
    IReadOnlyList<Team> Teams, IReadOnlyList<Participant> Participants)
{
    /// <summary>The optional rules the players opted into: keys and values the game's ruleset defines (snake_case), opaque outside it. An absent key is that
    /// option's default, so an empty map is the core game. Set in the lobby with SetConfiguration; frozen from playing on.</summary>
    public IReadOnlyDictionary<string, string> OptionalRules { get; init; } = new Dictionary<string, string>();

    /// <summary>The name of the rule set the game's properties row holds (management.properties.name), shown beside the game; null from a source that does not read it.</summary>
    public string? RuleSet { get; init; }

    /// <summary>The facts of GameRules: the server computes them from its catalog (<see cref="RuleSets.Facts"/>; null for a rule set outside
    /// <see cref="RuleSets.All"/>); a client reads the wire's copy, so a rule set its own catalog lacks still has its name. A copy equal to the
    /// computed one is not held, so equality and <c>with { GameRules = … }</c> follow the id.</summary>
    public RuleSetFacts? RuleSetFacts
    {
        get => _ruleSetFacts ?? RuleSets.Facts(GameRules);
        init => _ruleSetFacts = value == RuleSets.Facts(GameRules) ? null : value;
    }
    private readonly RuleSetFacts? _ruleSetFacts;
}

public sealed record ArmyInPlay(Guid ParticipantId, ArmySnapshot Snapshot);

/// <summary>The draft during setup (Armies empty) or the log's initial state from playing on.</summary>
public sealed record Board(TableState Table, IReadOnlyList<ArmyInPlay> Armies);
