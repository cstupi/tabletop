using Tabletop.Client.Hud;
using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Theming;
using Tabletop.Protocol;

namespace Tabletop.Client.Panels;

/// <summary>
/// The team columns (spec 2026-11-07-lobby-and-setup-redesign-design.md, TeamColumns): one column per team, then Watching. The lobby's are
/// wide, side by side and wrapping; setup's Teams tool stacks them compact, one a row at the tool panel's full width. A column's Join (setup: its band's +) adds
/// a seat for my account; a row's Move to menu and a row dragged onto another column move it, and my row's Leave team gives its team up; each of my rows
/// holds its army picker.
/// </summary>
public partial class TeamColumnsPanel : MarginContainer
{
    const int NameMinWidth = 64;   // a name or army shrinks to this before it wraps
    readonly bool _compact;
    readonly Container _flow;
    Session _s = null!;
    readonly Dictionary<Guid, Control> _editing = new();
    Action<Guid>? _onPresence; Action? _onTheme;
    IReadOnlyList<ArmyOption>? _options;
    readonly List<(ArmySeat Seat, OptionButton Box)> _pickers = new();

    public TeamColumnsPanel(bool compact)
    {
        _compact = compact;
        if (compact) { _flow = new VBoxContainer(); _flow.AddThemeConstantOverride("separation", Space.S); }
        else { _flow = new HFlowContainer(); _flow.AddThemeConstantOverride("h_separation", Space.L); _flow.AddThemeConstantOverride("v_separation", Space.L); }
        AddChild(_flow);
    }

    /// <summary>A watcher of an inline report: a failed army list goes to the panel that owns the columns.</summary>
    public Action<string>? Report { get; init; }

    public override void _Ready()
    {
        _s = Main.Instance.Session;
        _onTheme = Build; Ui.Changed += _onTheme;
        if (_compact) { _onPresence = _ => ShowEditing(); _s.PresenceChanged += _onPresence; }
        Build();
        Guarded.Run(async () =>
        {
            if (_s.Game is not { } game) return;
            var list = (await _s.Management.ListArmies(null, game.GameRules)).Items;
            if (!IsInstanceValid(this) || _s.Game is null) return;
            _options = LobbyView.ArmyOptions(list);
            FillPickers();
        }, text => Report?.Invoke(text));
    }

    public override void _ExitTree()
    {
        Ui.Changed -= _onTheme;
        if (_onPresence is not null) _s.PresenceChanged -= _onPresence;
    }

    void Build()
    {
        foreach (var c in _flow.GetChildren()) { _flow.RemoveChild(c); c.QueueFree(); }
        _editing.Clear(); _pickers.Clear();
        if (_s.Game is not { } game) return;
        foreach (var column in TeamColumns.Of(game, _s.ParticipantId, _s.IsCreator, _compact, _s.Computers)) _flow.AddChild(Column(column));
        if (_s.IsCreator)
        {
            var add = new Button { Text = _compact ? TeamColumns.AddTeamCompact : TeamColumns.AddTeam,
                TooltipText = "Add a team", CustomMinimumSize = _compact ? new Vector2(0, 0) : new Vector2(220, 160),
                SizeFlagsVertical = _compact ? SizeFlags.ShrinkBegin : SizeFlags.Fill, SizeFlagsHorizontal = _compact ? SizeFlags.ShrinkBegin : SizeFlags.Fill };
            add.Pressed += () => Guarded.Send(_s, LobbyEdits.CreateTeam());
            _flow.AddChild(add);
        }
        FillPickers();
        ShowEditing();
    }

