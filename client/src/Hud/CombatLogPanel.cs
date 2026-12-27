using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Panels;
using Tabletop.Client.Table;
using Tabletop.Client.Theming;

namespace Tabletop.Client.Hud;

/// <summary>The play log (combat-log spec → The log): a filter over CombatLog's entries drawn as LogSheet's text, summary or Detailed (beside
/// the filter, ClientSettings.LogDetailed; monospace). The whole log is one selectable text: a drag selects across any number of entries and
/// Ctrl+C or the right-click menu copies them as plain lines; the head's Copy puts the whole log as shown on the clipboard. A click that
/// selects nothing picks the entry under it (lit; its pieces lit on the table) and gives the focus back, and the head's Undo to here undoes
/// to the picked entry. Renders only; every word is LogSheet's.</summary>
public partial class CombatLogPanel : VBoxContainer
{
    static readonly string[] FilterLabels = ["All", "Rolls", "My units", "This unit"];   // LogFilter's order
    Session _s = null!; TableView _view = null!; Action<string> _report = _ => { };
    readonly OptionButton _filter = new();
    Button _copy = null!, _undo = null!;
    readonly CheckBox _detailed = new() { Text = "Detailed", TooltipText = "Each roll as tables of its dice, its modifiers and its totals" };
    readonly RichTextLabel _text = new()
    {
        BbcodeEnabled = true, SelectionEnabled = true, ContextMenuEnabled = true, ScrollActive = true, FocusMode = FocusModeEnum.All,
        AutowrapMode = TextServer.AutowrapMode.WordSmart, MetaUnderlined = false, SizeFlagsVertical = SizeFlags.ExpandFill,
        SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new(160, 0),
    };
    IReadOnlyList<LogParagraph> _paragraphs = [];
    string _drawn = "", _picked = "";   // the bbcode on screen; the picked entry's key
    Guid? _reveal, _focus; bool _shown, _stale, _follow = true; double _place;
    Action<RenderCause>? _onFrame; Action? _onTheme;
    readonly HashSet<Guid> _lit = [];   // the pieces the picked entry lights, an overlay over the Ask's glow and the selection

    /// <summary>The unit on the card, which the This unit filter keeps; set by the screen when the card changes.</summary>
    public Guid? FocusUnit
    {
        get => _focus;
        set { if (_focus == value) return; _focus = value; if (_s is not null && _s.Settings.LogFilter == LogFilter.Unit) Render(); }
    }

