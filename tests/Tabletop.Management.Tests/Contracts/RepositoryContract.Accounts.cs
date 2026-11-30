using Tabletop.Management.Content.Assets;
using Tabletop.Management.Http;
using Tabletop.Management.Identity;
using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.Management.Tests.Contracts;

public abstract partial class RepositoryContract
{
    [Fact]
    public async Task Account_insert_is_a_no_op_on_an_existing_id_and_rename_reports_a_missing_one()
    {
        var id = await NewAccount("First");
        await Accounts.Insert(id, "Second");
        Assert.Equal(new AccountRow(id, "First"), await Accounts.Get(id));
        Assert.True(await Accounts.Rename(id, "Renamed"));
        Assert.Equal("Renamed", (await Accounts.Get(id))!.Name);
        Assert.False(await Accounts.Rename(Guid.CreateVersion7(), "Nobody"));
        Assert.Null(await Accounts.Get(Guid.CreateVersion7()));
    }

    [Fact]
    public async Task A_username_is_unique_ignoring_case_and_can_be_changed_or_cleared()
    {
        var (a, b) = (await NewAccount("Clay"), await NewAccount("Clay"));
        var name = "clay" + Guid.NewGuid().ToString("N")[..8];
        Assert.Equal(UsernameResult.Set, await Accounts.SetUsername(a, name));
        Assert.Equal(new AccountRow(a, "Clay", name), await Accounts.Get(a));
        Assert.Equal(UsernameResult.Taken, await Accounts.SetUsername(b, name.ToUpperInvariant()));
        Assert.Null((await Accounts.Get(b))!.Username);
        Assert.Equal(UsernameResult.Set, await Accounts.SetUsername(a, name.ToUpperInvariant()));     // the owner changes its case
        Assert.Equal(name.ToUpperInvariant(), (await Accounts.Get(a))!.Username);
        Assert.Equal(UsernameResult.Set, await Accounts.SetUsername(a, null));
        Assert.Equal(UsernameResult.Set, await Accounts.SetUsername(b, name));                        // freed
        Assert.Equal(UsernameResult.Missing, await Accounts.SetUsername(Guid.CreateVersion7(), "nobody" + name));
    }

    [Fact]
    public async Task Account_delete_cascades_its_content_and_participant_rows_and_leaves_others_alone()
    {
        var hash = await NewProperties();
        var (me, other) = (await NewAccount("Me"), await NewAccount("Other"));
        var asset = await Assets.Create(me, Mini());
        var folder = (await Folders.Create(me, new FolderRequest("F", null)))!;
        await Folders.AddAsset(me, folder.Id, asset.Id);
        var army = SmallArmy();
        await Armies.Insert(me, army);
        var layout = await Layouts.Save(me, SmallLayout());
        var theirs = (await Games.Create(other, GameRequest(hash)))!.Id;
        await Games.Join(theirs, me);
        var keys = await Accounts.BlobKeys(me);
        var theirAsset = await Assets.Create(other, Mini());

        await Accounts.Delete(me);

        Assert.Equal([IBlobStore.Key(me, asset.Hash)], keys);
        Assert.Null(await Accounts.Get(me));
        Assert.Null(await Assets.Get(me, asset.Id));
        Assert.Empty(await Assets.List(me, Keyset.Parse(null, null), null));
        Assert.Empty(await Accounts.BlobKeys(me));
        Assert.Empty(await Folders.List(me));
        Assert.Null(await Armies.Get(me, army.Id));
        Assert.Null(await Layouts.Get(me, layout.Id));
        Assert.Equal([other], (await Games.Get(theirs))!.Participants.Select(p => p.AccountId!.Value));   // a lobby seat with no army goes, as /leave
        Assert.NotNull(await Accounts.Get(other));
        Assert.NotNull(await Assets.Get(other, theirAsset.Id));
    }

