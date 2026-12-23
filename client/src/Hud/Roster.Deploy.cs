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
        // A flat ground under the list: the panel material's lines would otherwise cut through rows at heights of their own.
        var ground = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        ground.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Ui.Of(Ui.Current.Panel) with { A = 1 } });
        var into = new VBoxContainer(); into.AddThemeConstantOverride("separation", 0); ground.AddChild(into);
        _list.AddChild(ground);
        for (var i = 0; i < m.Teams.Count; i++) Section(m.Teams[i], menus, into, i == 0);
        return true;
    }

    // The panel's grid. Fills (the team band, a lit row) share one edge on each side; every text and control inside them sits S in from it, so
    // band text, group headings, names and the action columns share one left and one right line. Vertically: XS inside a row, rows touching,
    // a heading XS over its rows, M between groups, L between teams.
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
        // An action column stands on every row of the team once one row has that action, so the badges and buttons line up down it.
        var rows = team.Sections.SelectMany(x => x.Rows).ToList();
        bool HasMenu(DeployRow r) => team.Mine && !_s.IsWatching && menus.Contains(r.UnitId.ToString());
        var placeColumn = rows.Any(r => r.CanPlace); var menuColumn = rows.Any(HasMenu);
        var firstGroup = true;
        foreach (var section in team.Sections)
        {
            into.AddChild(Gap(firstGroup ? Space.S : Space.M)); firstGroup = false;
            var heading = new HBoxContainer(); heading.AddThemeConstantOverride("separation", Space.S);
            heading.AddChild(Small(section.Title.ToUpperInvariant(), fill: true));
            heading.AddChild(Small(section.Rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            var pad = new MarginContainer(); pad.AddThemeConstantOverride("margin_left", Space.S); pad.AddThemeConstantOverride("margin_right", Space.S);
            pad.AddThemeConstantOverride("margin_bottom", Space.XS); pad.AddChild(heading);
            into.AddChild(pad);
            foreach (var row in section.Rows) into.AddChild(DeployRowControl(row, HasMenu(row), section.Group == DeployGroup.Placed, placeColumn, menuColumn));
        }
    }

    static Control Gap(int height) => new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>A group heading's words: dim, at the badges' size, under the names in the hierarchy.</summary>
    static Label Small(string text, bool fill = false)
    {
        var l = new Label { Text = text, ThemeTypeVariation = Variation.Dim, SizeFlagsHorizontal = fill ? SizeFlags.ExpandFill : SizeFlags.ShrinkEnd };
        l.AddThemeFontSizeOverride("font_size", BadgeSize);
        return l;
    }

    /// <summary>A unit's row as the play roster draws one: flat, S across and XS down inside, lit at its left edge while in hand or selected. The name and its state
    /// badges flow on one line and wrap under it when they do not fit; Place and ▸ stand at the right end, ▸'s column kept on every row of my
    /// team so the right edges line up. A click selects the unit, a right-click opens its menu.</summary>
    Control DeployRowControl(DeployRow row, bool menu, bool placed, bool placeColumn, bool menuColumn)
    {
        var lit = row.InHand || row.UnitId == _selected;
        var edge = new StyleBoxFlat { BgColor = Ui.Accent with { A = lit ? 0.12f : 0 }, BorderColor = Ui.Accent, BorderWidthLeft = lit ? 3 : 0 };
        edge.ContentMarginLeft = edge.ContentMarginRight = Space.S; edge.ContentMarginTop = edge.ContentMarginBottom = Space.XS;   // rows XS apart, a group's rows reading as one list
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, TooltipText = row.Name };
        box.AddThemeStyleboxOverride("panel", edge);
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; line.AddThemeConstantOverride("separation", Space.S); box.AddChild(line);
        // Columns: the name takes the room left and trims, the badges sit right against the actions, so badges line up down a group.
        var name = new Label { Text = row.Name, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ThemeTypeVariation = placed ? Variation.Dim : "",
            CustomMinimumSize = new Vector2(0, BadgeHeight) };
        line.AddChild(name);
        foreach (var chip in row.Chips) line.AddChild(Badge(chip));
        var unit = row.UnitId;
        // Two fixed action columns on my rows, Place then the menu, each kept empty where it has nothing, so every row's columns line up.
        if (placeColumn)
        {
            var place = RowButton("Place", "Place this unit", accent: true);
            place.Pressed += () => DeployPicked?.Invoke(unit);
            line.AddChild(Slot(place, row.CanPlace));
        }
        if (menuColumn)
        {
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

    /// <summary>A state as a small solid badge, one look per kind (the mockup's state badges): a tint of the kind's colour with its text lifted toward
    /// the theme's text colour; the unit in hand in the accent itself. The rule's text as its tooltip.</summary>
    static Control Badge(DeployChip chip)
    {
        var t = Ui.Current;
        var colour = Ui.Of(chip.Kind switch
        {
            DeployBadge.BeingPlaced => t.Accent,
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
