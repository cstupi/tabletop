using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Management.Games;
using Tabletop.Management.Http;
using Tabletop.Protocol;

namespace Tabletop.Management.Tests;

public class GameArchiveTests : IClassFixture<ManagementFactory>
{
    private readonly ManagementFactory _f;
    public GameArchiveTests(ManagementFactory f) => _f = f;
    const string Hash = "sha256:archive-properties";
    static readonly string[] Admin = [CurrentAccount.AdminRole];

    sealed record Played(GameInfo Game, Guid TeamA, Guid TeamB, Guid SeatA, Guid MarkerId, Guid AssetPiece, Guid HostId);

    /// <summary>A game in play: two teams, two seats with frozen armies, a table with an uploaded-asset piece and a marker, and three events naming them.</summary>
    async Task<Played> Play()
    {
        lock (_f.Rows.Gate) if (!_f.Rows.Properties.ContainsKey(Hash)) _f.Rows.SeedProperties(Hash, "Grimdark Future core", "grimdark-future");
        Guid hostId = Guid.CreateVersion7(), guestId = Guid.CreateVersion7();
        var host = await _f.AuthenticatedClient(hostId, "Ann");
        var guest = await _f.AuthenticatedClient(guestId, "Bo");
        var game = await host.PostJson<GameInfo>("/v1/games", new CreateGameRequest("Friday night", Hash, SchedulerShape.AlternatingActivation, Enforcement.Warn, false));
        await guest.PostJson<GameInfo>($"/v1/games/{game.Id}/join", new { });
        var rows = _f.Rows;
        rows.SeedTeam(game.Id, hostId, 1);
        rows.SeedTeam(game.Id, guestId, 2);
        Guid teamA, teamB, seatA, asset = Guid.CreateVersion7();
        lock (rows.Gate)
        {
            teamA = rows.Teams.Single(t => t.GameId == game.Id && t.Ordinal == 1).Id;
            teamB = rows.Teams.Single(t => t.GameId == game.Id && t.Ordinal == 2).Id;
            seatA = rows.Participants.Single(p => p.GameId == game.Id && p.AccountId == hostId).Id;
            rows.Games[game.Id].Status = GameStatus.Playing;
        }
        rows.FreezeArmy(game.Id, hostId, ArmySnapshot.Of(new Army(Guid.CreateVersion7(), "Blue", "grimdark-future", "test", []), Guid.CreateVersion7()));
        rows.FreezeArmy(game.Id, guestId, ArmySnapshot.Of(new Army(Guid.CreateVersion7(), "Red", "grimdark-future", "test", []), Guid.CreateVersion7()));
        var volume = new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, new Footprint(FootprintKind.Rect, 6, 6), new Point2(0, 0), new Yaw(0), 0, 4, TerrainDeclarations.Cover, null));
        var piece = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfAsset(asset), new Point3(10, 10, 0), new Yaw(0), 1, [volume]);
        var builtin = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("hill"), new Point3(30, 20, 0), new Yaw(45), 1, []);
        var marker = new Marker(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(36, 24, 0), new Yaw(0), 3, null, VisualRef.OfBuiltin("objective-ring"));
        rows.SeedGameTable(game.Id, new TableState(Guid.CreateVersion7(), null, new TableSize(72, 48), VisualRef.OfBuiltin("grass"), [piece, builtin], [marker],
            [new DeploymentZone(Guid.CreateVersion7(), "frontline/1", 1), new DeploymentZone(Guid.CreateVersion7(), "frontline/2", 2)]));
        rows.SeedGameEvent(game.Id, 1, WireJson.Serialize(new GameEvent(1, null, new RoundStarted(1, [teamA, teamB], []), null)));
        rows.SeedGameEvent(game.Id, 2, WireJson.Serialize(new GameEvent(2, seatA, new TurnStarted(teamA), null)));
        rows.SeedGameEvent(game.Id, 3, WireJson.Serialize(new GameEvent(3, null, new GameEnded("objectives", [teamA]), null)));
        return new Played(game, teamA, teamB, seatA, marker.Id, piece.Id, hostId);
    }

    async Task<HttpClient> AdminClient() => await _f.AuthenticatedClient(Guid.CreateVersion7(), "Admin", Admin);

    [Fact]
    public async Task Export_and_import_are_admin_only()
    {
        var played = await Play();
        var player = await _f.AuthenticatedClient(played.HostId, "Ann");
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync($"/v1/games/{played.Game.Id}/export")).StatusCode);
        var file = await (await AdminClient()).GetStringAsync($"/v1/games/{played.Game.Id}/export");
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsync("/v1/games/import", new StringContent(file, Encoding.UTF8, "application/json"))).StatusCode);
    }

    [Fact]
    public async Task Export_refuses_an_unknown_or_unstarted_game()
    {
        var admin = await AdminClient();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/v1/games/{Guid.CreateVersion7()}/export")).StatusCode);
        lock (_f.Rows.Gate) if (!_f.Rows.Properties.ContainsKey(Hash)) _f.Rows.SeedProperties(Hash, "Grimdark Future core", "grimdark-future");
        var lobby = await admin.PostJson<GameInfo>("/v1/games", new CreateGameRequest("Lobby", Hash, SchedulerShape.PlayerTurn, Enforcement.Warn, false));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.GetAsync($"/v1/games/{lobby.Id}/export")).StatusCode);
    }

    [Fact]
    public async Task Export_carries_the_whole_game_and_no_seed_or_account()
    {
        var played = await Play();
        var response = await (await AdminClient()).GetAsync($"/v1/games/{played.Game.Id}/export");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"friday-night-{played.Game.Id}.tabletop.json", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("rngSeed", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(played.HostId.ToString(), text);
        var file = JsonSerializer.Deserialize<GameExport>(text, ContentJson.Options)!;
        Assert.Equal((GameExport.FormatName, GameExport.CurrentVersion, "Friday night", Hash), (file.Format, file.Version, file.Game.Name, file.Game.PropertiesHash));
        Assert.Equal(["Ann", "Bo"], file.Participants.Select(p => p.Name));
        Assert.All(file.Participants, p => Assert.Equal(JsonValueKind.Object, p.ArmySnapshot?.ValueKind));
        Assert.Equal([1L, 2L, 3L], file.Events.Select(e => e.GetProperty("seq").GetInt64()));
        Assert.Equal(2, file.Table.Terrain.Count);
    }

    [Fact]
    public async Task Import_makes_an_ended_replay_with_fresh_ids_throughout()
    {
        var played = await Play();
        var admin = await AdminClient();
        var file = await admin.GetStringAsync($"/v1/games/{played.Game.Id}/export");
        var response = await admin.PostAsync("/v1/games/import", new StringContent(file, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<GameImportResult>(ContentJson.Options))!;
        Assert.NotEqual(played.Game.Id, result.Id);

        var rows = _f.Rows;
        lock (rows.Gate)
        {
            var game = rows.Games[result.Id];
            Assert.Equal(("Friday night (imported)", GameStatus.Ended, Hash), (game.Name, game.Status, game.PropertiesHash));
            var teams = rows.Teams.Where(t => t.GameId == result.Id).OrderBy(t => t.Ordinal).ToList();
            Assert.Equal([1, 2], teams.Select(t => t.Ordinal));
            Assert.DoesNotContain(teams, t => t.Id == played.TeamA || t.Id == played.TeamB);
            var seats = rows.Participants.Where(p => p.GameId == result.Id).OrderBy(p => p.Id).ToList();
            Assert.Equal(["Ann", "Bo"], seats.Select(p => p.Name));
            Assert.All(seats, p => Assert.True(p.AccountId is null && p.Left && p.Snapshot is not null));
            Assert.Equal(teams.Select(t => (Guid?)t.Id), seats.Select(p => p.TeamId));
            var table = rows.GameTables[result.Id];
            Assert.DoesNotContain(table.Terrain, p => p.Id == played.AssetPiece);
            Assert.DoesNotContain(table.Markers, m => m.Id == played.MarkerId);

            // The log names the new rows: the teams in RoundStarted and TurnStarted, the seat as TurnStarted's actor.
            var log = rows.GameEventPayloads.Where(e => e.Key.GameId == result.Id).OrderBy(e => e.Key.Seq).Select(e => WireJson.Deserialize<GameEvent>(e.Value)).ToList();
            Assert.Equal(teams.Select(t => t.Id), ((RoundStarted)log[0].Payload).Order);
            Assert.Equal((seats[0].Id, teams[0].Id), (log[1].Actor!.Value, ((TurnStarted)log[1].Payload).TeamId));
            Assert.Equal([teams[0].Id], ((GameEnded)log[2].Payload).Winners);
        }
        // A second import of the same file is another game.
        var again = await admin.PostAsync("/v1/games/import", new StringContent(file, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task Import_stands_in_for_what_this_server_lacks()
    {
        var played = await Play();
        var admin = await AdminClient();
        var file = await admin.GetFromJsonAsync<GameExport>($"/v1/games/{played.Game.Id}/export", ContentJson.Options);
        lock (_f.Rows.Gate) _f.Rows.SeedProperties("sha256:archive-current", "Grimdark Future current", "grimdark-future", DateTimeOffset.UtcNow.AddYears(1));
        var moved = file! with { Game = file.Game with { PropertiesHash = "sha256:elsewhere" } };
        var result = (await (await admin.PostAsJsonAsync("/v1/games/import", moved, ContentJson.Options)).Content.ReadFromJsonAsync<GameImportResult>(ContentJson.Options))!;
        Assert.Contains(result.Warnings, w => w.Contains("sha256:elsewhere") && w.Contains("sha256:archive-current"));
        Assert.Contains(result.Warnings, w => w.StartsWith("1 uploaded mesh"));
        lock (_f.Rows.Gate)
        {
            Assert.Equal("sha256:archive-current", _f.Rows.Games[result.Id].PropertiesHash);
            var table = _f.Rows.GameTables[result.Id];
            Assert.Equal([GameImportPlan.StandInTerrain, "hill"], table.Terrain.Select(p => p.Mesh.Builtin));
            Assert.Equal(file.Table.Terrain[0].Volumes.Single().Volume, table.Terrain[0].Volumes.Single().Volume);
        }
    }

    [Fact]
    public async Task Import_refuses_what_it_cannot_replay()
    {
        var played = await Play();
        var admin = await AdminClient();
        var file = (await admin.GetFromJsonAsync<GameExport>($"/v1/games/{played.Game.Id}/export", ContentJson.Options))!;
        async Task<string> Refused(object body)
        {
            var r = await admin.PostAsJsonAsync("/v1/games/import", body, ContentJson.Options);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
            return await r.Content.ReadAsStringAsync();
        }
        Assert.Contains("not a game export", await Refused(new { hello = "world" }));
        Assert.Contains("version", await Refused(file with { Version = 99 }));
        Assert.Contains("no rules", await Refused(file with { Game = file.Game with { PropertiesHash = "sha256:none", GameRules = "warhammer-40k" } }));
        Assert.Contains("no events", await Refused(file with { Events = [] }));
        Assert.Contains("missing a part", await Refused(file with { Game = file.Game with { Name = null! } }));
        Assert.Contains("out of order", await Refused(file with { Events = [file.Events[1], file.Events[0]] }));
        var bad = new StringContent("{ not json", Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PostAsync("/v1/games/import", bad)).StatusCode);
    }

    [Fact]
    public void Remap_swaps_ids_as_values_and_as_keys_and_nothing_else()
    {
        Guid from = Guid.CreateVersion7(), to = Guid.CreateVersion7(), other = Guid.CreateVersion7();
        var json = JsonDocument.Parse($$"""{"a":"{{from}}","b":["{{from}}","{{other}}"],"{{from}}":{"n":1},"c":"x{{from}}"}""").RootElement;
        var swapped = GameImportPlan.Remap(json, new Dictionary<Guid, Guid> { [from] = to });
        Assert.Equal($$"""{"a":"{{to}}","b":["{{to}}","{{other}}"],"{{to}}":{"n":1},"c":"x{{from}}"}""", swapped);
    }

    [Fact]
    public void Only_the_import_route_takes_a_large_body()
    {
        var ctx = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        ctx.Request.Method = "POST";
        ctx.Request.Path = GameArchiveEndpoints.ImportPath;
        Assert.Equal(BodySizeLimit.ImportMaxBytes, BodySizeLimit.Limit(ctx.Request));
        ctx.Request.Path = "/v1/games";
        Assert.Equal(BodySizeLimit.MaxBytes, BodySizeLimit.Limit(ctx.Request));
    }
}
