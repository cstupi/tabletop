using Tabletop.Content;
using Tabletop.Management.Content.Armies;
using Tabletop.Management.Content.Assets;
using Tabletop.Management.Games;
using Tabletop.Management.Http;
using Tabletop.Protocol;

namespace Tabletop.Management.Tests.Contracts;

public abstract partial class RepositoryContract
{
    [Fact]
    public async Task Game_create_needs_a_known_set_and_seats_the_creator()
    {
        var hash = await NewProperties("age-of-fantasy");
        var creator = await NewAccount("Clay");
        Assert.Null(await Games.Create(creator, GameRequest("sha256:contract-unknown")));
        var game = (await Games.Create(creator, GameRequest(hash, "Friday") with { SchedulerShape = SchedulerShape.AlternatingActivation, Enforcement = Enforcement.Strict, WaitsBetweenSteps = true }))!;
        Assert.Equal(("Friday", GameStatus.Lobby, creator, "age-of-fantasy", hash, SchedulerShape.AlternatingActivation, Enforcement.Strict, true),
            (game.Name, game.Status, game.CreatedBy, game.GameRules, game.PropertiesHash, game.SchedulerShape, game.Enforcement, game.WaitsBetweenSteps));
        Assert.Equal([(creator, "Clay", (Guid?)null, (Guid?)null)], game.Participants.Select(p => (p.AccountId, p.Name, p.TeamId, p.ArmyId)));
        Assert.Empty(game.Teams);
        Assert.Equal(game.RngSeed, (await Games.Get(game.Id))!.RngSeed);
        Assert.Empty((await Games.Get(game.Id))!.OptionalRules);                                           // the column default: the core game
        Assert.NotEqual(game.RngSeed, (await Games.Create(creator, GameRequest(hash)))!.RngSeed);
        Assert.True(await Games.IsCreator(game.Id, creator));
        Assert.True(await Games.IsParticipant(game.Id, creator));
    }

    [Fact]
    public async Task Game_list_pages_descending_by_id_before_the_cursor_with_participant_names_in_join_order()
    {
        var hash = await NewProperties();
        var (a, b) = (await NewAccount("A"), await NewAccount("B"));
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++) ids.Add((await Games.Create(a, GameRequest(hash, $"g{i}")))!.Id);
        ids.Sort();
        await Games.Join(ids[0], b);

