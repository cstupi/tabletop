using Godot;
using Tabletop.Client.Core;
using Tabletop.Geometry;

namespace Tabletop.Client.Table;

/// <summary>Reachable regions as flat triangles just above the slab: the server's parameters, rendered by Tabletop.Geometry, drawn here. A move's area
/// is drawn on each level it gets to (LevelArea) in its bands (MoveBandLook), one standing mesh a band, refilled from vertex arrays built off the main thread (MeshesOf); Warm draws every
/// band once under the slab when a move Ask opens, so a pickup's area adds no new node, mesh or material to the frame it lands in.</summary>
public partial class MoveRegionNode : Node3D
{
    readonly List<MeshInstance3D> _meshes = [];
    Dictionary<MoveBand, (ArrayMesh Mesh, MeshInstance3D Node)> _bands = new();
    /// <summary>A second set of standing band meshes, filled hidden ahead of a pickup (Stage), swapped in when the pickup shows the same area.</summary>
    Dictionary<MoveBand, (ArrayMesh Mesh, MeshInstance3D Node)> _staged = new();
    BandMeshes? _stagedMeshes; Color _stagedTeam;
    readonly HashSet<MoveBand> _warming = [];

    /// <summary>One star-shaped region (the disembark region) as a fan about its centre.</summary>
    public void Show(IReadOnlyList<Point2> boundaryWire, Color colour)
    {
        var fan = new List<Point2>();
        if (boundaryWire.Count > 0)
        {
            var centre = new Point2(boundaryWire.Average(p => p.X), boundaryWire.Average(p => p.Y));
            for (var i = 0; i < boundaryWire.Count; i++) { fan.Add(centre); fan.Add(boundaryWire[(i + 1) % boundaryWire.Count]); fan.Add(boundaryWire[i]); }
        }
        ShowTriangles([fan], colour);
    }

    /// <summary>A move's area (MoveRegions.Levels) as vertex arrays, one per band, each triangle wound one way: built on any thread (MeshesOf), so
    /// the main thread only hands them to Godot (ShowBands).</summary>
    public sealed record BandMeshes(IReadOnlyList<(MoveBand Band, Vector3[] Vertices, Vector2[]? Across)> Layers);

    /// <summary>The area's vertices per band (MoveBandLook.Layers), wound for Godot; no Godot object is made, so any thread may build them.</summary>
    public static BandMeshes MeshesOf(IReadOnlyList<LevelArea> levels) =>
        new([.. levels.SelectMany(on => MoveBandLook.Layers([on.Area]).Select(l => (l.Band, Vertices: Vertices(l.Areas, on.Height + MoveBandLook.Lift(l.Band)))))
            .GroupBy(l => l.Band, l => l.Vertices).Select(g => (Band: g.Key, Vertices: g.SelectMany(v => v).ToArray())).Select(l => (l.Band, l.Vertices, Across(l.Band, l.Vertices)))]);

    /// <summary>Where each vertex of a patterned band lies on the table, for its pattern to run across it (Patterned); null for a plain band.</summary>
    static Vector2[]? Across(MoveBand band, Vector3[] vertices) =>
        MoveBandLook.Pattern(band) == MoveBandPattern.Plain ? null : Array.ConvertAll(vertices, v => new Vector2(v.X, v.Z));

    /// <summary>The held models' area in its bands, one mesh each, in its look for the moving team's colour.</summary>
    public void ShowBands(IReadOnlyList<LevelArea> levels, Color team) => ShowBands(MeshesOf(levels), team);

    /// <summary>Built band meshes drawn, each band's standing mesh refilled: one array handed to Godot per band.</summary>
    public void ShowBands(BandMeshes meshes, Color team)
    {
        Hide();
        if (ReferenceEquals(meshes, _stagedMeshes) && team == _stagedTeam)
        {
            // Filled and uploaded ahead (Stage): the pickup only swaps which set is shown.
            (_bands, _staged) = (_staged, _bands);
            _stagedMeshes = null;
            foreach (var (band, layer) in _bands) { _warming.Remove(band); layer.Node.Visible = layer.Mesh.GetSurfaceCount() > 0; }
            return;
        }
        foreach (var (band, vertices, across) in meshes.Layers) Fill(band, vertices, across, team);
    }

    /// <summary>An area a pickup is about to show (the whole unit's, built from the Ask's opening) filled now into the hidden set, so the
    /// pickup's ShowBands of the same meshes hands Godot nothing.</summary>
    public void Stage(BandMeshes meshes, Color team)
    {
        foreach (var (band, vertices, across) in meshes.Layers) Fill(_staged, band, vertices, across, team, visible: false);
        _stagedMeshes = meshes; _stagedTeam = team;
    }

    /// <summary>A band's standing mesh (made on first use) refilled with these vertices in its look for the team's colour, hidden when it has none.</summary>
    void Fill(MoveBand band, Vector3[] vertices, Vector2[]? across, Color team)
    {
        _warming.Remove(band);
        Fill(_bands, band, vertices, across, team, visible: true);
    }

