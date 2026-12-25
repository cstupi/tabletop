using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Hud;
using Tabletop.Client.Panels;
using Tabletop.Client.Table;
using Tabletop.Client.Theming;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Screens;

/// <summary>
/// Play (spec → Layout): the Hud parts float over the table, the overlays draw on it, and the events between them meet here.
/// Everything is built once when play starts and freed when the screen leaves play.
/// </summary>
public partial class GameScreen
{
    HeaderBar? _header; UnitCard? _card; DecisionBox? _decision; DiceTray? _dice; LogDrawer? _logDrawer; UndoButton? _undo; EndMessage? _end; KeyOverlay? _keys;
    HoverLabels? _hover; SightLines? _sight; TargetLines? _targets; BattleFx? _fx; SoundPlayer? _sounds; ViolationMarks? _violations; CanvasLayer? _tableLayer;
    Animator? _animator; PieceMenu? _menu; bool _layoutQueued;
    Guid? _acting;
    ReplayBar? _replay;
    Roster? _roster; TurnBanner? _banner; UnitMarkerNodes? _markers; FloatingText? _floating; RangeRingNode? _rings; ModelMarkNodes? _modelMarks; Action<IReadOnlyList<GameEvent>>? _onFollow;
    // Input outlives the play parts: its subscriptions are fields and come off when they go.
    Action<Guid, Vector2>? _onPieceRight; Action<MenuItem>? _onItem;

