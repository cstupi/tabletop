using Tabletop.Client.Core;
using Tabletop.Geometry;

namespace Tabletop.Client.Tests;

public class BuiltinContentTests
{
    [Fact]
    public void Every_builtin_solid_over_three_inches_from_bottom_to_top_is_impassable() =>   // p.11 elevated terrain; a raised deck is a step from the one below
        Assert.All(BuiltinContent.Terrain.Values.SelectMany(t => t.Volumes).Where(v => v.Kind == VolumeKind.Solid && v.Top - v.Bottom > 3),
            v => Assert.True(v.Declarations.HasFlag(TerrainDeclarations.Impassable)));

    [Fact]
    public void The_ruin_is_walk_in_difficult_ground_seen_into_and_out_of() =>   // owner ruling: passable, difficult, not seen through
        Assert.Equal((VolumeKind.Area, TerrainDeclarations.Difficult | TerrainDeclarations.Cover | TerrainDeclarations.BlocksLineOfSight | TerrainDeclarations.SeeInAndOut),
            (BuiltinContent.Terrain["ruin"].Volumes[0].Kind, BuiltinContent.Terrain["ruin"].Declarations));

    [Fact]
    public void Declarations_follow_the_rulebook_text()
    {
        Assert.Equal(TerrainDeclarations.Difficult | TerrainDeclarations.Cover | TerrainDeclarations.BlocksLineOfSight | TerrainDeclarations.SeeInAndOut, BuiltinContent.Terrain["forest"].Declarations);
        Assert.Equal(TerrainDeclarations.Impassable | TerrainDeclarations.BlocksLineOfSight, BuiltinContent.Terrain["large-building"].Declarations);
        // p.18/p.19 "Ruins or Debris: Counts as Cover terrain, as well as Dangerous terrain when using Rush/Charge actions."
        // Owner ruling: ruins are seen into and out of, not through (3.6.0 p.12 Dense).
        const TerrainDeclarations dense = TerrainDeclarations.BlocksLineOfSight | TerrainDeclarations.SeeInAndOut;
        foreach (var ruins in new[] { "ruins", "large-ruins" })
        {
            Assert.Equal((VolumeKind.Area, dense | TerrainDeclarations.Cover | TerrainDeclarations.DangerousOnRushCharge),
                (BuiltinContent.Terrain[ruins].Volumes[0].Kind, BuiltinContent.Terrain[ruins].Declarations));
            Assert.Null(BuiltinContent.Terrain[ruins].Volumes[0].Notes);
        }
        // p.19 "Quicksand: Counts as Dangerous terrain when using Rush/Charge actions."
        Assert.Equal(TerrainDeclarations.DangerousOnRushCharge, BuiltinContent.Terrain["quicksand"].Declarations);
        Assert.Equal(TerrainDeclarations.Difficult | TerrainDeclarations.Cover, BuiltinContent.Terrain["wall-or-fence"].Declarations);   // "Difficult when moving through it" is what Difficult means
        Assert.Equal(VolumeKind.Area, BuiltinContent.Terrain["deep-river"].Volumes[0].Kind);
        Assert.Equal(TerrainDeclarations.Impassable, BuiltinContent.Terrain["deep-river"].Declarations);
        // The ruins pack's own pieces. p.12 "Ruins - Cover + Dangerous when using rush/charge", as the generators' ruins, and Dense.
        Assert.Equal((VolumeKind.Area, dense | TerrainDeclarations.Cover | TerrainDeclarations.DangerousOnRushCharge),
            (BuiltinContent.Terrain["ruined-corner"].Volumes[0].Kind, BuiltinContent.Terrain["ruined-corner"].Declarations));
        Assert.Equal(dense | TerrainDeclarations.Cover | TerrainDeclarations.Difficult, BuiltinContent.Terrain["overgrown-ruins"].Declarations);
        Assert.Equal(dense | TerrainDeclarations.Cover | TerrainDeclarations.Difficult | TerrainDeclarations.Dangerous, BuiltinContent.Terrain["deadly-vegetation"].Declarations);
        // p.11 Blocking terrain "Examples: Walls, Buildings, Rocks"; Elevated terrain "over 3" tall ... are impassable".
        Assert.Equal((VolumeKind.Solid, TerrainDeclarations.Impassable | TerrainDeclarations.BlocksLineOfSight),
            (BuiltinContent.Terrain["ruined-wall"].Volumes[0].Kind, BuiltinContent.Terrain["ruined-wall"].Declarations));
        // p.12 "Rubble - Difficult".
        Assert.Equal((VolumeKind.Area, TerrainDeclarations.Difficult),
            (BuiltinContent.Terrain["rubble-field"].Volumes[0].Kind, BuiltinContent.Terrain["rubble-field"].Declarations));
    }

