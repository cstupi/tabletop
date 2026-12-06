using System.Numerics;
using System.Text;
using System.Text.Json;
using Tabletop.Geometry;
using Tabletop.Management.Content.Assets;

namespace Tabletop.Management.Tests;

public class BaseFitTests
{
    private static double Mm(double mm) => mm / 25.4;
    private static readonly (double Scale, double Pitch, double Yaw, double Roll) MmZUp = (1 / 25.4, 0, 0, 0);

    private static IEnumerable<Vector3> Ring(double l, double w, double z, int n = 32) =>
        Enumerable.Range(0, n).Select(i => { var t = 2 * Math.PI * i / n; return new Vector3((float)(l / 2 * Math.Cos(t)), (float)(w / 2 * Math.Sin(t)), (float)z); });

    /// <summary>A miniature on a base: the base disc's two rims, then arms reaching well past the base, then the head.</summary>
    private static List<Vector3> Mini(double l, double w, double reach, double tall) =>
        [.. Ring(l, w, 0), .. Ring(l, w, 3), .. Ring(reach, reach, tall * 0.6, 8), new Vector3(0, 0, (float)tall)];

    [Fact]
    public void Footprint_is_where_the_model_meets_the_table_and_its_full_height()
    {
        var f = BaseFit.Footprint(Mini(32, 32, 60, 40), MmZUp);
        Assert.InRange(f.Width * 25.4, 31.5, 32.5);
        Assert.InRange(f.Length * 25.4, 31.5, 32.5);
        Assert.Equal(40, f.Height * 25.4, 4);
    }

    [Fact]
    public void A_gltf_stands_y_up_on_the_table()
    {
        var f = BaseFit.Footprint([new(-0.0125f, 0, -0.0125f), new(0.0125f, 0, 0.0125f), new(0, 0.032f, 0)], (1000 / 25.4, 90, 180, 0));
        Assert.Equal(32, f.Height * 25.4, 3);
        Assert.Equal(25, f.Width * 25.4, 3);
    }

    [Theory]
    [InlineData(30, 30, "circle", 32, 32)]
    [InlineData(24, 25, "circle", 25, 25)]
    [InlineData(47, 48, "circle", 50, 50)]
    [InlineData(36, 58, "oval", 60, 35)]
    [InlineData(104, 72, "oval", 105, 70)]
    [InlineData(118, 82, "rect", 120, 80)]
    [InlineData(5, 5, "circle", 25, 25)]
    [InlineData(119.2, 220.6, "rect", 221, 119)]   // a hull no base fits: its own footprint
    [InlineData(140, 100, "rect", 140, 100)]
    [InlineData(150, 118, "oval", 160, 122)]
    public void Nearest_base_is_a_published_one_or_a_hull(double w, double l, string shape, double a, double b)
    {
        var got = BaseFit.NearestBase(Mm(w), Mm(l));
        Assert.Equal(shape, got.Shape.ToString().ToLowerInvariant());
        Assert.Equal(a, got.A * 25.4, 6);
        Assert.Equal(b, got.B * 25.4, 6);
    }

    [Theory]
    [InlineData(0.032, 1000 / 25.4, null)]       // a 32 mm model in metres: plausible as stored
    [InlineData(32, 1000 / 25.4, 1 / 25.4)]       // stored in mm, read as metres: 32 m tall, so millimetres
    [InlineData(3.2, 1000 / 25.4, 10 / 25.4)]     // stored in cm: centimetres
    public void Implausible_sizes_take_the_unit_nearest_a_miniature(double largest, double scale, double? expected) =>
        Assert.Equal(expected, BaseFit.PlausibleScale(largest, scale));

    [Fact]
    public void Reads_positions_through_node_transforms_and_quantization()
    {
        // One int16-normalized position (32767, 0, -32767) under a node scaled by 0.01 and moved +1 on Y: world (0.01, 1, -0.01).
        var bin = new byte[8];
        BitConverter.TryWriteBytes(bin.AsSpan(0), (short)32767); BitConverter.TryWriteBytes(bin.AsSpan(2), (short)0); BitConverter.TryWriteBytes(bin.AsSpan(4), (short)-32767);
        var json = JsonSerializer.Serialize(new
        {
            asset = new { version = "2.0" },
            scene = 0, scenes = new[] { new { nodes = new[] { 0 } } },
            nodes = new object[] { new { children = new[] { 1 }, translation = new[] { 0.0, 1, 0 } }, new { mesh = 0, scale = new[] { 0.01, 0.01, 0.01 } } },
            meshes = new[] { new { primitives = new[] { new { attributes = new { POSITION = 0 } } } } },
            accessors = new[] { new { bufferView = 0, componentType = 5122, normalized = true, count = 1, type = "VEC3" } },
            bufferViews = new[] { new { buffer = 0, byteOffset = 0, byteLength = 8 } },
            buffers = new[] { new { byteLength = 8 } },
        });
        var p = GlbPositions.Read(Glb(json, bin));
        Assert.Single(p);
        Assert.Equal(0.01, p[0].X, 5); Assert.Equal(1, p[0].Y, 5); Assert.Equal(-0.01, p[0].Z, 5);
    }

    [Fact]
    public void Refuses_a_node_reached_twice()
    {
        // Node 0 lists node 1 twice: instancing a subtree through shared children would multiply the work, so the file is refused.
        var json = JsonSerializer.Serialize(new
        {
            asset = new { version = "2.0" },
            nodes = new object[] { new { children = new[] { 1, 1 } }, new { } },
        });
        Assert.Throws<FormatException>(() => GlbPositions.Read(Glb(json, new byte[4])));
    }

    [Fact]
    public void Fits_the_starter_figures_to_their_own_bases()
    {
        foreach (var m in StarterMeshes.All)
        {
            var fit = BaseFit.Fit(GlbPositions.Read(m.Glb), (1, 0, 0, 0));
            Assert.Equal(m.ModelledBase, fit.Base);
            Assert.Equal(1.0, fit.Scale);
        }
    }

    private static byte[] Glb(string json, byte[] bin)
    {
        var j = Encoding.UTF8.GetBytes(json.PadRight((json.Length + 3) / 4 * 4));
        using var s = new MemoryStream();
        void U(uint v) => s.Write(BitConverter.GetBytes(v));
        U(0x46546C67); U(2); U((uint)(12 + 8 + j.Length + 8 + bin.Length));
        U((uint)j.Length); U(0x4E4F534A); s.Write(j);
        U((uint)bin.Length); U(0x004E4942); s.Write(bin);
        return s.ToArray();
    }
}
