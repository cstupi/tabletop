using Tabletop.Client.Core; using Tabletop.Content; using Tabletop.Content.Tests; using Tabletop.Geometry; using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

public class ShotScriptTests
{
    const string Head = "account standing-demo\ngame 01a2816a-ec3f-77bc-8e15-c499f528b9be\n";
    static readonly Guid GameId = Guid.Parse("01a2816a-ec3f-77bc-8e15-c499f528b9be");

    static IReadOnlyList<ScriptStep> Steps(string body)
    {
        var parsed = ShotScript.Parse(Head + body);
        Assert.True(parsed.Ok, string.Join("\n", parsed.Errors));
        return parsed.Steps.Skip(2).ToList();
    }

    static IReadOnlyList<string> Errors(string text) { var parsed = ShotScript.Parse(text); Assert.Empty(parsed.Steps); return parsed.Errors; }

    [Fact]
    public void Every_step_reads_with_its_line_and_comments_and_blanks_are_skipped()
    {
        var all = ShotScript.Parse(Head + """

            # the hover shot
            window 1600x1000
            focus "Battle Brothers"      # the unit
            focus 46.7 -2
            zoom 16
            hover "Battle Brothers"
            click "Veterans"
            key Enter
            place 46.7 44.71
            wait 0.5
            shot bb-hover
            shot bb_2.crop around "Battle Brothers" 420x240
            drag "Battle Brothers" 40 -1.5
            drop
            """).Steps;
        Assert.Equal([new AccountStep(1, "standing-demo"), new GameStep(2, GameId)], all.Take(2));
        Assert.Equal(new ScriptStep[]
        {
            new WindowStep(5, 1600, 1000), new FocusUnitStep(6, "Battle Brothers"), new FocusPointStep(7, 46.7, -2), new ZoomStep(8, 16),
            new HoverStep(9, "Battle Brothers"), new ClickStep(10, "Veterans"), new KeyStep(11, "Enter"), new PlaceStep(12, 46.7, 44.71),
            new WaitStep(13, 0.5), new ShotStep(14, "bb-hover"), new ShotStep(15, "bb_2.crop", "Battle Brothers", 420, 240),
            new DragStep(16, "Battle Brothers", 40, -1.5), new DropStep(17),
        }, all.Skip(2));
    }

    [Fact]
    public void A_hash_inside_a_unit_name_is_part_of_the_name()
    {
        Assert.Equal([new HoverStep(3, "Squad #2")], Steps("hover \"Squad #2\" # and a comment"));
    }

    [Fact]
    public void Account_comes_first_and_game_right_after_once_each()
    {
        Assert.Contains("the script starts with one `account <name>` line", Errors("game 01a2816a-ec3f-77bc-8e15-c499f528b9be\nshot a"));
        Assert.Contains("`game <id>` comes once, right after `account`", Errors("account a\nshot a"));
        Assert.Contains("`game <id>` comes once, right after `account`", Errors(Head + "game 01a2816a-ec3f-77bc-8e15-c499f528b9be"));
        Assert.Contains("the script starts with one `account <name>` line", Errors(Head + "account b"));
        Assert.NotEmpty(Errors(""));
    }

    [Fact]
    public void Every_bad_line_is_named_and_nothing_runs()
    {
        var errors = Errors(Head + """
            jump 3
            window 1600
            focus Battle
            zoom -4
            hover Battle
            place 1
            wait soon
            shot "named"
            shot a around Battle 10x10
            shot a around "Battle" 0x10
            hover "open
            game nope
            drag Battle 1 2
            drag "Battle" 1
            drop 3
            """);
        Assert.Equal([
            "line 3: no step `jump`",
            "line 4: `1600` is not a size <w>x<h>",
            "line 5: `focus` takes a \"unit\" or a point <x> <y>",
            "line 6: `-4` is not above zero",
            "line 7: `hover \"<unit>\"`",
            "line 8: `place` takes a point <x> <y>",
            "line 9: `soon` is not a number",
            "line 10: `shot` takes a name of letters, digits, '.', '-' and '_'",
            "line 11: `shot <name>` or `shot <name> around \"<unit>\" <w>x<h>`",
            "line 12: `0x10` is not a size <w>x<h>",
            "line 13: a quote is not closed",
            "line 14: `game` takes a game id",                  // a line that does not read is not a second game
            "line 15: `drag` takes a \"unit\" and a point <x> <y>",
            "line 16: `drag` takes a \"unit\" and a point <x> <y>",
            "line 17: `drop` takes nothing",
        ], errors);
    }

    [Fact]
    public void A_unit_is_found_by_its_roster_name_and_a_missing_or_shared_name_is_an_error()
    {
        var p = TableUx.After(TableUx.Deploy);
        Assert.Equal((TableUx.Squad.Id, (string?)null), ShotScript.FindUnit(p, TableUx.Game, "Squad"));
        Assert.Equal((null, "no unit named \"Knights\""), ShotScript.FindUnit(p, TableUx.Game, "Knights"));
        Assert.Equal((null, "no unit named \"squad\""), ShotScript.FindUnit(p, TableUx.Game, "squad"));   // the roster's name, as written
    }

    [Fact]
    public void A_name_two_units_share_is_an_error_naming_their_teams()
    {
        static Unit Named(string name) => new(Guid.CreateVersion7(), 1, name, new Dictionary<string, string>(), [],
            [new ModelSlot(Guid.CreateVersion7(), 1, "M1", new Dictionary<string, string>(), [], Base.Circle(1), 1.5, null, [])]);
        static ArmyInPlay Of(Guid participant, Unit unit) => new(participant, ArmySnapshot.Of(new Army(Guid.CreateVersion7(), "A", "grimdark-future", "x", [unit]), Guid.CreateVersion7()));
        var p = new EventApplier(new Board(TableStateTests.Sample(), [Of(TableUx.P1, Named("Brothers")), Of(TableUx.P2, Named("Brothers"))]), TableUx.Game).Projection;
        Assert.Equal((null, "2 units are named \"Brothers\" (Team 1, Team 2)"), ShotScript.FindUnit(p, TableUx.Game, "Brothers"));
    }
}
