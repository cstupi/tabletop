using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Theming;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Projection = Tabletop.Protocol.Projection;

namespace Tabletop.Client.Table;

/// <summary>One scene for setup and play. Draws from the draft or the projection; never holds truth of its own.</summary>
public partial class TableView : Node3D
{
    Session _session = null!; MeshLoader _meshes = null!;
    readonly SlabNode _slab = new(); readonly Node3D _pieces = new(), _terrain = new(), _markers = new(), _zones = new(), _ghosts = new();
    public OrbitCamera Camera { get; } = new();
    /// <summary>The open move Ask's paths and footprints (MovePaths.Proposed), drawn by the decision box; the last move's are LastMovePath's.</summary>
    public MovePathNode Paths { get; } = new();
    /// <summary>The placed ghosts' unit coherency (CoherencyView): rings, and a line per model out of it; drawn by the decision box.</summary>
    public CoherencyNode Coherency { get; } = new();
    public TableSize Size { get; private set; } = new(72, 48);
    VisualRef _texture;   // the print the slab draws: a new size or print rebuilds it
    Task? _slabDrawn;     // the slab's last Set: null before the first
    /// <summary>The board is drawn: its print has loaded (the loading curtain waits for it).</summary>
    public bool SlabReady => _slabDrawn is { IsCompleted: true };
    /// <summary>The meshes this table is loading, for the loading strip; null before Bind.</summary>
    public AssetProgress? MeshProgress => _meshes?.Progress;
    public IReadOnlyList<WorldVolume> Volumes { get; private set; } = [];
    /// <summary>Ids whose nodes Redraw leaves where they are: a drop the server has not answered, a drag in hand.</summary>
    public Func<Guid, bool> IsHeld { get; set; } = _ => false;
    /// <summary>The models of my team's deployment pick, whose one layout this client draws itself: PresenceOverlay draws no teammate's copy of them.</summary>
    public IReadOnlySet<Guid> SharedPick { get => _sharedPick; set { if (_sharedPick.SetEquals(value)) return; _sharedPick = value; if (value.Count > 0) SharedPickChanged?.Invoke(); } }
    IReadOnlySet<Guid> _sharedPick = new HashSet<Guid>();
    public event Action? SharedPickChanged;
    /// <summary>The models the Animator is gliding now.</summary>
    public HashSet<Guid> Gliding { get; } = new();
    /// <summary>A model's node a batch of events takes off the table: true when the callee took it out of the model layer (a removed model
    /// falls, BattleFx); false drops it at once. Not asked on a new board.</summary>
    public Func<PieceNode, bool>? Removing { get; set; }
    bool _redrawingEvents;
    /// <summary>The selected piece's id, which setup edits (its volumes draw in full while setup edits it).</summary>
    public Func<Guid?> Selected { get; set; } = () => null;

    public override void _Ready()
    {
        foreach (var n in new Node[] { _slab, _pieces, _terrain, _markers, _zones, _ghosts, Camera, Paths, Coherency }) AddChild(n);
        (_key, _environment) = TableLighting.AddTo(this);
        ApplyGraphics();
        Camera.Current = true;
    }

    DirectionalLight3D _key = null!; Godot.Environment _environment = null!; GraphicsProfile? _graphics;
    Action? _onBoard, _onGame, _onBuiltins, _onSettings, _onTheme, _onFacts; Action<IReadOnlyList<GameEvent>>? _onEvents;
    /// <summary>The open move's objective preview (DecisionBox, ObjectiveReach): each named marker drawn as it would stand after the move. Null outside one.</summary>
    IReadOnlyDictionary<Guid, ObjectiveForecast>? _objectivePreview;
    GameStatus? _status;

    public override void _ExitTree()
    {
        if (_session is null) return;
        _meshes.Dispose();
        _session.FactsChanged -= _onFacts;
        _session.BoardChanged -= _onBoard; _session.EventsApplied -= _onEvents; _session.GameChanged -= _onBoard; _session.GameChanged -= _onGame;
        BuiltinContent.Changed -= _onBuiltins; _session.SettingsChanged -= _onSettings; Ui.Changed -= _onTheme;
    }

    /// <summary>A new built-in catalog: the slab's texture and every built-in piece's mesh are drawn again from it.</summary>
    void RedrawBuiltins()
    {
        if (Table is { } table) _slabDrawn = _slab.Set(Size, _texture = table.Texture, _meshes.Progress);
        foreach (var n in _terrain.GetChildren().OfType<TerrainNode>()) if (n.Drawn.Mesh.IsBuiltin) LoadTerrainMesh(n, n.Drawn);
    }