    partial void ShowPlayPanels(bool playing)
    {
        if (!playing) { FreePlayPanels(); return; }
        if (_header is not null) return;

        // Hud parts, bottom of the input order first: the end message and the key overlay are added last and hear keys first.
        _hud.AddChild(_header = new HeaderBar()); _header.Bind(_session, Table, Input);
        _hud.AddChild(_roster = new Roster()); _roster.Bind(_session, Input);
        _hud.AddChild(_card = new UnitCard()); _card.Bind(_session, Table, Input);
        _hud.AddChild(_decision = new DecisionBox()); _decision.Bind(_session, Table, Input);
        _hud.AddChild(_dice = new DiceTray()); _dice.Bind(_session, Table, Input);
        _hud.AddChild(_logDrawer = new LogDrawer()); _logDrawer.Bind(_session, Table, Input);
        _hud.AddChild(_undo = new UndoButton()); _undo.Bind(_session, Input);
        if (_session.Replaying) { _hud.AddChild(_replay = new ReplayBar()); _replay.Bind(_session); }
        _hud.MoveChild(_toasts, -1); _hud.MoveChild(_strip, -1);   // they overlay the panels (HudRow.Overlay): drawn over them, under the banner and the dialogs
        _dice.RollClicked += _logDrawer.OpenAt;
        _card.FocusChanged += id => { if (_logDrawer is { } d) d.CombatLog.FocusUnit = id; };
        _logDrawer.CombatLog.FocusUnit = _card.UnitId;
        _hud.AddChild(_banner = new TurnBanner()); _banner.Bind(_session);
        _hud.AddChild(_end = new EndMessage()); _end.Bind(_session, Table, Input);
        _hud.AddChild(_keys = new KeyOverlay()); _keys.Bind(_session, Table, Input); _keys.Actions = () => IsInstanceValid(_decision) ? _decision!.Actions : [];
        _decision.KeysRequested += () => { if (IsInstanceValid(_keys) && _keys.Visible) _keys.Visible = false; else KeyOverlay.Request(); };   // the card's ⌨

        // Table overlays: Node3D children of the table, and the markers and floating text in a canvas layer of the table's own viewport.
        Table.AddChild(_hover = new HoverLabels()); _hover.Bind(_session, Table, Input);
        Table.AddChild(_violations = new ViolationMarks()); _violations.Bind(_session, Table, Input);
        Table.AddChild(_sight = new SightLines()); _sight.Bind(_session, Table, Input);
        Table.AddChild(_targets = new TargetLines()); _targets.Bind(_session, Table, Input);
        Table.AddChild(_rings = new RangeRingNode()); _rings.Bind(_session, Input);
        Table.AddChild(_modelMarks = new ModelMarkNodes()); _modelMarks.Bind(_session, Table);
        Table.AddChild(_tableLayer = new CanvasLayer());

        // The floating text subscribes before the Animator is made, so it hears each batch before the Animator plays it.
        _tableLayer.AddChild(_markers = new UnitMarkerNodes()); _markers.Bind(_session, Table, Input);
        _tableLayer.AddChild(_floating = new FloatingText()); _floating.Bind(_session, Table);
        AddChild(_sounds = new SoundPlayer()); _sounds.Bind(_session);
        Table.AddChild(_fx = new BattleFx()); _fx.Bind(_session, Table, _sounds);

        _animator = new Animator(_session, Table, Input);
        _menu = new PieceMenu(_session, Toast); AddChild(_menu);
        _menu.PickPieceRequested += Input.PickNextPiece; _menu.PickPointRequested += Input.PickNextPoint;
        _onItem = item => Input.Locks.Chosen(item);                                       // Unlock and Lock are local
        _menu.ItemChosen += _onItem;
        // A watcher changes nothing (Session.IsWatching): no piece, team or roster menu. Giving up a seat is Home's ▸ Leave.
        _onPieceRight = (id, at) => { if (MenuCtx() is { } ctx) _menu?.Open(Menus.Piece(ctx, id, Godot.Input.IsKeyPressed(Key.Shift)), at); };
        Input.PieceRightClicked += _onPieceRight;

        // The parts die with the screen, so their own events need no unsubscribing.
        _header.TeamMenuRequested += OpenTeamMenu;
        _header.GameOverPressed += _end.Open;
        _header.MenuRequested += _gameMenu.Open;
        _card.ModelPicked += SelectModel;
        _decision.RangePreviewed += range => { if (_rings is { } r && IsInstanceValid(r)) r.Preview(range); };   // an expanding card's looked-over option: its ring
        _decision.PickHovered += id => { if (_card is { } c && IsInstanceValid(c)) c.Preview(id); };   // a deploy pick's tile under the pointer shows in the card
        _card.Lit += pieces => { if (_decision is { } d && IsInstanceValid(d)) d.Light(pieces); };   // a weapon or group row under the pointer lights its models
        _decision.TargetsChanged += ShowTargets;
        _logDrawer.Reported += Toast;
        _undo.Reported += Toast;
        _animator.Played += _floating.Show;
        _roster.UnitPicked += id => { Input.Select(id); Input.Focus(id); };
        _roster.DeployPicked += id => _decision?.PickDeploy(id);
        _roster.UnitMenuRequested += (id, at) => { if (MenuCtx() is { } ctx) _menu?.Open(Menus.Roster(ctx, id), at); };
        _roster.HasMenu = id => MenuCtx() is { } ctx && Menus.Roster(ctx, id).Count > 0;
        _end.LeaveRequested += () => Guarded.Run(_session.DisconnectAsync, Toast);
        // Follow (spec → Camera): an action frame starting glides to its actor, unless the player moved the camera in the last 2 s
        // or holds a unit; never for the history replayed on join.
        _onFollow = batch =>
        {
            if (_session.CatchingUp || _session.Projection is not { } p) return;
            if (CameraFocus.FollowTarget(batch, p) is { } at) Table.Camera.Follow(WorldFrame.ToGodot(at), _session.Settings.CameraFollow);
            // Playing both sides: when the acting team changes between activations, the camera goes to that team's side of the table, by
            // the same follow rule; inside a frame (a melee's Asks to either team) it stays.
            var acting = _session.MyTeamId;
            if (_session.MyTeamIds.Count > 1 && _session.Game is { } g && CameraFocus.SideOnSwitch(p, g, _acting, acting, _session.Zones) is { } side)
                Table.Camera.Follow(WorldFrame.ToGodot(side), _session.Settings.CameraFollow);
            _acting = acting;
        };
        _session.EventsApplied += _onFollow;
        foreach (var part in new Control?[] { _header, _roster, _card, _decision, _dice, _replay }) if (part is not null) { part.MinimumSizeChanged += QueueLayout; part.VisibilityChanged += QueueLayout; }
        _logDrawer.OpenChanged += QueueLayout;
        foreach (var button in new Control[] { _undo, _logDrawer.Toggle }) button.MinimumSizeChanged += QueueLayout;   // a theme's larger button face moves the toasts and the column's top
        QueueLayout();
    }

