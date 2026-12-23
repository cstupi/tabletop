using Godot; using Tabletop.Client.Core; using Tabletop.Client.Theming; using Tabletop.Protocol;
using Projection = Tabletop.Protocol.Projection;
namespace Tabletop.Client.Hud;

/// <summary>The roster during deployment (spec 2026-12-22-deployment-panel-design.md): per team, mine first, its band with what it has left to
/// place, then its units grouped To place / Placed / In a transport / Set aside / Reserve, each group headed with its count and each row
/// carrying its state as words. Place picks the unit at my open deploy Ask (the decision box draws no card for it); ▸ opens the roster menu
/// (set aside, return, put in or take out of a transport). Built again only when DeploymentModel.Key, the selection or the menus change.</summary>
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
        var menus = string.Join(",", m.Teams.Where(t => t.Mine).SelectMany(t => t.Sections).SelectMany(s => s.Rows)
            .Where(r => !_s.IsWatching && HasMenu?.Invoke(r.UnitId) == true).Select(r => r.UnitId));
        var key = $"{m.Key}#{_collapsed}#{_selected}#{menus}#{Ui.Current.Id}";
        if (key == _deployKey) return true;
        if (_deployKey is null) _drawn = null;                                     // the roster's own rows go
        _deployKey = key;
        Clear(); _drawn = null;
        foreach (var team in m.Teams) Section(team, menus);
        return true;
    }

    void Section(DeployTeam team, string menus)
    {
        var band = new PanelContainer(); band.AddThemeStyleboxOverride("panel", Ui.TeamBand(team.Ordinal, compact: true));
        var head = new HBoxContainer(); head.AddThemeConstantOverride("separation", Space.S); band.AddChild(head);
        var ink = Ui.OnBand(team.Ordinal);
        head.AddChild(HudBits.Icon("team", ink, 16));
        Label Ink(string text, bool fill = false) { var l = new Label { Text = text, SizeFlagsHorizontal = fill ? SizeFlags.ExpandFill : SizeFlags.ShrinkBegin }; l.AddThemeColorOverride("font_color", ink); return l; }
        head.AddChild(Ink(team.Name.ToUpperInvariant() + (team.Mine ? " · YOU" : ""), fill: true));
        head.AddChild(Ink(team.Left == 0 ? "all placed" : $"{team.Left} to place"));
        var chevron = new Button { Text = _collapsed ? "›" : "⌄", Flat = true, ThemeTypeVariation = Variation.FlatButton, FocusMode = FocusModeEnum.None, TooltipText = _collapsed ? "Show the units" : "Hide the units" };
        chevron.AddThemeColorOverride("font_color", ink); chevron.AddThemeColorOverride("font_hover_color", ink);
        chevron.Pressed += Collapse; head.AddChild(chevron);
        _list.AddChild(band);
        if (_collapsed) return;
        foreach (var section in team.Sections)
        {
            var heading = new HBoxContainer(); heading.AddThemeConstantOverride("separation", Space.S);
            heading.AddChild(new Label { Text = section.Title.ToUpperInvariant(), ThemeTypeVariation = Variation.Dim, SizeFlagsHorizontal = SizeFlags.ExpandFill });
            heading.AddChild(new Label { Text = section.Rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), ThemeTypeVariation = Variation.Dim });
            var pad = new MarginContainer(); pad.AddThemeConstantOverride("margin_left", Space.S); pad.AddThemeConstantOverride("margin_right", Space.S);
            pad.AddThemeConstantOverride("margin_top", Space.S); pad.AddChild(heading);   // S above a group, its rows S apart inside
            _list.AddChild(pad);
            foreach (var row in section.Rows) _list.AddChild(DeployRowControl(row, team.Mine && menus.Contains(row.UnitId.ToString()), team.Mine && !_s.IsWatching));
        }
        _list.AddChild(new Control { CustomMinimumSize = new Vector2(0, Space.M), MouseFilter = MouseFilterEnum.Ignore });   // M between teams
    }

    /// <summary>A unit's row as the play roster draws one: flat, S across and XS down inside, lit at its left edge while in hand or selected. The name and its state
    /// badges flow on one line and wrap under it when they do not fit; Place and ▸ stand at the right end, ▸'s column kept on every row of my
    /// team so the right edges line up. A click selects the unit, a right-click opens its menu.</summary>
    Control DeployRowControl(DeployRow row, bool menu, bool mine)
    {
        var lit = row.InHand || row.UnitId == _selected;
        var edge = new StyleBoxFlat { BgColor = Ui.Accent with { A = lit ? 0.12f : 0 }, BorderColor = Ui.Accent, BorderWidthLeft = lit ? 3 : 0 };
        edge.ContentMarginLeft = edge.ContentMarginRight = Space.S; edge.ContentMarginTop = edge.ContentMarginBottom = Space.XS;   // rows XS apart, a group's rows reading as one list
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, TooltipText = row.Name };
        box.AddThemeStyleboxOverride("panel", edge);
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; line.AddThemeConstantOverride("separation", Space.S); box.AddChild(line);
        var words = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        words.AddThemeConstantOverride("h_separation", Space.S); words.AddThemeConstantOverride("v_separation", Space.XS);
        var placed = row.Chips.Any(c => c.Kind == DeployBadge.Placed);
        // Every row as tall as a badge, so rows with and without one keep one rhythm.
        words.AddChild(new Label { Text = row.Name, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center, ThemeTypeVariation = placed ? Variation.Dim : "",
            CustomMinimumSize = new Vector2(0, BadgeHeight) });
        foreach (var chip in row.Chips) words.AddChild(Badge(chip));
        line.AddChild(words);
        var unit = row.UnitId;
        if (row.CanPlace)
        {
            var place = PlaceButton();
            place.Pressed += () => DeployPicked?.Invoke(unit);
            line.AddChild(place);
        }
        if (mine)
        {
            var more = new Button { Text = "▸", Flat = true, ThemeTypeVariation = Variation.FlatButton, FocusMode = FocusModeEnum.None, TooltipText = "Unit menu",
                SizeFlagsVertical = SizeFlags.ShrinkCenter, Modulate = menu ? HudBits.Plain : HudBits.Plain with { A = 0 }, Disabled = !menu };
            more.Pressed += () => UnitMenuRequested?.Invoke(unit, more.GlobalPosition + new Vector2(more.Size.X, 0));
            line.AddChild(more);
        }
        box.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true } b) return;
            if (b.ButtonIndex == MouseButton.Left) UnitPicked?.Invoke(unit);
            else if (b.ButtonIndex == MouseButton.Right && menu) UnitMenuRequested?.Invoke(unit, b.GlobalPosition);
        };
        return box;
    }

    /// <summary>A state as a small solid badge, one look per kind (the mockup's state badges): a tint of the kind's colour with its text lifted toward
    /// the theme's text colour; the unit in hand in the accent itself. The rule's text as its tooltip.</summary>
    static Control Badge(DeployChip chip)
    {
        var t = Ui.Current;
        var colour = Ui.Of(chip.Kind switch
        {
            DeployBadge.BeingPlaced => t.Accent,
            DeployBadge.Placed => t.DimText,
            DeployBadge.Carrying or DeployBadge.InTransport => t.Success,
            DeployBadge.SetAside => t.Warning,
            _ => t.Chrome,
        });
        var solid = chip.Kind == DeployBadge.BeingPlaced;
        var face = new StyleBoxFlat { BgColor = solid ? colour : colour with { A = 0.22f }, CornerDetail = 4 };
        face.SetCornerRadiusAll(4); face.ContentMarginLeft = face.ContentMarginRight = Space.S; face.ContentMarginTop = face.ContentMarginBottom = Space.XS;
        var box = new PanelContainer { MouseFilter = chip.Tip.Length > 0 ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore, TooltipText = chip.Tip, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        box.AddThemeStyleboxOverride("panel", face);
        var label = new Label { Text = chip.Text, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_color", solid ? Ui.Background with { A = 1 } : colour.Lerp(Ui.Text, 0.45f));
        label.AddThemeFontSizeOverride("font_size", BadgeSize);
        box.AddChild(label);
        return box;
    }

    /// <summary>Place as a compact button of the badge's height, so a row with it stands as tall as one without: the accent's tint, a hairline in
    /// the accent, brighter under the pointer and pressed.</summary>
    static Button PlaceButton()
    {
        StyleBoxFlat Face(float fill)
        {
            var f = new StyleBoxFlat { BgColor = Ui.Accent with { A = fill }, BorderColor = Ui.Accent, CornerDetail = 4 };
            f.SetBorderWidthAll(1); f.SetCornerRadiusAll(4);
            f.ContentMarginLeft = f.ContentMarginRight = Space.S; f.ContentMarginTop = f.ContentMarginBottom = Space.XS;
            return f;
        }
        var b = new Button { Text = "Place", FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter, TooltipText = "Place this unit" };
        b.AddThemeStyleboxOverride("normal", Face(0.18f)); b.AddThemeStyleboxOverride("hover", Face(0.32f)); b.AddThemeStyleboxOverride("pressed", Face(0.45f));
        var ink = Ui.Accent.Lerp(Ui.Text, 0.35f);
        foreach (var k in new[] { "font_color", "font_hover_color", "font_pressed_color" }) b.AddThemeColorOverride(k, ink);
        b.AddThemeFontSizeOverride("font_size", BadgeSize);
        return b;
    }

    /// <summary>A badge's text two points under the body's, so a badge sits inside the line of its unit's name.</summary>
    static float BadgeHeight => Ui.Theme.GetFont("font", "Label").GetHeight(BadgeSize) + 2 * Space.XS;

    static int BadgeSize => Math.Max(1, Ui.Current.Body.Size - 2);
}
