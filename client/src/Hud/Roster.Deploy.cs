using Godot; using Tabletop.Client.Core; using Tabletop.Client.Theming; using Tabletop.Protocol;
using Projection = Tabletop.Protocol.Projection;
namespace Tabletop.Client.Hud;

/// <summary>The roster during deployment (spec 2026-12-22-deployment-panel-design.md): per team, mine first, its band with what it has left to
/// place, then every unit in one list by name. A row never moves and its columns never shift: a state dot, the name, the state in words, then
/// Place and ⋯ in columns my team always keeps, filled only where the row has them. Place picks the unit at my open deploy Ask (the decision
/// box draws no card for it); ⋯ opens the roster menu (set aside, return, put in or take out of a transport). Built again only when
/// DeploymentModel.Key, the selection or the menus change.</summary>
public partial class Roster
{
    /// <summary>Place on a row: the unit my open deploy Ask picks.</summary>
    public event Action<Guid>? DeployPicked;
    string? _deployKey;

    /// <summary>Draws the deployment panel and returns true while DeploymentView is active; leaving it clears the panel for the roster.</summary>
    bool RenderDeploy(Projection p, GameInfo game)
    {
        if (!DeploymentView.Active(p)) { if (_deployKey is not null) { _deployKey = null; Clear(); } return false; }
        var m = DeploymentView.Of(p, game, _s.Log, _s.MyTeamIds, _s.IsWatching, _s.SetAsideRules);
        var menus = string.Join(",", m.Teams.Where(t => t.Mine).SelectMany(t => t.Rows)
            .Where(r => !_s.IsWatching && HasMenu?.Invoke(r.UnitId) == true).Select(r => r.UnitId));
        var key = $"{m.Key}#{_collapsed}#{_selected}#{menus}#{Ui.Current.Id}";
        if (key == _deployKey) return true;
        if (_deployKey is null) _drawn = null;                                     // the roster's own rows go
        _deployKey = key;
        Clear(); _drawn = null;
        // A flat ground under the list: the panel material's lines would otherwise cut through rows at heights of their own.
        var ground = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        ground.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Ui.Of(Ui.Current.Panel) with { A = 1 } });
        var into = new VBoxContainer(); into.AddThemeConstantOverride("separation", 0); ground.AddChild(into);
        _list.AddChild(ground);
        for (var i = 0; i < m.Teams.Count; i++) Section(m.Teams[i], menus, into, i == 0);
        return true;
    }

    // The panel's grid. Fills (the team band, a lit row) share one edge on each side; every text and control inside them sits S in from it, so
    // band text, dots, names and the action columns share one left and one right line. Rows touch; S under a band, L between teams.
    void Section(DeployTeam team, string menus, VBoxContainer into, bool first)
    {
        if (!first) into.AddChild(Gap(Space.L));
        var band = new PanelContainer(); band.AddThemeStyleboxOverride("panel", Ui.TeamBand(team.Ordinal, compact: true));
        var name = new Label { Text = team.Name.ToUpperInvariant() + (team.Mine ? " · YOU" : "") }; name.AddThemeColorOverride("font_color", Ui.OnBand(team.Ordinal));
        var head = new HBoxContainer(); head.AddThemeConstantOverride("separation", Space.S); band.AddChild(head);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill; name.VerticalAlignment = VerticalAlignment.Center; head.AddChild(name);
        var left = new Label { Text = team.Left == 0 ? "all placed" : $"{team.Left} to place", VerticalAlignment = VerticalAlignment.Center };
        left.AddThemeColorOverride("font_color", Ui.OnBand(team.Ordinal)); head.AddChild(left);
        var chevron = new Button { Text = _collapsed ? "›" : "⌄", Flat = true, ThemeTypeVariation = Variation.FlatButton, FocusMode = FocusModeEnum.None,
            TooltipText = _collapsed ? "Show the units" : "Hide the units", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        chevron.AddThemeColorOverride("font_color", Ui.OnBand(team.Ordinal)); chevron.AddThemeColorOverride("font_hover_color", Ui.OnBand(team.Ordinal));
        chevron.AddThemeStyleboxOverride("normal", new StyleBoxEmpty()); chevron.AddThemeStyleboxOverride("hover", new StyleBoxEmpty()); chevron.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        chevron.Pressed += Collapse; head.AddChild(chevron);
        into.AddChild(band);
        if (_collapsed) return;
        into.AddChild(Gap(Space.S));
        // My team keeps both action columns on every row from the first frame to the last, my turn or not, so nothing shifts as Place comes and goes.
        var columns = team.Mine && !_s.IsWatching;
        foreach (var row in team.Rows) into.AddChild(DeployRowControl(row, columns && menus.Contains(row.UnitId.ToString()), columns));
    }

    static Control Gap(int height) => new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>A unit's row: flat, S across and XS down inside, lit at its left edge while in hand or selected. A state dot, the name (dim once
    /// placed or put away) over its state in words in the state's colour, then my team's Place and ⋯ columns. A click selects the unit, a
    /// right-click opens its menu.</summary>
    Control DeployRowControl(DeployRow row, bool menu, bool columns)
    {
        var lit = row.InHand || row.UnitId == _selected;
        var edge = new StyleBoxFlat { BgColor = Ui.Accent with { A = lit ? 0.12f : 0 }, BorderColor = Ui.Accent, BorderWidthLeft = lit ? 3 : 0 };
        edge.ContentMarginLeft = edge.ContentMarginRight = Space.S; edge.ContentMarginTop = edge.ContentMarginBottom = Space.XS;
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, TooltipText = row.Name };
        box.AddThemeStyleboxOverride("panel", edge);
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; line.AddThemeConstantOverride("separation", Space.S); box.AddChild(line);
        line.AddChild(Dot(row));
        // Two lines on every row, the name over its state, so no name is cut for the state and every row stands as tall as the next.
        var text = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill }; text.AddThemeConstantOverride("separation", 0);
        var name = new Label { Text = row.Name, MouseFilter = MouseFilterEnum.Ignore, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ThemeTypeVariation = row.State == DeployGroup.ToPlace ? "" : Variation.Dim };
        text.AddChild(name);
        var words = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; words.AddThemeConstantOverride("separation", Space.S);
        foreach (var chip in row.Chips) words.AddChild(Word(chip));
        text.AddChild(words);
        line.AddChild(text);
        var unit = row.UnitId;
        if (columns)
        {
            var place = RowButton("Place", "Place this unit", accent: true);
            place.Pressed += () => DeployPicked?.Invoke(unit);
            line.AddChild(Slot(place, row.CanPlace));
            var more = RowButton("⋯", "Set aside, transport", accent: false);
            more.Pressed += () => UnitMenuRequested?.Invoke(unit, more.GlobalPosition + new Vector2(more.Size.X, 0));
            line.AddChild(Slot(more, menu));
        }
        box.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } b) return;
            if (b.ButtonIndex == MouseButton.Left) UnitPicked?.Invoke(unit);
            else if (b.ButtonIndex == MouseButton.Right && menu) UnitMenuRequested?.Invoke(unit, b.GlobalPosition);
        };
        return box;
    }

    /// <summary>The state's colour: the accent while in hand, success once placed or aboard, warning set aside, chrome in reserve, the text's
    /// still to place.</summary>
    static Color StateColour(DeployRow row) => row.InHand ? Ui.Accent : row.State switch
    {
        DeployGroup.Placed or DeployGroup.InTransport => Ui.Of(Ui.Current.Success),
        DeployGroup.SetAside => Ui.Of(Ui.Current.Warning),
        DeployGroup.Reserve => Ui.Of(Ui.Current.Chrome),
        _ => Ui.Text,
    };

    /// <summary>The row's state at a glance, in one fixed column: a ring still to place, a solid dot otherwise, in the state's colour.</summary>
    static Control Dot(DeployRow row)
    {
        var colour = StateColour(row);
        var solid = row.InHand || row.State != DeployGroup.ToPlace;
        var face = new StyleBoxFlat { BgColor = solid ? colour : colour with { A = 0 }, BorderColor = colour with { A = solid ? 1 : 0.6f }, CornerDetail = 16 };
        face.SetCornerRadiusAll(DotSize); face.SetBorderWidthAll(2);
        var dot = new Panel { CustomMinimumSize = new Vector2(DotSize, DotSize), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        dot.AddThemeStyleboxOverride("panel", face);
        return dot;
    }

    const int DotSize = 12;

    /// <summary>A state in words: plain text at the small size, its kind's colour lifted toward the text; the rule's text as its tooltip.</summary>
    static Control Word(DeployChip chip)
    {
        var t = Ui.Current;
        var colour = chip.Kind switch
        {
            DeployBadge.BeingPlaced => Ui.Accent,
            DeployBadge.ToPlace => Ui.Text,
            DeployBadge.Placed or DeployBadge.Carrying or DeployBadge.InTransport => Ui.Of(t.Success),
            DeployBadge.SetAside => Ui.Of(t.Warning),
            _ => Ui.DimText,
        };
        var label = new Label { Text = chip.Text, TooltipText = chip.Tip,
            MouseFilter = chip.Tip.Length > 0 ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_color", chip.Kind == DeployBadge.ToPlace ? Ui.DimText : colour.Lerp(Ui.Text, 0.3f));
        label.AddThemeFontSizeOverride("font_size", BadgeSize);
        return label;
    }

    /// <summary>A row's action: a compact button exactly a badge's height, the accent's tint for Place, the chrome's for the menu; brighter under the
    /// pointer and pressed.</summary>
    static Button RowButton(string text, string tip, bool accent)
    {
        var colour = accent ? Ui.Accent : Ui.Text;   // Place in the accent; the menu quiet, its face only under the pointer
        StyleBoxFlat Face(float fill)
        {
            var f = new StyleBoxFlat { BgColor = colour with { A = accent ? fill : fill * 0.5f }, BorderColor = colour with { A = 0.8f }, CornerDetail = 4 };
            f.SetBorderWidthAll(accent ? 1 : 0); f.SetCornerRadiusAll(4);
            f.ContentMarginLeft = f.ContentMarginRight = Space.S; f.ContentMarginTop = f.ContentMarginBottom = 0;   // the height is BadgeHeight's
            return f;
        }
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter, TooltipText = tip,
            CustomMinimumSize = new Vector2(0, BadgeHeight) };
        b.AddThemeStyleboxOverride("normal", Face(accent ? 0.16f : 0)); b.AddThemeStyleboxOverride("hover", Face(0.3f)); b.AddThemeStyleboxOverride("pressed", Face(0.42f)); b.AddThemeStyleboxOverride("disabled", Face(0)); b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        var ink = accent ? colour.Lerp(Ui.Text, 0.4f) : Ui.DimText;
        foreach (var k in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_disabled_color" }) b.AddThemeColorOverride(k, ink);
        b.AddThemeFontSizeOverride("font_size", BadgeSize);
        return b;
    }

    /// <summary>An action column: the button, or the same button unseen and inert where the row has no such action.</summary>
    static Control Slot(Button b, bool shown)
    {
        if (shown) return b;
        b.Disabled = true; b.MouseFilter = MouseFilterEnum.Ignore; b.Modulate = HudBits.Plain with { A = 0 }; b.TooltipText = "";   // its exact width, unseen
        return b;
    }

    /// <summary>A badge's text two points under the body's, so a badge sits inside the line of its unit's name.</summary>
    static float BadgeHeight => Ui.Theme.GetFont("font", "Label").GetHeight(BadgeSize) + 2 * Space.XS;

    static int BadgeSize => Math.Max(1, Ui.Current.Body.Size - 2);
}