    public void Bind(Session session)
    {
        if (_session is not null) throw new InvalidOperationException("TableView is already bound.");
        _session = session;
        _meshes = new MeshLoader(Main.Instance.Cache, session.Management, session.GameId!.Value);
        _meshes.RefreshManifest();
        _status = session.Game?.Status;
        _onBoard = Redraw; _onEvents = _ => { _redrawingEvents = true; try { Redraw(); } finally { _redrawingEvents = false; } };
        // The manifest lists the game's assets by who has picked what; it is fetched again when play starts, when every army is in.
        _onGame = () => { var status = _session.Game?.Status; if (status == GameStatus.Playing && _status != GameStatus.Playing) _meshes.RefreshManifest(); _status = status; };
        session.BoardChanged += _onBoard; session.EventsApplied += _onEvents; session.GameChanged += _onBoard; session.GameChanged += _onGame;
        _onBuiltins = RedrawBuiltins; BuiltinContent.Changed += _onBuiltins;
        _onFacts = () => { if (Table is { } t) SyncMarkers(t); }; session.FactsChanged += _onFacts;   // the objective standing rides on ModelFacts
        _onSettings = () => { RefreshLooks(); ApplyGraphics(); }; session.SettingsChanged += _onSettings;
        _onTheme = Redraw; Ui.Changed += _onTheme;   // team colours (the colour-blind palette) tint pieces, zones and markers
        Redraw(); Camera.FocusOn(Size);
        var last = new LastMovePath(); AddChild(last); last.Bind(session, this);
    }

    /// <summary>Settings → Graphics on the table's SubViewport (MSAA, Render scale, LOD threshold), the environment (SSAO) and the key light (shadow splits, distance, softness); the Hud is in the root viewport.</summary>
    void ApplyGraphics()
    {
        var p = Main.Instance.Session.Settings.Graphics;
        if (p == _graphics) return;
        GraphicsApplier.ApplyViewport(GetViewport(), p); GraphicsApplier.ApplyKeyLight(_key, p); GraphicsApplier.ApplyEnvironment(_environment, p); _graphics = p;
    }

    /// <summary>The fingerprint of what TerrainFade last measured: the terrain and every model and ghost node's position. A drag moves a node
    /// without an event, so the table checks each frame and measures again only when it changed.</summary>
    int _fadeStamp;

    public override void _Process(double delta)
    {
        if (_session is null || Table is not { } table) return;
        foreach (var n in _pieces.GetChildren().OfType<PieceNode>()) n.SetMoving(IsHeld(n.ModelId) || Gliding.Contains(n.ModelId));
        var stamp = new HashCode(); stamp.Add(table.Terrain.Count); foreach (var t in table.Terrain) stamp.Add(t);
        var bodies = _pieces.GetChildren().OfType<PieceNode>().Concat(_ghosts.GetChildren().OfType<PieceNode>()).ToList();
        foreach (var n in bodies) { stamp.Add(n.GlobalPosition); stamp.Add(n.Body); }
        if (stamp.ToHashCode() is var h && h == _fadeStamp) return;
        _fadeStamp = h;
        var models = bodies.Select(n => new PlacedModel(n.Body, new Placement(WorldFrame.FromGodot(n.GlobalPosition), new Yaw(0)))).ToList();
        var occupied = TerrainFade.Occupied(table.Terrain, models);
        foreach (var n in _terrain.GetChildren().OfType<TerrainNode>()) n.SetFaded(occupied.Contains(n.PlacementId));
    }

    /// <summary>Show hitboxes, Show terrain hitboxes and the selection, on every drawn model and terrain piece: a setting or selection change applies at once.</summary>
    public void RefreshLooks()
    {
        if (_session is null) return;
        var show = _session.Settings.ShowHitboxes; var showTerrain = _session.Settings.ShowTerrainHitboxes; var selected = Selected();
        foreach (var n in _pieces.GetChildren().OfType<PieceNode>()) n.SetShowHitboxes(show);
        foreach (var n in _terrain.GetChildren().OfType<TerrainNode>()) n.SetLook(showTerrain, HitboxLook.Selected(n.PlacementId, selected));
    }

    TableState? Table => _session.Projection?.Board.Table ?? _session.Draft;

