using Tabletop.Client.Core;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;

namespace Tabletop.Client.Tests;

public class LobbyViewTests
{
    static readonly Guid Me = Guid.CreateVersion7(), Other = Guid.CreateVersion7();

    static GameInfo Lobby(Guid? myTeam, Guid? otherTeam, Guid? myArmy = null) => Samples.Game with
    {
        Status = GameStatus.Lobby,
        Participants = [new Participant(Me, Guid.CreateVersion7(), "Clay", myTeam, myArmy), new Participant(Other, Guid.CreateVersion7(), "Ana", otherTeam, null)],
    };

    /// <summary>The GET /v1/properties rows the pickers read: each system's served set, and GF 3.5 not served.</summary>
    static readonly IReadOnlyList<PropertiesSummary> Sets =
    [
        new("sha256:a", "Grimdark Future v3.5.1", "grimdark-future", false, "grimdark-future", "3.5", "Grimdark Future 3.5", Served: false),
        new("sha256:b", "Grimdark Future v3.6.0", "grimdark-future-3.6", true, "grimdark-future", "3.6", "Grimdark Future 3.6", Served: true),
        new("sha256:c", "Age of Fantasy v3.6.1", "age-of-fantasy-3.6", false, "age-of-fantasy", "3.6", "Age of Fantasy 3.6", Served: true),
    ];

    static readonly GameInfo Gf36 = Samples.Game with { GameRules = "grimdark-future-3.6", GameSystem = "grimdark-future", Edition = "3.6", DisplayName = "Grimdark Future 3.6" };

    static ArmySummary Army(string name, string system, string edition, string displayName) => new(Guid.CreateVersion7(), name, system, "x", 1, 1, edition, displayName);

    [Fact]
    public void Army_label_is_name_and_display_name()
    {
        Assert.Equal("Orcs (Grimdark Future 3.6)", LobbyView.ArmyLabel(Army("Orcs", "grimdark-future", "3.6", "Grimdark Future 3.6")));
    }

    [Fact]
    public void Matching_army_is_selectable()
    {
        var option = Assert.Single(LobbyView.ArmyOptions(Gf36, [Army("Elves", "grimdark-future", "3.6", "Grimdark Future 3.6")], Sets));
        Assert.True(option.Enabled);
        Assert.Equal("Elves (Grimdark Future 3.6)", option.Text);
    }

    [Fact]
    public void Army_of_another_system_is_disabled_with_reason()
    {
        var elves = Army("Elves", "grimdark-future", "3.6", "Grimdark Future 3.6"); var dwarves = Army("Dwarves", "age-of-fantasy", "3.6", "Age of Fantasy 3.6");
        var options = LobbyView.ArmyOptions(Gf36, [dwarves, elves], Sets);
        Assert.Equal([(elves.Id, (string?)null), (dwarves.Id, "Age of Fantasy 3.6 list; this game plays Grimdark Future 3.6")], options.Select(o => (o.Army.Id, o.DisabledReason)));
        Assert.Equal("Dwarves (Age of Fantasy 3.6) · Age of Fantasy 3.6 list; this game plays Grimdark Future 3.6", options[1].Text);
    }

    [Fact]
    public void Unserved_edition_adds_reimport()
    {
        var option = Assert.Single(LobbyView.ArmyOptions(Gf36, [Army("Orcs", "grimdark-future", "3.5", "Grimdark Future 3.5")], Sets));
        Assert.Equal("Grimdark Future 3.5 list; this game plays Grimdark Future 3.6; re-import it from Army Forge", option.DisabledReason);
    }

    [Fact]
    public void An_unserved_army_of_another_system_than_the_game_has_no_reimport()
    {
        var aof = Samples.Game with { GameRules = "age-of-fantasy-3.6", GameSystem = "age-of-fantasy", Edition = "3.6", DisplayName = "Age of Fantasy 3.6" };
        var option = Assert.Single(LobbyView.ArmyOptions(aof, [Army("Orcs", "grimdark-future", "3.5", "Grimdark Future 3.5")], Sets));
        Assert.Equal("Grimdark Future 3.5 list; this game plays Age of Fantasy 3.6", option.DisabledReason);
    }

    [Fact]
    public void A_served_army_in_an_older_edition_game_is_disabled_without_reimport()
    {
        var gf35 = Samples.Game with { GameSystem = "grimdark-future", Edition = "3.5", DisplayName = "Grimdark Future 3.5" };
        var option = Assert.Single(LobbyView.ArmyOptions(gf35, [Army("Elves", "grimdark-future", "3.6", "Grimdark Future 3.6")], Sets));
        Assert.Equal("Grimdark Future 3.6 list; this game plays Grimdark Future 3.5", option.DisabledReason);
    }

    [Fact]
    public void A_game_without_rule_set_facts_disables_nothing()
    {
        Assert.True(Assert.Single(LobbyView.ArmyOptions(Samples.Game, [Army("Dwarves", "age-of-fantasy", "3.6", "Age of Fantasy 3.6")], Sets)).Enabled);
    }

    /// <summary>Self-play: one account on both teams, a row per team, an army picker per team.</summary>
    [Fact]
    public void One_account_on_both_teams_picks_an_army_for_each()
    {
        var account = Guid.CreateVersion7(); var second = Guid.CreateVersion7(); var army = Guid.CreateVersion7();
        var game = Samples.Game with { Status = GameStatus.Lobby, Participants =
            [new Participant(Me, account, "Clay", Samples.Team1, army), new Participant(second, account, "Clay", Samples.Team2, null)] };
        var armies = LobbyView.Armies(game, Me);
        Assert.Equal([("Your army for Team 1", (Guid?)army), ("Your army for Team 2", null)], armies.Select(a => (a.Label, a.ArmyId)));
        Assert.Equal(new PickArmy(army, Samples.Team2), armies[1].Pick(army));
        Assert.Equal([new ArmySeat(null, "Your army", null)], LobbyView.Armies(Lobby(null, null), Me));
    }

    [Fact]
    public void End_setup_counts_the_pieces_off_the_table_in_table_words()
    {
        var table = Tabletop.Content.Tests.TableStateTests.Sample();
        var piece = table.Terrain[0];
        Tabletop.Content.TableState With(params (double X, double Y)[] at) =>
            table with { Terrain = at.Select(p => piece with { Id = Guid.CreateVersion7(), Position = new Tabletop.Geometry.Point3(p.X, p.Y, 0) }).ToList() };
        Assert.Equal("End setup", LobbyView.EndSetupText(null));
        Assert.Equal("End setup", LobbyView.EndSetupText(With((72, 48), (10, 10))));      // the edge is on the table
        Assert.Equal("End setup (1 piece off the table will be removed)", LobbyView.EndSetupText(With((76, 4), (10, 10))));
        Assert.Equal("End setup (3 pieces off the table will be removed)", LobbyView.EndSetupText(With((76, 4), (-1, 4), (10, 49))));
    }

    /// <summary>Rulebook p.50 Team Games: two players on a side, each with their own army picker.</summary>
    [Fact]
    public void Two_players_on_one_team_each_pick_their_own_army()
    {
        var game = Lobby(Samples.Team1, Samples.Team1);
        Assert.Equal([new ArmySeat(Samples.Team1, "Your army", null)], LobbyView.Armies(game, Me));
        Assert.Equal([new ArmySeat(Samples.Team1, "Your army", null)], LobbyView.Armies(game, Other));
    }
}