    Control Column(TeamColumn column)
    {
        var box = new ColumnBox(this, column) { CustomMinimumSize = new Vector2(_compact ? 0 : 250, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeStyleboxOverride("panel", Ui.TeamColumn(column.Ordinal));
        var stack = new VBoxContainer(); stack.AddThemeConstantOverride("separation", 0); box.AddChild(stack);
        stack.AddChild(Band(column));
        var body = new MarginContainer();
        foreach (var edge in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" }) body.AddThemeConstantOverride(edge, _compact ? Space.XS : Space.M);
        stack.AddChild(body);
        var rows = new VBoxContainer(); rows.AddThemeConstantOverride("separation", _compact ? Space.XS : Space.S); body.AddChild(rows);
        if (column.Members.Count == 0)
            rows.AddChild(new Label { Text = column.TeamId is null ? "No one" : "No players yet", ThemeTypeVariation = Variation.Dim });
        foreach (var m in column.Members) rows.AddChild(Member(box, column, m));
        // Compact (setup): Join is the band's +.
        if (column.Join is { } join && !_compact)
        {
            var b = new Button { Text = join.Text, Disabled = !join.Enabled, TooltipText = join.Why ?? "", SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
                CustomMinimumSize = new Vector2(column.Computer is null ? 140 : 100, 0) };
            if (join.Edit is { } edit) b.Pressed += () => Guarded.Send(_s, edit);
            rows.AddChild(new Control { CustomMinimumSize = new Vector2(0, Space.XS) });
            var line = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center };
            line.AddThemeConstantOverride("h_separation", Space.S); line.AddThemeConstantOverride("v_separation", Space.S); rows.AddChild(line);
            line.AddChild(b);
            if (column.Computer is { } ai) line.AddChild(AddComputer(_s, ai, TeamColumns.AddComputer));
            if ((join.Why ?? column.Computer?.Why) is { } why) rows.AddChild(Wrapping(why, Variation.Dim));
        }
        return box;
    }

    /// <summary>The header band: the team icon, the title and the state on the team's colour.</summary>
    Control Band(TeamColumn column)
    {
        var band = new PanelContainer { TooltipText = column.StateText }; band.AddThemeStyleboxOverride("panel", Ui.TeamBand(column.Ordinal, _compact));
        var line = new HBoxContainer(); line.AddThemeConstantOverride("separation", Space.S); band.AddChild(line);
        var ink = Ui.OnBand(column.Ordinal);
        line.AddChild(Icon(column.TeamId is null ? "watch" : "team", ink, _compact ? 18 : 28));
        var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; words.AddThemeConstantOverride("separation", 0); line.AddChild(words);
        var title = new Label { Text = column.Title.ToUpperInvariant(), ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        if (!_compact) title.ThemeTypeVariation = Variation.Display;
        title.AddThemeColorOverride("font_color", ink); words.AddChild(title);
        // Compact: the state is an icon after the title, its words the band's tooltip.
        if (_compact)
        {
            if (column.State != ColumnState.Watching) line.AddChild(Icon(column.State == ColumnState.Ready ? "ready" : "warning", ink, 16));
            if (column.TeamId is not null && column.Join is { } join)
            {
                var plus = new Button { Text = TeamColumns.JoinCompact, Flat = true, ThemeTypeVariation = Variation.FlatButton, Disabled = !join.Enabled, TooltipText = join.Why ?? $"{TeamColumns.Join} {column.Title}",
                    FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter };
                foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) plus.AddThemeColorOverride(c, ink);
                if (join.Edit is { } edit) plus.Pressed += () => Guarded.Send(_s, edit);
                line.AddChild(plus);
            }
            if (column.Computer is { } ai)
            {
                var add = AddComputer(_s, ai, TeamColumns.AddComputerCompact);
                add.Flat = true; add.ThemeTypeVariation = Variation.FlatButton; add.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) add.AddThemeColorOverride(c, ink);
                line.AddChild(add);
            }
        }
        else
        {
            var state = new HBoxContainer(); state.AddThemeConstantOverride("separation", Space.XS); words.AddChild(state);
            if (column.State is ColumnState.Ready or ColumnState.NeedsPlayer or ColumnState.NeedsArmy)
                state.AddChild(Icon(column.State == ColumnState.Ready ? "ready" : "warning", ink, 16));
            var text = new Label { Text = column.StateText, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            text.AddThemeColorOverride("font_color", ink); state.AddChild(text);
        }
        return band;
    }

    /// <summary>A player row: the name with its chips, Move to menu and (mine) Leave team, then the army line or my picker. Dragged onto another column, it moves.</summary>
    Control Member(ColumnBox box, TeamColumn column, ColumnMember m)
    {
        var row = new MemberRowBox(box, column, m) { TooltipText = m.Moves.Count > 0 ? "Drag to another column to move" : "" };
        row.AddThemeStyleboxOverride("panel", Ui.MemberRow(m.You));
        var lines = new VBoxContainer(); lines.AddThemeConstantOverride("separation", _compact ? 0 : Space.XS); row.AddChild(lines);
        var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", Space.S); lines.AddChild(top);
        top.AddChild(Icon("player", column.Ordinal > 0 ? Ui.Team(column.Ordinal) : Ui.DimText, _compact ? 16 : 22));
        // Names and armies wrap at spaces and hyphens, a long token mid-word. No overrun trim: Godot gives a wrapping label that trims a minimum
        // height of 1 px, so in a row no taller than its icon it drew no line at all.
        top.AddChild(new Label { Text = m.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(NameMinWidth, 0),
            TooltipText = m.Name, MouseFilter = MouseFilterEnum.Pass });
        var editing = Icon("editing", Ui.Accent, 16); editing.Visible = false; editing.TooltipText = "Editing the table"; editing.MouseFilter = MouseFilterEnum.Pass;
        top.AddChild(editing); _editing[m.ParticipantId] = editing;
        if (m.You && !_compact) top.AddChild(new Label { Text = TeamColumns.You, ThemeTypeVariation = Variation.Accent });   // compact: the lit row says it
        // My own row says Leave team as a button; the moves to other teams (and, for the creator, another player's every move) are a Move to menu.
        var leave = m.You ? m.Moves.FirstOrDefault(x => x.TeamId is null) : null;
        var moves = m.Moves.Where(x => x != leave).ToList();
        if (moves.Count > 0)
        {
            var menu = new MenuButton { Text = TeamColumns.MoveMenu, Flat = true, ThemeTypeVariation = Variation.FlatButton, TooltipText = $"Move {m.Name} to another column", FocusMode = FocusModeEnum.None };
            for (var i = 0; i < moves.Count; i++) menu.GetPopup().AddItem(moves[i].Text, i);
            menu.GetPopup().IdPressed += id => Guarded.Send(_s, moves[(int)id].Edit);
            top.AddChild(menu);
        }
        if (leave is not null)
        {
            var b = new Button { Text = _compact ? TeamColumns.LeaveCompact : TeamColumns.LeaveTeam, TooltipText = TeamColumns.LeaveTip(leave, column.Title), FocusMode = FocusModeEnum.None,
                SizeFlagsVertical = SizeFlags.ShrinkCenter };
            b.Pressed += () => Guarded.Send(_s, leave.Edit);
            top.AddChild(b);
        }
        if (m.Computer is { } computer) foreach (var c in ComputerControls(_s, computer, _compact)) top.AddChild(c);
        // Watching rows name an army only when they have one, or on my row with its picker.
        if (column.TeamId is null && m.Army is null && m.MyArmy is null) return row;
        var army = new HBoxContainer(); army.AddThemeConstantOverride("separation", Space.S); lines.AddChild(army);
        army.AddChild(new Control { CustomMinimumSize = new Vector2(_compact ? 4 : 14, 0) });
        var warn = m.Army is null && m.NoArmyWarns;
        army.AddChild(Icon(m.Army is null ? (warn ? "warning" : "army") : "army", warn ? Ui.Warning : m.Army is null ? Ui.DimText : Ui.Text, _compact ? 14 : 18));
        // My picker: always in the lobby; in setup only while my seat has no army.
        if (m.MyArmy is { } seat && (!_compact || seat.ArmyId is null))
        {
            var picker = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, FitToLongestItem = false, TooltipText = seat.Label,
                CustomMinimumSize = new Vector2(NameMinWidth, 0) };
            picker.AddItem(TeamColumns.NoArmy);
            army.AddChild(picker); _pickers.Add((seat, picker));
        }
        else
            army.AddChild(new Label { Text = m.Army ?? TeamColumns.NoArmy, ThemeTypeVariation = warn ? Variation.Warning : m.Army is null ? Variation.Dim : "",
                SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(NameMinWidth, 0), TooltipText = m.Army ?? "",
                MouseFilter = MouseFilterEnum.Pass });
        return row;
    }

    /// <summary>Add AI: a menu of its levels, disabled with the reason as its tooltip where it may not sit down.</summary>
    internal static MenuButton AddComputer(Session s, ColumnComputer ai, string text)
    {
        var menu = new MenuButton { Text = text, Flat = false, Disabled = ai.Why is not null, TooltipText = ai.Why ?? "", FocusMode = FocusModeEnum.None };
        var levels = ai.Levels;
        for (var i = 0; i < levels.Count; i++) menu.GetPopup().AddItem(levels[i].Text, i);
        menu.GetPopup().IdPressed += id => Guarded.Send(s, levels[(int)id].Edit);
        return menu;
    }

    /// <summary>The AI's row, for the creator: its level, its army's size, and Remove.</summary>
    internal static IEnumerable<Control> ComputerControls(Session s, ComputerRow ai, bool compact)
    {
        var levels = ai.Levels;
        var level = new OptionButton { TooltipText = "Level", FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        foreach (var l in levels) level.AddItem(l.Text);
        level.Select(ai.Offer.Levels.ToList().IndexOf(ai.Level));
        level.ItemSelected += i => Guarded.Send(s, levels[(int)i].Edit);
        yield return level;
        if (ai.Sizes is { Count: > 0 } sizes)
        {
            var size = new OptionButton { TooltipText = "Army size", FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            foreach (var z in sizes) size.AddItem(z.Text);
            size.Select(ai.Large ? 1 : 0);
            size.ItemSelected += i => Guarded.Send(s, sizes[(int)i].Edit);
            yield return size;
        }
        var remove = compact ? HudBits.IconButton("remove", TeamColumns.RemoveComputer) : new Button { Text = TeamColumns.RemoveComputer, FocusMode = FocusModeEnum.None };
        remove.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        remove.Pressed += () => Guarded.Send(s, ai.Remove);
        yield return remove;
    }

    /// <summary>The army list, once it arrives, into every picker on my rows, the picked one selected.</summary>
    void FillPickers()
    {
        if (_options is not { } options) return;
        foreach (var (seat, box) in _pickers)
        {
            if (!IsInstanceValid(box) || box.ItemCount > 1) continue;
            LobbyPanel.AddArmies(box, options);
            if (seat.ArmyId is { } picked) { var at = options.ToList().FindIndex(o => o.Army.Id == picked); if (at >= 0) box.Select(at + 1); }
            box.ItemSelected += i => Guarded.Send(_s, seat.Pick(i == 0 ? null : options[(int)i - 1].Army.Id));
        }
    }

    void ShowEditing()
    {
        if (!_compact) return;
        var editing = TeamColumns.Editing(_s.Others.All);
        foreach (var (id, icon) in _editing) if (IsInstanceValid(icon)) icon.Visible = editing.Contains(id);
    }

    /// <summary>The move a row dropped on a column makes, or null.</summary>
    internal LobbyEdit? DropOn(TeamColumn column, Variant data) =>
        _s.Game is { } game && data.VariantType == Variant.Type.String && Guid.TryParse(data.AsString(), out var row)
            ? TeamColumns.MoveTo(game, _s.ParticipantId, _s.IsCreator, row, column.TeamId) : null;

    internal void Drop(TeamColumn column, Variant data) { if (DropOn(column, data) is { } edit) Guarded.Send(_s, edit); }

    static TextureRect Icon(string name, Color tint, int size) => new()
    {
        Texture = Ui.Icon(name), Modulate = tint, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore,
    };

    static Label Wrapping(string text, string variation) => new() { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, ThemeTypeVariation = variation };
}

/// <summary>A team column: takes a dragged row, lit while one hovers that may land here.</summary>
public partial class ColumnBox : PanelContainer
{
    readonly TeamColumnsPanel _panel = null!; readonly TeamColumn _column = null!;
    bool _lit;
    public ColumnBox() { }
    internal ColumnBox(TeamColumnsPanel panel, TeamColumn column) { _panel = panel; _column = column; }
    public override bool _CanDropData(Vector2 at, Variant data) { var ok = _panel.DropOn(_column, data) is not null; Light(ok); return ok; }
    public override void _DropData(Vector2 at, Variant data) { Light(false); _panel.Drop(_column, data); }
    public override void _Notification(int what) { if (what is (int)NotificationDragEnd or (int)NotificationMouseExit) Light(false); }
    internal void Light(bool on) { if (on == _lit || _column is null) return; _lit = on; AddThemeStyleboxOverride("panel", Ui.TeamColumn(_column.Ordinal, on)); }
}

/// <summary>A player row: dragged when the viewer may move it; a drop over it lands on its column.</summary>
public partial class MemberRowBox : PanelContainer
{
    readonly ColumnBox _box = null!; readonly TeamColumn _column = null!; readonly ColumnMember _member = null!;
    public MemberRowBox() { }
    internal MemberRowBox(ColumnBox box, TeamColumn column, ColumnMember member) { _box = box; _column = column; _member = member; }
    public override Variant _GetDragData(Vector2 at)
    {
        if (_member is null || _member.Moves.Count == 0) return default;
        var preview = new PanelContainer(); preview.AddThemeStyleboxOverride("panel", Ui.TeamColumn(_column.Ordinal));
        preview.AddChild(new Label { Text = _member.Name }); SetDragPreview(preview);
        return _member.ParticipantId.ToString();
    }
    public override bool _CanDropData(Vector2 at, Variant data) => _box is not null && _box._CanDropData(at, data);
    public override void _DropData(Vector2 at, Variant data) => _box?._DropData(at, data);
}
