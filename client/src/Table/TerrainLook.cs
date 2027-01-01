using Godot;
using Tabletop.Client.Core;

namespace Tabletop.Client.Table;

/// <summary>
/// The surface grain on built-in terrain (spec 2026-10-19-tabletop-look-design.md → Terrain): each surface of a built-in mesh takes
/// its <see cref="SurfaceFamily"/>'s detail print, world-space triplanar, multiplied into its vertex paint, with that print's normal
/// map and a matte roughness. Ground, foliage, stone and wood draw through the terrain shaders, which also take the tones of the board they
/// stand on (<see cref="BoardTones"/>, <see cref="SetBoard"/>). Liquid and plain surfaces keep the glTF material as it is. A surface is
/// dressed once; the meshes' duplicates share it.
/// </summary>
public static class TerrainLook
{
    /// <summary>Per family: the print, inches per repeat, the print's relief in inches, the roughness (null keeps the glTF's) and the
    /// normal depth.</summary>
    static readonly Dictionary<SurfaceFamily, (string File, float Inches, float Relief, float? Roughness, float Depth)> Grains = new()
    {
        [SurfaceFamily.Stone] = ("res://content/table/detail-stone.png", 2.5f, 0.02f, 0.9f, 1f),
        [SurfaceFamily.Ground] = ("res://content/table/detail-ground.png", 1.2f, 0.012f, 0.95f, 1f),
        [SurfaceFamily.Foliage] = ("res://content/table/detail-foliage.png", 0.8f, 0.006f, 0.8f, 0.6f),
        [SurfaceFamily.Wood] = ("res://content/table/detail-wood.png", 1.5f, 0.01f, 0.88f, 1f),
        [SurfaceFamily.Metal] = ("res://content/table/detail-metal.png", 2f, 0.006f, null, 0.8f),
    };

    /// <summary>The grain prints sit around 0.88; the albedo factor lifts them back to the paint's own value.</summary>
    const float Lift = 1.12f;
    /// <summary>Foliage is lit through and around its many small cards, which the bake's wash and the shadow pass both darken: it is
    /// lifted further, toward the bright clump foliage of hobby trees.</summary>
    const float FoliageLift = 1.4f;
    const string Done = "tabletop_terrain_look";
    /// <summary>A material's mean painted luminance (linear), measured as its file is parsed (<see cref="Measure"/>).</summary>
    const string Mean = "tabletop_paint_mean";

    static readonly Shader Solid = GD.Load<Shader>("res://content/shaders/terrain.gdshader"), Foliage = GD.Load<Shader>("res://content/shaders/terrain_foliage.gdshader");
    /// <summary>Every surface that takes the board's tones. Built-in templates live until exit, and one board is on the table at a time.</summary>
    static readonly List<(ShaderMaterial Material, BoardPart Part)> Themed = [];
    static BoardTones _tones = BoardTones.Plain;
    static Texture2D? _print;

    /// <summary>The board terrain now stands on, by its texture's name (null for one that is not a built-in), and its print once loaded.</summary>
    public static void SetBoard(string? name, Texture2D? print)
    {
        (_tones, _print) = (BoardTones.Of(name), print);
        Themed.RemoveAll(t => !GodotObject.IsInstanceValid(t.Material));
        foreach (var (material, part) in Themed) Tone(material, part);
    }

    /// <summary>At exit: lets go of the dressed surfaces and the board's print before Godot's servers shut down.</summary>
    public static void Clear() { Themed.Clear(); _print = null; Solid.Dispose(); Foliage.Dispose(); }

    static void Tone(ShaderMaterial m, BoardPart part)
    {
        var tone = _tones.For(part); var cover = _tones.Cover;
        m.SetShaderParameter("tone", new Color(tone.R, tone.G, tone.B)); m.SetShaderParameter("tone_strength", tone.Strength);
        m.SetShaderParameter("board", _print ?? default(Variant)); m.SetShaderParameter("board_strength", part == BoardPart.Ground && _tones.Printed && _print is not null ? 1f : 0f);
        // Flat ground that takes the print has the board's snow or sand already.
        m.SetShaderParameter("cover", new Color(cover.R, cover.G, cover.B));
        m.SetShaderParameter("cover_strength", part == BoardPart.Ground ? 0f : part is BoardPart.Leaves or BoardPart.Grass ? cover.Strength * 0.5f : cover.Strength);
    }

    /// <summary>Notes each material's mean paint, which the tones are shaded by. On the parse's thread.</summary>
    public static void Measure(GltfState state)
    {
        foreach (var mesh in state.GetMeshes())
            for (var i = 0; i < (mesh.Mesh?.GetSurfaceCount() ?? 0); i++)
                if (mesh.Mesh!.GetSurfaceMaterial(i) is { } material && mesh.Mesh.GetSurfaceArrays(i)[(int)Mesh.ArrayType.Color] is { VariantType: Variant.Type.PackedColorArray } colours)
                {
                    var paint = colours.AsColorArray();
                    if (paint.Length > 0) material.SetMeta(Mean, paint.Average(c => 0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B));
                }
    }

