using Godot; using Tabletop.Client.Core; using Tabletop.Client.Hud; using Tabletop.Client.Theming; using Tabletop.Protocol;
namespace Tabletop.Client.Table;

/// <summary>A row of icons over each unit (UnitMarkers): activated and conditions, a text chip only over the selected or hovered unit; wounds and tokens are per model (ModelMarkNodes).
/// Hidden at table level (End), behind the camera, and where a nearer row already stands (MarkerDeclutter). Over a placement's ghosts, the terrain preview
/// (TableView.Standing, terrain standing spec) as a panel of chips, always shown and kept clear of the rows. Its CanvasLayer inherits no theme, so it sets its own.</summary>
public partial class UnitMarkerNodes : Control
{
    Session _s = null!; TableView _view = null!; TableInput _input = null!; Guid? _hovered;
    /// <summary>Per unit, the icons its row draws, where it stands, and the row: a render rebuilds only a row whose icons changed.</summary>
    readonly Dictionary<Guid, (IReadOnlyList<MarkerIcon> Icons, Vector3 At, HBoxContainer Row, bool Focus)> _rows = new();
    readonly List<PlacedMarker> _placed = new();
    Action<RenderCause>? _onFrame; Action? _onTheme, _onSelection, _onStanding; Action<Guid?>? _onHover;
    PanelContainer? _preview; Vector3 _previewAt; HoverLabels? _labels;

    HoverLabels? Labels()
    {
        if (_labels is not null && IsInstanceValid(_labels)) return _labels;
        _labels = _view.GetChildren().OfType<HoverLabels>().FirstOrDefault();
        return _labels;
    }

    public void Bind(Session session, TableView view, TableInput input)
    {
        _s = session; _view = view; _input = input; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore;
        _onFrame = c => { if ((c & (RenderCause.Events | RenderCause.Board | RenderCause.Facts)) != 0) Render(); }; _onTheme = () => { Theme = Ui.Theme; Clear(); Render(); };
        _onSelection = Render; _onHover = u => { _hovered = u; Render(); };
        _onStanding = ShowPreview;
        session.Frame.Render += _onFrame; Ui.Changed += _onTheme; input.SelectionChanged += _onSelection; input.HoveredUnitChanged += _onHover; view.StandingChanged += _onStanding; _onTheme();
    }
    public override void _ExitTree()
    {
        Ui.Changed -= _onTheme;
        if (_input is not null) { _input.SelectionChanged -= _onSelection; _input.HoveredUnitChanged -= _onHover; }
        if (_view is not null) _view.StandingChanged -= _onStanding;
        if (_s is null) return; _s.Frame.Render -= _onFrame;
    }

    /// <summary>A unit's row as drawn this frame, in the table viewport's pixels; null when it has none or it is hidden.</summary>
    public Rect2? RowRect(Guid unit) => _rows.TryGetValue(unit, out var r) && r.Row.Visible ? r.Row.GetRect() : null;

    void Clear() { foreach (var (_, _, row, _) in _rows.Values) row.QueueFree(); _rows.Clear(); ShowPreview(); }

    /// <summary>The placement's preview panel, made again from TableView.Standing: its heading, then a chip per effect, icon and word in the effect's colour
    /// (what it would leave and open ground in the dim colour).</summary>
    void ShowPreview()
    {
        _preview?.QueueFree(); _preview = null;
        if (_view?.Standing is not { } view) return;
        _preview = new PanelContainer { ThemeTypeVariation = Variation.Card, MouseFilter = MouseFilterEnum.Ignore };
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; box.AddThemeConstantOverride("separation", Space.XS); _preview.AddChild(box);
        box.AddChild(new Label { Text = view.Heading, ThemeTypeVariation = Variation.Dim });
        var chips = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; chips.AddThemeConstantOverride("separation", Space.S); box.AddChild(chips);
        foreach (var c in view.Chips)
        {
            var colour = c.Kind == StandingKind.Gains ? Ui.Of(c.Colour) : Ui.DimText;
            var chip = new PanelContainer { ThemeTypeVariation = Variation.Chip, MouseFilter = MouseFilterEnum.Ignore };
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", Space.XS); chip.AddChild(row);
            if (c.Kind != StandingKind.Open && Ui.Icon(c.Icon) is not null) row.AddChild(HudBits.Icon(c.Icon, colour, 18));
            var word = new Label { Text = c.Text }; word.AddThemeColorOverride("font_color", colour); row.AddChild(word);
            chips.AddChild(chip);
        }
        AddChild(_preview);
        _previewAt = WorldFrame.ToGodot(view.Anchor) + Vector3.Up * 0.8f;
    }

