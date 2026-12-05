using System.Buffers.Binary;
using System.Text.Json;

namespace Tabletop.Client.Core;

/// <summary>
/// Godot 4.7's JPEG loader (libjpeg-turbo) refuses a JPEG that carries an APP2 ICC_PROFILE segment, and the glTF import then
/// leaves that texture out: a model whose base colour JPEG has one draws white. Browsers decode it. Before Godot parses a GLB,
/// each embedded JPEG's ICC_PROFILE segments are relabelled as comments (marker 0xE2 to 0xFE), in place: no byte moves, so every
/// buffer view and accessor still holds. The colour profile is dropped; the pixels are read as sRGB, which glTF requires anyway.
/// </summary>
public static class GlbJpegIcc
{
    static readonly byte[] IccTag = "ICC_PROFILE\0"u8.ToArray();

    /// <summary>Rewrites <paramref name="glb"/> in place and returns the segments relabelled. A file that does not parse is left
    /// alone (0); <see cref="GlbPreflight"/> runs first and refuses it.</summary>
    public static int Neutralize(byte[] glb)
    {
        try { return Rewrite(glb); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException or IndexOutOfRangeException or FormatException) { return 0; }
    }

    static int Rewrite(byte[] glb)
    {
        if (glb.Length < 20 || BinaryPrimitives.ReadUInt32LittleEndian(glb) != 0x46546C67) return 0;
        var jsonLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(12));
        var binStart = 20 + jsonLength + 8;
        if (jsonLength <= 0 || binStart > glb.Length) return 0;
        using var doc = JsonDocument.Parse(glb.AsMemory(20, jsonLength));
        var root = doc.RootElement;
        if (!root.TryGetProperty("images", out var images) || !root.TryGetProperty("bufferViews", out var views)) return 0;
        var changed = 0;
        foreach (var image in images.EnumerateArray())
        {
            if (!image.TryGetProperty("bufferView", out var index)) continue;
            var view = views[index.GetInt32()];
            var offset = binStart + (view.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0);
            var length = view.GetProperty("byteLength").GetInt32();
            if (offset < binStart || length < 0 || offset > glb.Length - length) continue;
            changed += RewriteJpeg(glb.AsSpan(offset, length));
        }
        return changed;
    }

    /// <summary>Walks the JPEG's marker segments up to the scan; a PNG or WebP is not a JPEG and is skipped.</summary>
    static int RewriteJpeg(Span<byte> jpeg)
    {
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8) return 0;
        var changed = 0;
        var i = 2;
        while (i + 4 <= jpeg.Length)
        {
            if (jpeg[i] != 0xFF) return changed;
            var marker = jpeg[i + 1];
            if (marker == 0xFF) { i++; continue; }                                   // fill byte
            if (marker is 0x01 or (>= 0xD0 and <= 0xD7)) { i += 2; continue; }       // no length
            if (marker is 0xDA or 0xD9) return changed;                              // the scan, or the end
            var length = BinaryPrimitives.ReadUInt16BigEndian(jpeg[(i + 2)..]);
            if (length < 2 || i + 2 + length > jpeg.Length) return changed;
            if (marker == 0xE2 && length >= 2 + IccTag.Length && jpeg.Slice(i + 4, IccTag.Length).SequenceEqual(IccTag))
            {
                jpeg[i + 1] = 0xFE;
                changed++;
            }
            i += 2 + length;
        }
        return changed;
    }
}
