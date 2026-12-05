using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using Tabletop.Client.Core;

namespace Tabletop.Client.Tests;

public class GlbPreflightTests
{
    /// <summary>One triangle: three float positions (36 bytes) and three uint16 indices (6 bytes, padded to 8).</summary>
    static (JsonObject Json, byte[] Bin) Triangle()
    {
        var json = JsonNode.Parse("""
        {
          "asset": { "version": "2.0" },
          "buffers": [ { "byteLength": 44 } ],
          "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 36 }, { "buffer": 0, "byteOffset": 36, "byteLength": 6 } ],
          "accessors": [
            { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3" },
            { "bufferView": 1, "componentType": 5123, "count": 3, "type": "SCALAR" }
          ],
          "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1 } ] } ]
        }
        """)!.AsObject();
        return (json, new byte[44]);
    }

    static byte[] Glb(JsonNode json, byte[]? bin, uint version = 2, uint jsonType = 0x4E4F534A)
    {
        var text = Encoding.UTF8.GetBytes(json.ToJsonString());
        var jsonPadded = Pad(text, 0x20);
        var binPadded = bin is null ? null : Pad(bin, 0);
        var total = 12 + 8 + jsonPadded.Length + (binPadded is null ? 0 : 8 + binPadded.Length);
        var b = new byte[total];
        BinaryPrimitives.WriteUInt32LittleEndian(b, 0x46546C67);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), version);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(8), (uint)total);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(12), (uint)jsonPadded.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(16), jsonType);
        jsonPadded.CopyTo(b, 20);
        if (binPadded is not null)
        {
            var at = 20 + jsonPadded.Length;
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), (uint)binPadded.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at + 4), 0x004E4942);
            binPadded.CopyTo(b, at + 8);
        }
        return b;
    }

    static byte[] Pad(byte[] bytes, byte with)
    {
        var padded = new byte[(bytes.Length + 3) / 4 * 4];
        Array.Fill(padded, with);
        bytes.CopyTo(padded, 0);
        return padded;
    }

    static byte[] Png(int w, int h)
    {
        var b = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(b, 0);
        BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(8), 13);
        "IHDR"u8.CopyTo(b.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(16), (uint)w);
        BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(20), (uint)h);
        return b;
    }

    internal static byte[] Jpeg(int w, int h) =>
    [
        0xFF, 0xD8,
        0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00,                                                          // APP0, 2 bytes of payload
        0xFF, 0xC0, 0x00, 0x0B, 0x08, (byte)(h >> 8), (byte)h, (byte)(w >> 8), (byte)w, 0x01, 0x01, 0x11, 0x00,
        0xFF, 0xD9,
    ];

    /// <summary>A WebP header: lossy (VP8), lossless (VP8L) or extended (VP8X), with the given dimensions.</summary>
    static byte[] Webp(string kind, int w, int h)
    {
        var b = new byte[32];
        "RIFF"u8.CopyTo(b); BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), 24); "WEBP"u8.CopyTo(b.AsSpan(8));
        Encoding.ASCII.GetBytes(kind.PadRight(4)).CopyTo(b, 12);
        switch (kind)
        {
            case "VP8":
                b[23] = 0x9D; b[24] = 0x01; b[25] = 0x2A;
                BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(26), (ushort)w); BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(28), (ushort)h);
                break;
            case "VP8L":
                b[20] = 0x2F;
                BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(21), (uint)(w - 1) | (uint)(h - 1) << 14);
                break;
            default:
                b[24] = (byte)(w - 1); b[25] = (byte)((w - 1) >> 8); b[26] = (byte)((w - 1) >> 16);
                b[27] = (byte)(h - 1); b[28] = (byte)((h - 1) >> 8); b[29] = (byte)((h - 1) >> 16);
                break;
        }
        return b;
    }

    /// <summary>The triangle plus the given images, each in its own buffer view after the geometry.</summary>
    internal static byte[] WithImages(params byte[][] images)
    {
        var (json, bin) = Triangle();
        var all = new List<byte>(bin);
        var views = json["bufferViews"]!.AsArray();
        var entries = new JsonArray();
        foreach (var image in images)
        {
            views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = all.Count, ["byteLength"] = image.Length });
            entries.Add(new JsonObject { ["bufferView"] = views.Count - 1, ["mimeType"] = "image/png" });
            all.AddRange(image);
            while (all.Count % 4 != 0) all.Add(0);
        }
        json["images"] = entries;
        json["buffers"]![0]!["byteLength"] = all.Count;
        return Glb(json, all.ToArray());
    }

    static void Passes(byte[] glb) => Assert.Null(GlbPreflight.Check(glb));
    static void Refused(byte[] glb, string fragment)
    {
        var reason = GlbPreflight.Check(glb);
        Assert.NotNull(reason);
        Assert.Contains(fragment, reason);
    }

    [Fact]
    public void A_well_formed_triangle_passes() { var (j, b) = Triangle(); Passes(Glb(j, b)); }

    [Fact]
    public void Wrong_magic_is_refused()
    {
        var (j, b) = Triangle(); var glb = Glb(j, b); glb[0] = (byte)'x';
        Refused(glb, "magic");
    }

    [Fact]
    public void Version_one_is_refused() { var (j, b) = Triangle(); Refused(Glb(j, b, version: 1), "version"); }

    [Fact]
    public void A_header_length_that_disagrees_with_the_file_is_refused()
    {
        var (j, b) = Triangle(); var glb = Glb(j, b);
        Refused([.. glb, 0, 0, 0, 0], "header length");
    }

    [Fact]
    public void A_file_over_64_MB_is_refused_before_it_is_read()
    {
        var path = Path.GetTempFileName();
        try
        {
            using (var f = File.OpenWrite(path)) f.SetLength(GlbPreflight.MaxBytes + 1);
            Assert.Contains("over", GlbPreflight.CheckFile(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_first_chunk_that_is_not_JSON_is_refused() { var (j, b) = Triangle(); Refused(Glb(j, b, jsonType: 0x004E4942), "not JSON"); }

    [Fact]
    public void A_JSON_chunk_over_1_MB_is_refused()
    {
        var (j, b) = Triangle();
        j["extras"] = new string('x', GlbPreflight.MaxJsonBytes);
        Refused(Glb(j, b), "JSON chunk is");
    }

    [Fact]
    public void JSON_that_does_not_parse_is_refused()
    {
        var (j, b) = Triangle(); var glb = Glb(j, b); glb[20] = (byte)'!';
        Refused(glb, "does not parse");
    }

    [Fact]
    public void Two_buffers_are_refused()
    {
        var (j, b) = Triangle();
        j["buffers"]!.AsArray().Add(new JsonObject { ["byteLength"] = 4 });
        Refused(Glb(j, b), "exactly one");
    }

    [Fact]
    public void A_buffer_with_a_uri_is_refused()
    {
        var (j, b) = Triangle();
        j["buffers"]![0]!["uri"] = "file:///etc/passwd";
        Refused(Glb(j, b), "buffer has a uri");
    }

    [Fact]
    public void An_image_with_a_uri_is_refused()
    {
        var (j, b) = Triangle();
        j["images"] = new JsonArray(new JsonObject { ["uri"] = "http://example.invalid/x.png" });
        Refused(Glb(j, b), "image has a uri");
    }

    [Fact]
    public void Embedded_images_within_limits_pass() => Passes(WithImages(Png(64, 64), Jpeg(4096, 4096)));

    [Fact]
    public void Embedded_WebP_images_within_limits_pass() => Passes(WithImages(Webp("VP8", 64, 32), Webp("VP8L", 4096, 1), Webp("VP8X", 1, 4096)));

    [Theory]
    [InlineData("VP8", 4097, 1)]
    [InlineData("VP8L", 1, 4097)]
    [InlineData("VP8X", 5000, 10)]
    public void A_WebP_over_4096_is_refused(string kind, int w, int h) => Refused(WithImages(Webp(kind, w, h)), $"{w}x{h}");

    [Fact]
    public void More_than_eight_images_are_refused() => Refused(WithImages(Enumerable.Repeat(Png(4, 4), 9).ToArray()), "9 images");

    [Fact]
    public void A_PNG_wider_than_4096_is_refused() => Refused(WithImages(Png(4097, 1)), "4097x1");

    [Fact]
    public void A_JPEG_taller_than_4096_is_refused() => Refused(WithImages(Jpeg(10, 5000)), "10x5000");

    [Fact]
    public void An_unreadable_image_is_refused()
    {
        Refused(WithImages("RIFF\0\0\0\0WEBPVP8 "u8.ToArray()), "PNG, JPEG or WebP");   // a WebP header cut short
        Refused(WithImages("GIF89a\x04\0\x04\0"u8.ToArray()), "PNG, JPEG or WebP");
    }

    [Fact]
    public void An_accessor_past_its_buffer_view_is_refused()
    {
        var (j, b) = Triangle();
        j["accessors"]![0]!["count"] = 4;
        Refused(Glb(j, b), "accessor runs past");
    }

    [Fact]
    public void A_strided_accessor_past_its_buffer_view_is_refused()
    {
        var (j, b) = Triangle();
        j["bufferViews"]![0]!["byteStride"] = 16;   // 2 * 16 + 12 = 44 > 36
        Refused(Glb(j, b), "accessor runs past");
    }

    [Fact]
    public void A_buffer_view_past_the_BIN_chunk_is_refused()
    {
        var (j, b) = Triangle();
        j["bufferViews"]![1]!["byteLength"] = 100;
        Refused(Glb(j, b), "buffer view runs past");
    }

    [Fact]
    public void A_buffer_longer_than_the_BIN_chunk_is_refused()
    {
        var (j, b) = Triangle();
        j["buffers"]![0]!["byteLength"] = 1000;
        Refused(Glb(j, b), "longer than the BIN chunk");
    }

    [Fact]
    public void More_than_500k_vertices_are_refused()
    {
        var (j, b) = Triangle();
        j["accessors"]!.AsArray().Add(new JsonObject { ["componentType"] = 5126, ["count"] = 500_001, ["type"] = "VEC3" });   // no buffer view: zeros
        j["meshes"]![0]!["primitives"]![0]!["attributes"]!["POSITION"] = 2;
        j["meshes"]![0]!["primitives"]![0]!.AsObject().Remove("indices");
        Refused(Glb(j, b), "vertices");
    }

    [Fact]
    public void More_than_a_million_triangles_are_refused()
    {
        var (j, b) = Triangle();
        // Two primitives of 500,001 triangles each: every accessor is under its own cap, the sum is not.
        j["accessors"]!.AsArray().Add(new JsonObject { ["componentType"] = 5125, ["count"] = 1_500_003, ["type"] = "SCALAR" });
        j["meshes"]![0]!["primitives"]![0]!["indices"] = 2;
        j["meshes"]![0]!["primitives"]!.AsArray().Add(new JsonObject { ["attributes"] = new JsonObject { ["POSITION"] = 0 }, ["indices"] = 2 });
        Refused(Glb(j, b), "triangles");
    }

    /// <summary>The extensions Godot 4.7's runtime import loads, and management's accepted list (UploadLimits.RequiredExtensions).</summary>
    [Theory]
    [InlineData("KHR_mesh_quantization")]
    [InlineData("KHR_texture_transform")]
    [InlineData("KHR_materials_unlit")]
    [InlineData("KHR_materials_emissive_strength")]
    [InlineData("EXT_texture_webp")]
    public void An_allowed_required_extension_passes(string extension)
    {
        var (j, b) = Triangle();
        j["extensionsRequired"] = new JsonArray(extension);
        Passes(Glb(j, b));
    }

    /// <summary>KHR_mesh_quantization's layout as the miniature export writes it: normalized int16 positions (stride 8) under the node's
    /// translation and scale, normalized int8 normals (stride 4), normalized uint16 UVs, uint16 indices.</summary>
    [Fact]
    public void A_quantized_mesh_passes()
    {
        var json = JsonNode.Parse("""
        {
          "asset": { "version": "2.0" },
          "extensionsUsed": [ "KHR_mesh_quantization" ], "extensionsRequired": [ "KHR_mesh_quantization" ],
          "buffers": [ { "byteLength": 56 } ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 24, "byteStride": 8, "target": 34962 },
            { "buffer": 0, "byteOffset": 24, "byteLength": 12, "byteStride": 4, "target": 34962 },
            { "buffer": 0, "byteOffset": 36, "byteLength": 12, "target": 34962 },
            { "buffer": 0, "byteOffset": 48, "byteLength": 6, "target": 34963 }
          ],
          "accessors": [
            { "bufferView": 0, "componentType": 5122, "normalized": true, "count": 3, "type": "VEC3", "min": [ -32767, -32767, 0 ], "max": [ 32767, 32767, 0 ] },
            { "bufferView": 1, "componentType": 5120, "normalized": true, "count": 3, "type": "VEC3" },
            { "bufferView": 2, "componentType": 5123, "normalized": true, "count": 3, "type": "VEC2" },
            { "bufferView": 3, "componentType": 5123, "count": 3, "type": "SCALAR" }
          ],
          "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 3 } ] } ],
          "nodes": [ { "mesh": 0, "translation": [ 0, 0.04, 0 ], "scale": [ 0.04, 0.04, 0.04 ] } ],
          "scenes": [ { "nodes": [ 0 ] } ], "scene": 0
        }
        """)!;
        Passes(Glb(json, new byte[56]));
    }

    /// <summary>A GLB management accepts is one the client loads: the two lists agree (UploadLimits.RequiredExtensions, read from its source).</summary>
    [Fact]
    public void The_allowed_extensions_are_managements()
    {
        var source = File.ReadAllText(Path.Combine(CallCases.RepoRoot(), "server", "management", "Content", "Assets", "UploadLimits.cs"));
        var set = System.Text.RegularExpressions.Regex.Match(source, @"RequiredExtensions\s*=\s*new[^{]*\{([^}]*)\}").Groups[1].Value;
        var management = System.Text.RegularExpressions.Regex.Matches(set, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        Assert.NotEmpty(management);
        Assert.True(management.SetEquals(GlbPreflight.AllowedRequiredExtensions), $"management: {string.Join(", ", management.Order())}");
    }

    [Fact]
    public void An_unlisted_required_extension_is_refused()
    {
        var (j, b) = Triangle();
        j["extensionsRequired"] = new JsonArray("KHR_draco_mesh_compression");
        Refused(Glb(j, b), "KHR_draco_mesh_compression");
    }

    [Fact]
    public void An_index_that_names_no_accessor_is_refused()
    {
        var (j, b) = Triangle();
        j["meshes"]![0]!["primitives"]![0]!["indices"] = 9;
        Refused(Glb(j, b), "names nothing");
    }

    [Fact]
    public void A_negative_offset_is_refused()
    {
        var (j, b) = Triangle();
        j["bufferViews"]![0]!["byteOffset"] = -4;
        Refused(Glb(j, b), "non-negative");
    }

    [Fact]
    public void An_unreferenced_huge_accessor_without_a_buffer_view_is_refused()
    {
        var (j, b) = Triangle();
        j["accessors"]!.AsArray().Add(new JsonObject { ["componentType"] = 5126, ["count"] = 100_000_000, ["type"] = "MAT4" });
        Refused(Glb(j, b), "accessor");
    }

    [Fact]
    public void Accessors_whose_bytes_together_exceed_the_budget_are_refused()
    {
        var (j, b) = Triangle();
        // Each 2.9M VEC4 floats = 46.4 MB, under the per-accessor caps; four of them blow the total.
        for (var i = 0; i < 4; i++) j["accessors"]!.AsArray().Add(new JsonObject { ["componentType"] = 5126, ["count"] = 2_900_000, ["type"] = "VEC4" });
        Refused(Glb(j, b), "accessor bytes");
    }

    [Fact]
    public void An_attribute_whose_count_differs_from_POSITION_is_refused()
    {
        var (j, b) = Triangle();
        j["accessors"]!.AsArray().Add(new JsonObject { ["componentType"] = 5126, ["count"] = 400_000, ["type"] = "VEC3" });
        j["meshes"]![0]!["primitives"]![0]!["attributes"]!["NORMAL"] = 2;
        Refused(Glb(j, b), "NORMAL");
    }

    [Fact]
    public void A_morph_target_whose_count_differs_from_POSITION_is_refused()
    {
        var (j, b) = Triangle();
        j["accessors"]!.AsArray().Add(new JsonObject { ["componentType"] = 5126, ["count"] = 400_000, ["type"] = "VEC3" });
        j["meshes"]![0]!["primitives"]![0]!["targets"] = new JsonArray(new JsonObject { ["POSITION"] = 2 });
        Refused(Glb(j, b), "target");
    }

    [Fact]
    public void A_primitive_without_POSITION_is_refused()
    {
        var (j, b) = Triangle();
        j["meshes"]![0]!["primitives"]![0]!["attributes"] = new JsonObject { ["NORMAL"] = 0 };
        Refused(Glb(j, b), "POSITION");
    }

    [Theory]
    [InlineData("""{"asset":{"version":"2.0"},"buffers":[{"byteLength":44}],"bufferViews":[{"buffer":0,"byteLength":36}],"accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","sparse":[1,2]}]}""")]
    [InlineData("""{"asset":{"version":"2.0"},"buffers":[{"byteLength":44}],"bufferViews":[{"buffer":0,"byteLength":36}],"accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","sparse":{"count":1,"indices":7,"values":{}}}]}""")]
    [InlineData("""{"asset":{"version":"2.0"},"buffers":[{"byteLength":44}],"meshes":[{"primitives":[{"attributes":{"POSITION":0},"targets":[5]}]}],"accessors":[{"componentType":5126,"count":3,"type":"VEC3"}]}""")]
    [InlineData("""{"asset":{"version":"2.0"},"buffers":[{"byteLength":44}],"meshes":[{"primitives":[]}],"extensionsRequired":"KHR_mesh_quantization"}""")]
    [InlineData("""[1,2,3]""")]
    public void Malformed_shapes_are_refused_not_thrown(string json) => Assert.NotNull(GlbPreflight.Check(Glb(JsonNode.Parse(json)!, new byte[44])));

    [Fact]
    public void Meshopt_compression_is_not_an_allowed_required_extension()
    {
        var (j, b) = Triangle();
        j["extensionsRequired"] = new JsonArray("EXT_meshopt_compression");
        Refused(Glb(j, b), "EXT_meshopt_compression");
    }

    public static TheoryData<string, long> Wrapping => new()
    {
        { "bufferViews.0.byteOffset", int.MaxValue },
        { "bufferViews.0.byteOffset", uint.MaxValue },
        { "bufferViews.0.byteOffset", long.MaxValue },
        { "bufferViews.0.byteLength", uint.MaxValue - 35 },
        { "bufferViews.0.byteLength", long.MaxValue },
        { "accessors.0.byteOffset", int.MaxValue },
        { "accessors.0.byteOffset", long.MaxValue - 8 },
        { "accessors.0.count", long.MaxValue },
        { "accessors.0.count", (long.MaxValue / 12) + 2 },
        { "buffers.0.byteLength", long.MaxValue },
    };

    static void Set(JsonObject json, string path, long value)
    {
        var parts = path.Split('.');
        JsonNode node = json;
        for (var i = 0; i < parts.Length - 1; i++) node = int.TryParse(parts[i], out var k) ? node[k]! : node[parts[i]]!;
        node[parts[^1]] = value;
    }

    [Theory]
    [MemberData(nameof(Wrapping))]
    public void Offsets_lengths_and_counts_that_would_wrap_are_refused(string path, long value)
    {
        var (j, b) = Triangle();
        Set(j, path, value);
        Assert.NotNull(GlbPreflight.Check(Glb(j, b)));
    }

    [Theory]
    [InlineData("indices", int.MaxValue)]
    [InlineData("indices", long.MaxValue)]
    [InlineData("values", int.MaxValue)]
    [InlineData("values", long.MaxValue)]
    public void Sparse_offsets_that_would_wrap_are_refused(string part, long offset)
    {
        var (j, b) = Triangle();
        var sparse = new JsonObject
        {
            ["count"] = 1,
            ["indices"] = new JsonObject { ["bufferView"] = 1, ["componentType"] = 5123 },
            ["values"] = new JsonObject { ["bufferView"] = 0 },
        };
        sparse[part]!["byteOffset"] = offset;
        j["accessors"]![0]!["sparse"] = sparse;
        Assert.NotNull(GlbPreflight.Check(Glb(j, b)));
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(long.MaxValue)]
    public void An_image_buffer_view_offset_that_would_wrap_is_refused(long offset)
    {
        var glb = WithImages(Png(4, 4));
        var reason = GlbPreflight.Check(glb);
        Assert.Null(reason);
        var json = (JsonObject)JsonNode.Parse(Encoding.UTF8.GetString(glb, 20, (int)BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(12))).TrimEnd())!;
        var bin = glb[(28 + (int)BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(12)))..];
        json["bufferViews"]![2]!["byteOffset"] = offset;
        Assert.NotNull(GlbPreflight.Check(Glb(json, bin)));
    }

    /// <summary>Real GLBs from scripts/terrain-meshes (gltf-transform, as the web converter writes) pass.</summary>
    [Fact]
    public void The_built_in_terrain_meshes_pass()
    {
        var dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client/content/builtin/terrain"));
        var files = Directory.GetFiles(dir, "*.glb");
        Assert.NotEmpty(files);
        Assert.All(files, f => Assert.Null(GlbPreflight.CheckFile(f)));
    }
}