    [Fact]
    public void Hills_are_steep_and_opaque()
    {
        // 3.6.0 p.30 "Hill Counts as Cover and Steep terrain"; 3.5.1 p.12 Hills "Difficult when moving up".
        // p.5 "Models can't see through solid obstacles": a hill is opaque, so it blocks a line through it and never one over it (#115).
        // The terrain card carries no note for them: 3.5.1's line-of-sight allowance for units on top is not enforced and 3.6.0 drops it.
        foreach (var id in new[] { "hill", "large-hill", "small-dunes", "steep-hill" })
        {
            Assert.Equal(TerrainDeclarations.BlocksLineOfSight | TerrainDeclarations.Cover | TerrainDeclarations.Steep, BuiltinContent.Terrain[id].Declarations);
            Assert.Null(BuiltinContent.Terrain[id].Volumes[0].Notes);
        }
        Assert.Equal(TerrainDeclarations.BlocksLineOfSight | TerrainDeclarations.Difficult, BuiltinContent.Terrain["crumbly-rock"].Declarations);
    }

    /// <summary>Issue #115: a monster on a hill rests 2" up, so its body blocks only from there; the hill under it must block the rest.</summary>
    [Fact]
    public void A_monster_on_a_hill_hides_the_one_behind_it()
    {
        var hill = new WorldVolume(Guid.CreateVersion7(), BuiltinContent.Terrain["large-hill"].Volumes[0], new TerrainTransform(new Point3(12, 0, 0), new Yaw(0), 1));
        var archer = new PlacedModel(new ModelBody(Base.Circle(1.26), 1.5), new Placement(new Point3(0, 0, 0), new Yaw(0)));
        var onHill = new PlacedModel(new ModelBody(Base.Circle(3.94), 4), new Placement(new Point3(12, 0, 2), new Yaw(0)));
        var behind = new PlacedModel(new ModelBody(Base.Circle(3.94), 4), new Placement(new Point3(22, 0, 0), new Yaw(0)));
        var onHillId = Guid.CreateVersion7();
        var blockers = new SightBlockers([hill, Bodies.AsBlockingVolume(onHillId, onHill)]);
        Assert.False(blockers.Measure(archer, behind).Clear);
        Assert.True(blockers.Measure(archer, onHill, onHillId).Clear);   // the one on top is still seen
        var tall = new PlacedModel(new ModelBody(Base.Circle(1.26), 1.5), new Placement(new Point3(0, 0, 4), new Yaw(0)));
        Assert.True(new SightBlockers([hill]).Measure(tall, behind).Clear);   // and the hill is seen over
    }

