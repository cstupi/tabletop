using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>The setup edits the toolbar and the terrain card send, one function per control. The browser's setup/edits.ts and catalog.ts build the same.</summary>
public static class SetupEdits
{
    /// <summary>Beside the table: x = W + 4 + 8·⌊3r⌋, y = 4 + 8·⌊4r'⌋, z 0, from two draws in [0, 1), x first.</summary>
    public static Point3 Beside(TableSize size, Func<double> random)
    {
        var x = size.Width + 4 + Math.Floor(random() * 3) * 8;
        var y = 4 + Math.Floor(random() * 4) * 8;
        return new Point3(x, y, 0);
    }

    public static SetTableSize TableSize(double width, double length) => new(new TableSize(width, length));
    public static SetTexture Texture(string builtin) => new(VisualRef.OfBuiltin(builtin));
    /// <summary>What follows a new board: a mesh for each piece whose look does not suit it (BuiltinTerrain.Themed).</summary>
    public static IReadOnlyList<SwapTerrainMesh> Retheme(TableState draft, string builtin) =>
        BuiltinTerrain.Themed(draft.Terrain, builtin, BuiltinContent.Terrain).Where((t, i) => t.Mesh != draft.Terrain[i].Mesh).Select(t => new SwapTerrainMesh(t.Id, t.Mesh)).ToList();

    /// <summary>A tile clicked: the piece beside the table, in the look that suits the board and fewest pieces there have (BuiltinTerrain.NextLook).</summary>
    public static AddTerrain AddBuiltin(string name, TableState draft, Func<double> random) =>
        new(BuiltinContent.Place(BuiltinContent.Catalog.NextLook(name, draft), Beside(draft.Size, random), new Yaw(0)));

    /// <summary>A tile dropped on the table (spec 2026-11-07-ux-redesign-1-client-shell.md → Setup): the piece where it lands, as a lifted
    /// setup drag lands (DragBodies.Piece): at the drop when its footprint enters no Impassable piece, else at the nearest spot that does not.</summary>
    public static AddTerrain DropBuiltin(string name, TableState draft, Point2 at)
    {
        var piece = BuiltinContent.Place(BuiltinContent.Catalog.NextLook(name, draft), new Point3(at.X, at.Y, 0), new Yaw(0));
        var end = DragBodies.Piece([.. draft.Terrain, piece], piece.Id, new Placement(piece.Position, piece.Yaw), at, free: false, level: null);
        return new(piece with { Position = end.Lands });
    }

    /// <summary>A copied piece pasted on the table: its mesh, volumes, facing and scale under new ids, landing as a dropped tile does.</summary>
    public static AddTerrain Paste(TerrainPlacement copied, TableState draft, Point2 at)
    {
        var piece = Copy(copied, new Point3(at.X, at.Y, 0));
        var end = DragBodies.Piece([.. draft.Terrain, piece], piece.Id, new Placement(piece.Position, piece.Yaw), at, free: false, level: null);
        return new(piece with { Position = end.Lands });
    }

    /// <summary>A copy edge to edge with the piece, at its height: past its right end, else its left, its back or its front (as the piece faces),
    /// the first side on the table with no piece in the way. With none free it is pasted at the first side on the table.</summary>
    public static AddTerrain Duplicate(TerrainPlacement piece, TableState draft)
    {
        var size = piece.Volumes.Count == 0 ? Footprint.Rect(4, 4) : TerrainSize.Around(piece.Volumes.Select(v => v.Volume).ToList()).Footprint;
        double w = size.A * piece.Scale, l = size.B * piece.Scale;
        var turn = piece.Yaw.Degrees * Math.PI / 180;
        var (cos, sin) = (Math.Cos(turn), Math.Sin(turn));
        Point2[] sides = [.. new[] { (w, 0.0), (-w, 0.0), (0.0, l), (0.0, -l) }
            .Select(d => new Point2(piece.Position.X + d.Item1 * cos - d.Item2 * sin, piece.Position.Y + d.Item1 * sin + d.Item2 * cos))];
        bool OnTable(Point2 p) => p.X >= 0 && p.X <= draft.Size.Width && p.Y >= 0 && p.Y <= draft.Size.Length;
        bool Taken(Point2 p) => draft.Terrain.Any(t =>
        {
            double dx = t.Position.X - p.X, dy = t.Position.Y - p.Y;
            return Math.Abs(t.Position.Z - piece.Position.Z) < 0.05 && Math.Abs(dx * cos + dy * sin) < w / 2 - 0.05 && Math.Abs(dy * cos - dx * sin) < l / 2 - 0.05;
        });
        var on = sides.Where(OnTable).ToList();
        foreach (var side in on.Where(p => !Taken(p)))
            if (Paste(piece, draft, side) is var copy && copy.Placement.Position is var at && at.Horizontal.DistanceTo(side) < 0.01 && Math.Abs(at.Z - piece.Position.Z) < 0.01) return copy;
        return Paste(piece, draft, on.Count > 0 ? on[0] : sides[0]);
    }