    /// <summary>Dresses every surface of the scene once its grains have loaded (off the main thread, PrintTextures); the scene is
    /// returned to the caller only after, so a piece never shows undressed. <paramref name="mesh"/> is the built-in mesh's name.</summary>
    public static async Task ApplyAsync(Node node, string mesh)
    {
        var materials = new List<(StandardMaterial3D Material, Mesh Mesh, int Surface)>();
        Collect(node, materials);
        foreach (var group in materials.GroupBy(x => x.Material))
        {
            var m = group.Key;
            if (m.HasMeta(Done)) continue;
            var family = SurfaceFamilies.Of(m.ResourceName ?? "", m.Metallic, m.Transparency != BaseMaterial3D.TransparencyEnum.Disabled);
            if (!Grains.TryGetValue(family, out var grain)) { m.SetMeta(Done, true); continue; }
            var print = await PrintTextures.LoadAsync(grain.File, grain.Relief / (grain.Inches / 512));
            if (!GodotObject.IsInstanceValid(m) || m.HasMeta(Done)) continue;   // another duplicate of the template dressed it meanwhile
            m.SetMeta(Done, true);
            if (print is null) continue;
            if (family == SurfaceFamily.Metal || m.Transparency != BaseMaterial3D.TransparencyEnum.Disabled || !m.VertexColorUseAsAlbedo) { Dress(m, family, grain, print); continue; }
            var part = BoardTones.PartOf(mesh, m.ResourceName ?? "");
            var shaded = Shaded(m, family, grain, print);
            Tone(shaded, part); Themed.Add((shaded, part));
            foreach (var (_, of, surface) in group) of.SurfaceSetMaterial(surface, shaded);
        }
    }

    static void Collect(Node node, List<(StandardMaterial3D, Mesh, int)> into)
    {
        if (node is MeshInstance3D { Mesh: { } mesh })
            for (var i = 0; i < mesh.GetSurfaceCount(); i++)
                if (mesh.SurfaceGetMaterial(i) is StandardMaterial3D material) into.Add((material, mesh, i));
        foreach (var child in node.GetChildren()) Collect(child, into);
    }

    /// <summary>The shader material that stands in for a surface's glTF one: its grain as <see cref="Dress"/> lays it, and room for the board's tones.</summary>
    static ShaderMaterial Shaded(StandardMaterial3D from, SurfaceFamily family, (string File, float Inches, float Relief, float? Roughness, float Depth) grain, PrintTextures.Print print)
    {
        var foliage = family == SurfaceFamily.Foliage;
        var m = new ShaderMaterial { Shader = foliage ? Foliage : Solid, ResourceName = from.ResourceName };
        m.SetShaderParameter("grain", print.Albedo); m.SetShaderParameter("grain_normal", print.Normal);
        m.SetShaderParameter("grain_scale", 1 / grain.Inches); m.SetShaderParameter("grain_depth", grain.Depth);
        m.SetShaderParameter("lift", foliage ? FoliageLift : Lift); m.SetShaderParameter("matte", grain.Roughness ?? from.Roughness);
        m.SetShaderParameter("paint_mean", from.HasMeta(Mean) ? Math.Max(from.GetMeta(Mean).AsSingle(), 0.01f) : 0.2f);
        if (foliage) m.SetShaderParameter("through", new Vector3(0.45f, 0.5f, 0.3f));
        return m;
    }

    static void Dress(StandardMaterial3D m, SurfaceFamily family, (string File, float Inches, float Relief, float? Roughness, float Depth) grain, PrintTextures.Print print)
    {
        m.AlbedoTexture = print.Albedo;
        var lift = family == SurfaceFamily.Foliage ? FoliageLift : Lift;
        m.AlbedoColor = new Color(m.AlbedoColor.R * lift, m.AlbedoColor.G * lift, m.AlbedoColor.B * lift, m.AlbedoColor.A);
        m.NormalEnabled = true; m.NormalTexture = print.Normal; m.NormalScale = grain.Depth;
        m.Uv1Triplanar = true; m.Uv1WorldTriplanar = true; m.Uv1TriplanarSharpness = 4f;
        m.Uv1Scale = Vector3.One / grain.Inches;
        m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
        if (grain.Roughness is { } r) m.Roughness = r;
        m.SpecularMode = BaseMaterial3D.SpecularModeEnum.SchlickGgx;
        if (family != SurfaceFamily.Foliage) return;
        // Leaves face every way: wrapped diffuse and light through from behind keep a canopy from going black on its shadowed side.
        m.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.LambertWrap;
        m.BacklightEnabled = true; m.Backlight = new Color(0.45f, 0.5f, 0.3f);
    }
}