    [Fact]
    public void Samples_and_the_servers_default_render()
    {
        Assert.Contains("grass", BuiltinContent.Textures);                 // the game server's default draft texture
        Assert.Contains("desert", BuiltinContent.Textures);
        Assert.Equal(["objective-ring"], BuiltinContent.MarkerVisuals);
        Assert.True(BuiltinContent.Terrain.ContainsKey("hill-small")); Assert.True(BuiltinContent.Terrain.ContainsKey("ruin"));
        // Every piece names one of the catalog's meshes: 67 files for 55 pieces, seventeen of them other looks (`looks`), the rest shared only by the same terrain at other sizes.
        Assert.Equal(67, BuiltinContent.TerrainMeshGroups.Count);
        Assert.All(BuiltinContent.Terrain.Values, t => Assert.Contains(BuiltinContent.MeshPathOf(t.Name), BuiltinContent.TerrainMeshGroups.Select(BuiltinCatalog.MeshPath)));
        Assert.Equal("terrain/hill.glb", BuiltinContent.MeshPathOf("steep-hill"));
        Assert.Equal("terrain/sludge-canal.glb", BuiltinContent.MeshPathOf("sludge-stream"));
        Assert.Equal("terrain/death-marsh.glb", BuiltinContent.MeshPathOf("death-marsh"));
        Assert.Null(BuiltinContent.MeshPathOf("no-such-piece"));
    }

    [Fact]
    public void Placing_copies_the_volumes_with_fresh_ids()
    {
        var a = BuiltinContent.Place("forest", new Point3(10, 10, 0), new Yaw(0));
        var b = BuiltinContent.Place("forest", new Point3(20, 10, 0), new Yaw(0));
        Assert.NotEqual(a.Id, b.Id); Assert.NotEqual(a.Volumes[0].Id, b.Volumes[0].Id);
        Assert.Equal(BuiltinContent.Terrain["forest"].Volumes[0], a.Volumes[0].Volume);
        Assert.Equal("forest", a.Mesh.Builtin);
        Assert.Single(BuiltinContent.VolumesOf("forest"));
    }