    [Fact]
    public async Task Account_delete_keeps_its_seats_in_play_by_name_without_the_account_and_marked_left()
    {
        var hash = await NewProperties();
        var (me, other) = (await NewAccount("Me"), await NewAccount("Other"));
        var playing = (await Games.Create(other, GameRequest(hash)))!.Id;
        await Games.Join(playing, me);
        await SeedTeam(playing, other, 1);
        await SeedTeam(playing, me, 2);
        await FreezeArmy(playing, other, ArmySnapshot.Of(SmallArmy("Theirs"), Guid.CreateVersion7()));
        await FreezeArmy(playing, me, ArmySnapshot.Of(SmallArmy("Mine"), Guid.CreateVersion7()));
        var seat = (await Games.Get(playing))!.Participants.Single(p => p.AccountId == me).Id;
        await SeedGameEvent(playing, 1);

        await Accounts.Delete(me);

        Assert.Null(await Accounts.Get(me));
        var game = (await Games.Get(playing))!;
        var kept = Assert.Single(game.Participants, p => p.Id == seat);
        Assert.Equal((null, "Me"), (kept.AccountId, kept.Name));                        // the name is frozen on the seat, the account link cleared
        Assert.Equal(GameStatus.Lobby, game.Status);                                     // the other player is still in: the game goes on
        Assert.Equal(1, await GameEventCount(playing));
        Assert.True(await Games.IsParticipant(playing, other));
        var summary = (await Games.List(new Keyset(50, null), other)).Single(g => g.Id == playing);
        Assert.Equal(1, summary.Participants);                                            // the seat counts as left
        Assert.Equal(["Other"], summary.ParticipantNames);
    }

    [Fact]
    public async Task Account_delete_passes_its_games_to_the_earliest_joined_other_participant_and_deletes_the_ones_it_has_alone()
    {
        var hash = await NewProperties();
        var (me, b, c) = (await NewAccount("Me"), await NewAccount("B"), await NewAccount("C"));
        var alone = (await Games.Create(me, GameRequest(hash)))!.Id;
        await SeedTeam(alone, me, 1);
        await FreezeArmy(alone, me, ArmySnapshot.Of(SmallArmy(), Guid.CreateVersion7()));   // self-play: no other participant
        await SeedGameEvent(alone, 1);
        var shared = (await Games.Create(me, GameRequest(hash)))!.Id;
        await Games.Join(shared, b);
        await Games.Join(shared, c);
        var left = (await Games.Create(me, GameRequest(hash)))!.Id;
        await Games.Join(left, c);
        Assert.True(await Games.Leave(left, me));                                        // created_by me, no participant row of mine
        var outlived = (await Games.Create(me, GameRequest(hash)))!.Id;
        await Games.Join(outlived, b);
        await SeedTeam(outlived, b, 1);
        await FreezeArmy(outlived, b, ArmySnapshot.Of(SmallArmy(), Guid.CreateVersion7()));
        Assert.True(await Games.Leave(outlived, b));                                     // b's seat stays, left; I am the one still in
        var abandoned = (await Games.Create(b, GameRequest(hash)))!.Id;
        await Games.Join(abandoned, me);
        Assert.True(await Games.Leave(abandoned, b));                                    // I am its last participant

        await Accounts.Delete(me);

        Assert.Null(await Games.Get(alone));
        Assert.Equal(0, await GameEventCount(alone));
        Assert.True(await Games.IsCreator(shared, b));
        Assert.Equal(GameStatus.Lobby, (await Games.Get(shared))!.Status);
        Assert.True(await Games.IsCreator(left, c));
        var kept = (await Games.Get(outlived))!;
        Assert.True(await Games.IsCreator(outlived, b));                                 // a left seat is still another participant
        Assert.Equal(GameStatus.Ended, kept.Status);                                     // nobody is left in it
        Assert.Equal(GameStatus.Ended, (await Games.Get(abandoned))!.Status);
        Assert.DoesNotContain((await Games.Get(abandoned))!.Participants, p => p.AccountId is null);   // a lobby seat with no army goes
    }
}