    static TerrainPlacement Copy(TerrainPlacement piece, Point3 at) =>
        piece with { Id = Guid.CreateVersion7(), Position = at, Volumes = Fresh(piece.Volumes.Select(v => v.Volume).ToList()) };

    public static AddTerrain AddAsset(Guid assetId, IReadOnlyList<Volume> volumes, TableSize size, Func<double> random) =>
        new(new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfAsset(assetId), Beside(size, random), new Yaw(0), 1, Fresh(volumes)));

    public static AddSetupMarker Objective(TableState draft) =>
        new(new Marker(Guid.CreateVersion7(), MarkerKind.Objective, SetupLimits.FreeSpot(draft.Size, draft.Markers, 3), new Yaw(0), 3, null, VisualRef.OfBuiltin("objective-ring")));

    public static SetZoneStyle Zones(string style) => new(style, ZoneStyles.ShapesOf(style));
    public static SwapZones SwapZones(int teamOrdinalA, int teamOrdinalB) => new(teamOrdinalA, teamOrdinalB);

    public static ReplaceDraft ClearTerrain(TableState draft) => new(draft with { Terrain = [] });
    public static ReplaceDraft Random(TableState draft, RandomTable laid) => new(LayoutChoices.WithTerrain(draft, laid));
    public static ReplaceDraft Load(TableState layout) => new(layout);

    public static ScaleTerrain Scale(Guid placementId, double scale) => new(placementId, scale);
    public static SwapTerrainMesh SwapBuiltin(Guid placementId, string builtin) => new(placementId, VisualRef.OfBuiltin(builtin));
    public static SwapTerrainMesh SwapAsset(Guid placementId, Guid assetId) => new(placementId, VisualRef.OfAsset(assetId));
    public static RemoveTerrain RemoveTerrain(Guid placementId) => new(placementId);
    public static RemoveSetupMarker RemoveMarker(Guid markerId) => new(markerId);

    /// <summary>Reset volumes: the given volumes under new ids.</summary>
    public static OverrideTerrainVolumes ResetVolumes(Guid placementId, IReadOnlyList<Volume> volumes) => new(placementId, Fresh(volumes));

    /// <summary>The placement's whole volume list with one volume changed.</summary>
    public static OverrideTerrainVolumes ChangeVolume(TerrainPlacement piece, Guid volumeId, Func<Volume, Volume> change) =>
        new(piece.Id, piece.Volumes.Select(v => v.Id != volumeId ? v : v with { Volume = change(v.Volume) }).ToList());

    public static Func<Volume, Volume> WithKind(VolumeKind kind) => v => v with { Kind = kind };
    /// <summary>A circle's radius sets A and B; a rect's A is its width.</summary>
    public static Func<Volume, Volume> WithFootprintA(double value) =>
        v => v with { Footprint = v.Footprint.Kind == FootprintKind.Circle ? new Footprint(FootprintKind.Circle, value, value) : v.Footprint with { A = value } };
    public static Func<Volume, Volume> WithFootprintB(double value) => v => v with { Footprint = v.Footprint with { B = value } };
    public static Func<Volume, Volume> WithBottom(double bottom) => v => v with { Bottom = bottom };
    public static Func<Volume, Volume> WithTop(double top) => v => v with { Top = top };
    public static Func<Volume, Volume> WithDeclaration(TerrainDeclarations flag, bool on) =>
        v => v with { Declarations = on ? v.Declarations | flag : v.Declarations & ~flag };
    /// <summary>Clipped to TextLimits.Notes; "" is null.</summary>
    public static Func<Volume, Volume> WithNotes(string text) =>
        v => v with { Notes = text.Length == 0 ? null : text.Length > TextLimits.Notes ? text[..TextLimits.Notes] : text };

    static List<TerrainVolume> Fresh(IReadOnlyList<Volume> volumes) => volumes.Select(v => new TerrainVolume(Guid.CreateVersion7(), v)).ToList();
}
