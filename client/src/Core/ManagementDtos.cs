using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

// Mirrors of Tabletop.Management's DTOs (management plan → Interfaces → Produces). Same property names, same JSON under ContentJson.
public sealed record AccountRow(Guid Id, string Name);
public sealed record SessionResponse(string SessionJwt, AccountRow Account);
public sealed record OtpSentResponse(string MethodId);
public sealed record Page<T>(IReadOnlyList<T> Items, Guid? Next);
/// <summary>Joined: this account holds a participant row in the game.</summary>
/// <summary>A row of GET /v1/games. Teams and TeamsReady: the game's teams and those with a participant holding an army. Progress: where a game in
/// play stands, as the game server last wrote it; null before (lobby, setup) and from a server that does not send it. GameRules: the rule-set id;
/// GameSystem, Edition and DisplayName its facts; each null from a server that does not send it or for a rule set it does not know.</summary>
public sealed record GameSummary(Guid Id, string Name, GameStatus Status, Guid CreatedBy, DateTimeOffset CreatedAt, int Participants, bool Joined = false, string? RuleSet = null,
    IReadOnlyList<string>? ParticipantNames = null, int Teams = 0, int TeamsReady = 0, GameProgress? Progress = null, DateTimeOffset? EndedAt = null,
    string? GameRules = null, string? GameSystem = null, string? Edition = null, string? DisplayName = null);
public sealed record CreateGameRequest(string Name, string PropertiesHash, SchedulerShape SchedulerShape, Enforcement Enforcement, bool WaitsBetweenSteps);
/// <summary>A row of GET /v1/properties. GameSystem, Edition and DisplayName: its rule set's facts, null for a rule set the server does not know; Served:
/// its rule set is the one its game system's imports take.</summary>
public sealed record PropertiesSummary(string ContentHash, string Name, string GameRules, bool Default = false, string? GameSystem = null, string? Edition = null,
    string? DisplayName = null, bool Served = false);

/// <summary>One catalog entry of a pinned property set (GET /v1/properties/{hash}/rules). Played is false on a generated text-only entry; a row without it is played.</summary>
public sealed record RuleTextDto(string Name, string Kind, bool TakesParameter, string RuleText, bool Played = true);
/// <summary>An effect row a grant can carry (GET /v1/properties/{hash}/grants): an AddGrant names its entry and this id.</summary>
public sealed record GrantableEffectDto(string EntryName, Guid EffectId, string Duration);
/// <summary>DisplayName: the player-visible name of its game system and edition ("Grimdark Future 3.6"); null from a server that does not send it.</summary>
public sealed record ArmySummary(Guid Id, string Name, string GameSystem, string Source, int Units, int Models, string Edition, string? DisplayName = null);
public sealed record LayoutSummary(Guid Id, string Name, TableSize Size, int Terrain, int Markers);
/// <summary>POST /v1/layouts/random: the draft's size and zone rows, the game's Side Battle legs; no seed lets the server pick one.</summary>
public sealed record RandomTableRequest(TableSize Size, Planet Planet, IReadOnlyList<DeploymentZone>? Zones, int? Seed, ZoneLegs? Legs = null);
/// <summary>The laid terrain; Unplaced names the rolled pieces withdrawn for want of room, Unlisted those the server's catalog lacks.</summary>
public sealed record RandomTable(int Seed, IReadOnlyList<TerrainPlacement> Terrain, IReadOnlyList<string> Unplaced, IReadOnlyList<string> Unlisted);
public enum AssetKind { Miniature, Terrain, Texture }
public sealed record AssetDto(Guid Id, string Name, AssetKind Kind, string Hash, long ByteSize, string ContentType, bool Uploaded, double Scale, Orientation Orientation, Base? ModelledBase);
public sealed record DownloadResponse(Uri Url, DateTimeOffset ExpiresAt);
public sealed record ManifestEntry(Guid AssetId, AssetKind Kind, string Hash, Uri Url, double Scale, Orientation Orientation);
public sealed record Manifest(IReadOnlyList<ManifestEntry> Assets, DateTimeOffset ExpiresAt);

/// <summary>A non-2xx answer: the problem+json title and detail when the body had them.</summary>
public class ManagementException(int status, string title, string? detail) : Exception(detail is null ? title : $"{title}: {detail}")
{
    public int Status { get; } = status;
    public string Title { get; } = title;
    public string? Detail { get; } = detail;
}

/// <summary>426: this build is older than the server accepts. The client shows the update screen and stops.</summary>
public sealed class UpdateRequiredException(string title, string? detail) : ManagementException(ProtocolVersion.UpgradeRequiredStatusCode, title, detail);
