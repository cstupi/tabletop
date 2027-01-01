using Tabletop.Client.Core;

namespace Tabletop.Client.Tests;

public class KeyOverlayViewTests
{
    [Fact]
    public void With_no_ask_the_overlay_is_camera_measure_and_table()
    {
        Assert.Equal(["Camera", "Measure", "Table"], KeyOverlayView.Of(null, null, []).Select(g => g.Title));
    }

    static readonly IReadOnlyList<CardAction> MoveActions = [new(CardActions.Commit, "Commit", "ready", true, 1), new(CardActions.Stop, "Stop here", "hold", false, 2)];

    /// <summary>The owner, 2026-11-21: "if 1,2,3 decides then users should hit 1 not enter". The card's actions are listed by their numbers.</summary>
    [Fact]
    public void A_move_ask_s_keys_come_first_under_its_title_its_actions_by_number()
    {
        var groups = KeyOverlayView.Of(AskMode.Move, "Advance", MoveActions);
        Assert.Equal("Now · Advance", groups[0].Title);
        Assert.Equal(new KeyRow(["1"], "commit"), groups[0].Rows[0]);
        Assert.Equal(new KeyRow(["2"], "stop here"), groups[0].Rows[1]);
        Assert.Contains(new KeyRow(["Alt"], "place freely"), groups[0].Rows);
        Assert.DoesNotContain(groups[0].Rows, r => r.Keys.Contains("⏎"));
        Assert.DoesNotContain(new KeyRow(["2"], "stop here"), KeyOverlayView.Of(AskMode.Move, "Advance", MoveActions.Take(1).ToList())[0].Rows);
    }

    [Fact]
    public void An_action_with_no_key_is_not_listed()
        => Assert.DoesNotContain(KeyOverlayView.Of(AskMode.Assign, "Shoot", [new(CardActions.Pass, "Pass", "skip", false)])[0].Rows, r => r.Does == "pass");

    [Fact]
    public void Every_open_asks_keys_end_with_T_for_every_enemy_threat_and_the_table_lists_it()
    {
        foreach (var mode in new[] { AskMode.Move, AskMode.PickPieces, AskMode.Choose, AskMode.Assign })
            Assert.Equal(new KeyRow(["T"], "all enemy threats"), KeyOverlayView.Of(mode, "Deploy", [])[0].Rows[^1]);
        Assert.Contains(new KeyRow(["T"], "all enemy threats"), KeyOverlayView.Table(KeyBindings.Default).Rows);
    }

    /// <summary>#159: Tab pings, and Next unit and Previous unit have no key until the player gives them one.</summary>
    [Fact]
    public void The_ping_reads_Tab_and_an_action_with_no_key_has_no_row()
    {
        Assert.Equal(["Tab"], KeyOverlayView.Table(KeyBindings.Default).Rows.Single(r => r.Does == "ping").Keys);
        Assert.DoesNotContain(KeyOverlayView.Camera(KeyBindings.Default).Rows, r => r.Does == "next of mine");
        var bound = KeyBindings.Default.With(Intent.NextUnit, 0, new KeyBinding(HotKey.N, null, false));
        Assert.Equal(["N"], KeyOverlayView.Camera(bound).Rows.Single(r => r.Does == "next of mine").Keys);
    }

    [Fact]
    public void Each_key_the_overlay_names_is_one_the_hotkeys_map()
    {
        // The single-letter caps of Camera, Measure and Table each map to an intent.
        foreach (var row in new[] { KeyOverlayView.Camera(KeyBindings.Default), KeyOverlayView.Measure(KeyBindings.Default), KeyOverlayView.Table(KeyBindings.Default) }.SelectMany(g => g.Rows))
            foreach (var key in row.Keys.Where(k => k.Length == 1 && char.IsAsciiLetterUpper(k[0])))
                Assert.NotNull(KeyBindings.Default.Of(Enum.Parse<HotKey>(key), row.Keys.Contains("⇧"), row.Keys.Contains("Ctrl")));
    }

    static KeyRow R(string does, params string[] keys) => new(keys, does);

    [Fact]
    public void The_default_bindings_give_the_overlay_its_caps()
    {
        Assert.Equal([R("move", "W", "A", "S", "D"), R("orbit", "Q", "E"), R("zoom", "Wheel"), R("top-down", "Home"), R("level", "End"),
            R("to the active unit", "Space")], KeyOverlayView.Camera(KeyBindings.Default).Rows);
        Assert.Equal([R("ruler from the point", "Ctrl"), R("measure tool", "M"), R("2D or 3D", "H"), R("sight check", "L")], KeyOverlayView.Measure(KeyBindings.Default).Rows);
        Assert.Equal([R("range rings", "V"), R("all enemy threats", "T"), R("model hitboxes", "B"), R("terrain hitboxes", "⇧", "B"), R("roster", "R"), R("log", "G"),
            R("undo", "Ctrl", "Z"), R("ping", "Tab"), R("remove (setup)", "Del"), R("copy (setup)", "Ctrl", "C"), R("paste (setup)", "Ctrl", "V"), R("duplicate (setup)", "Ctrl", "D"), R("this overlay", "F1")], KeyOverlayView.Table(KeyBindings.Default).Rows);
        var move = KeyOverlayView.Of(AskMode.Move, "Advance", MoveActions, KeyBindings.Default)[0].Rows;
        Assert.Contains(R("turn each held model", "⇧", "Q", "E"), move);
        Assert.Contains(R("lower or raise held", "PgDn", "PgUp"), move);
    }

    [Fact]
    public void A_rebind_shows_in_the_overlay()
    {
        var keys = KeyBindings.Default.With(Intent.ToggleRangeRings, 0, new KeyBinding(HotKey.J));
        Assert.Contains(R("range rings", "J"), KeyOverlayView.Table(keys).Rows);
        Assert.Contains(R("range rings", "J"), KeyOverlayView.Of(null, null, [], keys)[2].Rows);
    }

    static string[] Packed(IReadOnlyList<KeyGroup> groups, int columns) => [.. KeyOverlayView.Pack(groups, columns).Select(c => string.Join(" / ", c.Select(g => g.Title)))];

    /// <summary>A view too narrow for a column per group stacks the shortest two, so the overlay stays as low as it can (issue #157).</summary>
    [Fact]
    public void Fewer_columns_stack_the_shortest_groups()
    {
        var choose = KeyOverlayView.Of(AskMode.Choose, "Activate", [], KeyBindings.Default);
        Assert.Equal(["Now · Activate", "Camera", "Measure", "Table"], Packed(choose, 4));
        Assert.Equal(["Now · Activate / Measure", "Camera", "Table"], Packed(choose, 3));
        Assert.Equal(["Now · Advance", "Camera / Measure", "Table"], Packed(KeyOverlayView.Of(AskMode.Move, "Advance", MoveActions, KeyBindings.Default), 3));
    }

    [Fact]
    public void Packing_keeps_every_group_once_and_a_column_s_order()
    {
        foreach (var groups in new[] { KeyOverlayView.Of(null, null, []), KeyOverlayView.Of(AskMode.Move, "Advance", MoveActions), KeyOverlayView.Of(AskMode.Choose, "Activate", []) })
            for (var n = 1; n <= groups.Count; n++)
            {
                var columns = KeyOverlayView.Pack(groups, n);
                Assert.Equal(n, columns.Count);
                Assert.Equal(groups.OrderBy(g => g.Title), columns.SelectMany(c => c).OrderBy(g => g.Title));
                Assert.All(columns, c => Assert.Equal(c.OrderBy(g => groups.ToList().IndexOf(g)), c));
            }
    }
}
