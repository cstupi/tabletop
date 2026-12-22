using System.Text.Json;
using System.Text.Json.Nodes;
using Tabletop.Content;
using Tabletop.Management.Http;
using Tabletop.Protocol;

namespace Tabletop.Management.Games;

/// <summary>A game as one file (game export spec): its settings, teams, seats with their frozen armies, the table and the whole log,
/// undone events included. Events and snapshots are the stored JSON, as the game server wrote it. No dice seed and no account ids.</summary>
public sealed record GameExport(string Format, int Version, DateTimeOffset ExportedAt, int ProtocolVersion, ExportedGame Game,
    IReadOnlyList<Team> Teams, IReadOnlyList<ExportedSeat> Participants, TableState Table, IReadOnlyList<JsonElement> Events)
{
    public const string FormatName = "tabletop-game-export";
    public const int CurrentVersion = 1;
}

public sealed record ExportedGame(Guid Id, string Name, GameStatus Status, string GameRules, string PropertiesHash, string? RuleSet,
    SchedulerShape SchedulerShape, Enforcement Enforcement, bool WaitsBetweenSteps, IReadOnlyDictionary<string, string> OptionalRules,
    DateTimeOffset CreatedAt, DateTimeOffset? EndedAt);

/// <summary>A seat: its name as the game showed it, its team, and its army snapshot (null for a seat that brought none).</summary>
public sealed record ExportedSeat(Guid Id, string Name, Guid? TeamId, JsonElement? ArmySnapshot);

/// <summary>Id: the new game, a replay any admin can watch. Warnings: what the import changed to fit this server.</summary>
public sealed record GameImportResult(Guid Id, IReadOnlyList<string> Warnings);

public sealed class InvalidGameExportException(string message) : Exception(message);

/// <summary>What the importing server holds, as the plan asks it.</summary>
public interface IImportTarget
{
    bool PropertiesExist(string hash);
    /// <summary>The newest properties set of these game rules; null when there is none.</summary>
    string? CurrentProperties(string gameRules);
    bool AssetExists(Guid id);
}

/// <summary>The rows an import writes, every id fresh, so a file imports into the environment it came from as well, and twice.</summary>
public sealed record GameImportRows(Guid GameId, string Name, string GameRules, string PropertiesHash, SchedulerShape SchedulerShape, Enforcement Enforcement,
    bool WaitsBetweenSteps, string OptionalRules, DateTimeOffset? EndedAt, IReadOnlyList<Team> Teams, IReadOnlyList<ImportedSeat> Seats, TableState Table,
    IReadOnlyList<GameEvent> Events, IReadOnlyList<string> Warnings);

public sealed record ImportedSeat(Guid Id, string Name, Guid? TeamId, ArmySnapshot? Snapshot);

/// <summary>Checks a file and builds the rows its import writes (game export spec → Import). Shared by the SQL class and the fake.</summary>
public static class GameImportPlan
{
    /// <summary>The built-ins that stand in for an asset this server does not hold: the piece keeps its own volumes, only its look changes.</summary>
    public const string StandInTerrain = "large-sight-blocker", StandInTexture = "grass", StandInMarker = "objective-ring";
    public const string Suffix = " (imported)";