    public void Redraw()
    {
        var table = Table;
        if (table is null) { Clear(); return; }
        if (table.Size != Size || table.Texture != _texture || _slabDrawn is null) { Size = table.Size; _slabDrawn = _slab.Set(Size, _texture = table.Texture, _meshes.Progress); }
        Volumes = table.Terrain.SelectMany(t => t.WorldVolumes()).ToList();
        Sync(_terrain, table.Terrain, t => t.Id, BoardDiff.SameShape,
            t => { var n = new TerrainNode { PlacementId = t.Id }; n.Build(t); n.SetLook(_session.Settings.ShowTerrainHitboxes, HitboxLook.Selected(t.Id, Selected())); LoadTerrainMesh(n, t); return n; }, (n, t) => n.Place(t));
        SyncMarkers(table);
        var teams = _session.Game?.Teams ?? [];
        Sync(_zones, ZonesShown(table, _session.Projection, teams).Select(z => (Zone: z, Size, Legs: _session.Zones, Colour: ZoneColour(z, teams))).ToList(), x => x.Zone.Id, (a, b) => a == b,
            x => { var n = new ZoneNode(); n.Build(x.Zone, x.Size, x.Legs, x.Colour); return n; }, (_, _) => { });
        var onTable = _session.Projection?.Models.Values.Where(m => m.Location is OnTable).ToList() ?? [];
        // Each model's proxy takes its team's tint, recoloured on every redraw so it follows ownership as GameInfo arrives.
        Color Tint(ModelInPlay m) => Palette.Tinted(_session.Projection is { } p && _session.Game is { } g ? SheetFocus.TeamOf(p, g, m.UnitId)?.Ordinal : null);
        Sync(_pieces, onTable, m => m.Id, (_, _) => true,
            m => { var n = new PieceNode { ModelId = m.Id, UnitId = m.UnitId }; n.SetBody(m.Slot.Base, m.Slot.Height); n.SetShowHitboxes(_session.Settings.ShowHitboxes); n.SetTint(Tint(m)); Place(n, m); LoadPieceMesh(n, m); return n; },
            (n, m) => { n.SetTint(Tint(m)); Place(n, m); });
    }

    /// <summary>The objective markers alone: the disc in its holder's colour, the ring and chip by the round-end forecast (ObjectiveView.Looks over
    /// Session.Objectives, the open move's preview winning). Called by Redraw, on each ModelFacts and as the preview changes, which a drag frame does:
    /// it touches no other layer, so a dragged ghost stays where it is.</summary>
    void SyncMarkers(TableState table)
    {
        // One disc per id: a play marker wins over a setup marker of the same id, and a destroyed one is gone.
        var markers = _session.Projection?.MarkersOnTable ?? table.Markers;
        Color? ControlColour(Marker m) => _session.Projection?.Control.TryGetValue(m.Id, out var holder) == true
            && _session.Game?.Teams.FirstOrDefault(t => t.Id == holder) is { } team ? Palette.Team(team.Ordinal) : null;
        var range = _session.MarkerRange;
        var looks = _session.Projection is { } p && _session.Game is { } game ? ObjectiveView.Looks(p, game, _session.Objectives, _objectivePreview) : null;
        ObjectiveLook LookOf(Marker m) => looks?.GetValueOrDefault(m.Id) ?? ObjectiveLook.Plain;
        Sync(_markers, markers.Select(m => (Marker: m, Team: ControlColour(m), Range: range, Look: LookOf(m))).ToList(), x => x.Marker.Id,
            (a, b) => BoardDiff.SameShape(a.Marker, b.Marker) && a.Team == b.Team && a.Range == b.Range && a.Look.Equals(b.Look),
            x => { var n = new MarkerNode { MarkerId = x.Marker.Id }; n.Build(x.Marker, x.Team, x.Range, x.Look); return n; }, (n, x) => n.Place(x.Marker));
    }

    /// <summary>The open placement's terrain preview over its ghosts (terrain standing spec), drawn by UnitMarkerNodes; null while no ghosts are down.</summary>
    public StandingView? Standing { get; private set; }
    public event Action? StandingChanged;

    /// <summary>Show the placement's terrain preview, or null to take it down (the Ask closed, the placement ended).</summary>
    public void PreviewStanding(StandingView? view)
    {
        if (view is null && Standing is null) return;
        if (view is not null && view.Equals(Standing)) return;
        Standing = view;
        StandingChanged?.Invoke();
    }