    /// <summary>A terrain icon in its effect's colour on the theme's chip box, its word the tooltip.</summary>
    static Control TerrainChip(string key, Color tint, string word)
    {
        var chip = new PanelContainer { ThemeTypeVariation = Variation.Chip, TooltipText = word };
        chip.AddChild(HudBits.Icon(key, tint, UnitMarkers.TerrainIconSize, word));
        return chip;
    }

    void Render()
    {
        if (_s.Projection is not { } p) { Clear(); return; }
        var seen = new HashSet<Guid>();
        Guid[] focus = [.. new[] { _input.Selected?.PieceId, _hovered }.OfType<Guid>()];
        foreach (var m in UnitMarkers.Of(p, c => Ui.Icon(c) is not null, focus, _s.Standing, _s.TerrainWords))
        {
            seen.Add(m.UnitId);
            var at = WorldFrame.ToGodot(m.Anchor) + Vector3.Up * 0.6f;
            if (_rows.TryGetValue(m.UnitId, out var drawn) && drawn.Icons.SequenceEqual(m.Icons)) { _rows[m.UnitId] = drawn with { At = at, Focus = m.Focus }; continue; }
            drawn.Row?.QueueFree();
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            foreach (var i in m.Icons)
            {
                var c = i.Key is { } k && Ui.Icon(k) is not null ? i.Tint is { } tint ? TerrainChip(k, Ui.Of(tint), i.Text) : Roster.Icon(k) : Roster.Chip(i.Text);
                c.MouseFilter = MouseFilterEnum.Ignore; row.AddChild(c);
            }
            AddChild(row); _rows[m.UnitId] = (m.Icons, at, row, m.Focus);
        }
        foreach (var gone in _rows.Keys.Where(k => !seen.Contains(k)).ToList()) { _rows[gone].Row.QueueFree(); _rows.Remove(gone); }
    }

    public override void _Process(double delta)
    {
        var cam = _view.Camera; var level = CameraFocus.TableLevel(cam.Pitch); var eye = cam.GlobalPosition;
        _placed.Clear();
        // The preview first, as a row in focus: always drawn, and no other row stands over it.
        if (_preview is { } panel)
        {
            panel.Visible = !level && !cam.IsPositionBehind(_previewAt);
            panel.Position = cam.UnprojectPosition(_previewAt) - new Vector2(panel.Size.X / 2, panel.Size.Y);
            if (panel.Visible) _placed.Add(new PlacedMarker(Guid.Empty, new HudRect(panel.Position.X, panel.Position.Y, panel.Size.X, panel.Size.Y), 0, true));
        }
        foreach (var (unit, (_, at, row, focus)) in _rows)
        {
            if (level || cam.IsPositionBehind(at)) { row.Visible = false; continue; }
            var over = cam.UnprojectPosition(at);
            var bottom = UnitMarkers.RowBottom(over.Y, Labels()?.ShownNameBox(unit), Space.XS);   // a hovered unit's row clears its name label
            row.Position = new Vector2(over.X - row.Size.X / 2, bottom - row.Size.Y);
            _placed.Add(new PlacedMarker(unit, new HudRect(row.Position.X, row.Position.Y, row.Size.X, row.Size.Y), eye.DistanceTo(at), focus));
        }
        var shown = MarkerDeclutter.Shown(_placed);
        foreach (var m in _placed) if (m.UnitId != Guid.Empty) _rows[m.UnitId].Row.Visible = shown.Contains(m.UnitId);
    }
}
