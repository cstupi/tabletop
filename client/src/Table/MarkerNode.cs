using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Theming;
using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Client.Table;

/// <summary>An objective marker: a disc of its diameter in its holder's colour with its label, and a ring at the rule set's marker range about its
/// centre (Session.MarkerRange, from Welcome): a model whose base edge reaches the ring is within range. The ring shows the round-end forecast
/// (objective standing spec, ObjectiveLook): thin in the holder's colour when nobody counts, thick in the team's colour that takes or keeps it,
/// dashed in the contesting teams' colours. A marker that will change hands carries a chip above it: the objective icon in the incoming team's
/// colour, split for a contest, which hovering explains (HoverLabels). Markers ignore terrain (setup content).</summary>
public partial class MarkerNode : Node3D, IDrawn<(Marker Marker, Color? Team, double? Range, ObjectiveLook Look)>
{
    public Guid MarkerId { get; init; }
    public Guid Id => MarkerId;
    public (Marker Marker, Color? Team, double? Range, ObjectiveLook Look) Drawn { get; set; }
    MeshInstance3D? _disc;

    /// <summary>How high above the table the chip's centre floats, and its half-size: TableInput picks it as a ball of this radius.</summary>
    public const float ChipHeight = 2.6f, ChipHalf = 0.7f;
    /// <summary>The chip's centre in world space, null with no chip.</summary>
    public Vector3? ChipCentre => Drawn.Look?.HasChip == true ? GlobalPosition + Vector3.Up * ChipHeight : null;

    /// <summary>Once per node. A controlled objective takes its team's colour; a neutral one keeps the objective gold. A new colour, shape or look gets a new node.</summary>
    public void Build(Marker m, Color? team = null, double? range = null, ObjectiveLook? look = null)
    {
        Place(m);
        look ??= ObjectiveLook.Plain;
        var r = (float)m.Diameter / 2;
        var colour = team ?? Gold;
        _disc = new MeshInstance3D { Mesh = Disc(r), Position = new Vector3(0, 0.05f, 0), MaterialOverride = Solid(colour) };
        AddChild(_disc);
        if (range is { } reach and > 0)
        {
            switch (look.Ring)
            {
                case ObjectiveRing.Team:
                    AddChild(Flat(Annulus((float)reach, 0.11f, [Palette.Team(look.RingTeams[0])], dashed: false)));
                    break;
                case ObjectiveRing.Contested when look.RingTeams.Count > 0:
                    AddChild(Flat(Annulus((float)reach, 0.11f, look.RingTeams.Select(Palette.Team).ToList(), dashed: true)));
                    break;
                default:
                    AddChild(new MeshInstance3D
                    {
                        Mesh = Ring(reach), Position = new Vector3(0, 0.06f, 0), Scale = new Vector3(1, 0.4f, 1), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                        MaterialOverride = Palette.Unshaded(colour with { A = 0.85f }),
                    });
                    break;
            }
        }
        if (look.HasChip) AddChild(Chip(look.ChipTeams.Select(Palette.Team).ToList()));
        if (m.Label is { } text) AddChild(new Label3D { Text = text, Position = new Vector3(0, 0.6f, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled });
    }

    static readonly Color Gold = new(0.95f, 0.8f, 0.2f);

    // Shared by every marker of a size, range and colour: a layout's markers arrive together, and each new mesh is an upload.
    static readonly Dictionary<float, Mesh> Discs = new(); static readonly Dictionary<double, Mesh> Rings = new(); static readonly Dictionary<Color, StandardMaterial3D> Solids = new();
    static Mesh Disc(float r) => Discs.TryGetValue(r, out var m) ? m : Discs[r] = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.1f };
    static Mesh Ring(double reach) => Rings.TryGetValue(reach, out var m) ? m
        : Rings[reach] = new TorusMesh { InnerRadius = (float)reach - 0.06f, OuterRadius = (float)reach + 0.06f, Rings = 96, RingSegments = 6 };
    static StandardMaterial3D Solid(Color c) => Solids.TryGetValue(c, out var m) ? m : Solids[c] = new StandardMaterial3D { AlbedoColor = c };