    void Fill(Dictionary<MoveBand, (ArrayMesh Mesh, MeshInstance3D Node)> set, MoveBand band, Vector3[] vertices, Vector2[]? across, Color team, bool visible)
    {
        if (!set.TryGetValue(band, out var layer))
        {
            var mesh = new ArrayMesh();
            var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            AddChild(node);
            set[band] = layer = (mesh, node);
        }
        var c = MoveBandLook.Colour(band, new Rgba(team.R, team.G, team.B, team.A));
        var colour = new Color(c.R, c.G, c.B, c.A);
        // The dangerous band draws over every model's clear and difficult bands (MoveBandLook.Priority, and Lift in MeshesOf).
        var pattern = MoveBandLook.Pattern(band);
        Material material = pattern == MoveBandPattern.Plain ? Palette.Translucent(colour) : Patterned(pattern, colour, MoveBandLook.Priority(band));
        if (layer.Node.MaterialOverride != material) layer.Node.MaterialOverride = material;
        layer.Mesh.ClearSurfaces();
        if (vertices.Length >= 3) layer.Mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Arrays(vertices, across));
        layer.Node.Visible = visible && vertices.Length >= 3;
    }

    /// <summary>Each band not showing drawn for one frame as a sliver under the slab at `at`, in the team's look, then hidden: its node, mesh and
    /// material exist and have drawn before the first pickup asks for them.</summary>
    public void Warm(Point3 at, Color team)
    {
        var under = WorldFrame.ToGodot(new Point3(at.X, at.Y, -1));
        Vector3[] sliver = [under, under + new Vector3(0.1f, 0, 0), under + new Vector3(0, 0, 0.1f)];
        foreach (var band in Enum.GetValues<MoveBand>())
        {
            if (_bands.TryGetValue(band, out var shown) && shown.Node.Visible) continue;
            Fill(band, sliver, Across(band, sliver), team);
            _warming.Add(band);
        }
        AfterDraw(() => { foreach (var band in _warming) _bands[band].Node.Visible = false; _warming.Clear(); });
    }

    async void AfterDraw(Action then)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (IsInstanceValid(this)) then();
    }

    /// <summary>Several areas in one mesh, each as triangles (three points each).</summary>
    public void ShowTriangles(IReadOnlyList<IReadOnlyList<Point2>> areas, Color colour)
    {
        Hide();
        Add(Vertices(areas), Palette.Translucent(colour with { A = 0.25f }));
    }

    static Vector3[] Vertices(IReadOnlyList<IReadOnlyList<Point2>> areas, double lift = 0.03)
    {
        var vertices = new Vector3[areas.Sum(a => a.Count / 3 * 3)];
        var n = 0;
        foreach (var area in areas)
            for (var i = 0; i + 2 < area.Count; i += 3)
            {
                Vector3 a = At(area[i], lift), b = At(area[i + 1], lift), c = At(area[i + 2], lift);
                // Godot culls clockwise-from-above back faces: wind each triangle one way whatever order the geometry gave it.
                vertices[n++] = a;
                if ((area[i + 1] - area[i]).Cross(area[i + 2] - area[i]) > 0) { vertices[n++] = c; vertices[n++] = b; }
                else { vertices[n++] = b; vertices[n++] = c; }
            }
        return vertices;
    }

    static Godot.Collections.Array Arrays(Vector3[] vertices, Vector2[]? across = null)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        if (across is not null) arrays[(int)Mesh.ArrayType.TexUV] = across;
        return arrays;
    }

    void Add(Vector3[] vertices, Material material)
    {
        if (vertices.Length < 3) return;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Arrays(vertices));
        var instance = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(instance);
        _meshes.Add(instance);
    }

    static readonly Dictionary<(MoveBandPattern, Color), StandardMaterial3D> _patterned = new();
    static readonly Dictionary<MoveBandPattern, ImageTexture> _patterns = new();

    /// <summary>A see-through material in a colour, striped diagonally across the table every MoveBandLook.StripeSpacing inches or dotted every DotSpacing
    /// (its vertices' own table coordinates, Across); shared per pattern and colour, never changed.</summary>
    static StandardMaterial3D Patterned(MoveBandPattern pattern, Color c, int priority)
    {
        if (_patterned.TryGetValue((pattern, c), out var made)) return made;
        var dots = pattern == MoveBandPattern.Dots;
        if (!_patterns.TryGetValue(pattern, out var texture))
        {
            var size = dots ? 32 : 16;
            var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            for (var x = 0; x < size; x++)
                for (var y = 0; y < size; y++)
                {
                    var (dx, dy) = (x + 0.5f - size / 2f, y + 0.5f - size / 2f);
                    image.SetPixel(x, y, new Color(1, 1, 1, dots
                        ? Mathf.Lerp(1, MoveBandLook.DotGround, Mathf.Clamp(Mathf.Sqrt(dx * dx + dy * dy) - size * 0.28f + 0.5f, 0, 1))
                        : (x + y) % size < size / 2 ? 1 : 0.35f));
                }
            image.GenerateMipmaps();
            _patterns[pattern] = texture = ImageTexture.CreateFromImage(image);
        }
        var scale = (float)(1 / (dots ? MoveBandLook.DotSpacing : MoveBandLook.StripeSpacing));
        return _patterned[(pattern, c)] = new StandardMaterial3D
        {
            AlbedoColor = c, AlbedoTexture = texture, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Uv1Scale = new Vector3(scale, scale, scale),
            RenderPriority = priority,
        };
    }

    static Vector3 At(Point2 p, double lift) => WorldFrame.ToGodot(new Point3(p.X, p.Y, lift));

    public new void Hide()
    {
        foreach (var mesh in _meshes) if (IsInstanceValid(mesh)) mesh.QueueFree();
        _meshes.Clear();
        foreach (var (band, layer) in _bands) if (!_warming.Contains(band)) layer.Node.Visible = false;
    }
}
