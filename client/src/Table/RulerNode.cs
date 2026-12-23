using Godot;
using Tabletop.Client.Core;
using Tabletop.Geometry;

namespace Tabletop.Client.Table;

/// <summary>A line from where a piece started to where it is, with the distance in inches and, in a declared move, what is left. The
/// reading is screen-sized (as the hover name, Palette.ScreenPixel) times the UI scale, over the terrain, so it reads at any zoom and
/// resolution.</summary>
public partial class RulerNode : Node3D
{
    readonly ImmediateMesh _mesh = new();
    readonly MeshInstance3D _line = new(); readonly Label3D _label = new() { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 40, PixelSize = Palette.ScreenPixel, FixedSize = true, OutlineSize = 10, NoDepthTest = true };
    public override void _Ready() { _line.Mesh = _mesh; AddChild(_line); AddChild(_label); Hide(); }

    public void Show(Point3 from, Point3 to, RulerReadout readout, Color colour) => Show([from, to], readout, colour);

    /// <summary>A move's ruler along the path its base takes (a straight line is a path of two points), with its length and what is left. A `jump` in it, from that
    /// point of the path to the next, is not walked: no line runs along it, its dashes and label being the path's own (MovePathNode).</summary>
    public void Show(IReadOnlyList<Point3> path, RulerReadout readout, Color colour, int? jump = null) =>
        Draw(path, readout.Text, readout.OutOfRange ? Colors.Red : colour, readout.OutOfRange ? Colors.Red : Colors.White, jump);

    /// <summary>A measurement: the line between its two points and its reading in its mode (`12.4" (2D)`, `13.0" (3D)  Δh 3.0"`).</summary>
    public void Show(Point3 from, Point3 to, MeasureReading reading, Color colour) => Draw([from, to], reading.Label, colour, Colors.White);

    IReadOnlyList<Point3> _path = []; string _text = ""; Color _lineColour, _labelColour; int? _jump;

    void Draw(IReadOnlyList<Point3> path, string text, Color line, Color label, int? jump = null)
    {
        // A held ruler that has not moved is left as drawn: a drag frame redraws every ruler, most of them unchanged.
        if (Visible && text == _text && line == _lineColour && label == _labelColour && jump == _jump && path.SequenceEqual(_path)) return;
        (_path, _text, _lineColour, _labelColour, _jump) = (path, text, line, label, jump);
        var points = path.Select(p => WorldFrame.ToGodot(p) + Vector3.Up * 0.3f).ToList();
        // One mesh and one material per colour, refilled each drag frame: a ruler per held model is redrawn every frame.
        _mesh.ClearSurfaces();
        if (points.Count > 2 || jump is null)                                                // a surface with no vertex is an error: a jump alone has no line
        {
            _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
            for (var i = 0; i + 1 < points.Count; i++) if (i != jump) { _mesh.SurfaceAddVertex(points[i]); _mesh.SurfaceAddVertex(points[i + 1]); }
            _mesh.SurfaceEnd();
        }
        _line.MaterialOverride = Palette.Unshaded(line);
        // Over the middle of the path; with a jump, over the longer of its two walks, clear of the jump's own label.
        var (first, last) = jump is not { } at ? (0, points.Count - 1) : Length(0, at) >= Length(at + 1, points.Count - 1) ? (0, at) : (at + 1, points.Count - 1);
        var count = last - first + 1;
        _label.Position = points[first + Math.Max(0, count / 2 - (count % 2 == 0 ? 1 : 0))].Lerp(points[first + count / 2], 0.5f) + Vector3.Up * 0.8f;
        if (_label.Text != text) _label.Text = text;
        var size = Palette.ScreenPixel * GetWindow().ContentScaleFactor;
        if (!Mathf.IsEqualApprox(_label.PixelSize, size)) _label.PixelSize = size;
        _label.Modulate = label;
        Visible = true;

        float Length(int from, int to) { var sum = 0f; for (var i = from; i < to; i++) sum += points[i].DistanceTo(points[i + 1]); return sum; }
    }

    public new void Hide() => Visible = false;
}