        var newest = await Games.List(new Keyset(2, null), b);
        Assert.Equal([ids[2], ids[1]], newest.Select(g => g.Id));
        Assert.All(newest, g => Assert.False(g.Joined));
        var older = await Games.List(new Keyset(2, ids[1]), b);
        Assert.Equal(ids[0], older[0].Id);
        var summary = (await Games.List(new Keyset(1, ids[1]), b))[0];
        Assert.Equal((2, GameStatus.Lobby, a, true), (summary.Participants, summary.Status, summary.CreatedBy, summary.Joined));
        Assert.Equal(["A", "B"], summary.ParticipantNames);
    }

    [Fact]
    public async Task Game_list_joined_only_keeps_the_viewers_games_at_any_status()
    {
        var hash = await NewProperties();
        var (a, b) = (await NewAccount("A"), await NewAccount("B"));
        var mine = (await Games.Create(b, GameRequest(hash, "mine")))!.Id;
        var joined = (await Games.Create(a, GameRequest(hash, "joined")))!.Id;
        var other = (await Games.Create(a, GameRequest(hash, "other")))!.Id;
        await Games.Join(joined, b);
        Assert.True(await Games.End(joined));

        var listed = await Games.List(new Keyset(50, null), b, joinedOnly: true);
        Assert.Equal(new[] { joined, mine }.Order().Reverse(), listed.Select(g => g.Id).Where(id => id == mine || id == joined || id == other));
        Assert.All(listed, g => Assert.True(g.Joined));
        Assert.Equal(GameStatus.Ended, listed.Single(g => g.Id == joined).Status);
        Assert.InRange(listed.Single(g => g.Id == joined).EndedAt!.Value, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.Null(listed.Single(g => g.Id == mine).EndedAt);
        Assert.Contains(await Games.List(new Keyset(50, null), b), g => g.Id == other && !g.Joined);
    }

    [Fact]
    public async Task Game_list_counts_teams_ready_and_carries_the_progress_the_game_server_wrote()
    {
        var hash = await NewProperties();
        var (a, b) = (await NewAccount("A"), await NewAccount("B"));
        var game = (await Games.Create(a, GameRequest(hash)))!.Id;
        await Games.Join(game, b);
        var row = (await Games.List(new Keyset(50, null), a)).Single(g => g.Id == game);
        Assert.Equal((0, 0), (row.Teams, row.TeamsReady));
        Assert.Null(row.Progress);

        await SeedTeam(game, a, 1);
        await SeedTeam(game, b, 2);
        var army = SmallArmy();
        await Armies.Insert(a, army);
        await PickArmy(game, a, army.Id);
        row = (await Games.List(new Keyset(50, null), a)).Single(g => g.Id == game);
        Assert.Equal((2, 1), (row.Teams, row.TeamsReady));

        await SeedProgress(game, new GameProgress(3, 2, [b], null));
        Assert.True(new GameProgress(3, 2, [b], null).SameAs((await Games.List(new Keyset(50, null), b)).Single(g => g.Id == game).Progress));
        await SeedProgress(game, new GameProgress(4, null, [], [1]));
        Assert.True(new GameProgress(4, null, [], [1]).SameAs((await Games.List(new Keyset(50, null), b)).Single(g => g.Id == game).Progress));
    }

    [Fact]
    public async Task Game_join_is_one_row_at_any_status_and_the_last_leave_ends_the_game()
    {
        var hash = await NewProperties();
        var (a, b) = (await NewAccount("A"), await NewAccount("B"));
        var game = (await Games.Create(a, GameRequest(hash)))!.Id;
        Assert.Null(await Games.Join(Guid.CreateVersion7(), b));
        Assert.True(await Games.End(game));
        Assert.Equal(GameStatus.Ended, (await Games.Join(game, b))!.Status);
        Assert.Equal(2, (await Games.Join(game, b))!.Participants.Count);

        Assert.True(await Games.Leave(game, a));
        Assert.False(await Games.Leave(game, a));
        Assert.False(await Games.Leave(Guid.CreateVersion7(), a));
        Assert.True(await Games.IsCreator(game, a));
        Assert.False(await Games.IsParticipant(game, a));
        Assert.False(await Games.IsCreator(game, b));
        Assert.True(await Games.Leave(game, b));
        Assert.Empty((await Games.Get(game))!.Participants);
        var lastLeft = (await Games.Create(a, GameRequest(hash)))!.Id;
        await Games.Leave(lastLeft, a);
        Assert.NotNull((await Games.List(new Keyset(50, null), b)).Single(g => g.Id == lastLeft).EndedAt);
    }

    [Fact]
    public async Task Game_leave_keeps_a_seat_whose_army_is_in_play_and_join_takes_it_back()
    {
        var hash = await NewProperties();
        var (a, b) = (await NewAccount("A"), await NewAccount("B"));
        var game = (await Games.Create(a, GameRequest(hash)))!.Id;
        await Games.Join(game, b);
        await SeedTeam(game, b, 1);
        var army = SmallArmy();
        await FreezeArmy(game, b, ArmySnapshot.Of(army, Guid.CreateVersion7()));
        var seat = (await Games.Get(game))!.Participants.Single(p => p.AccountId == b).Id;

        Assert.True(await Games.Leave(game, b));
        Assert.False(await Games.Leave(game, b));
        Assert.False(await Games.IsParticipant(game, b));
        Assert.False((await Games.List(new Keyset(50, null), b)).Single(g => g.Id == game).Joined);
        Assert.DoesNotContain(await Games.List(new Keyset(50, null), b, joinedOnly: true), g => g.Id == game);
        Assert.Equal(1, (await Games.List(new Keyset(50, null), a)).Single(g => g.Id == game).Participants);
        Assert.Contains((await Games.Get(game))!.Participants, p => p.Id == seat);       // the seat and its army stay in the game
        Assert.Equal(GameStatus.Lobby, (await Games.Get(game))!.Status);

        var rejoined = (await Games.Join(game, b))!;
        Assert.Equal([seat], rejoined.Participants.Where(p => p.AccountId == b).Select(p => p.Id));
        Assert.True(await Games.IsParticipant(game, b));

        Assert.True(await Games.Leave(game, b));
        Assert.True(await Games.Leave(game, a));                                          // the last player out ends it; the left seat does not hold it open
        Assert.Equal(GameStatus.Ended, (await Games.Get(game))!.Status);
    }

    [Fact]
    public async Task A_computers_seat_is_ready_is_no_player_and_holds_no_game_open()
    {
        var hash = await NewProperties();
        var (a, b) = (await NewAccount("A"), await NewAccount("B"));
        var game = (await Games.Create(a, GameRequest(hash)))!.Id;
        await SeedComputer(game, 2, "normal");
        var seat = (await Games.Get(game))!.Participants.Single(p => p.Computer is not null);
        Assert.Equal(("normal", "AI · Normal", null, true), (seat.Computer, seat.Name, seat.AccountId, seat.HasArmy));
        var row = (await Games.List(new Keyset(50, null), a)).Single(g => g.Id == game);
        Assert.Equal((1, 1, 1), (row.Participants, row.Teams, row.TeamsReady));
        Assert.Equal(["A", "AI · Normal"], row.ParticipantNames);
        Assert.True(await Games.Leave(game, a));
        Assert.Equal(GameStatus.Ended, (await Games.Get(game))!.Status);

        // Deleting an account: the game it made with the AI alone goes; another's that it was the last player of ends.
        var alone = (await Games.Create(b, GameRequest(hash)))!.Id;
        await SeedComputer(alone, 2, "easy");
        var others = (await Games.Create(a, GameRequest(hash)))!.Id;
        await Games.Join(others, b);
        await SeedComputer(others, 2, "easy");
        Assert.True(await Games.Leave(others, a));
        await Accounts.Delete(b);
        Assert.Null(await Games.Get(alone));
        Assert.Equal(GameStatus.Ended, (await Games.Get(others))!.Status);
    }

    [Fact]
    public async Task Game_last_leave_ends_a_lobby_game_under_concurrent_leaves()
    {
        var hash = await NewProperties();
        var (a, b) = (await NewAccount(), await NewAccount());
        var game = (await Games.Create(a, GameRequest(hash)))!.Id;
        await Games.Join(game, b);
        await Task.WhenAll(Games.Leave(game, a), Games.Leave(game, b));
        Assert.Equal(GameStatus.Ended, (await Games.Get(game))!.Status);
        var other = (await Games.Create(a, GameRequest(hash)))!.Id;
        await Games.Join(other, b);
        await Games.Leave(other, b);
        Assert.Equal(GameStatus.Lobby, (await Games.Get(other))!.Status);
    }

    [Fact]
    public async Task Game_delete_takes_the_participants_and_the_log()
    {
        var hash = await NewProperties();
        var a = await NewAccount();
        var game = (await Games.Create(a, GameRequest(hash)))!.Id;
        await SeedGameEvent(game, 1);
        await SeedGameEvent(game, 2);
        Assert.False(await Games.End(Guid.CreateVersion7()));
        Assert.True(await Games.Delete(game));
        Assert.Null(await Games.Get(game));
        Assert.Equal(0, await GameEventCount(game));
        Assert.False(await Games.Delete(game));
    }

    [Fact]
    public async Task Properties_list_the_newest_set_of_each_catalog_rule_set_newest_first()
    {
        var tag = Guid.NewGuid().ToString("N")[..6];
        var (older, aof, newer, other) = ("sha256:contract-old-" + tag, "sha256:contract-aof-" + tag, "sha256:contract-new-" + tag, "sha256:contract-34-" + tag);
        var now = DateTimeOffset.UtcNow;
        await SeedProperties(older, "Grimdark Future v3.6.0", RuleSets.Gf360Id, now.AddDays(-1));
        await SeedProperties(aof, "Age of Fantasy v3.6.1", RuleSets.Aof36Id, now.AddSeconds(-1));
        await SeedProperties(newer, "Grimdark Future v3.6.1", RuleSets.Gf360Id, now);
        await SeedProperties(other, "GF 3.4", "grimdark-future-3.4", now);
        var listed = (await Games.ListProperties()).Where(p => p.GameRules is RuleSets.Gf360Id or RuleSets.Aof36Id).ToList();
        Assert.Equal([new PropertiesSummary(newer, "Grimdark Future v3.6.1", RuleSets.Gf360Id), new PropertiesSummary(aof, "Age of Fantasy v3.6.1", RuleSets.Aof36Id)], listed);
        Assert.DoesNotContain(await Games.ListProperties(), p => p.RuleSetFacts is null);
        Assert.NotNull(await Games.Create(await NewAccount(), GameRequest(older)));
    }

    [Fact]
    public async Task A_listed_game_carries_its_rule_set_facts()
    {
        var a = await NewAccount();
        var aof = (await Games.Create(a, GameRequest(await NewProperties(RuleSets.Aof36.Id))))!.Id;
        var old = (await Games.Create(a, GameRequest(await NewProperties("grimdark-future-3.4"))))!.Id;
        var listed = (await Games.List(new Keyset(50, null), a)).ToDictionary(g => g.Id);
        Assert.Equal((RuleSets.Aof36.Id, RuleSets.Facts(RuleSets.Aof36.Id)), (listed[aof].GameRules, listed[aof].RuleSetFacts));
        Assert.Equal(("grimdark-future-3.4", (RuleSetFacts?)null), (listed[old].GameRules, listed[old].RuleSetFacts));
        Assert.Equal(RuleSets.Facts(RuleSets.Aof36.Id), (await Games.Get(aof))!.RuleSetFacts);
    }

    [Fact]
    public async Task Properties_flag_the_default_rule_set()
    {
        var old = await NewProperties(RuleSets.Gf351.Id);
        var current = await NewProperties(RuleSets.Default.Id);
        var listed = (await Games.ListProperties()).ToDictionary(p => p.ContentHash);
        Assert.False(listed[old].Default);
        Assert.True(listed[current].Default);
    }

    [Fact]
    public async Task Grantable_effects_are_a_sets_top_level_non_interaction_rows_by_entry_then_ordinal()
    {
        var hash = await NewProperties();
        await SeedCatalogEntry(hash, "Hex", "unit", false, "Target gets -1 to hit once.", true);
        await SeedCatalogEntry(hash, "Growth", "unit", false, "Gets a marker.", true);
        await SeedCatalogEntry(hash, "Fearless", "unit", false, "+1 to morale.", true);
        Guid hexB = Guid.CreateVersion7(), hexA = Guid.CreateVersion7(), growth = Guid.CreateVersion7(), fearless = Guid.CreateVersion7(), child = Guid.CreateVersion7();
        await SeedEffect(hash, "Hex", hexB, 2, "once");
        await SeedEffect(hash, "Hex", hexA, 1, "once");
        await SeedEffect(hash, "Hex", child, 1, "once", parentId: hexA);
        await SeedEffect(hash, "Growth", growth, 1, "marker");
        await SeedEffect(hash, "Fearless", fearless, 1, "interaction");
        Assert.Equal([new GrantableEffect("Growth", growth, "marker"), new GrantableEffect("Hex", hexA, "once"), new GrantableEffect("Hex", hexB, "once")],
            await Games.GrantableEffects(hash));
        Assert.Null(await Games.GrantableEffects("sha256:contract-unknown"));
    }

    [Fact]
    public async Task Rule_texts_are_a_sets_entries_by_name_and_catalog_kinds_read_its_unit_and_model_entries()
    {
        var rules = "contract-rules-" + Guid.NewGuid().ToString("N")[..6];
        var hash = await NewProperties(rules);
        var bare = await NewProperties();
        await SeedCatalogEntry(hash, "Tough", "model", true, "Must take X wounds.", true);
        await SeedCatalogEntry(hash, "AP", "weapon", true, "-X to Defense.", true);
        await SeedCatalogEntry(hash, "Fearless", "unit", false, "+1 to morale.", true);
        await SeedCatalogEntry(hash, "Precise", "model", false, "+1 to hit.", false);
        Assert.Equal([
            new CatalogRuleText("AP", "weapon", true, "-X to Defense.", true),
            new CatalogRuleText("Fearless", "unit", false, "+1 to morale.", true),
            new CatalogRuleText("Precise", "model", false, "+1 to hit.", false),
            new CatalogRuleText("Tough", "model", true, "Must take X wounds.", true),
        ], await Games.RuleTexts(hash));
        Assert.Empty((await Games.RuleTexts(bare))!);
        Assert.Null(await Games.RuleTexts("sha256:contract-unknown"));
        var kinds = await Kinds.For(rules);
        Assert.Equal(new Dictionary<string, PropertyLevel> { ["Tough"] = PropertyLevel.Model, ["Precise"] = PropertyLevel.Model, ["Fearless"] = PropertyLevel.Unit }, kinds);
        Assert.Empty(await Kinds.For("contract-no-such-rules"));
    }

    [Fact]
    public async Task Manifest_is_every_uploaded_asset_in_play_that_a_participant_owns()
    {
        var hash = await NewProperties();
        var (a, b) = (await NewAccount("A"), await NewAccount("B"));
        var game = (await Games.Create(a, GameRequest(hash)))!.Id;
        await Games.Join(game, b);
        async Task<AssetDto> Uploaded(Guid owner, Content.Assets.CreateAssetRequest r) { var x = await Assets.Create(owner, r); await Assets.MarkUploaded(owner, x.Hash); return (await Assets.Get(owner, x.Id))!; }
        var aMesh = await Uploaded(a, Mini(name: "a-mesh"));
        var bMesh = await Uploaded(b, Mini(name: "b-mesh"));
        var texture = await Uploaded(b, Texture());
        var pending = await Assets.Create(a, Mini(name: "pending"));
        await Assets.Patch(b, bMesh.Id, new PatchAssetRequest(null, 2.5, new Tabletop.Geometry.Orientation(90, 0, 0), null));

        var aArmy = SmallArmy();
        await Armies.Insert(a, aArmy);
        await Armies.Patch(a, aArmy.Id, new PatchArmyRequest(null, [new UnitPatch(aArmy.Units[0].Id, aMesh.Id)], [new SlotPatch(aArmy.Units[0].Models[1].Id, pending.Id, false, null, null)]));
        await PickArmy(game, a, aArmy.Id);
        var bArmy = SmallArmy();
        var stranger = await NewAccount("C");
        var strangerMesh = await Uploaded(stranger, Mini(name: "c-mesh"));                // named in play, owned by no participant: never presigned
        var frozen = ArmySnapshot.Of(bArmy with { Units = [bArmy.Units[1] with { Models = [bArmy.Units[1].Models[0] with { AssetId = bMesh.Id },
            bArmy.Units[1].Models[0] with { Id = Guid.CreateVersion7(), AssetId = strangerMesh.Id }] }] }, Guid.CreateVersion7());
        await FreezeArmy(game, b, frozen);
        await SeedGameTable(game, texture.Id);

        var rows = await Games.ManifestAssets(game);
        Assert.Equal(new HashSet<Guid> { aMesh.Id, bMesh.Id, texture.Id }, rows.Select(r => r.AssetId).ToHashSet());
        Assert.Equal(new ManifestRow(bMesh.Id, b, "miniature", bMesh.Hash, IBlobStore.Key(b, bMesh.Hash), 2.5, 90, 0, 0), rows.Single(r => r.AssetId == bMesh.Id));
        Assert.Equal(new ManifestRow(texture.Id, b, "texture", texture.Hash, IBlobStore.Key(b, texture.Hash), 1, 0, 0, 0), rows.Single(r => r.AssetId == texture.Id));
        Assert.Empty(await Games.ManifestAssets((await Games.Create(a, GameRequest(hash)))!.Id));
    }
}