    public void Bind(Session s, TableView view, Action<string> report)
    {
        _s = s; _view = view; _report = report;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        for (var i = 0; i < FilterLabels.Length; i++) _filter.AddItem(FilterLabels[i], i);
        _filter.Selected = (int)s.Settings.LogFilter;
        _filter.ItemSelected += i => { _s.UpdateSettings(x => x with { LogFilter = (LogFilter)(int)i }); Render(); };
        _detailed.ButtonPressed = s.Settings.LogDetailed;
        _detailed.Toggled += on => { _s.UpdateSettings(x => x with { LogDetailed = on }); Render(); };
        // The head: the log's icon and name, the filter, Detailed, Undo to here (the picked entry) and Copy (the whole log as shown).
        var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", Space.S);
        top.AddChild(HudBits.Icon("log", Ui.Accent, 18)); top.AddChild(new Label { Text = "LOG", ThemeTypeVariation = Variation.Display });
        _undo = HudBits.IconButton("undo", "Undo to here: pick an entry first", 18); _undo.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _copy = HudBits.IconButton("copy", "Copy the log as shown", 18); _copy.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _filter.SizeFlagsHorizontal = SizeFlags.ExpandFill; top.AddChild(_filter); top.AddChild(_detailed); top.AddChild(_undo); top.AddChild(_copy);
        _copy.Pressed += () => DisplayServer.ClipboardSet(LogSheet.Text(_paragraphs));
        _undo.Pressed += () => { if (Picked() is { } e && CombatLog.UndoHere(e, _s.IsWatching)) Guarded.Run(() => _s.UndoToAsync(e.Seq), _report); };
        AddChild(top); AddChild(_text);
        _text.MetaClicked += meta => { if (_text.GetSelectedText().Length == 0 && int.TryParse(meta.AsString(), out var i)) Pick(i); };
        _text.MetaHoverStarted += meta => _text.TooltipText = int.TryParse(meta.AsString(), out var i) && i < _paragraphs.Count
            && _paragraphs[i].Entry is ActivationBlock { Spell: { } spell } cast ? SpellText.Tooltip(_s.Rules, spell, cast.SpellCost) ?? "" : "";
        _text.MetaHoverEnded += _ => _text.TooltipText = "";
        // A left click that selected nothing gives the focus back, so the table's keys work again; a selection keeps it until Ctrl+C.
        _text.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } && _text.GetSelectedText().Length == 0) _text.ReleaseFocus(); };
        // The newest entry stays in view until the reader scrolls away from the end, and again once they scroll back to it. Only their own
        // input moves the place: laying the text out again (a new text, a resized panel) runs the bar through other values.
        var bar = _text.GetVScrollBar();
        bar.Changed += () => { Keep(); CallDeferred(nameof(Keep)); };   // again once the layout is done: it moves the bar after its last change
        _text.GuiInput += Scrolled; bar.GuiInput += Scrolled;
        _onFrame = c => { if ((c & (RenderCause.Events | RenderCause.Board)) != 0) Render(); };
        s.Frame.Render += _onFrame;
        _onTheme = () => { _drawn = ""; Render(); }; Ui.Changed += _onTheme;   // the colours are the theme's
        _text.Resized += () => { if (_shown && !_s.Settings.LogDetailed) { _drawn = ""; Render(); } };   // the stops and the labels that fit follow the width
        Render();
    }

    public override void _ExitTree()
    {
        Ui.Changed -= _onTheme;
        if (_s is not null) _s.Frame.Render -= _onFrame;
        Highlight(null);
    }

    /// <summary>Whether the drawer shows the panel. Closed, a render only marks the text stale; opening renders it and shows the newest entry.</summary>
    public bool Shown
    {
        get => _shown;
        set
        {
            _shown = value;
            if (!value) { Highlight(null); return; }
            _follow = true;
            if (_stale) Render(); else CallDeferred(nameof(ToEnd));
        }
    }

    /// <summary>Pick the entry holding this RollRecord and scroll to it.</summary>
    public void Reveal(Guid rollId) { _reveal = rollId; Render(); }

    static string Key(LogEntry e) => e is RollEntry r ? $"r{r.Record.Id}" : $"{e.GetType().Name}{e.Seq}";

    LogEntry? Picked() => _paragraphs.FirstOrDefault(p => Key(p.Entry) == _picked)?.Entry;

    void Pick(int i)
    {
        if (i >= _paragraphs.Count) return;
        var e = _paragraphs[i].Entry;
        _picked = _picked == Key(e) ? "" : Key(e);
        Render();
    }

    /// <summary>LogSheet over the filtered entries, drawn through LogBbcode; set only when it changed. The scroll stays at the end when it
    /// was there, else where it was; a reveal scrolls to the picked roll's paragraph.</summary>
    void Render()
    {
        if (!_shown) { _stale = true; return; }
        _stale = false;
        IReadOnlyList<LogEntry> next = [];
        var state = _s.Projection is not null ? _s.CombatLog : null;
        if (state is not null)
        {
            var n = state.Names;
            next = CombatLog.Filter(state.Entries, _s.Settings.LogFilter, u => n.TeamOfUnit(u) is { } t && t == _s.MyTeamId, _focus);
        }
        var detailed = _s.Settings.LogDetailed;
        _paragraphs = LogSheet.Of(next, detailed);
        int? revealAt = null;
        if (_reveal is { } id && _paragraphs.Select((p, i) => (p, i)).FirstOrDefault(x => x.p.Entries.Any(e => e is RollEntry r && r.Record.Id == id)) is { p: not null } hit)
        {
            _picked = Key(hit.p.Entry); revealAt = hit.i;
        }
        _reveal = null;
        if (Picked() is null) _picked = "";
        Highlight(Picked());   // again on each render: a redrawn piece is a new node
        _undo.Disabled = Picked() is not { } picked || !CombatLog.UndoHere(picked, _s.IsWatching);
        _undo.TooltipText = _undo.Disabled ? "Undo to here: pick an entry first" : "Undo to here";
        _undo.Visible = !_s.IsWatching;
        _text.ThemeTypeVariation = detailed ? Variation.Mono : "";
        _text.TabStops = detailed ? [] : LedgerStops();
        var bbcode = Bbcode(state, out var lineOf);
        if (bbcode == _drawn && revealAt is null) return;
        var bar = _text.GetVScrollBar();
        _drawn = bbcode; _text.Text = bbcode;
        _text.GetContentHeight();   // lays the text out now, so the bar's range is the new text's
        if (revealAt is { } at) { _follow = false; _text.ScrollToParagraph(lineOf[at]); _place = bar.Value; }
        else Keep();
    }

    /// <summary>LogBbcode over the paragraphs: an undone one struck and faded, one past a pending undo faded, a block's header in its team's colour, the picked one tinted.</summary>
    string Bbcode(CombatLogState? state, out IReadOnlyList<int> lineOf)
    {
        var faded = $"#{(Ui.Text with { A = 0.45f }).ToHtml()}"; var lit = $"#{(Ui.Accent with { A = 0.22f }).ToHtml()}";
        Func<string, bool>? fits = null;
        if (!_s.Settings.LogDetailed)
        {
            var font = _text.GetThemeFont("normal_font"); var size = _text.GetThemeFontSize("normal_font_size"); var stop = LedgerStops()[0] - Space.S;
            fits = label => font.GetStringSize(label, fontSize: size).X <= stop;
        }
        // The summary's inline colours (LogInk): unit names by team, qualifiers dim, results in their colours; a dimmed paragraph keeps one colour.
        var summary = !_s.Settings.LogDetailed; var units = summary && state is not null ? state.Names.UnitTeams() : null;
        bool Dim(LogParagraph p) => p.Undone || _s.PendingUndoTo is { } to && p.Entry.Seq > to;
        string Hex(InkRun r) => "#" + (r.Ink switch
        {
            Ink.Team => Ui.Team(r.Team), Ink.Muted => Ui.DimText, Ink.Good => Ui.Success, Ink.Bad => Ui.Failure, Ink.Warn => Ui.Warning, _ => Ui.Accent,
        }).ToHtml(false);
        Func<LogParagraph, string, IReadOnlyList<(int, int, string)>>? ink = units is null ? null
            : (p, line) => Dim(p) ? [] : [.. LogInk.Of(p, line, units).Select(r => (r.Start, r.Length, Hex(r)))];
        return LogBbcode.Of(_paragraphs, p =>
        {
            var dim = Dim(p);
            var band = p.Entry is ActivationBlock && state is not null && _s.Game is { } game ? CombatLogRows.Band(p.Entry, state.Names, game) : 0;
            var round = p.Entry is LineEntry { Event.Payload: Tabletop.Protocol.RoundStarted };   // `Round N` stands out: the summary's headers no longer say the round
            return new ParagraphLook(p.Undone, dim ? faded : units is not null ? null : band > 0 ? $"#{Ui.Team(band).ToHtml(false)}" : round ? $"#{Ui.Accent.ToHtml(false)}" : null, Key(p.Entry) == _picked ? lit : null);
        }, fits, ink, out lineOf);
    }

    /// <summary>The summary ledger's tab stops (LogSheet.Ledger): three columns as wide as the widest column head and a gap, ending at the
    /// text's right edge; RichTextLabel reads each stop as a distance from the one before it.</summary>
    float[] LedgerStops()
    {
        var font = _text.GetThemeFont("normal_font"); var size = _text.GetThemeFontSize("normal_font_size");
        var column = LogSheet.LedgerHeads.Max(h => font.GetStringSize(h, fontSize: size).X) + Space.M;
        var width = _text.Size.X - _text.GetVScrollBar().Size.X - Space.S;
        return [Mathf.Max(column, width - 3 * column), column, column];
    }

    void Keep() { if (!IsInstanceValid(_text)) return; var bar = _text.GetVScrollBar(); bar.Value = _follow ? bar.MaxValue : _place; }

    void Scrolled(InputEvent ev)
    {
        if (ev is InputEventMouseButton or InputEventPanGesture or InputEventKey or InputEventMouseMotion { ButtonMask: not 0 }) CallDeferred(nameof(ReadPlace));
    }

    void ReadPlace()
    {
        if (!IsInstanceValid(_text)) return;
        var bar = _text.GetVScrollBar();
        _place = bar.Value; _follow = _place >= bar.MaxValue - bar.Page - 1;
    }

    void ToEnd() { if (IsInstanceValid(_text)) _text.GetVScrollBar().Value = _text.GetVScrollBar().MaxValue; }

    void Highlight(LogEntry? e)
    {
        if (_view is null || !IsInstanceValid(_view)) return;
        HashSet<Guid> now = e is null ? [] : LogText.Touched(e.Event).ToHashSet();
        foreach (var id in _lit) if (!now.Contains(id)) _view.PieceAt(id)?.SetOverlay(this, HighlightLayer.Log, null);
        foreach (var id in now) _view.PieceAt(id)?.SetOverlay(this, HighlightLayer.Log, Ui.Accent);
        _lit.Clear(); _lit.UnionWith(now);
    }
}
