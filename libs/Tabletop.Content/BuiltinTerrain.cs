using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Tabletop.Geometry;

namespace Tabletop.Content;

/// <summary>The box a piece's mesh is fitted to, centred on the piece's origin: from <paramref name="Bottom"/> to <paramref name="Top"/> over the footprint.</summary>
public sealed record TerrainSize(Footprint Footprint, double Top, double Bottom = 0)
{
    /// <summary>A volume's own extent, its offset and yaw left out.</summary>
    public static TerrainSize Of(Volume v) => new(v.Footprint, v.Top, v.Bottom);

    /// <summary>The least box centred on the origin that holds the volumes, offsets and yaws counted.</summary>
    public static TerrainSize Around(IReadOnlyCollection<Volume> volumes)
    {
        double x = 0, y = 0;
        foreach (var v in volumes)
        {
            var f = v.Footprint;
            var (cos, sin) = (Math.Abs(Math.Cos(v.Yaw.Degrees * Math.PI / 180)), Math.Abs(Math.Sin(v.Yaw.Degrees * Math.PI / 180)));
            var (hx, hy) = f.Kind == FootprintKind.Circle ? (f.A, f.A) : ((cos * f.A + sin * f.B) / 2, (sin * f.A + cos * f.B) / 2);
            (x, y) = (Math.Max(x, Math.Abs(v.Offset.X) + hx), Math.Max(y, Math.Abs(v.Offset.Y) + hy));
        }
        return new TerrainSize(Footprint.Rect(2 * x, 2 * y), volumes.Max(v => v.Top), volumes.Min(v => v.Bottom));
    }
}