    /// <summary>The open move's objective preview, or null to draw the server's standing again (the Ask closed).</summary>
    public void PreviewObjectives(IReadOnlyDictionary<Guid, ObjectiveForecast>? preview)
    {
        if (preview is null && _objectivePreview is null) return;
        _objectivePreview = preview;
        if (Table is { } t) SyncMarkers(t);
    }

    /// <summary>Put the named models' nodes back on the projection's placements, held or not: a move Ask that starts again from the server's positions.</summary>
    public void Snap(IEnumerable<Guid> modelIds)
    {
        foreach (var id in modelIds)
            if (PieceAt(id) is { } node && _session.Projection?.Models.GetValueOrDefault(id) is { Location: OnTable } m) Place(node, m);
    }

    /// <summary>
    /// Setup (no projection): every ordinal, grey without a team. Play: each team's zone through round 0 — deployment, then the
    /// phases before the first round — and none once round 1 has started.
    /// </summary>
    static IReadOnlyList<DeploymentZone> ZonesShown(TableState table, Projection? p, IReadOnlyList<Team> teams) =>
        p is null ? table.Zones
        : p.Scheduler.Round >= 1 ? []
        : table.Zones.Where(z => teams.Any(t => t.Ordinal == z.TeamOrdinal)).ToList();

    static Color ZoneColour(DeploymentZone z, IReadOnlyList<Team> teams) => teams.Any(t => t.Ordinal == z.TeamOrdinal) ? Palette.Team(z.TeamOrdinal) with { A = 0.35f } : Palette.Unassigned;

    static void Place(PieceNode n, ModelInPlay m)
    {
        var p = ((OnTable)m.Location).Placement;
        n.Position = WorldFrame.ToGodot(p.Position); n.Rotation = new Vector3(0, WorldFrame.Radians(p.Yaw), 0);
    }

    /// <summary>
    /// One layer against what its nodes last drew (<see cref="BoardDiff"/>): a removed id's node goes, a new id gets a node, a
    /// reshaped one is replaced, and a kept one only takes its transform, which also snaps back a drag the server did not take.
    /// A held id is left as it is, and keeps what it last drew until it is let go.
    /// </summary>
    void Sync<TNode, TItem>(Node parent, IReadOnlyList<TItem> items, Func<TItem, Guid> id, Func<TItem, TItem, bool> sameShape, Func<TItem, TNode> create, Action<TNode, TItem> place)
        where TNode : Node3D, IDrawn<TItem>
    {
        var nodes = parent.GetChildren().OfType<TNode>().ToDictionary(n => n.Id);
        var diff = BoardDiff.Of(nodes.ToDictionary(kv => kv.Key, kv => kv.Value.Drawn), items, id, sameShape);
        foreach (var key in diff.Removed)
            if (!(_redrawingEvents && nodes[key] is PieceNode piece && Removing?.Invoke(piece) == true)) Drop(nodes[key]);
        foreach (var item in diff.Reshaped) if (!IsHeld(id(item))) { Drop(nodes[id(item)]); Add(item); }
        foreach (var item in diff.Kept) if (!IsHeld(id(item))) { var n = nodes[id(item)]; n.Drawn = item; place(n, item); }
        foreach (var item in diff.Added) Add(item);
        void Add(TItem item) { var n = create(item); n.Drawn = item; parent.AddChild(n); }
        if (parent == _pieces && (diff.Removed.Count > 0 || diff.Reshaped.Count > 0 || diff.Added.Count > 0)) _pieceIndex = null;
    }

    /// <summary>Out of the tree now, so a lookup by id this frame finds only the live node; freed at the end of the frame.</summary>
    static void Drop(Node n) { n.GetParent().RemoveChild(n); n.QueueFree(); }

