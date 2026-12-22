using System.Text.Json;
using Tabletop.Content;
using Tabletop.Management.Games;
using Tabletop.Protocol;

namespace Tabletop.Management.Tests;

/// <summary>GameArchive over InMemoryRows: the same plan, the rows written by hand. Events export only when seeded with a payload.</summary>
public sealed class InMemoryGameArchive(InMemoryRows rows) : IGameArchive
{
    public Task<GameExport?> Export(Guid id)
    {
        lock (rows.Gate)
        {
            if (!rows.Games.TryGetValue(id, out var g) || !rows.GameTables.TryGetValue(id, out var table)) return Task.FromResult<GameExport?>(null);
            var seats = rows.Participants.Where(p => p.GameId == id).OrderBy(p => p.Id)
                .Select(p => new ExportedSeat(p.Id, rows.NameOf(p), p.TeamId, p.Snapshot is null ? null : Element(ContentJson.Serialize(p.Snapshot)))).ToList();
            var events = rows.GameEventPayloads.Where(e => e.Key.GameId == id).OrderBy(e => e.Key.Seq).Select(e => Element(e.Value)).ToList();
            var properties = rows.Properties.TryGetValue(g.PropertiesHash, out var p) ? p.Name : null;
            return Task.FromResult<GameExport?>(new GameExport(GameExport.FormatName, GameExport.CurrentVersion, DateTimeOffset.UtcNow, ProtocolVersion.Current,
                new ExportedGame(id, g.Name, g.Status, g.GameRules, g.PropertiesHash, properties, g.SchedulerShape, g.Enforcement, g.WaitsBetweenSteps,
                    new Dictionary<string, string>(), g.CreatedAt, g.EndedAt),
                rows.Teams.Where(t => t.GameId == id).OrderBy(t => t.Ordinal).Select(t => new Team(t.Id, t.Ordinal)).ToList(), seats, table, events));
        }
    }

    public Task<GameImportResult> Import(Guid importer, GameExport? file)
    {
        lock (rows.Gate)
        {
            var plan = GameImportPlan.Plan(file, new Target(rows));
            rows.RequireAccount(importer);
            rows.Games.Add(plan.GameId, new InMemoryRows.GameRow
            {
                Name = plan.Name, Status = GameStatus.Ended, GameRules = plan.GameRules, PropertiesHash = plan.PropertiesHash, SchedulerShape = plan.SchedulerShape,
                Enforcement = plan.Enforcement, WaitsBetweenSteps = plan.WaitsBetweenSteps, RngSeed = Random.Shared.NextInt64(), CreatedBy = importer,
                CreatedAt = DateTimeOffset.UtcNow, EndedAt = plan.EndedAt ?? DateTimeOffset.UtcNow,
            });
            foreach (var t in plan.Teams) rows.Teams.Add(new InMemoryRows.TeamRow(t.Id, plan.GameId, t.Ordinal));
            foreach (var s in plan.Seats)
                rows.Participants.Add(new InMemoryRows.ParticipantRow { Id = s.Id, GameId = plan.GameId, Name = s.Name, TeamId = s.TeamId, Snapshot = s.Snapshot, Left = true });
            rows.GameTables[plan.GameId] = plan.Table;
            foreach (var e in plan.Events) rows.SeedGameEvent(plan.GameId, e.Seq, WireJson.Serialize(e));
            return Task.FromResult(new GameImportResult(plan.GameId, plan.Warnings));
        }
    }

    private sealed class Target(InMemoryRows rows) : IImportTarget
    {
        public bool PropertiesExist(string hash) => rows.Properties.ContainsKey(hash);
        public string? CurrentProperties(string gameRules) =>
            rows.Properties.Where(p => p.Value.GameRules == gameRules).OrderByDescending(p => p.Value.SeededAt).Select(p => p.Key).FirstOrDefault();
        public bool AssetExists(Guid id) => rows.Assets.ContainsKey(id);
    }

    private static JsonElement Element(string json) { using var d = JsonDocument.Parse(json); return d.RootElement.Clone(); }
}