    /// <summary>Lay the Hud out once, at the end of this frame, however many changes asked for it. A layout that keeps changing a
    /// part's minimum size would queue itself again inside the same deferred flush, which Godot drains until its message queue
    /// overflows; past <see cref="LayoutPasses"/> passes in one frame the next pass waits for the next frame.</summary>
    void QueueLayout()
    {
        if (_layoutQueued) return;
        _layoutQueued = true;
        var frame = Engine.GetProcessFrames();
        if (frame != _layoutFrame) { _layoutFrame = frame; _layoutPasses = 0; }
        if (++_layoutPasses <= LayoutPasses) { Callable.From(Layout).CallDeferred(); return; }
        if (_layoutPasses == LayoutPasses + 1) GD.PushWarning($"Hud layout did not settle in {LayoutPasses} passes this frame; continuing next frame. Changed in the last pass: {_layoutChanged}");
        GetTree().Connect(SceneTree.SignalName.ProcessFrame, Callable.From(Layout), (uint)ConnectFlags.OneShot);
    }
    const int LayoutPasses = 8;   // the first frame of play settles in five or six: the header wraps, then the decision box, then the dice
    ulong _layoutFrame; int _layoutPasses;
    // Each part's minimum size, size and visibility after the last pass, so an unsettled layout names what keeps changing.
    readonly Dictionary<string, string> _layoutSeen = new(); string _layoutChanged = "";

    void NoteLayout()
    {
        var changed = new List<string>();
        foreach (var (name, part) in new (string, Control?)[] { ("corner", _corner), ("toasts", _toasts), ("header", _header), ("roster", _roster), ("card", _card), ("terrain", _terrainCard),
            ("decision", _decision), ("dice", _dice), ("log", _logDrawer), ("undo", _undo), ("replay", _replay) })
        {
            if (part is null || !IsInstanceValid(part)) continue;
            var now = $"min {part.GetCombinedMinimumSize()} size {part.Size} at {part.Position} visible {part.Visible}";
            if (_layoutSeen.GetValueOrDefault(name) != now) changed.Add($"{name} [{_layoutSeen.GetValueOrDefault(name) ?? "-"} -> {now}]");
            _layoutSeen[name] = now;
        }
        _layoutChanged = changed.Count == 0 ? "nothing" : string.Join("; ", changed);
    }

    /// <summary>One frame per pass (HudFrame.Of over HudFrame.Play or CompactPlay; lobby and setup over HudFrame.SetupFor, LayoutSetup), published on the session
    /// for every overlay, and every Hud part into its rect. The parts that measure (the header, the replay bar, the roster, the cards, the
    /// decision box, the dice tray) are fitted to their slots while the frame is built, so a part below or above one stands against it as it
    /// is: the unit card under a collapsed roster, the dice and the open log above a short decision box.</summary>
    void Layout()
    {
        _layoutQueued = false;
        if (!IsInstanceValid(_hud) || _hud.Size.X <= 0 || _hud.Size.Y <= 0) return;
        if (Shows(_topBar)) { LayoutSetup(); NoteLayout(); return; }
        if (IsInstanceValid(_tableBox)) HudPlacement.Fill(_tableBox, new HudRect(0, 0, _hud.Size.X, _hud.Size.Y));   // play: the table to the edges
        var logOpen = _logDrawer is { } l && IsInstanceValid(l) && l.Open;
        // The corner buttons are square: the larger side of either face.
        var buttonSize = _undo is { } u && IsInstanceValid(u) && _logDrawer is { } ld && IsInstanceValid(ld)
            ? new[] { u.GetCombinedMinimumSize(), ld.Toggle.GetCombinedMinimumSize() }.Max(s => Math.Max(s.X, s.Y)) : HudFrame.CornerButton;
        var shown = new HashSet<HudPart> { HudPart.Corner, HudPart.LogButton };
        foreach (var (part, on) in new[]
        {
            (HudPart.Header, Shows(_header)), (HudPart.Roster, Shows(_roster)), (HudPart.UnitCard, Shows(_card) || Shows(_terrainCard)),
            (HudPart.Decision, Shows(_decision) || Shows(_waiting)), (HudPart.Dice, Shows(_dice)), (HudPart.LogPanel, logOpen),
            (HudPart.Replay, Shows(_replay)), (HudPart.Loading, Shows(_strip)), (HudPart.UndoButton, Shows(_undo)),
        })
            if (on) shown.Add(part);
        var f = HudFrame.Of(_hud.Size.X, _hud.Size.Y, shown, (part, slot) => Fit(part, slot, buttonSize));
        _session.PublishHud(f);
        PlaceCorner(f[HudPart.Corner]);
        HudPlacement.Top(_toasts, f[HudPart.Toasts]);
        if (Shows(_strip)) HudPlacement.Bottom(_strip, f[HudPart.Loading]);
        if (Shows(_header)) HudPlacement.Top(_header!, f[HudPart.Header]);
        if (Shows(_replay)) _replay!.Place(f[HudPart.Replay]);
        if (_logDrawer is { } log && IsInstanceValid(log)) log.Place(f[HudPart.LogButton], f.Rects.TryGetValue(HudPart.LogPanel, out var panel) ? panel : null);
        if (_undo is { } undo && IsInstanceValid(undo)) HudPlacement.Fill(undo, f[HudPart.UndoButton]);
        // Placed while hidden too: the banner shows itself between layouts, and nothing queues one when it does.
        if (_banner is { } banner && IsInstanceValid(banner)) HudPlacement.Fill(banner, f[HudPart.Banner]);
        NoteLayout();
    }

