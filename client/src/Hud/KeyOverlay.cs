using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Table;
using Tabletop.Client.Theming;
using Tabletop.Protocol;

namespace Tabletop.Client.Hud;

/// <summary>
/// Centre: the keys (UX redesign part 2 → Key overlay, KeyOverlayView): the open Ask's keys first, then Camera, Measure and Table, as key caps
/// in captioned groups. F1 or ? opens and closes it, as does <see cref="Request"/> (the decision card's ⌨); any other key closes it.
/// </summary>
public partial class KeyOverlay : PanelContainer
{
    /// <summary>Opens the overlay from a control (the decision card's ⌨).</summary>
    public static void Request() => Requested?.Invoke();
    static event Action? Requested;

    Session _s = null!;
    readonly HBoxContainer _columns = new();
    readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    /// <summary>The decision card's actions with their keys (DecisionBox.Actions), listed first under the open Ask.</summary>
    public Func<IReadOnlyList<CardAction>>? Actions;
    Action? _onRequest, _onTheme;

    public void Bind(Session session, TableView view, TableInput input)
    {
        _s = session;
        SetAnchorsAndOffsetsPreset(LayoutPreset.Center, LayoutPresetMode.Minsize);
        GrowHorizontal = GrowDirection.Both; GrowVertical = GrowDirection.Both;
        Visible = false; MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", Ui.FloatingPanel());
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", Space.M); AddChild(box);
        var title = new HBoxContainer(); title.AddThemeConstantOverride("separation", Space.S); box.AddChild(title);
        title.AddChild(HudBits.Icon("key", Ui.Accent, 28));
        title.AddChild(new Label { Text = "KEYS", ThemeTypeVariation = Variation.Display, VerticalAlignment = VerticalAlignment.Center });
        _columns.AddThemeConstantOverride("separation", Space.XL); _scroll.AddChild(_columns); box.AddChild(_scroll);
        _onRequest = () => { if (IsInsideTree()) Open(); }; Requested += _onRequest;
        _onTheme = () => { AddThemeStyleboxOverride("panel", Ui.FloatingPanel()); if (Visible) Open(); }; Ui.Changed += _onTheme;
    }

    public override void _ExitTree() { Requested -= _onRequest; Ui.Changed -= _onTheme; }

    void Open() { Build(); Visible = true; ResetSize(); SetAnchorsAndOffsetsPreset(LayoutPreset.Center, LayoutPresetMode.Minsize); }

    /// <summary>The groups for the Ask open now, a column each side by side, or in as many as the window is wide enough for
    /// (KeyOverlayView.Pack); a list taller than the window scrolls.</summary>
    void Build()
    {
        AskMode? mode = null; string? title = null;
        if (_s.Projection is { } p && _s.Game is { } game && !_s.IsWatching && AskViewModel.Mine(p, game, _s.MyTeamId) is { } mine) { mode = mine.Mode; title = mine.Ask.Prompt; }
        var groups = KeyOverlayView.Of(mode, title, mode is null ? [] : Actions?.Invoke() ?? []);
        var room = GetParentAreaSize() - new Vector2(2 * HudFrame.M, 2 * HudFrame.M);
        for (var n = groups.Count; n > 0; n--)
        {
            Fill(KeyOverlayView.Pack(groups, n), mode is null ? null : groups[0]);
            FitHeight(room.Y);
            if (GetCombinedMinimumSize().X <= room.X) break;
        }
    }

    void Fill(IReadOnlyList<IReadOnlyList<KeyGroup>> columns, KeyGroup? now)
    {
        foreach (var c in _columns.GetChildren()) { _columns.RemoveChild(c); c.QueueFree(); }
        foreach (var groups in columns)
        {
            var column = new VBoxContainer(); column.AddThemeConstantOverride("separation", Space.L); _columns.AddChild(column);
            foreach (var g in groups) column.AddChild(Group(g, now: g == now));
        }
    }

    /// <summary>The list as tall as its columns, or as the window leaves, and then with a scroll bar.</summary>
    void FitHeight(float room)
    {
        var height = _columns.GetCombinedMinimumSize().Y;
        _scroll.CustomMinimumSize = new Vector2(0, height);
        var over = GetCombinedMinimumSize().Y - room;
        _scroll.VerticalScrollMode = over > 0 ? ScrollContainer.ScrollMode.Reserve : ScrollContainer.ScrollMode.Disabled;
        if (over > 0) _scroll.CustomMinimumSize = new Vector2(0, height - over);
    }

    static Control Group(KeyGroup g, bool now)
    {
        var box = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin }; box.AddThemeConstantOverride("separation", Space.S);
        var head = new HBoxContainer(); head.AddThemeConstantOverride("separation", Space.S); box.AddChild(head);
        head.AddChild(HudBits.Icon(g.Icon, now ? Ui.Accent : Ui.DimText, 20));
        head.AddChild(new Label { Text = g.Title.ToUpperInvariant(), ThemeTypeVariation = now ? Variation.Accent : Variation.Dim, VerticalAlignment = VerticalAlignment.Center });
        var grid = new GridContainer { Columns = 2 }; grid.AddThemeConstantOverride("h_separation", Space.M); grid.AddThemeConstantOverride("v_separation", Space.S); box.AddChild(grid);
        foreach (var row in g.Rows)
        {
            var keys = HudBits.KeyCaps(row.Keys); keys.Alignment = BoxContainer.AlignmentMode.End; grid.AddChild(keys);
            grid.AddChild(new Label { Text = row.Does, VerticalAlignment = VerticalAlignment.Center });
        }
        return box;
    }

    public override void _Input(InputEvent e)
    {
        if (IntentOf(e, GetViewport()) == Intent.KeyOverlay) { if (Visible) Visible = false; else Open(); GetViewport().SetInputAsHandled(); }
        else if (Visible && e is InputEventKey { Pressed: true, Echo: false }) { Visible = false; GetViewport().SetInputAsHandled(); }
    }

    /// <summary>A key press to its intent. HotKey carries the Godot names, so the keycode converts by name. Nothing while a
    /// text field has focus: a menu's number prompt or a spin box takes its own digits and Enter.</summary>
    public static Intent? IntentOf(InputEvent e, Viewport viewport) =>
        e is InputEventKey { Pressed: true, Echo: false } k && viewport.GuiGetFocusOwner() is not (LineEdit or TextEdit)
            && Enum.TryParse<HotKey>(k.Keycode.ToString(), out var key) && Enum.IsDefined(key) ? Hotkeys.Of(key, k.ShiftPressed, k.CtrlPressed) : null;
}
