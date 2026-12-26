using Godot;
using Tabletop.Client.Core;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Table;

/// <summary>What others are doing, drawn in their team's colour and never animated: cursors, measurements, held pieces, ghosts, and their rulers; and every ping, mine too.</summary>
public partial class PresenceOverlay : Node3D
{
    TableView _view = null!; Session _session = null!;
    readonly CylinderMesh _coneMesh = new() { TopRadius = 0, BottomRadius = 0.25f, Height = 0.8f };
    readonly Dictionary<Guid, (MeshInstance3D Cone, Label3D Name)> _cursors = new();
    readonly Dictionary<Guid, RulerNode> _measures = new();
    // By who placed it as well as the piece: two teammates can each hold a placement of the same unit, and each one's nodes go with their own presence.
    readonly Dictionary<(Guid By, Guid Piece), RulerNode> _rulers = new();
    readonly Dictionary<(Guid By, Guid Piece), Node3D> _ghosts = new();
    readonly Dictionary<Guid, Presence> _drawn = new();          // what this overlay last drew per participant
    readonly Dictionary<Guid, HashSet<Guid>> _lit = new();       // the models each participant lights, an overlay over the Ask's glow and the selection

    readonly PingArrows _pings = new();

    public void Bind(TableView view, Session session)
    {
        _view = view; _session = session;
        var layer = new CanvasLayer(); layer.AddChild(_pings); AddChild(layer);
        session.PresenceChanged += Draw; session.Pinged += OnPing; view.SharedPickChanged += DrawAll;
    }

    public override void _ExitTree()
    {
        if (_session is null) return;
        _session.PresenceChanged -= Draw; _session.Pinged -= OnPing;
        if (IsInstanceValid(_view)) _view.SharedPickChanged -= DrawAll;
    }

    void DrawAll() { foreach (var id in _drawn.Keys.ToList()) Draw(id); }

    Color ColourOf(Guid participantId)
    {
        var teamId = _session.Game?.Participants.FirstOrDefault(p => p.Id == participantId)?.TeamId;
        var ordinal = _session.Game?.Teams.FirstOrDefault(t => t.Id == teamId)?.Ordinal ?? 0;
        return ordinal == 0 ? Colors.LightGray : Palette.Team(ordinal);
    }

    /// <summary>Presence arrives 20 times a second per participant: the cursor, rulers and ghosts are made once and moved, not built again.</summary>
    void Draw(Guid participantId)
    {
        var value = _session.Others.Of(participantId);
        if (value is null) { Release(participantId); _view.Redraw(); return; }   // a held piece returns to where the projection has it
        var previous = _drawn.GetValueOrDefault(participantId)?.Placements ?? [];
        _drawn[participantId] = value;
        var colour = ColourOf(participantId);
        var lit = new HashSet<Guid>();
        DrawCursor(participantId, value.Cursor, colour, lit);
        if (value.Measurement is { } m)
        {
            if (!_measures.TryGetValue(participantId, out var ruler)) { AddChild(ruler = new RulerNode()); _measures[participantId] = ruler; }
            ruler.Show(m.From, m.To, MeasureReading.Of(m.From, m.To, m.Mode ?? MeasureMode.Horizontal), colour);   // the sender's mode, so both read one number
        }
        else if (_measures.Remove(participantId, out var gone)) gone.QueueFree();
        // The last update's rulers and ghosts are reused for the pieces still placed; the rest are freed after.
        var keptRulers = new Dictionary<Guid, RulerNode>(); var kept = new Dictionary<Guid, Node3D>();
        foreach (var placement in previous)
        {
            if (_rulers.Remove((participantId, placement.PieceId), out var r)) keptRulers[placement.PieceId] = r;
            if (_ghosts.Remove((participantId, placement.PieceId), out var g)) kept[placement.PieceId] = g;
        }
        try { DrawPlacements(value, colour, lit, keptRulers, kept); }
        finally { foreach (var r in keptRulers.Values) r.QueueFree(); foreach (var g in kept.Values) g.QueueFree(); }
        Light(participantId, lit, colour);
    }

