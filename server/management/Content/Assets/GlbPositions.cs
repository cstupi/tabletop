using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;

namespace Tabletop.Management.Content.Assets;

/// <summary>Every vertex position of a GLB, through its nodes' transforms, in the file's own frame: what the web app's `readGlb` gives.
/// Float, and normalized or plain integer positions (KHR_mesh_quantization); sparse accessors are not read. Each node is visited once (a node
/// reached twice, a shared child or a cycle, refuses the file) and at most MaxPositions are emitted, so a crafted node graph cannot
/// multiply the work.</summary>
public static class GlbPositions
{
    public const long MaxPositions = 4 * UploadLimits.Vertices;

    public static List<Vector3> Read(byte[] glb)
    {
        var jsonLength = GlbHeader.JsonChunkLength(glb);
        using var doc = JsonDocument.Parse(glb.AsMemory(GlbHeader.HeaderBytes, jsonLength));
        var binStart = GlbHeader.HeaderBytes + jsonLength + 8;
        var bin = binStart <= glb.Length ? glb.AsMemory(binStart, (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(binStart - 8)), (uint)(glb.Length - binStart))) : Memory<byte>.Empty;
        var root = doc.RootElement;
        var nodes = root.TryGetProperty("nodes", out var n) ? n.EnumerateArray().ToList() : [];
        var children = nodes.SelectMany(x => x.TryGetProperty("children", out var c) ? c.EnumerateArray().Select(i => i.GetInt32()) : []).ToHashSet();
        var out_ = new List<Vector3>();
        var visited = new HashSet<int>();
        void Visit(int i, Matrix4x4 parent, int depth)
        {
            if (depth > 64) throw new FormatException("Node hierarchy too deep.");
            if (i < 0 || i >= nodes.Count || !visited.Add(i)) throw new FormatException("A node is missing or reached twice.");
            var node = nodes[i];
            var world = Local(node) * parent;
            if (node.TryGetProperty("mesh", out var m))
                foreach (var prim in root.GetProperty("meshes")[m.GetInt32()].GetProperty("primitives").EnumerateArray())
                    if (prim.GetProperty("attributes").TryGetProperty("POSITION", out var acc))
                    {
                        var vs = Accessor(root, bin, acc.GetInt32());
                        if (out_.Count + vs.Length > MaxPositions) throw new FormatException("Too many positions.");
                        foreach (var v in vs) out_.Add(Vector3.Transform(v, world));
                    }
            if (node.TryGetProperty("children", out var cs)) foreach (var c in cs.EnumerateArray()) Visit(c.GetInt32(), world, depth + 1);
        }
        for (var i = 0; i < nodes.Count; i++) if (!children.Contains(i)) Visit(i, Matrix4x4.Identity, 0);
        return out_;
    }

    private static Matrix4x4 Local(JsonElement node)
    {
        if (node.TryGetProperty("matrix", out var mx))
        {
            var m = mx.EnumerateArray().Select(e => e.GetSingle()).ToArray();   // column-major: as row-vector System.Numerics, element for element
            return new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
        }
        float[] F(string k, float[] d) => node.TryGetProperty(k, out var e) ? e.EnumerateArray().Select(x => x.GetSingle()).ToArray() : d;
        var t = F("translation", [0, 0, 0]); var r = F("rotation", [0, 0, 0, 1]); var s = F("scale", [1, 1, 1]);
        return Matrix4x4.CreateScale(s[0], s[1], s[2]) * Matrix4x4.CreateFromQuaternion(new Quaternion(r[0], r[1], r[2], r[3])) * Matrix4x4.CreateTranslation(t[0], t[1], t[2]);
    }

    private static Vector3[] Accessor(JsonElement root, ReadOnlyMemory<byte> bin, int index)
    {
        var a = root.GetProperty("accessors")[index];
        if (!a.TryGetProperty("bufferView", out var bvi)) return [];
        var declared = a.GetProperty("count").GetInt32();
        if (declared > MaxPositions) throw new FormatException("Too many positions.");
        var bv = root.GetProperty("bufferViews")[bvi.GetInt32()];
        int type = a.GetProperty("componentType").GetInt32(), count = a.GetProperty("count").GetInt32();
        bool normalized = a.TryGetProperty("normalized", out var nz) && nz.GetBoolean();
        int size = type switch { 5120 or 5121 => 1, 5122 or 5123 => 2, 5126 => 4, _ => throw new FormatException("POSITION componentType") };
        int start = (bv.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
        int stride = bv.TryGetProperty("byteStride", out var st) ? st.GetInt32() : 3 * size;
        if (count < 0 || start < 0 || (count > 0 && start + (long)(count - 1) * stride + 3 * size > bin.Length)) throw new FormatException("POSITION outside BIN");
        var result = new Vector3[count];
        for (var i = 0; i < count; i++)
        {
            var at = start + i * stride;
            float C(int k)
            {
                var s = bin.Span.Slice(at + k * size, size);
                return type switch
                {
                    5126 => BinaryPrimitives.ReadSingleLittleEndian(s),
                    5120 => normalized ? Math.Max((sbyte)s[0] / 127f, -1) : (sbyte)s[0],
                    5121 => normalized ? s[0] / 255f : s[0],
                    5122 => normalized ? Math.Max(BinaryPrimitives.ReadInt16LittleEndian(s) / 32767f, -1) : BinaryPrimitives.ReadInt16LittleEndian(s),
                    _ => normalized ? BinaryPrimitives.ReadUInt16LittleEndian(s) / 65535f : BinaryPrimitives.ReadUInt16LittleEndian(s),
                };
            }
            result[i] = new Vector3(C(0), C(1), C(2));
        }
        return result;
    }
}
