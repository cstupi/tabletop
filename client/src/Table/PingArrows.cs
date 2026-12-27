using Godot;
using Tabletop.Client.Core;

namespace Tabletop.Client.Table;

/// <summary>The pings in the air (PingArrow): a vertical arrow and a ring in the sender's colour, one size on screen at any zoom, over whatever stands in front of the point.</summary>
public partial class PingArrows : Control
{
    readonly List<(Vector3 At, Color Colour, ulong Start)> _live = [];

    public PingArrows() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; }

    public void Add(Vector3 at, Color colour) => _live.Add((at, colour, Time.GetTicksMsec()));

    static double Alpha(ulong start) => PingArrow.Alpha((Time.GetTicksMsec() - start) / 1000.0);

    public override void _Process(double delta)
    {
        if (_live.Count == 0) return;
        _live.RemoveAll(p => Alpha(p.Start) <= 0);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (GetViewport().GetCamera3D() is not { } camera) return;
        foreach (var (at, colour, start) in _live)
        {
            if (camera.IsPositionBehind(at)) continue;
            var tip = camera.UnprojectPosition(at); var alpha = (float)Alpha(start);
            var fill = colour with { A = alpha }; var edge = new Color(0.02f, 0.03f, 0.05f, alpha);
            DrawArc(tip, PingArrow.Ring, 0, Mathf.Tau, 40, edge, 6, true); DrawArc(tip, PingArrow.Ring, 0, Mathf.Tau, 40, fill, 3, true);
            var outline = PingArrow.Outline.Select(p => tip + new Vector2(p.X, p.Y)).ToArray();
            DrawPolyline([.. outline, outline[0]], edge, 4, true); DrawColoredPolygon(outline, fill);
        }
    }
}