    /// <summary>A measured part fitted to its frame slot, and the size it takes there (HudFit); null for a part that takes its slot as it is.</summary>
    (float W, float H)? Fit(HudPart part, HudRect slot, float buttonSize)
    {
        static (float, float) Size(Control c) => (c.Size.X, c.Size.Y);
        switch (part)
        {
            case HudPart.LogButton or HudPart.UndoButton: return (buttonSize, buttonSize);
            // The header draws the fullest fit for its slot's width, then its slot takes the height that fit draws at.
            case HudPart.Header when Shows(_header): _header!.FitTo(slot.W, _hud.Size.X < HudFrame.CompactBelow); return (slot.W, _header.GetCombinedMinimumSize().Y);
            case HudPart.Replay when Shows(_replay): return (slot.W, _replay!.GetCombinedMinimumSize().Y);   // its three rows in the theme's font
            case HudPart.Roster when Shows(_roster): _roster!.Place(slot); return Size(_roster);
            case HudPart.UnitCard:
                // The unit card and the terrain card share the slot: SheetFocus names no unit while terrain is selected.
                if (Shows(_card)) { _card!.Place(slot); return Size(_card); }
                if (Shows(_terrainCard)) { _terrainCard!.Place(slot); return Size(_terrainCard); }
                return null;
            case HudPart.Decision:
                if (Shows(_decision)) { _decision!.Place(slot); return Size(_decision); }
                if (Shows(_waiting)) { HudPlacement.Bottom(_waiting!, slot); return Size(_waiting!); }   // waiting for players: the team columns in the decision slot
                return null;
            case HudPart.Dice when Shows(_dice): HudPlacement.Bottom(_dice!, slot); return Size(_dice!);
            default: return null;
        }
    }

