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
        head.AddChild(Ink(team.Name.ToUpperInvariant() + (team.Mine ? "  ★ you" : ""), fill: true));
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
            pad.AddThemeConstantOverride("margin_top", Space.XS); pad.AddChild(heading);
            _list.AddChild(pad);
            foreach (var row in section.Rows) _list.AddChild(DeployRowControl(row, team.Mine && menus.Contains(row.UnitId.ToString())));
        }
        _list.AddChild(new Control { CustomMinimumSize = new Vector2(0, Space.S), MouseFilter = MouseFilterEnum.Ignore });
    }

    /// <summary>A unit's row: the name and its state words in a tile (a click selects the unit, a right-click opens its menu), Place where my open
    /// deploy Ask names it, ▸ where its menu has an item.</summary>
    Control DeployRowControl(DeployRow row, bool menu)
    {
        var line = new HBoxContainer(); line.AddThemeConstantOverride("separation", Space.S);
        var lit = row.InHand || row.UnitId == _selected;
        var tile = new Button { FocusMode = FocusModeEnum.None, ThemeTypeVariation = lit ? Variation.TileLit : Variation.Tile, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var words = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        words.AddThemeConstantOverride("h_separation", Space.S); words.AddThemeConstantOverride("v_separation", Space.XS);
        words.AddChild(new Label { Text = row.Name, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center,
            ThemeTypeVariation = row.Chips.Any(c => c.Kind == DeployBadge.Placed) ? Variation.Dim : "" });
        foreach (var chip in row.Chips) words.AddChild(Badge(chip));
        DecisionTiles.Holding(tile, words, Space.S, Space.XS);
        var unit = row.UnitId;
        tile.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } b && menu) UnitMenuRequested?.Invoke(unit, b.GlobalPosition);
        };
        tile.Pressed += () => UnitPicked?.Invoke(unit);
        line.AddChild(tile);
        if (row.CanPlace) line.AddChild(DecisionTiles.Action("Place", "", () => DeployPicked?.Invoke(unit), primary: true));
        if (menu)
        {
            var more = new Button { Text = "▸", Flat = true, ThemeTypeVariation = Variation.FlatButton, FocusMode = FocusModeEnum.None, TooltipText = "Set aside, transport" };
            more.Pressed += () => UnitMenuRequested?.Invoke(unit, more.GlobalPosition + new Vector2(more.Size.X, 0));
            line.AddChild(more);
        }
        return line;
    }

    /// <summary>A state word in a chip tinted by its kind; the rule's text as its tooltip.</summary>
    static Control Badge(DeployChip chip)
    {
        var box = new PanelContainer { MouseFilter = chip.Tip.Length > 0 ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore, TooltipText = chip.Tip };
        var t = Ui.Current;
        box.AddThemeStyleboxOverride("panel", Ui.EffectChip(chip.Kind switch
        {
            DeployBadge.BeingPlaced => t.Accent,
            DeployBadge.Placed => t.Success,
            DeployBadge.Carrying or DeployBadge.InTransport => t.Chrome,
            DeployBadge.SetAside => t.Warning,
            _ => t.DimText,
        }));
        box.AddChild(new Label { Text = chip.Text, MouseFilter = MouseFilterEnum.Ignore });
        return box;
    }
}