    public static GameImportRows Plan(GameExport? file, IImportTarget target)
    {
        if (file is null || file.Format != GameExport.FormatName) throw Invalid($"This is not a game export (format {GameExport.FormatName}).");
        if (file.Version != GameExport.CurrentVersion) throw Invalid($"Export version {file.Version} is not one this server reads ({GameExport.CurrentVersion}).");
        if (file.Game is null || file.Table is null || file.Teams is null || file.Participants is null || file.Events is null
            || string.IsNullOrWhiteSpace(file.Game.Name) || file.Game.GameRules is null || file.Game.PropertiesHash is null || file.Table.Terrain is null
            || file.Table.Markers is null || file.Table.Zones is null || !file.Table.Texture.IsValid) throw Invalid("The export is missing a part.");
        if (file.Events.Count == 0) throw Invalid("The export has no events.");
        var warnings = new List<string>();
        if (file.ProtocolVersion != ProtocolVersion.Current)
            warnings.Add($"Exported at protocol version {file.ProtocolVersion}; this server is {ProtocolVersion.Current}. The replay may not apply.");

        var hash = file.Game.PropertiesHash;
        if (!target.PropertiesExist(hash))
        {
            hash = target.CurrentProperties(file.Game.GameRules) ?? throw Invalid($"This server has no rules for {file.Game.GameRules}.");
            warnings.Add($"Properties set {file.Game.PropertiesHash} is not on this server; the game uses {hash}, the current {file.Game.GameRules} set.");
        }

        var owned = new List<Guid>();
        void Fresh(Guid old, string what)
        {
            if (old == Guid.Empty || owned.Contains(old)) throw Invalid($"The export repeats or lacks the id of {what}.");
            owned.Add(old);
        }
        Fresh(file.Game.Id, "the game");
        foreach (var t in file.Teams) Fresh(t.Id, $"team {t.Ordinal}");
        foreach (var p in file.Participants) Fresh(p.Id, $"seat {p.Name}");
        Fresh(file.Table.Id, "the table");
        foreach (var p in file.Table.Terrain) { Fresh(p.Id, "a terrain piece"); foreach (var v in p.Volumes) Fresh(v.Id, "a terrain volume"); }
        foreach (var m in file.Table.Markers) Fresh(m.Id, "a marker");
        foreach (var z in file.Table.Zones) Fresh(z.Id, "a deployment zone");
        // Sorted, so the rows read back by id in the file's order: v7 ids made in one millisecond are not ordered among themselves.
        var fresh = owned.Select(_ => Guid.CreateVersion7()).Order().ToList();
        var ids = owned.Zip(fresh).ToDictionary(p => p.First, p => p.Second);
        Guid New(Guid old) => ids[old];

        var teams = file.Teams.Select(t => new Team(New(t.Id), t.Ordinal)).ToList();
        if (teams.Select(t => t.Ordinal).Distinct().Count() != teams.Count) throw Invalid("Two teams share an ordinal.");
        var seats = file.Participants.Select(p =>
        {
            if (Limits.Text(p.Name, "a seat's name", Limits.Name) is { } problem) throw Invalid(problem);
            if (p.TeamId is { } team && !file.Teams.Any(t => t.Id == team)) throw Invalid($"Seat {p.Name} names a team the export does not hold.");
            ArmySnapshot? snapshot = p.ArmySnapshot is { ValueKind: JsonValueKind.Object } s ? Read(() => ContentJson.Deserialize<ArmySnapshot>(Remap(s, ids)), $"seat {p.Name}'s army") : null;
            return new ImportedSeat(New(p.Id), p.Name, p.TeamId is { } t ? New(t) : null, snapshot);
        }).ToList();

        var table = Read(() => ContentJson.Deserialize<TableState>(Remap(JsonSerializer.SerializeToElement(file.Table, ContentJson.Options), ids)), "the table");
        var missing = 0;
        VisualRef Held(VisualRef v, string standIn)
        {
            if (v.AssetId is not { } asset || target.AssetExists(asset)) return v;
            missing++;
            return VisualRef.OfBuiltin(standIn);
        }
        table = table with
        {
            Texture = Held(table.Texture, StandInTexture),
            Terrain = table.Terrain.Select(p => p with { Mesh = Held(p.Mesh, StandInTerrain) }).ToList(),
            Markers = table.Markers.Select(m => m with { Visual = Held(m.Visual, StandInMarker) }).ToList(),
        };
        if (missing > 0) warnings.Add($"{missing} uploaded {(missing == 1 ? "mesh or texture is" : "meshes or textures are")} not on this server; built-ins stand in.");

        long last = 0;
        var events = file.Events.Select((e, i) =>
        {
            var ev = Read(() => WireJson.Deserialize<GameEvent>(Remap(e, ids)), $"event {i + 1}");
            if (ev.Seq <= last) throw Invalid($"Event {i + 1} (seq {ev.Seq}) is out of order.");
            last = ev.Seq;
            return ev;
        }).ToList();

        var name = file.Game.Name.Length + Suffix.Length <= Limits.Name ? file.Game.Name + Suffix : file.Game.Name[..(Limits.Name - Suffix.Length)] + Suffix;
        return new GameImportRows(New(file.Game.Id), name, file.Game.GameRules, hash, file.Game.SchedulerShape, file.Game.Enforcement, file.Game.WaitsBetweenSteps,
            JsonSerializer.Serialize(file.Game.OptionalRules ?? new Dictionary<string, string>()), file.Game.EndedAt, teams, seats, table, events, warnings);
    }

    /// <summary>Every id the file's rows own, given its new value wherever it appears: string values and object keys (a map keyed by id).
    /// Ids are random, so an exact match is the id; unit and model ids live only in the snapshots and stay as they are.</summary>
    public static string Remap(JsonElement json, IReadOnlyDictionary<Guid, Guid> ids)
    {
        var node = JsonNode.Parse(json.GetRawText());
        return node is null ? "null" : Walk(node, ids)!.ToJsonString();
    }

    static JsonNode? Walk(JsonNode? node, IReadOnlyDictionary<Guid, Guid> ids)
    {
        switch (node)
        {
            case JsonObject o:
                var props = o.ToList();
                o.Clear();
                foreach (var (key, value) in props) o[Swap(key, ids)] = Walk(value, ids);
                return o;
            case JsonArray a:
                var items = a.ToList();
                a.Clear();
                foreach (var item in items) a.Add(Walk(item, ids));
                return a;
            case JsonValue v when v.GetValueKind() == JsonValueKind.String:
                var s = v.GetValue<string>();
                var swapped = Swap(s, ids);
                return ReferenceEquals(s, swapped) ? v : JsonValue.Create(swapped);
            default:
                return node;
        }
    }

    static string Swap(string s, IReadOnlyDictionary<Guid, Guid> ids) =>
        s.Length == 36 && Guid.TryParseExact(s, "D", out var g) && ids.TryGetValue(g, out var to) ? to.ToString() : s;

    static T Read<T>(Func<T> read, string what)
    {
        try { return read(); }
        catch (Exception ex) when (ex is JsonException or ArgumentException or NotSupportedException or InvalidOperationException)
        { throw Invalid($"{what} does not read: {ex.Message}"); }
    }

    static InvalidGameExportException Invalid(string message) => new(message);
}