    /// <summary>Lobby and setup (spec 2026-11-21-setup-screen-layout-design.md → Layout): HudFrame.SetupFor's frame: the top bar across the top with
    /// the corner over its left end, in setup the rail, the open tool's panel and the hint bar, the table's box in the rest with the terrain
    /// card on its right; the lobby's page in the rest.</summary>
    void LayoutSetup()
    {
        var setup = Shows(_rail);
        var shown = new HashSet<HudPart> { HudPart.TopBar, HudPart.Corner };
        if (setup) { shown.Add(HudPart.Rail); shown.Add(HudPart.Hints); }
        if (setup && Shows(_toolPanel)) shown.Add(HudPart.ToolPanel);
        if (Shows(_terrainCard)) shown.Add(HudPart.TerrainCard);
        if (Shows(_strip)) shown.Add(HudPart.Loading);
        var f = HudFrame.Of(_hud.Size.X, _hud.Size.Y, shown, (part, slot) => part switch
        {
            HudPart.TopBar => (slot.W, _topBar!.GetCombinedMinimumSize().Y),
            HudPart.Hints when _hints is { } hb && IsInstanceValid(hb) => FitHints(hb, slot),
            HudPart.Corner => (slot.W, _corner.GetCombinedMinimumSize().Y),   // centred in the bar as it draws
            HudPart.TerrainCard when Shows(_terrainCard) => PlaceCard(slot),
            _ => null,
        }, HudFrame.SetupFor(_hud.Size.X));
        _session.PublishHud(f);
        HudPlacement.Fill(_topBar!, f[HudPart.TopBar]);
        PlaceCorner(f[HudPart.Corner] with { H = f.Slots[HudPart.Corner].H });
        // The bar's items start a group's gap past what the corner draws (a short name leaves no hole), never past its slot.
        var corner = f[HudPart.Corner];
        _topBar!.Lead = MathF.Min(corner.Right, corner.X + _corner.GetCombinedMinimumSize().X + Space.L) - Space.S;
        _topBar.FitTo(f[HudPart.TopBar].W);
        HudPlacement.Top(_toasts, f[HudPart.Toasts]);
        if (Shows(_strip)) HudPlacement.Bottom(_strip, f[HudPart.Loading]);
        if (f.Rects.TryGetValue(HudPart.Rail, out var rail)) HudPlacement.Fill(_rail!, rail);
        if (f.Rects.TryGetValue(HudPart.ToolPanel, out var panel)) { _toolPanel!.FitTo(panel.H); HudPlacement.Fill(_toolPanel, panel); }
        if (f.Rects.TryGetValue(HudPart.Hints, out var hints) && _hints is { } h && IsInstanceValid(h)) HudPlacement.Fill(h, hints);
        var table = f[HudPart.Table];
        if (setup) { HudPlacement.Fill(_tableBox, table); HudPlacement.Fill(_veil, table); }
        else
        {
            HudPlacement.Fill(_sideColumn, table);
            // Game settings as tall as the page under it: its settings scroll inside, Start setup stays in view.
            if (_lobbyPanel is { } lp && IsInstanceValid(lp) && _lobby is { } page && IsInstanceValid(page))
            {
                var height = MathF.Max(0, table.H - 2 * Space.XL - page.Position.Y);
                if (lp.CustomMinimumSize.Y != height) lp.CustomMinimumSize = new Vector2(LobbyColumnWidth, height);
            }
        }
    }

    static (float, float) FitHints(KeyHintBar bar, HudRect slot) { bar.FitTo(slot.W); return (slot.W, bar.GetCombinedMinimumSize().Y); }

    (float, float) PlaceCard(HudRect slot) { _terrainCard!.Place(slot); return (_terrainCard.Size.X, _terrainCard.Size.Y); }

    /// <summary>The corner keeps to its slot's width: the game's name gives up what Home and the tail take, and clips.</summary>
    void PlaceCorner(HudRect slot)
    {
        var others = _corner.GetCombinedMinimumSize().X - _status.GetCombinedMinimumSize().X;   // Home, the tail and the gaps
        var full = _status.GetThemeFont("font").GetStringSize(_status.Text, HorizontalAlignment.Left, -1, _status.GetThemeFontSize("font_size")).X;
        var width = new Vector2(MathF.Ceiling(Math.Min(full, Math.Max(0, slot.W - others))), 0);
        if (_status.CustomMinimumSize != width) _status.CustomMinimumSize = width;   // only a change: each set queues another layout
        HudPlacement.Top(_corner, slot);
    }

    static bool Shows(Control? c) => c is not null && IsInstanceValid(c) && c.Visible;

    void FreePlayPanels()
    {
        if (Input is not null && IsInstanceValid(Input)) Input.PieceRightClicked -= _onPieceRight;
        if (_onFollow is not null) _session.EventsApplied -= _onFollow;
        _onFollow = null;
        _animator?.Dispose(); _animator = null;
        foreach (var node in new Node?[] { _replay, _header, _roster, _card, _decision, _dice, _logDrawer, _undo, _banner, _end, _keys, _hover, _violations, _sight, _targets, _fx, _sounds, _rings, _modelMarks, _markers, _floating, _tableLayer, _menu })
            if (node is not null && IsInstanceValid(node)) node.QueueFree();
        _header = null; _card = null; _decision = null; _dice = null; _logDrawer = null; _end = null; _keys = null;
        _hover = null; _violations = null; _sight = null; _targets = null; _fx = null; _sounds = null; _tableLayer = null; _undo = null; _menu = null;
        _replay = null; _roster = null; _banner = null; _markers = null; _floating = null; _rings = null; _modelMarks = null;
        _onPieceRight = null; _onItem = null;
    }