    void LoadPieceMesh(PieceNode n, ModelInPlay m)
    {
        if (m.Slot.AssetId is { } asset) LoadMesh(n, asset, WorldFrame.ToGodot(((OnTable)m.Location).Placement.Position));
    }
    // A loaded asset comes back at once (MeshLoader keeps it resolved), so a node never draws a frame without it.
    async void LoadMesh(PieceNode n, Guid asset, Vector3 at)
    {
        var scene = await _meshes.LoadAssetAsync(asset, Camera.IsInsideTree() ? Camera.GlobalPosition : Camera.Position, at);
        if (!IsInstanceValid(n) || n.IsQueuedForDeletion()) { scene?.QueueFree(); return; }
        n.SetMesh(scene);
    }
    // A built-in's group mesh is fitted to the placement's first volume; an asset's mesh carries its own scale.
    async void LoadTerrainMesh(TerrainNode n, TerrainPlacement t)
    {
        var scene = t.Mesh.IsBuiltin ? await _meshes.LoadBuiltinAsync(t.Mesh.Builtin!, t.Volumes.Count > 0 ? t.Volumes[0].Volume : null) : await _meshes.LoadAssetAsync(t.Mesh.AssetId!.Value, Camera.GlobalPosition, WorldFrame.ToGodot(t.Position));
        if (!IsInstanceValid(n)) { scene?.QueueFree(); return; }
        n.SetMesh(scene);
    }

    /// <summary>
    /// The placement ghosts (in-game UX spec → Deployment placement): one node per relocation at its OnTable placement, in the ghost
    /// colour, for models on the shelf or inside a container (a disembark's passengers, MoveRuler.ExitStart). An occupant has no piece
    /// node, so its ghost is its only node. They live in their own child, which Redraw never diffs, so a board event arriving mid-answer
    /// cannot delete them and their dragged positions survive until the player commits; ClearExitGhosts clears them.
    /// </summary>
    public void ShowGhosts(IReadOnlyList<ModelRelocation> placements)
    {
        ClearExitGhosts();
        if (_session.Projection is not { } p) return;
        foreach (var g in GhostLooks.Placing(p, placements)) _ghosts.AddChild(Ghost(g, Palette.Ghost));
    }

    /// <summary>A ghost of a model (<see cref="GhostLook"/>): its hitbox at once, its own mesh — the placed model's, from the same loader
    /// and template — when it has one and it has loaded. Not in any layer: the caller parents it.</summary>
    public PieceNode Ghost(GhostLook g, Color colour)
    {
        var n = new PieceNode { ModelId = g.ModelId, UnitId = g.UnitId };
        n.SetBody(g.Base, g.Height);
        n.Position = WorldFrame.ToGodot(g.At.Position);
        n.Rotation = new Vector3(0, WorldFrame.Radians(g.At.Yaw), 0);
        n.SetGhost(colour);
        if (g.AssetId is { } asset) LoadMesh(n, asset, n.Position);
        return n;
    }

    public void ClearExitGhosts() { foreach (var c in _ghosts.GetChildren()) Drop(c); }
    public bool IsExitGhost(Guid modelId) => _ghosts.GetChildren().OfType<PieceNode>().Any(p => p.ModelId == modelId);

    /// <summary>The projection's node first, then a disembark ghost — an occupant has only the ghost, and never both at once.</summary>
    public PieceNode? PieceAt(Guid modelId)
    {
        if (_pieceIndex is null) { _pieceIndex = new(); foreach (var n in _pieces.GetChildren()) if (n is PieceNode p) _pieceIndex[p.ModelId] = p; }
        if (_pieceIndex.TryGetValue(modelId, out var piece) && IsInstanceValid(piece) && piece.GetParent() == _pieces) return piece;
        foreach (var n in _ghosts.GetChildren()) if (n is PieceNode g && g.ModelId == modelId) return g;
        return null;
    }
    /// <summary>The model layer by id, rebuilt on the next lookup after the layer gains or loses a node: callers look pieces up every frame.</summary>
    Dictionary<Guid, PieceNode>? _pieceIndex;
    public TerrainNode? TerrainAt(Guid id) => _terrain.GetChildren().OfType<TerrainNode>().FirstOrDefault(t => t.PlacementId == id);
    public MarkerNode? MarkerAt(Guid id) => _markers.GetChildren().OfType<MarkerNode>().FirstOrDefault(m => m.MarkerId == id);
    public IEnumerable<Node3D> Pieces => _pieces.GetChildren().OfType<Node3D>().Concat(_ghosts.GetChildren().OfType<Node3D>())
        .Concat(_terrain.GetChildren().OfType<Node3D>()).Concat(_markers.GetChildren().OfType<Node3D>());

    void Clear() { foreach (var parent in new[] { _pieces, _terrain, _markers, _zones, _ghosts }) foreach (var c in parent.GetChildren()) Drop(c); _pieceIndex = null; }
}

/// <summary>A table node by its board id, with the item it was last built or placed from.</summary>
public interface IDrawn<TItem> { Guid Id { get; } TItem Drawn { get; set; } }
