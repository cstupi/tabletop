using Tabletop.Content;

namespace Tabletop.Protocol.Tests;

public class GameTests
{
    [Fact]
    public void Scheduler_shape_uses_the_hyphenated_wire_names()
    {
        var json = ContentJson.Serialize(SchedulerShape.AlternatingActivation);
        Assert.Equal("\"alternating-activation\"", json);
        Assert.Equal(SchedulerShape.PlayerTurn, ContentJson.Deserialize<SchedulerShape>("\"player-turn\""));
    }

    [Fact]
    public void Location_is_one_of_three_places()
    {
        Location[] all = [new OnTable(new(new(1, 2, 0), new(90))), new OnShelf(), new Inside(Guid.CreateVersion7())];
        Assert.Equal(3, all.Select(l => l.GetType()).Distinct().Count());
    }

    [Fact]
    public void Game_info_never_puts_the_rng_seed_on_the_wire()
    {
        // Every die is a pure function of the seed, so a client that knew it could predict every roll.
        var game = new GameInfo(Guid.CreateVersion7(), "Friday", GameStatus.Lobby, Guid.CreateVersion7(),
            "grimdark-future", "sha256:abc", SchedulerShape.PlayerTurn, Enforcement.Warn, false, -9223372036854775807L, [], []);
        var json = ContentJson.Serialize(game);
        Assert.DoesNotContain("rngSeed", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("9223372036854775807", json);
        Assert.Equal(0L, ContentJson.Deserialize<GameInfo>(json).RngSeed);
        Assert.Equal(0L, ContentJson.Deserialize<GameInfo>(json.Replace("\"teams\"", "\"rngSeed\":42,\"teams\"")).RngSeed);   // a sent one is ignored too
        Assert.DoesNotContain("rngSeed", WireJson.Serialize<SocketMessage>(new GameInfoMessage(game)));
    }

    [Fact]
    public void Game_info_carries_its_optional_rules_and_reads_none_when_absent()
    {
        var game = new GameInfo(Guid.CreateVersion7(), "Friday", GameStatus.Lobby, Guid.CreateVersion7(),
            "grimdark-future", "sha256:abc", SchedulerShape.PlayerTurn, Enforcement.Warn, false, 7, [], [])
        { OptionalRules = new Dictionary<string, string> { ["line_of_sight"] = "hybrid_true" } };
        var json = ContentJson.Serialize(game);
        const string field = ",\"optionalRules\":{\"line_of_sight\":\"hybrid_true\"}";
        Assert.Contains(field, json);
        Assert.Equal("hybrid_true", ContentJson.Deserialize<GameInfo>(json).OptionalRules["line_of_sight"]);
        Assert.Empty(ContentJson.Deserialize<GameInfo>(json.Replace(field, "")).OptionalRules);
    }

    [Fact]
    public void Rule_set_facts_are_computed_on_the_server_and_read_from_the_wire_by_a_client()
    {
        var game = new GameInfo(Guid.CreateVersion7(), "Friday", GameStatus.Lobby, Guid.CreateVersion7(),
            "age-of-fantasy-3.6", "sha256:abc", SchedulerShape.PlayerTurn, Enforcement.Warn, false, 7, [], []);
        var json = ContentJson.Serialize(game);
        Assert.Contains("\"ruleSetFacts\":{\"id\":\"age-of-fantasy-3.6\",\"gameSystem\":\"age-of-fantasy\",\"edition\":\"3.6\",\"displayName\":\"Age of Fantasy 3.6\"}", json);
        Assert.Equal("Age of Fantasy 3.6 (server)", ContentJson.Deserialize<GameInfo>(json.Replace("Age of Fantasy 3.6", "Age of Fantasy 3.6 (server)")).RuleSetFacts!.DisplayName);
        var unknownHere = json.Replace("\"gameRules\":\"age-of-fantasy-3.6\"", "\"gameRules\":\"age-of-fantasy-3.7\"").Replace("\"id\":\"age-of-fantasy-3.6\"", "\"id\":\"age-of-fantasy-3.7\"");
        Assert.Equal("age-of-fantasy-3.7", ContentJson.Deserialize<GameInfo>(unknownHere).RuleSetFacts!.Id);   // a rule set the client's catalog lacks
        Assert.Equal(game, ContentJson.Deserialize<GameInfo>(json) with { RngSeed = game.RngSeed, Teams = game.Teams, Participants = game.Participants, OptionalRules = game.OptionalRules });
        Assert.Null((game with { GameRules = "grimdark-future-3.4" }).RuleSetFacts);
    }

    [Fact]
    public void Welcome_carries_the_rulesets_option_catalog()
    {
        var catalog = new RulesOptionCatalog(
            [new RulesOption("line_of_sight", "Line of sight method", [new RulesOptionValue("core", "Core"), new RulesOptionValue("hybrid_true", "Hybrid True Line of Sight")], "core")],
            [new RulesPreset("Core rules", new Dictionary<string, string>(), null)]);
        var back = (Welcome)WireJson.Deserialize(WireJson.Serialize(new Welcome(Guid.CreateVersion7(), Samples.Game) { Options = catalog }));
        Assert.Equal(("line_of_sight", "Line of sight method", 2, "Core rules"), (back.Options.Options[0].Key, back.Options.Options[0].Label, back.Options.Options[0].Values.Count, back.Options.Presets[0].Name));
        Assert.Empty(((Welcome)WireJson.Deserialize(WireJson.Serialize(new Welcome(Guid.CreateVersion7(), Samples.Game)))).Options.Options);
    }

    [Fact]
    public void An_options_and_its_values_descriptions_round_trip_and_read_empty_when_absent()
    {
        var catalog = new RulesOptionCatalog(
            [new RulesOption("melee_separation", "Melee separation", [new RulesOptionValue("on", "Separate units by 1\"", "The charger moves back 1\".")], "on", "Whether units step apart.")], []);
        var json = WireJson.Serialize(new RulesOptionsMessage(catalog));
        var back = ((RulesOptionsMessage)WireJson.Deserialize(json)).Options.Options[0];
        Assert.Equal(("Whether units step apart.", "The charger moves back 1\"."), (back.Description, back.Values[0].Description));
        var old = ((RulesOptionsMessage)WireJson.Deserialize(json.Replace(",\"description\":\"Whether units step apart.\"", "").Replace(",\"description\":\"The charger moves back 1\\u0022.\"", ""))).Options.Options[0];
        Assert.Equal(("", ""), (old.Description, old.Values[0].Description));
    }

    [Fact]
    public void A_game_with_no_computer_reads_on_the_wire_as_it_did_before_there_was_one()
    {
        var id = Guid.CreateVersion7();
        Assert.Equal($"{{\"id\":\"{id}\",\"name\":\"Ann\"}}", ContentJson.Serialize(new Participant(id, null, "Ann", null, null)));
        Assert.DoesNotContain("reason", WireJson.Serialize(new CommandMessage(id, new AnswerAsk(id, new Passed()))));
        Assert.DoesNotContain("reason", WireJson.Serialize(new EventsMessage([new GameEvent(1, null, new AskAnswered(id, id, new Passed(), false), null)])));
        Assert.DoesNotContain("computers", WireJson.Serialize(new Welcome(id, Samples.Game)));
        Assert.Null(((Welcome)WireJson.Deserialize(WireJson.Serialize(new Welcome(id, Samples.Game)))).Computers);
    }

    [Fact]
    public void A_computers_seat_round_trips_and_brings_an_army()
    {
        var seat = new Participant(Guid.CreateVersion7(), null, "AI · Medium", Samples.Team2, null) { Computer = "medium" };
        var json = ContentJson.Serialize(seat);
        Assert.Contains("\"computer\":\"medium\"", json);
        Assert.DoesNotContain("hasArmy", json);
        var back = ContentJson.Deserialize<Participant>(json);
        Assert.Equal(("medium", true, false), (back.Computer, back.HasArmy, back.Left));
    }

    [Theory]
    [InlineData("grimdark-future-3.6", SchedulerShape.AlternatingActivation, 2, null)]
    [InlineData("grimdark-future", SchedulerShape.AlternatingActivation, 2, "Needs Grimdark Future 3.6")]
    [InlineData("age-of-fantasy-3.6", SchedulerShape.AlternatingActivation, 2, "Needs Grimdark Future 3.6")]
    [InlineData("grimdark-future-3.6", SchedulerShape.PlayerTurn, 2, "Needs alternating activation")]
    [InlineData("grimdark-future-3.6", SchedulerShape.AlternatingActivation, 3, "Needs two teams")]
    [InlineData("grimdark-future-3.6", SchedulerShape.AlternatingActivation, 1, "Needs two teams")]
    public void A_computer_sits_where_its_offer_plays(string rules, SchedulerShape shape, int teams, string? problem)
    {
        var offer = new ComputerOffer(["easy", "medium"], "grimdark-future-3.6", "Grimdark Future 3.6", [new("Battle Brothers", "Balanced", 1000)]);
        var game = Samples.Game with { GameRules = rules, SchedulerShape = shape, Teams = Enumerable.Range(1, teams).Select(n => new Team(n == 1 ? Samples.Team1 : Guid.CreateVersion7(), n)).ToList() };
        Assert.Equal(problem, ComputerSeats.Problem(game, offer));
    }

    /// <summary>The same cases stand in viewer/tests/teamColumns.test.ts: both clients name the army the server seats.</summary>
    [Theory]
    [InlineData("019a0000-0000-7000-8000-000000000000", "A"), InlineData("019a0000-0000-7000-8000-000000000005", "C")]
    [InlineData("019a0000-0000-7000-8000-0123ffffffff", "A"), InlineData("019a0000-0000-7000-8000-ffff80000000", "C")]
    public void A_seats_army_is_drawn_by_its_id(string seat, string army)
    {
        ComputerOffer Of(params string[] names) => new(["easy"], "rules", "Rules", [.. names.Select(n => new ComputerArmy(n, "Balanced", 1000))]);
        Assert.Equal(army, ComputerSeats.ArmyOf(Of("A", "B", "C"), Guid.Parse(seat))!.Name);
        Assert.Null(ComputerSeats.ArmyOf(Of(), Guid.Parse(seat)));
    }

    [Fact]
    public void A_large_seats_army_is_the_same_one_at_the_large_points()
    {
        var offer = new ComputerOffer(["easy"], "rules", "Rules", [new("A", "Balanced", 1000)]) { LargePoints = 2000 };
        var seat = new Participant(Guid.CreateVersion7(), null, "AI", null, null) { Computer = "easy" };
        Assert.Equal(1000, ComputerSeats.ArmyOf(offer, seat)!.Points);
        Assert.Equal(new ComputerArmy("A", "Balanced", 2000), ComputerSeats.ArmyOf(offer, seat with { ComputerLarge = true }));
        Assert.Equal(1000, ComputerSeats.ArmyOf(offer with { LargePoints = null }, seat with { ComputerLarge = true })!.Points);
        Assert.DoesNotContain("computerLarge", ContentJson.Serialize(seat));
        Assert.True(ContentJson.Deserialize<Participant>(ContentJson.Serialize(seat with { ComputerLarge = true })).ComputerLarge);
    }

    [Fact]
    public void Version_check_constants() => Assert.Equal((6, 426), (ProtocolVersion.Current, ProtocolVersion.UpgradeRequiredStatusCode));
}
