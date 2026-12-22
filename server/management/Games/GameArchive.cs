using System.Text.Json;
using Dapper;
using Npgsql;
using NpgsqlTypes;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Management.Content;
using Tabletop.Management.Content.Layouts;
using Tabletop.Management.Persistence;
using Tabletop.Protocol;

namespace Tabletop.Management.Games;

public sealed class GameArchive(Database db, IGameRepository games) : IGameArchive
{
    private sealed record Head(Guid Id, string? Name, double Width, double Length, string? TextureBuiltin, Guid? TextureAssetId);
    private sealed record Stamp(DateTime CreatedAt, DateTime? EndedAt);
    private sealed record SeatRow(Guid Id, string Name, Guid? TeamId, string? Snapshot);

    public async Task<GameExport?> Export(Guid id)
    {
        if (await games.Get(id) is not { } info) return null;
        await using var c = await db.Open();
        var h = await c.QuerySingleOrDefaultAsync<Head>("select id as Id, name as Name, width::float8 as Width, length::float8 as Length, texture_builtin as TextureBuiltin, texture_asset_id as TextureAssetId from table_state where game_id = @id", new { id });
        if (h is null) return null;
        var table = await LayoutRepository.ReadTree(c, h.Id, h.Name, new TableSize(h.Width, h.Length), new VisualRef(h.TextureBuiltin, h.TextureAssetId));
        var stamp = await c.QuerySingleAsync<Stamp>("select created_at as CreatedAt, ended_at as EndedAt from game where id = @id", new { id });
        var seats = (await c.QueryAsync<SeatRow>(@"select p.id as Id, coalesce(a.name, p.name) as Name, p.team_id as TeamId, p.army_snapshot::text as Snapshot
            from participant p left join account a on a.id = p.account_id where p.game_id = @id order by p.id", new { id }))
            .Select(s => new ExportedSeat(s.Id, s.Name, s.TeamId, s.Snapshot is null ? null : Element(s.Snapshot))).ToList();
        var events = (await c.QueryAsync<string>("select payload::text from game.game_event where game_id = @id order by seq", new { id })).Select(Element).ToList();
        return new GameExport(GameExport.FormatName, GameExport.CurrentVersion, DateTimeOffset.UtcNow, ProtocolVersion.Current,
            new ExportedGame(info.Id, info.Name, info.Status, info.GameRules, info.PropertiesHash, info.RuleSet, info.SchedulerShape, info.Enforcement, info.WaitsBetweenSteps,
                info.OptionalRules, Utc(stamp.CreatedAt), stamp.EndedAt is { } e ? Utc(e) : null),
            info.Teams, seats, table, events);
    }

    public async Task<GameImportResult> Import(Guid importer, GameExport? file)
    {
        await using var c = await db.Open();
        var rows = GameImportPlan.Plan(file, await Target(c, file));
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecuteAsync(@"insert into game (id, name, status, game_rules, properties_hash, scheduler_shape, enforcement, waits_between_steps, rng_seed, created_by, optional_rules, ended_at)
            values (@GameId, @Name, 'ended', @GameRules, @PropertiesHash, @shape, @enforcement, @WaitsBetweenSteps, @seed, @importer, @OptionalRules::jsonb, coalesce(@EndedAt, now()))",
            new { rows.GameId, rows.Name, rows.GameRules, rows.PropertiesHash, shape = GameRepository.Wire(rows.SchedulerShape), enforcement = rows.Enforcement.ToString().ToLowerInvariant(),
                rows.WaitsBetweenSteps, seed = Random.Shared.NextInt64(), importer, rows.OptionalRules, rows.EndedAt }, tx);
        foreach (var t in rows.Teams)
            await c.ExecuteAsync("insert into team (id, game_id, ordinal) values (@Id, @game, @Ordinal)", new { t.Id, game = rows.GameId, t.Ordinal }, tx);
        foreach (var s in rows.Seats)
            await c.ExecuteAsync("insert into participant (id, game_id, team_id, name, left_at, army_snapshot) values (@Id, @game, @TeamId, @Name, now(), @snapshot::jsonb)",
                new { s.Id, game = rows.GameId, s.TeamId, s.Name, snapshot = s.Snapshot is null ? null : ContentJson.Serialize(s.Snapshot) }, tx);
        await WriteTable(c, tx, rows.GameId, rows.Table);
        await using (var batch = new NpgsqlBatch(c, tx))
        {
            foreach (var e in rows.Events)
                batch.BatchCommands.Add(new NpgsqlBatchCommand("insert into game.game_event (game_id, seq, kind, payload) values ($1, $2, $3, $4)")
                {
                    Parameters = { new NpgsqlParameter { Value = rows.GameId }, new NpgsqlParameter { Value = e.Seq }, new NpgsqlParameter { Value = e.Kind }, new NpgsqlParameter { Value = WireJson.Serialize(e), NpgsqlDbType = NpgsqlDbType.Jsonb } },
                });
            await batch.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return new GameImportResult(rows.GameId, rows.Warnings);
    }

    /// <summary>The lookups the plan makes, answered up front: the file's properties hash, its rules' current set, and which of its assets exist.</summary>
    private static async Task<IImportTarget> Target(NpgsqlConnection c, GameExport? file)
    {
        if (file?.Game?.PropertiesHash is null || file.Game.GameRules is null || file.Table?.Terrain is null || file.Table.Markers is null) return new Answers(false, null, new HashSet<Guid>());
        var exists = await c.ExecuteScalarAsync<bool>("select exists(select 1 from properties where content_hash = @hash)", new { hash = file.Game.PropertiesHash });
        var current = await c.ExecuteScalarAsync<string?>("select content_hash from properties where game_rules = @rules order by seeded_at desc limit 1", new { rules = file.Game.GameRules });
        var named = new[] { file.Table.Texture.AssetId }.Concat(file.Table.Terrain.Select(p => p.Mesh.AssetId)).Concat(file.Table.Markers.Select(m => m.Visual.AssetId))
            .OfType<Guid>().Distinct().ToArray();
        var held = named.Length == 0 ? [] : (await c.QueryAsync<Guid>("select id from asset where id = any(@named)", new { named })).ToHashSet();
        return new Answers(exists, current, held);
    }

    private sealed record Answers(bool Exists, string? Current, IReadOnlySet<Guid> Held) : IImportTarget
    {
        public bool PropertiesExist(string hash) => Exists;
        public string? CurrentProperties(string gameRules) => Current;
        public bool AssetExists(Guid id) => Held.Contains(id);
    }

    /// <summary>The game's table_state tree with the plan's ids, as the game server's end of setup leaves it.</summary>
    private static async Task WriteTable(NpgsqlConnection c, NpgsqlTransaction tx, Guid gameId, TableState s)
    {
        await c.ExecuteAsync("insert into table_state (id, game_id, name, width, length, texture_builtin, texture_asset_id) values (@id, @gameId, @name, @w, @l, @tb, @ta)",
            new { id = s.Id, gameId, name = s.Name, w = s.Size.Width, l = s.Size.Length, tb = s.Texture.Builtin, ta = s.Texture.AssetId }, tx);
        foreach (var p in s.Terrain)
        {
            await c.ExecuteAsync("insert into terrain_placement (id, table_state_id, builtin, asset_id, pos_x, pos_y, pos_z, yaw, scale) values (@pid, @tid, @b, @a, @x, @y, @z, @yaw, @scale)",
                new { pid = p.Id, tid = s.Id, b = p.Mesh.Builtin, a = p.Mesh.AssetId, x = p.Position.X, y = p.Position.Y, z = p.Position.Z, yaw = p.Yaw.Degrees, scale = p.Scale }, tx);
            foreach (var v in p.Volumes)
            {
                var r = VolumeRow.From(v.Id, v.Volume);
                await c.ExecuteAsync($"insert into terrain_volume (terrain_placement_id, {VolumeRow.InsertColumns}) values (@Pid, {VolumeRow.InsertValues})",
                    new { Pid = p.Id, r.Id, r.Kind, r.Footprint, r.DimA, r.DimB, r.OffsetX, r.OffsetY, r.Yaw, r.Bottom, r.Top, r.Impassable, r.BlocksLos, r.SeeInOut, r.Cover, r.Difficult, r.Dangerous, r.DangerousRushCharge, r.Steep, r.Notes }, tx);
            }
        }
        foreach (var m in s.Markers)
            await c.ExecuteAsync("insert into marker (id, table_state_id, kind, pos_x, pos_y, pos_z, yaw, diameter, label, visual_builtin, visual_asset_id) values (@id, @tid, @kind, @x, @y, @z, @yaw, @d, @label, @vb, @va)",
                new { id = m.Id, tid = s.Id, kind = m.Kind.ToString().ToLowerInvariant(), x = m.Position.X, y = m.Position.Y, z = m.Position.Z, yaw = m.Yaw.Degrees, d = m.Diameter, label = m.Label, vb = m.Visual.Builtin, va = m.Visual.AssetId }, tx);
        foreach (var z in s.Zones)
            await c.ExecuteAsync("insert into deployment_zone (id, table_state_id, shape, team_ordinal) values (@id, @tid, @shape, @ord)", new { id = z.Id, tid = s.Id, shape = z.Shape, ord = z.TeamOrdinal }, tx);
    }

    private static JsonElement Element(string json) { using var d = JsonDocument.Parse(json); return d.RootElement.Clone(); }
    private static DateTimeOffset Utc(DateTime t) => new(DateTime.SpecifyKind(t, DateTimeKind.Utc));
}