    /// <summary>The packed catalog names exactly the files the build ships, and the generator writes every mesh it names.</summary>
    [Fact]
    public void The_packed_catalog_names_the_shipped_files()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client/content/builtin"));
        Assert.Equal(BuiltinContent.Packed.Meshes.Order(), Directory.GetFiles(Path.Combine(root, "terrain"), "*.glb").Select(Path.GetFileNameWithoutExtension).Order());
        Assert.Equal(BuiltinContent.Packed.Textures.Order(), Directory.GetFiles(Path.Combine(root, "textures"), "*.png").Select(Path.GetFileNameWithoutExtension).Order());
        Assert.Null(BuiltinContent.Packed.Version);
        Assert.Empty(BuiltinContent.Packed.Files);
        Assert.Equal(55, BuiltinContent.Packed.Terrain.Values.Count(t => t.LookOf is null));
    }

    /// <summary>Each shipped mesh's POSITION bounds, read under BuiltinContent.MeshOrientation in the Orientation convention
    /// (pitch about table X, then roll about Y, then yaw about Z), land in the unit box: x and y in [−0.5, 0.5], z in [0, 1].</summary>
    [Fact]
    public void Built_in_meshes_stand_in_the_unit_box_under_their_orientation()
    {
        var dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client/content/builtin/terrain"));
        var files = Directory.GetFiles(dir, "*.glb");
        Assert.NotEmpty(files);
        var o = BuiltinContent.MeshOrientation;
        foreach (var file in files)
        {
            var (min, max) = PositionBounds(file);
            var corners = from x in new[] { min[0], max[0] } from y in new[] { min[1], max[1] } from z in new[] { min[2], max[2] } select Rotate(x, y, z, o);
            var c = corners.ToList();
            const double e = 1e-3;
            Assert.True(c.Min(p => p.Z) >= -e && c.Max(p => p.Z) <= 1 + e && c.Max(p => p.Z) > 0.05, $"{Path.GetFileName(file)}: z in [{c.Min(p => p.Z):0.###}, {c.Max(p => p.Z):0.###}]");
            Assert.True(c.All(p => Math.Abs(p.X) <= 0.5 + e && Math.Abs(p.Y) <= 0.5 + e), $"{Path.GetFileName(file)}: footprint outside the unit square");
        }
    }

    /// <summary>A development run reads a built-in mesh raw from res:// (FileAccess, GltfDocument.AppendFromFile), not through
    /// ResourceLoader, so each mesh must be imported as Keep File.</summary>
    [Fact]
    public void Every_built_in_mesh_is_kept_raw()
    {
        var client = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client"));
        foreach (var file in BuiltinContent.Packed.Meshes.Select(m => BuiltinContent.Packed.FileFor(BuiltinCatalog.MeshPath(m), null, _ => true)!))
        {
            var path = Path.Combine(client, file["res://".Length..]);
            Assert.True(File.Exists(path), $"{file} is missing");
            Assert.True(File.ReadAllText(path + ".import").Contains("importer=\"keep\""), $"{file}.import is not Keep File");
        }
    }

    /// <summary>A print's alpha is its height (PrintTextures), so its import must leave the colour under a low height alone (no
    /// alpha-border fix) and stay lossless, so the client can read the pixels back.</summary>
    [Fact]
    public void Every_packed_print_imports_lossless_with_its_alpha_as_data()
    {
        var client = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client"));
        var prints = BuiltinContent.Packed.Textures.Select(t => Path.Combine(client, "content", "builtin", BuiltinCatalog.TexturePath(t)))
            .Concat(Directory.GetFiles(Path.Combine(client, "content", "table"), "*.png"));
        foreach (var path in prints)
        {
            var import = File.ReadAllText(path + ".import");
            Assert.True(import.Contains("compress/mode=0") && import.Contains("process/fix_alpha_border=false") && import.Contains("detect_3d/compress_to=0"),
                $"{Path.GetFileName(path)}.import is not lossless with its alpha kept as data");
        }
    }

    static (double X, double Y, double Z) Rotate(double x, double y, double z, Orientation o)
    {
        double R(double d) => d * Math.PI / 180;
        var (cp, sp, cr, sr, cy, sy) = (Math.Cos(R(o.Pitch)), Math.Sin(R(o.Pitch)), Math.Cos(R(o.Roll)), Math.Sin(R(o.Roll)), Math.Cos(R(o.Yaw)), Math.Sin(R(o.Yaw)));
        (y, z) = (y * cp - z * sp, y * sp + z * cp);
        (x, z) = (x * cr + z * sr, -x * sr + z * cr);
        (x, y) = (x * cy - y * sy, x * sy + y * cy);
        return (x, y, z);
    }

    static (double[] Min, double[] Max) PositionBounds(string glb)
    {
        var bytes = File.ReadAllBytes(glb);
        var length = BitConverter.ToInt32(bytes, 12);
        using var json = System.Text.Json.JsonDocument.Parse(bytes.AsMemory(20, length));
        var accessors = json.RootElement.GetProperty("accessors");
        double[] min = [double.MaxValue, double.MaxValue, double.MaxValue], max = [double.MinValue, double.MinValue, double.MinValue];
        foreach (var mesh in json.RootElement.GetProperty("meshes").EnumerateArray())
            foreach (var prim in mesh.GetProperty("primitives").EnumerateArray())
            {
                var a = accessors[prim.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
                for (var i = 0; i < 3; i++) { min[i] = Math.Min(min[i], a.GetProperty("min")[i].GetDouble()); max[i] = Math.Max(max[i], a.GetProperty("max")[i].GetDouble()); }
            }
        return (min, max);
    }

    [Fact]
    public void Rect_hills_draw_the_square_plateau()
    {
        Assert.EndsWith("hill-rect.glb", BuiltinContent.MeshPathOf("hill-small"));
        Assert.EndsWith("dunes.glb", BuiltinContent.MeshPathOf("small-dunes"));
        Assert.Contains("hill-rect", BuiltinContent.TerrainMeshGroups);
    }
}
