using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Tabletop.Content;
using Tabletop.Management.Content.Armies;
using Tabletop.Management.Content.Assets;
using Tabletop.Management.Content.Layouts;
using Tabletop.Management.Games;
using Tabletop.Management.Identity;
using Tabletop.Protocol;

namespace Tabletop.Management.Tests;

public class AccountTests : IClassFixture<ManagementFactory>
{
    private readonly ManagementFactory _f;
    public AccountTests(ManagementFactory f) => _f = f;

    [Fact]
    public async Task Rename()
    {
        var id = Guid.CreateVersion7();
        var c = await _f.AuthenticatedClient(id, "Old");
        Assert.Equal(new AccountRow(id, "New"), await c.PatchJson<AccountRow>("/v1/account", new RenameRequest("New")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await c.PatchAsJsonAsync("/v1/account", new RenameRequest("  "), ContentJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await c.PatchAsJsonAsync("/v1/account", new RenameRequest(new string('n', 65)), ContentJson.Options)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await c.PatchAsJsonAsync("/v1/account", new RenameRequest("ev\u202Eil"), ContentJson.Options)).StatusCode);
        Assert.Equal("New", (await c.GetJson<AccountRow>("/v1/account")).Name);
    }

    [Fact]
    public async Task Deletion_removes_content_blobs_and_the_stytch_user_keeps_seats_in_play_and_passes_on_the_games_it_created()
    {
        var rows = _f.Rows;
        rows.SeedProperties("sha256:del", "GF", "grimdark-future");
        var (meId, otherId) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var me = await _f.AuthenticatedClient(meId, "Me"); var other = await _f.AuthenticatedClient(otherId, "Other");
        _f.Stytch.Users["me@example.com"] = new FakeStytch.User { Email = "me@example.com", ExternalId = meId.ToString() };

        var glb = TestGlb.Build((3, null, true));
        var created = await me.PostJson<CreateAssetResponse>("/v1/assets", new CreateAssetRequest("m", AssetKind.Miniature, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(glb)), glb.Length, "model/gltf-binary", 1, new(0, 0, 0), Tabletop.Geometry.Base.Circle(1.26)));
        using (var http = _f.Blobs.Client()) await http.PutAsync(created.UploadUrl, new ByteArrayContent(glb) { Headers = { ContentType = new("model/gltf-binary") } });
        await me.PostJson<ConfirmResponse>($"/v1/assets/{created.Asset.Id}/confirm", new { });
        var army = await me.PostJson<Army>("/v1/armies/import", new ImportRequest("c2-6YsWRH3py"));
        await me.PostJson<FolderDto>("/v1/folders", new FolderRequest("F", null));
        await me.PostJson<TableState>("/v1/layouts", LayoutTests.Sample());
        var mine = await me.PostJson<GameInfo>("/v1/games", new CreateGameRequest("Mine", "sha256:del", SchedulerShape.PlayerTurn, Enforcement.Warn, false));
        var passed = await me.PostJson<GameInfo>("/v1/games", new CreateGameRequest("Passed", "sha256:del", SchedulerShape.PlayerTurn, Enforcement.Warn, false));
        await other.PostJson<GameInfo>($"/v1/games/{passed.Id}/join", new { });
        var theirs = await other.PostJson<GameInfo>("/v1/games", new CreateGameRequest("Theirs", "sha256:del", SchedulerShape.PlayerTurn, Enforcement.Warn, false));
        await me.PostJson<GameInfo>($"/v1/games/{theirs.Id}/join", new { });
        rows.SeedTeam(theirs.Id, otherId, 1);
        rows.SeedTeam(theirs.Id, meId, 2);
        rows.FreezeArmy(theirs.Id, otherId, ArmySnapshot.Of(army, Guid.CreateVersion7()));
        rows.FreezeArmy(theirs.Id, meId, ArmySnapshot.Of(army, Guid.CreateVersion7()));
        rows.SeedGameEvent(mine.Id, 1);
        rows.SeedGameEvent(theirs.Id, 1);

        Assert.Equal(HttpStatusCode.NoContent, (await me.DeleteAsync("/v1/account")).StatusCode);

        lock (rows.Gate)
        {
            Assert.False(rows.Accounts.ContainsKey(meId));
            Assert.DoesNotContain(rows.Assets.Values, a => a.Owner == meId);
            Assert.DoesNotContain(rows.Blobs.Keys, b => b.Owner == meId);
            Assert.DoesNotContain(rows.Armies.Values, a => a.Owner == meId);
            Assert.DoesNotContain(rows.Folders.Values, f => f.Owner == meId);
            Assert.DoesNotContain(rows.Layouts.Values, l => l.Owner == meId);
            Assert.DoesNotContain(mine.Id, rows.Games.Keys);                                  // no other participant
            Assert.DoesNotContain(rows.GameEvents, e => e.GameId == mine.Id);
            Assert.Equal(otherId, rows.Games[passed.Id].CreatedBy);
            Assert.Contains(rows.GameEvents, e => e.GameId == theirs.Id);
            var seat = Assert.Single(rows.Participants, p => p.GameId == theirs.Id && p.AccountId is null);
            Assert.True(seat is { Left: true, Name: "Me", Snapshot: not null });
            Assert.DoesNotContain(rows.Participants, p => p.AccountId == meId);
        }
        var game = await other.GetJson<GameInfo>($"/v1/games/{theirs.Id}");
        Assert.Contains(game.Participants, p => p is { AccountId: null, Name: "Me" });
        Assert.Null(await _f.Blobs.Size(IBlobStore.Key(meId, created.Asset.Hash)));
        Assert.Contains(meId.ToString(), _f.Stytch.Deleted);
        var unauth = await me.GetAsync("/v1/account");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);
        Assert.Equal("application/problem+json", unauth.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_failed_stytch_delete_deletes_nothing_and_a_missing_stytch_user_does_not_stop_the_delete()
    {
        _f.Rows.SeedProperties("sha256:del-stytch", "GF", "grimdark-future");
        var meId = Guid.CreateVersion7();
        var me = await _f.AuthenticatedClient(meId, "Me");
        _f.Stytch.Users["stytch-fail@example.com"] = new FakeStytch.User { Email = "stytch-fail@example.com", ExternalId = meId.ToString() };
        var mine = await me.PostJson<GameInfo>("/v1/games", new CreateGameRequest("Mine", "sha256:del-stytch", SchedulerShape.PlayerTurn, Enforcement.Warn, false));

        _f.Stytch.Break = ($"/v1/users/{meId}", 503, "<html>Bad Gateway</html>");
        Assert.Equal(HttpStatusCode.BadGateway, (await me.DeleteAsync("/v1/account")).StatusCode);
        lock (_f.Rows.Gate)
        {
            Assert.True(_f.Rows.Accounts.ContainsKey(meId));
            Assert.Contains(mine.Id, _f.Rows.Games.Keys);
        }

        _f.Stytch.Users.Remove("stytch-fail@example.com");                                   // already gone at Stytch: 404
        Assert.Equal(HttpStatusCode.NoContent, (await me.DeleteAsync("/v1/account")).StatusCode);
        lock (_f.Rows.Gate)
        {
            Assert.False(_f.Rows.Accounts.ContainsKey(meId));
            Assert.DoesNotContain(mine.Id, _f.Rows.Games.Keys);
        }
    }
}