    void DrawCursor(Guid participantId, Cursor? cursor, Color colour, HashSet<Guid> lit)
    {
        if (cursor is not { } c) { if (_cursors.Remove(participantId, out var gone)) gone.Cone.QueueFree(); return; }
        if (!_cursors.TryGetValue(participantId, out var drawn))
        {
            var cone = new MeshInstance3D { Mesh = _coneMesh };
            var label = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 36, PixelSize = Palette.ScreenPixel, FixedSize = true, OutlineSize = 10, NoDepthTest = true,
                HorizontalAlignment = HorizontalAlignment.Left, Offset = new Vector2(30, 0) };
            cone.AddChild(label); AddChild(cone);
            _cursors[participantId] = drawn = (cone, label);
        }
        drawn.Cone.Position = WorldFrame.ToGodot(c.Point) + Vector3.Up * 0.5f;
        drawn.Cone.MaterialOverride = Palette.Translucent(colour);
        var name = _session.Game is { } game ? new Names(game, null).Participant(participantId) : Names.Short(participantId);
        if (drawn.Name.Text != name) drawn.Name.Text = name;
        if (drawn.Name.Modulate != colour) drawn.Name.Modulate = colour;
        if (c.Target is { } target) lit.Add(target);
    }

    void DrawPlacements(Presence value, Color colour, HashSet<Guid> lit, Dictionary<Guid, RulerNode> keptRulers, Dictionary<Guid, Node3D> kept)
    {
        foreach (var placement in value.Placements)
        {
            if (placement.Kind == PlacementKind.Held)
            {
                Node3D? node = _view.PieceAt(placement.PieceId) ?? (Node3D?)_view.TerrainAt(placement.PieceId) ?? _view.MarkerAt(placement.PieceId);
                if (node is null) continue;
                node.Position = WorldFrame.ToGodot(placement.Position); node.Rotation = new Vector3(0, WorldFrame.Radians(placement.Yaw), 0);
                if (node is PieceNode) lit.Add(placement.PieceId);
                if (StartOf(placement.PieceId) is not { } s) continue;
                if (!keptRulers.Remove(placement.PieceId, out var ruler)) AddChild(ruler = new RulerNode());
                ruler.Show(s, placement.Position, MoveRuler.Read(s.Horizontal, placement.Position.Horizontal, null), colour); _rulers[(value.ParticipantId, placement.PieceId)] = ruler;
            }
            else if (_view.SharedPick.Contains(placement.PieceId)) continue;                     // the team's one layout: the decision box's ghosts are it
            else if (kept.Remove(placement.PieceId, out var ghost))
            {
                if (ghost is PieceNode) { ghost.Position = WorldFrame.ToGodot(placement.Position); ghost.Rotation = new Vector3(0, WorldFrame.Radians(placement.Yaw), 0); }
                else ghost.Position = WorldFrame.ToGodot(placement.Position) + Vector3.Up * 0.75f;
                _ghosts[(value.ParticipantId, placement.PieceId)] = ghost;
            }
            else
            {
                // The model's own ghost, mesh and all, where and as they turned it; a piece the projection lacks keeps the plain marker.
                ghost = GhostLooks.Proposed(_session.Projection, placement) is { } look ? (Node3D)_view.Ghost(look, Palette.Ghost)
                    : new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.6f, Height = 1.5f }, Position = WorldFrame.ToGodot(placement.Position) + Vector3.Up * 0.75f, MaterialOverride = Palette.Translucent(Palette.Ghost) };
                AddChild(ghost); _ghosts[(value.ParticipantId, placement.PieceId)] = ghost;
            }
        }
    }

    /// <summary>Lights the models a participant points at or holds in their colour, over whatever else lights them; the ones let go show what was under.</summary>
    void Light(Guid participantId, HashSet<Guid> now, Color colour)
    {
        foreach (var id in _lit.GetValueOrDefault(participantId) ?? []) if (!now.Contains(id)) _view.PieceAt(id)?.SetOverlay(participantId, HighlightLayer.Presence, null);
        foreach (var id in now) _view.PieceAt(id)?.SetOverlay(participantId, HighlightLayer.Presence, colour);
        if (now.Count > 0) _lit[participantId] = now; else _lit.Remove(participantId);
    }

    void Release(Guid participantId)
    {
        if (_cursors.Remove(participantId, out var c)) c.Cone.QueueFree();
        if (_measures.Remove(participantId, out var m)) m.QueueFree();
        if (_drawn.Remove(participantId, out var previous))
            foreach (var placement in previous.Placements)
            { if (_rulers.Remove((participantId, placement.PieceId), out var r)) r.QueueFree(); if (_ghosts.Remove((participantId, placement.PieceId), out var g)) g.QueueFree(); }
        Light(participantId, [], default);
    }

    /// <summary>The start the viewer already holds: the projection's placement, or the draft's (presence → drawn "against the start position already in their projection").</summary>
    Point3? StartOf(Guid pieceId)
    {
        var p = _session.Projection; var t = p?.Board.Table ?? _session.Draft;
        if (p?.Models.GetValueOrDefault(pieceId)?.Location is OnTable on) return on.Placement.Position;
        return t?.Terrain.FirstOrDefault(x => x.Id == pieceId)?.Position ?? t?.Markers.FirstOrDefault(m => m.Id == pieceId)?.Position;
    }

    void OnPing(Ping ping) => _pings.Add(WorldFrame.ToGodot(ping.Point), ColourOf(ping.Sender));
}