/// <summary>A built-in terrain piece: its volumes (the data), the mesh it draws with and the box that mesh fills (builtin content spec).
/// <paramref name="Group"/> is the terrain list's heading it stands under; null groups it by what it does.
/// <paramref name="LookOf"/> names the piece this one is another look of, the same but for its mesh, and <paramref name="Look"/> that look; both null for a piece
/// the catalog lists itself. Equal by value, volumes included.</summary>
public sealed partial record BuiltinTerrain(string Name, string Label, IReadOnlyList<Volume> Volumes, string Mesh, TerrainSize Size, string? Group = null,
    string? LookOf = null, string? Look = null)
{
    /// <summary>Everything any of the piece's volumes declares.</summary>
    public TerrainDeclarations Declarations => Volumes.Aggregate(TerrainDeclarations.None, (d, v) => d | v.Declarations);

    public bool Equals(BuiltinTerrain? o) => o is not null && Name == o.Name && Label == o.Label && Mesh == o.Mesh && Size == o.Size && Group == o.Group
        && LookOf == o.LookOf && Look == o.Look && Volumes.SequenceEqual(o.Volumes);
    public override int GetHashCode() => HashCode.Combine(Name, Label, Mesh, Size, Group, Volumes.Count);

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,63}$")] private static partial Regex NamePattern();

    /// <summary>Each terrain declaration's snake_case name, as the catalog, the wire and IGameRules.TerrainWords spell it.</summary>
    public static IReadOnlyDictionary<string, TerrainDeclarations> DeclarationNames { get; } = new Dictionary<string, TerrainDeclarations>
    {
        ["impassable"] = TerrainDeclarations.Impassable, ["blocks_line_of_sight"] = TerrainDeclarations.BlocksLineOfSight,
        ["see_in_and_out"] = TerrainDeclarations.SeeInAndOut, ["cover"] = TerrainDeclarations.Cover,
        ["difficult"] = TerrainDeclarations.Difficult, ["dangerous"] = TerrainDeclarations.Dangerous,
        ["dangerous_on_rush_charge"] = TerrainDeclarations.DangerousOnRushCharge, ["steep"] = TerrainDeclarations.Steep,
    };

    /// <summary>The catalog's <c>terrain</c> array, checked; <see cref="FormatException"/> names the first fault. Ordinal key order is the array's.</summary>
    public static IReadOnlyDictionary<string, BuiltinTerrain> Parse(JsonElement terrain, IReadOnlyCollection<string> meshes)
    {
        List<TerrainDto> dtos;
        try { dtos = terrain.Deserialize<List<TerrainDto>>(Json) ?? throw new FormatException("The catalog has no terrain."); }
        catch (JsonException e) { throw new FormatException($"The catalog is not JSON: {e.Message}"); }
        var result = new Dictionary<string, BuiltinTerrain>();
        foreach (var t in dtos)
        {
            var id = t.Id is { } i && NamePattern().IsMatch(i) ? i : throw new FormatException($"Terrain id '{t.Id}' is not a name.");
            if (result.ContainsKey(id)) throw new FormatException($"Terrain '{id}' is listed twice.");
            if (string.IsNullOrWhiteSpace(t.Label) || t.Label.Length > 64) throw new FormatException($"Terrain '{id}' has no label, or one over 64 characters.");
            if (t.Mesh is null || !meshes.Contains(t.Mesh)) throw new FormatException($"Terrain '{id}' names mesh '{t.Mesh}', which the catalog does not list.");
            if (t.Group is { } group && (string.IsNullOrWhiteSpace(group) || group.Length > 64)) throw new FormatException($"Terrain '{id}' has a blank group, or one over 64 characters.");
            var (volumes, size) = t.Volumes is { Count: > 0 } several ? Several(id, t, several) : Single(id, t);
            var piece = result[id] = new BuiltinTerrain(id, t.Label, volumes, t.Mesh, size, t.Group);
            foreach (var l in t.Looks ?? [])
            {
                var look = l?.Id is { } name && NamePattern().IsMatch(name) ? name : throw new FormatException($"Terrain '{id}' has a look whose id '{l?.Id}' is not a name.");
                if (result.ContainsKey(look)) throw new FormatException($"Terrain '{look}' is listed twice.");
                if (string.IsNullOrWhiteSpace(l.Label) || l.Label.Length > 64) throw new FormatException($"Terrain '{look}' has no label, or one over 64 characters.");
                if (l.Mesh is null || !meshes.Contains(l.Mesh)) throw new FormatException($"Terrain '{look}' names mesh '{l.Mesh}', which the catalog does not list.");
                result[look] = piece with { Name = look, Mesh = l.Mesh, LookOf = id, Look = l.Label };
            }
        }
        if (result.Count == 0) throw new FormatException("The catalog has no terrain.");
        return result;
    }

    /// <summary>The piece's looks, itself first, in the catalog's order; the same list from any of them. Empty for a name the catalog lacks.</summary>
    public static IReadOnlyList<BuiltinTerrain> LooksOf(string name, IReadOnlyDictionary<string, BuiltinTerrain> catalog) =>
        catalog.TryGetValue(name, out var piece) ? catalog.Values.Where(t => (t.LookOf ?? t.Name) == (piece.LookOf ?? piece.Name)).ToList() : [];

    /// <summary>An entry that is one volume from the table up: its mesh fills it.</summary>
    static (IReadOnlyList<Volume>, TerrainSize) Single(string id, TerrainDto t)
    {
        if (t.Size is not null) throw new FormatException($"Terrain '{id}' has a size but no volumes.");
        var volume = Read($"Terrain '{id}'", new VolumeDto(t.Kind, t.Footprint, null, 0, 0, t.Top, t.Declarations, t.Notes));
        return ([volume], TerrainSize.Of(volume));
    }

    /// <summary>An entry of several volumes, each inside the size its mesh fills.</summary>
    static (IReadOnlyList<Volume>, TerrainSize) Several(string id, TerrainDto t, List<VolumeDto> several)
    {
        if (t.Kind is not null || t.Footprint is not null || t.Top is not null || t.Declarations is not null || t.Notes is not null)
            throw new FormatException($"Terrain '{id}' has volumes and a shape of its own: kind, footprint, top, declarations and notes go in each volume.");
        if (t.Size is not { A: > 0 and <= 144, B: > 0 and <= 144, Top: > 0 and <= 144 } s)
            throw new FormatException($"Terrain '{id}' has volumes but no size with a, b and top above 0 and up to 144\".");
        if (several.Count > TableState.MaxVolumesPerPiece) throw new FormatException($"Terrain '{id}' has {several.Count} volumes, over {TableState.MaxVolumesPerPiece}.");
        var volumes = several.Select((v, i) => Read($"Terrain '{id}' volume {i + 1}", v)).ToList();
        for (var i = 0; i < volumes.Count; i++)
        {
            var box = TerrainSize.Around([volumes[i]]);
            if (!(box.Footprint.A <= s.A + Within && box.Footprint.B <= s.B + Within && box.Top <= s.Top + Within))
                throw new FormatException($"Terrain '{id}' volume {i + 1} reaches outside its size.");
        }
        return (volumes, new TerrainSize(Footprint.Rect(s.A, s.B), s.Top));
    }

    /// <summary>How far past its size a volume may reach: the rounding of a turned one's corners.</summary>
    const double Within = 1e-6;

    static Volume Read(string what, VolumeDto? v)
    {
        v ??= new VolumeDto(null, null, null, 0, 0, null, null, null);
        if (v.Notes is { Length: > 500 }) throw new FormatException($"{what} has notes over 500 characters.");
        var kind = v.Kind switch { "solid" => VolumeKind.Solid, "area" => VolumeKind.Area, _ => throw new FormatException($"{what} has kind '{v.Kind}', not solid or area.") };
        var footprint = v.Footprint switch
        {
            { Kind: "circle", A: > 0 and <= 144 } f => Footprint.Circle(f.A),
            { Kind: "rect", A: > 0 and <= 144, B: > 0 and <= 144 } f => Footprint.Rect(f.A, f.B!.Value),
            _ => throw new FormatException($"{what} has no circle or rect footprint with positive sizes up to 144\"."),
        };
        if (v.Top is not (> 0 and <= 144 and var top)) throw new FormatException($"{what} has top {v.Top ?? 0}, not above 0 and up to 144\".");
        if (!(v.Bottom >= 0 && v.Bottom < top)) throw new FormatException($"{what} has bottom {v.Bottom}, not from 0 and under its top {top}.");
        var declarations = TerrainDeclarations.None;
        foreach (var d in v.Declarations ?? [])
            declarations |= DeclarationNames.TryGetValue(d, out var flag) ? flag : throw new FormatException($"{what} declares '{d}', which is not a terrain declaration.");
        return new Volume(kind, footprint, new Point2(v.Offset?.X ?? 0, v.Offset?.Y ?? 0), new Yaw(v.Yaw), v.Bottom, top, declarations, v.Notes);
    }

    /// <summary>The <c>terrain</c> of a whole catalog file (the repo's or the published one).</summary>
    public static IReadOnlyDictionary<string, BuiltinTerrain> FromCatalog(string catalogJson)
    {
        JsonElement root;
        try { root = JsonDocument.Parse(catalogJson).RootElement; }
        catch (JsonException e) { throw new FormatException($"The catalog is not JSON: {e.Message}"); }
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("terrain", out var terrain)) throw new FormatException("The catalog has no terrain.");
        var meshes = root.TryGetProperty("meshes", out var m) && m.ValueKind == JsonValueKind.Array ? m.EnumerateArray().Select(e => e.GetString() ?? "").ToList() : [];
        return Parse(terrain, meshes);
    }

    sealed record TerrainDto(string? Id, string? Label, string? Mesh, string? Group, string? Kind, FootprintDto? Footprint, double? Top, List<string>? Declarations, string? Notes,
        List<VolumeDto>? Volumes, SizeDto? Size, List<LookDto?>? Looks);
    sealed record LookDto(string? Id, string? Label, string? Mesh);
    sealed record VolumeDto(string? Kind, FootprintDto? Footprint, OffsetDto? Offset, double Yaw, double Bottom, double? Top, List<string>? Declarations, string? Notes);
    sealed record FootprintDto(string? Kind, double A, double? B);
    sealed record OffsetDto(double X, double Y);
    sealed record SizeDto(double A, double B, double Top);
}
