using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Theming;
using Tabletop.Protocol;

namespace Tabletop.Client.Hud;

/// <summary>
/// The pick-spell Ask and a before-attacking window as a list that expands (spec 2026-12-07-expanding-choice-design.md, ExpandingChoice): every
/// option a row with its range, a spell's casting value and its key; a click or its key expands one with rule text in the card, its text beside the
/// other options down the card's side and its ring on the table (RangePreviewed → RangeRingNode.Preview). The primary (Cast, Use; Enter) sends it; the
/// way back (All spells, All options; Esc) returns to the list. Nothing is sent until the primary; a row with no rule text is chosen at once.
/// </summary>
public partial class DecisionBox
{
    /// <summary>The option an expanding card shows now, expanded or under the pointer in the list; null when none.</summary>
    public event Action<TargetRange?>? RangePreviewed;
    TargetRange? _previewShown;

    void ShowPreviewRange(TargetRange? range)
    {
        if (Equals(range, _previewShown)) return;
        _previewShown = range; RangePreviewed?.Invoke(range);
    }

    void RenderExpanding(AskView mine, Names names)
    {
        var rows = ExpandingChoice.Rows(mine.Ask, _s.Rules, _numbered, id => names.Piece(id));
        var heading = ExpandingChoice.Words(mine.Ask).Heading;
        var expanded = CardActions.Expanded(mine.Ask);
        var own = _cardActions;                                                 // the Ask's own (Pass), after the primary and the way back while expanded
        var body = new VBoxContainer(); body.AddThemeConstantOverride("separation", Space.S); Add(body);
        string? open = null;

        void Draw()
        {
            if (!IsInstanceValid(body)) return;
            foreach (var c in body.GetChildren()) { body.RemoveChild(c); c.QueueFree(); }
            if (_lit is not null) Light(null);
            var shown = rows.FirstOrDefault(r => r.OptionId == open);
            if (shown is null)
            {
                foreach (var row in rows) body.AddChild(ListRow(row));
                _cardActions = own;
                foreach (var id in new[] { CardActions.Use, CardActions.Back })
                    if (_foot.FirstOrDefault(f => f.Id == id).Button is { } b && IsInstanceValid(b)) b.Visible = false;
                _foot.RemoveAll(f => f.Id is CardActions.Use or CardActions.Back);
            }
            else
            {
                body.AddChild(Expanded(rows, shown, heading, Pick));
                _cardActions = [.. expanded, .. own];
                Foot(Act(CardActions.Use, Choose)); Foot(Act(CardActions.Back, Close));
                if (_foot.FirstOrDefault(f => f.Id == CardActions.Pass).Button is { } pass && IsInstanceValid(pass)) Foot(pass);   // Pass stays last
            }
            ShowPreviewRange(shown?.Range);
            Rekey();
        }
        void Pick(string id)
        {
            if (rows.FirstOrDefault(r => r.OptionId == id) is not { } row) return;
            if (!row.Expands) { Send(mine.Ask, new Chosen(id)); return; }       // nothing to look over ("Cast a spell"): chosen at once
            open = id; Draw();
        }
        void Close() { open = null; Draw(); }
        void Choose() { if (open is { } id) Send(mine.Ask, new Chosen(id)); }

        _onTile = Pick; _onNumber = Pick;
        _onEnter = () => { if (open is not null) Choose(); };
        _onCancel = () => { if (open is null) return false; Close(); return true; };
        _cancels = () => open is not null;
        Draw();

        // The list's row: the option (its user under it when the options come from several models), its range and casting value, its key. The pointer on
        // it lights its pieces and shows its ring.
        Control ListRow(ExpandRow row)
        {
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; line.AddThemeConstantOverride("separation", Space.S);
            line.AddChild(NameColumn(row, Variation.Display));
            foreach (var pill in new[] { row.RangeText, row.CostText }) if (pill is not null) line.AddChild(Pill(pill));
            line.AddChild(DecisionTiles.Cap(DecisionCard.KeyCap(row.Key) ?? ""));
            var b = new Button { FocusMode = FocusModeEnum.None, ThemeTypeVariation = Variation.Tile, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            DecisionTiles.Holding(b, line, Space.M, Space.S);
            var id = row.OptionId; b.Pressed += () => Pick(id);
            b.MouseEntered += () => { Light(row.Pieces); ShowPreviewRange(row.Range); };
            b.MouseExited += () => { Light(null); ShowPreviewRange(rows.FirstOrDefault(r => r.OptionId == open)?.Range); };
            return b;
        }
    }

    /// <summary>The expanded option: the options down the side, this one lit, and its name, pills and text beside them.</summary>
    Control Expanded(IReadOnlyList<ExpandRow> rows, ExpandRow shown, string heading, Action<string> pick)
    {
        var split = new HBoxContainer(); split.AddThemeConstantOverride("separation", Space.M);
        var rail = new VBoxContainer { CustomMinimumSize = new Vector2(184, 0) }; rail.AddThemeConstantOverride("separation", Space.XS);
        rail.AddChild(new Label { Text = heading.ToUpperInvariant(), ThemeTypeVariation = Variation.Dim });
        foreach (var row in rows)
        {
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; line.AddThemeConstantOverride("separation", Space.S);
            line.AddChild(new Label { Text = row.Name, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore });
            line.AddChild(DecisionTiles.Cap(DecisionCard.KeyCap(row.Key) ?? ""));
            var b = new Button { FocusMode = FocusModeEnum.None, ThemeTypeVariation = row == shown ? Variation.TileLit : Variation.FlatButton, TooltipText = row.User is { } u ? $"{row.Name} · {u}" : row.Name };
            DecisionTiles.Holding(b, line, Space.S, Space.XS);
            var id = row.OptionId; b.Pressed += () => pick(id);
            rail.AddChild(b);
        }
        split.AddChild(rail);
        var main = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; main.AddThemeConstantOverride("separation", Space.S);
        main.AddChild(NameColumn(shown, Variation.Display));
        var pills = new HFlowContainer(); pills.AddThemeConstantOverride("h_separation", Space.S);
        foreach (var pill in new[] { shown.CostText, shown.RangeText is { } r ? $"range {r}" : null }) if (pill is not null) pills.AddChild(Pill(pill));
        if (pills.GetChildCount() > 0) main.AddChild(pills);
        if (shown.Text is { } text) main.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = HudBits.WrapMin });
        split.AddChild(main);
        return split;
    }

    static Control NameColumn(ExpandRow row, string variation)
    {
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        col.AddThemeConstantOverride("separation", 0);
        col.AddChild(new Label { Text = row.Name, ThemeTypeVariation = variation, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = HudBits.WrapMin, MouseFilter = MouseFilterEnum.Ignore });
        if (row.User is { } user) col.AddChild(new Label { Text = user, ThemeTypeVariation = Variation.Dim, MouseFilter = MouseFilterEnum.Ignore });
        return col;
    }

    static Control Pill(string text)
    {
        var chip = new PanelContainer { ThemeTypeVariation = Variation.Chip, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        chip.AddChild(new Label { Text = text, ThemeTypeVariation = Variation.Numerals, MouseFilter = MouseFilterEnum.Ignore });
        return chip;
    }
}
