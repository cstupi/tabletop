using Godot; using Tabletop.Client.Core; using Tabletop.Client.Hud; using Tabletop.Client.Theming; using Tabletop.Protocol;
namespace Tabletop.Client.Table;

/// <summary>A row of icons over each unit (UnitMarkers): activated (a success-green badge: the check, or the Hold bars for a unit that didn't move) and conditions (fatigued as a badge, UnitMarkers.ConditionBadges), a text chip only over the selected or hovered unit; wounds and tokens are per model (ModelMarkNodes).
/// Hidden at table level (End), behind the camera, and where a nearer row already stands (MarkerDeclutter). A focused row is scaled to the name label's
/// text and stands beside the hovered unit's name (UnitMarkers.BesideName), else over the unit. Over a placement's ghosts, the terrain it would stand in
/// (TableView.Standing, terrain standing spec) as the same badges, always shown and kept clear of the rows; the card gives the words. Its CanvasLayer
/// inherits no theme, so it sets its own.</summary>
public partial class UnitMarkerNodes : Control
{
    Session _s = null!; TableView _view = null!; TableInput _input = null!; Guid? _hovered;
    /// <summary>Per unit, the icons its row draws, where it stands, and the row: a render rebuilds only a row whose icons changed.</summary>
    readonly Dictionary<Guid, (IReadOnlyList<MarkerIcon> Icons, Vector3 At, HBoxContainer Row, bool Focus)> _rows = new();
    readonly List<PlacedMarker> _placed = new();
    Action<RenderCause>? _onFrame; Action? _onTheme, _onSelection, _onStanding; Action<Guid?>? _onHover;
    HBoxContainer? _preview; Vector3 _previewAt; HoverLabels? _labels;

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

    /// <summary>The placement's preview, made again from TableView.Standing: a badge per effect the ghosts would stand in, none when they would stand in
    /// none. What it would leave, cover short of its count and open ground are the card's lines (StandingPreview.Lines).</summary>
    void ShowPreview()
    {
        _preview?.QueueFree(); _preview = null;
        if (_view?.Standing is not { } view || view.Chips.Where(c => c.Kind == StandingKind.Gains && Ui.Icon(c.Icon) is not null).ToList() is not { Count: > 0 } gains) return;
        _preview = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (var c in gains) _preview.AddChild(TerrainBadge(c.Icon, c.Colour, c.Text));
        AddChild(_preview);
        _previewAt = WorldFrame.ToGodot(view.Anchor) + Vector3.Up * 0.8f;
    }

    /// <summary>An icon in the dark ink on a badge of its colour (Ui.TerrainBadge): a terrain effect's TerrainEffects colour or a condition's
    /// UnitMarkers.ConditionBadges fill, its word the tooltip.</summary>
    static Control TerrainBadge(string key, Rgba fill, string word)
    {
        var chip = new PanelContainer { TooltipText = word, MouseFilter = MouseFilterEnum.Ignore };
        chip.AddThemeStyleboxOverride("panel", Ui.TerrainBadge(fill));
        var icon = HudBits.Icon(key, Ui.Of(UnitMarkers.BadgeInk), UnitMarkers.TerrainIconSize, word); icon.MouseFilter = MouseFilterEnum.Ignore; chip.AddChild(icon);
        return chip;
    }

    void Render()
    {
        if (_s.Projection is not { } p) { Clear(); return; }
        var seen = new HashSet<Guid>();
        Guid[] focus = [.. new[] { _input.Selected?.PieceId, _hovered }.OfType<Guid>()];
        foreach (var m in UnitMarkers.Of(p, c => Ui.Icon(c) is not null, focus, _s.Standing, _s.TerrainWords, Ui.Current.Success, _s.ActivationMoveCondition))
        {
            seen.Add(m.UnitId);
            var at = WorldFrame.ToGodot(m.Anchor) + Vector3.Up * 0.6f;
            if (_rows.TryGetValue(m.UnitId, out var drawn) && drawn.Icons.SequenceEqual(m.Icons)) { _rows[m.UnitId] = drawn with { At = at, Focus = m.Focus }; continue; }
            drawn.Row?.QueueFree();
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            foreach (var i in m.Icons)
            {
                var c = i.Key is { } k && Ui.Icon(k) is not null ? i.Tint is { } tint ? TerrainBadge(k, tint, i.Text) : Roster.Icon(k) : Roster.Chip(i.Text);
                c.MouseFilter = MouseFilterEnum.Ignore; row.AddChild(c);
            }
            AddChild(row); _rows[m.UnitId] = (m.Icons, at, row, m.Focus);
        }
        foreach (var gone in _rows.Keys.Where(k => !seen.Contains(k)).ToList()) { _rows[gone].Row.QueueFree(); _rows.Remove(gone); }
    }

    public override void _Process(double delta)
    {
        var cam = _view.Camera; var level = CameraFocus.TableLevel(cam.Pitch); var eye = cam.GlobalPosition;
        var labels = Labels(); var line = labels?.NameLineHeight();
        _placed.Clear();
        // The preview first, as a row in focus: always drawn, and no other row stands over it.
        if (_preview is { } ghosts)
        {
            ghosts.Visible = !level && !cam.IsPositionBehind(_previewAt);
            var k = line is { } l ? UnitMarkers.ScaleTo(l, ghosts.Size.Y) : 1; ghosts.Scale = new Vector2(k, k);
            ghosts.Position = cam.UnprojectPosition(_previewAt) - new Vector2(ghosts.Size.X * k / 2, ghosts.Size.Y * k);
            if (ghosts.Visible) _placed.Add(new PlacedMarker(Guid.Empty, new HudRect(ghosts.Position.X, ghosts.Position.Y, ghosts.Size.X * k, ghosts.Size.Y * k), 0, true));
        }
        foreach (var (unit, (_, at, row, focus)) in _rows)
        {
            if (level || cam.IsPositionBehind(at)) { row.Visible = false; continue; }
            var over = cam.UnprojectPosition(at);
            if (focus && labels?.ShownNameLine(unit) is { } name)   // beside the hovered unit's name, as tall as its text
            {
                var (x, y, k) = UnitMarkers.BesideName(name, row.Size.Y, Space.S);
                row.Scale = new Vector2(k, k); row.Position = new Vector2(x, y);
            }
            else
            {
                var k = focus && line is { } l ? UnitMarkers.ScaleTo(l, row.Size.Y) : 1;   // a focused row keeps the name's size
                row.Scale = new Vector2(k, k); row.Position = new Vector2(over.X - row.Size.X * k / 2, over.Y - row.Size.Y * k);
            }
            _placed.Add(new PlacedMarker(unit, new HudRect(row.Position.X, row.Position.Y, row.Size.X * row.Scale.X, row.Size.Y * row.Scale.Y), eye.DistanceTo(at), focus));
        }
        var shown = MarkerDeclutter.Shown(_placed);
        foreach (var m in _placed) if (m.UnitId != Guid.Empty) _rows[m.UnitId].Row.Visible = shown.Contains(m.UnitId);
    }
}