    /// <summary>The team menu, from the header's team names (spec → Layout): what the team panel's right-click opened.</summary>
    void OpenTeamMenu(Guid teamId, Vector2 at)
    {
        if (MenuCtx() is { } ctx) _menu?.Open(Menus.Team(ctx, teamId), at);
    }

    /// <summary>A unit card group row's click (ModelGroup.Next) selects that one model on the table (spec → Unit card).</summary>
    void SelectModel(Guid modelId)
    {
        if (_session.Projection?.Models.GetValueOrDefault(modelId) is { } model) Input.Select(model.UnitId, modelId);
    }

    void ShowTargets()
    {
        if (_targets is null || !IsInstanceValid(_targets)) return;
        if (_decision?.Targets is { } t) _targets.Show(t.Groups, t.Assigned); else _targets.Clear();
        if (_sight is not null && IsInstanceValid(_sight))
            _sight.ShowAssigned(_decision?.Targets?.Groups ?? [], _decision?.Targets is { } a ? new Dictionary<string, Guid>(a.Assigned) : new Dictionary<string, Guid>());
    }

    /// <summary>What the menus read, built once per open; null before the game and its projection arrive.</summary>
    MenuContext? MenuCtx() => _session.Game is { } game && _session.Projection is { } p
        ? new MenuContext(game, p, _session.Log, _session.IsWatching, _session.MyTeamId, AskViewModel.Mine(p, game, _session.MyTeamId),
            _session.Grantable, _session.DeployInside, _session.MaySetAside, Input.Locks)
        : null;

    /// <summary>
    /// The settling work behind the curtain, a frame each (LoadSettled.Then), so none of it costs a frame after the curtain lifts: the unit card's
    /// controls (UnitCard.Prebuild), a move measured once (MoveWarmup), a move Ask's meshes drawn once (DecisionBox.WarmMove), a hover rehearsed on
    /// a unit of another team (its label and threat rings built and drawn) with the battle effects' flashes drawn beside it and every glyph the
    /// play screen's text uses (GlyphWarmup), held a moment so the pool's ring build lands and the pipelines compile, then put back; last the
    /// loading's garbage collected.
    /// </summary>
    void QueueSettling()
    {
        _settled.Then(() => _card?.Prebuild());
        _settled.Then(() => { if (_session.Projection is { } p) MoveWarmup.Run(p, Table.Volumes, Table.Size); });
        _settled.Then(() => _decision?.WarmMove());
        var fx = new List<Node>(); var since = TimeSpan.Zero;
        _settled.Then(() =>
        {
            since = TimeSpan.FromMilliseconds(Time.GetTicksMsec());
            fx.AddRange(GlyphWarmup.Warm(Table, _hud));
            if (RehearsedUnit() is not { } unit) return;
            Input.HoverUnit(unit);
            if (Table.Pieces.OfType<PieceNode>().FirstOrDefault(n => n.UnitId == unit) is { } piece)
                foreach (var node in BattleFx.WarmupNodes()) { node.Position += piece.Position + new Vector3(0, 1, 0); Table.AddChild(node); fx.Add(node); }
        });
        _settled.Then(() => TimeSpan.FromMilliseconds(Time.GetTicksMsec()) - since >= TimeSpan.FromMilliseconds(400));
        _settled.Then(() => { Input.HoverUnit(null); foreach (var node in fx) node.QueueFree(); fx.Clear(); });
        _settled.Then(() => GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true));
    }

    /// <summary>The unit the settling hover rehearses: one on the table of a team I do not act for, else any on the table.</summary>
    Guid? RehearsedUnit()
    {
        if (_session.Projection is not { } p || _session.Game is not { } game) return null;
        var units = Table.Pieces.OfType<PieceNode>().Select(n => n.UnitId).Distinct().Where(p.Units.ContainsKey).ToList();
        bool Mine(Guid u) => game.Participants.FirstOrDefault(x => x.Id == p.Units[u].ParticipantId)?.TeamId is { } t && t == _session.MyTeamId;   // the team I act for: one account may hold both, and the threat rings are of the others
        return units.Where(u => !Mine(u)).Cast<Guid?>().FirstOrDefault() ?? units.Cast<Guid?>().FirstOrDefault();
    }
}