    /// <summary>Vertex-coloured (the colours are sRGB, as Palette's and Ui's are), unshaded, see-through: the forecast ring flat on the table and the chip.</summary>
    static readonly StandardMaterial3D FlatMaterial = new()
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };
    static readonly StandardMaterial3D ChipMaterial = new()
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, RenderPriority = 10,
    };

    static MeshInstance3D Flat(Mesh mesh) => new() { Mesh = mesh, Position = new Vector3(0, 0.07f, 0), MaterialOverride = FlatMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };

    /// <summary>A flat ring of half-width <paramref name="half"/> about radius <paramref name="r"/> in the XZ plane: solid in its one colour, or dashed
    /// with the colours taking turns, each dash about 0.6" with a third of that between them.</summary>
    static ArrayMesh Annulus(float r, float half, IReadOnlyList<Color> colours, bool dashed)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        const int Smooth = 120;
        if (!dashed)
        {
            for (var i = 0; i < Smooth; i++) Arc(st, r, half, Mathf.Tau * i / Smooth, Mathf.Tau * (i + 1) / Smooth, colours[0]);
        }
        else
        {
            var dashes = Math.Max(colours.Count, (int)Math.Round(Mathf.Tau * r / 0.9f / colours.Count) * colours.Count);
            var step = Mathf.Tau / dashes;
            for (var i = 0; i < dashes; i++)
            {
                var start = step * i; var end = start + step * 0.66f;
                const int Pieces = 4;
                for (var k = 0; k < Pieces; k++) Arc(st, r, half, start + (end - start) * k / Pieces, start + (end - start) * (k + 1) / Pieces, colours[i % colours.Count]);
            }
        }
        return st.Commit();
    }

    static void Arc(SurfaceTool st, float r, float half, float a0, float a1, Color c)
    {
        Vector3 At(float radius, float a) => new(radius * Mathf.Cos(a), 0, radius * Mathf.Sin(a));
        var (i0, o0, i1, o1) = (At(r - half, a0), At(r + half, a0), At(r - half, a1), At(r + half, a1));
        foreach (var v in new[] { i0, o0, o1, i0, o1, i1 }) { st.SetColor(c); st.AddVertex(v); }
    }

    /// <summary>The chip: a dark square framed in the theme's accent with the objective icon (three rings) in the incoming team's colour, or split into
    /// equal slices, one per contesting team. Billboarded and drawn over the table so a model never hides it.</summary>
    static MeshInstance3D Chip(IReadOnlyList<Color> teams)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        var panel = Ui.Background with { A = 0.92f }; var frame = Ui.Accent;
        Quad(st, -ChipHalf, -ChipHalf, ChipHalf, ChipHalf, frame);
        const float Border = 0.05f;
        Quad(st, -ChipHalf + Border, -ChipHalf + Border, ChipHalf - Border, ChipHalf - Border, panel);
        // The objective icon (content/themes/*/icons/objective.svg): circles of radius 12, 6 and 1.5 in a 32 box, drawn at the chip's inner size.
        var scale = (ChipHalf - 0.12f) / 13f;
        foreach (var (radius, width) in new[] { (12f, 2.2f), (6f, 2.2f) })
            IconRing(st, radius * scale, width * scale / 2, teams);
        IconRing(st, 0.75f * scale, 0.75f * scale, teams);   // the centre dot: a ring with no hole
        return new MeshInstance3D { Mesh = st.Commit(), Position = new Vector3(0, ChipHeight, 0), MaterialOverride = ChipMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    /// <summary>A ring in the chip's plane (XY, facing the camera through the billboard), its colour by the slice of the circle it is in: one team
    /// all round, two the left and right halves (the mock-up's split), more in equal slices from the top.</summary>
    static void IconRing(SurfaceTool st, float r, float half, IReadOnlyList<Color> teams)
    {
        const int Segments = 64;
        for (var i = 0; i < Segments; i++)
        {
            var a0 = Mathf.Tau * i / Segments; var a1 = Mathf.Tau * (i + 1) / Segments;
            var mid = (a0 + a1) / 2;
            // Angle from the top, clockwise: slice k of n holds [k/n, (k+1)/n) of the turn, so two teams split left and right.
            var fromTop = Mathf.PosMod(Mathf.Pi / 2 - mid, Mathf.Tau);
            var c = teams[Math.Min(teams.Count - 1, (int)(fromTop / Mathf.Tau * teams.Count))];
            if (teams.Count == 2) c = Mathf.Cos(mid) < 0 ? teams[0] : teams[1];
            Vector3 At(float radius, float a) => new(radius * Mathf.Cos(a), radius * Mathf.Sin(a), 0.01f);
            var inner = Math.Max(0, r - half); var outer = r + half;
            foreach (var v in new[] { At(inner, a0), At(outer, a0), At(outer, a1), At(inner, a0), At(outer, a1), At(inner, a1) }) { st.SetColor(c); st.AddVertex(v); }
        }
    }

    static void Quad(SurfaceTool st, float x0, float y0, float x1, float y1, Color c)
    {
        foreach (var v in new[] { new Vector3(x0, y0, 0), new Vector3(x1, y0, 0), new Vector3(x1, y1, 0), new Vector3(x0, y0, 0), new Vector3(x1, y1, 0), new Vector3(x0, y1, 0) })
        { st.SetColor(c); st.AddVertex(v); }
    }

    public void Place(Marker m) { Position = WorldFrame.ToGodot(m.Position); Rotation = new Vector3(0, WorldFrame.Radians(m.Yaw), 0); }

    public Aabb Bounds => _disc is null ? new Aabb(GlobalPosition, Vector3.One) : _disc.GlobalTransform * _disc.GetAabb();
}
