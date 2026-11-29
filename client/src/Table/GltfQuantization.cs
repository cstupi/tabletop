using Godot;

namespace Tabletop.Client.Table;

/// <summary>KHR_mesh_quantization (normalized int16 positions dequantized by the node's translation and scale, int8 normals, uint16 UVs).
/// Godot's glTF import reads quantized accessors already but refuses a file that lists the extension in extensionsRequired unless a
/// registered extension declares it supported. Registered once at startup, before any GLB loads.</summary>
public partial class GltfQuantization : GltfDocumentExtension
{
    static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        GltfDocument.RegisterGltfDocumentExtension(new GltfQuantization());
        _registered = true;
    }

    public override string[] _GetSupportedExtensions() => ["KHR_mesh_quantization"];
}
