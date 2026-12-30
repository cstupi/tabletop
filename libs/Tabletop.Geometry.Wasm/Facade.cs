using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Tabletop.Geometry.Wasm;

/// <summary>Tabletop.Geometry as plain string-to-string methods: a JSON request in, a JSON answer out. A JSON that does not read throws JsonException.
/// Held things are always lifted (the browser drops them), so the compositions are DragBodies.Models and DragBodies.Piece with `free` false and no level.</summary>
public static class Facade
{
    static JsonTypeInfo<T> Info<T>() => (JsonTypeInfo<T>)FacadeJson.Options.GetTypeInfo(typeof(T));
    static T Read<T>(string json) => JsonSerializer.Deserialize(json, Info<T>()) ?? throw new JsonException("The request is null.");
    static string Write<T>(T value) => JsonSerializer.Serialize(value, Info<T>());

    static List<WorldVolume> Volumes(IEnumerable<Piece> terrain) => terrain.SelectMany(p => p.WorldVolumes()).ToList();
    static List<WorldVolume> ImpassableOf(IReadOnlyList<WorldVolume> volumes) => volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable)).ToList();
    static Piece PieceOf(IReadOnlyList<Piece> terrain, Guid id) => terrain.Single(t => t.Id == id);
    static List<WorldVolume> OthersOf(IReadOnlyList<Piece> terrain, Guid id) => Volumes(terrain.Where(t => t.Id != id));

    /// <summary>The held piece at a placement (its yaw included), and the volumes of every other piece.</summary>
    static (Piece Held, List<WorldVolume> Others) Held(IReadOnlyList<Piece> terrain, Guid id, Placement at) =>
        (PieceOf(terrain, id) with { Position = at.Position, Yaw = at.Yaw }, OthersOf(terrain, id));

    public static string LandModels(string json)
    {
        var r = Read<LandRequest>(json);
        var volumes = Volumes(r.Terrain);
        var walls = volumes.Where(v => r.Walls.Contains(v.Id)).ToList();
        var lands = Collision.Land(r.Held.Select(h => (h.At, h.To, (Func<Point3, bool>?)null)).ToList(), r.Stationary, walls, volumes, r.Abut, r.Gap,
            r.Held.Select(h => h.Home).ToList());
        return Write(r.Held.Select((h, i) =>
        {
            var at = h.At with { Placement = h.At.Placement with { Position = new Point3(h.To.X, h.To.Y, 0) } };
            return new HeldEnd(h.Id, new Point3(h.To.X, h.To.Y, Collision.Hover(at, volumes, r.Stationary, h.Home)), lands[i]);
        }).ToArray());
    }

    public static string LandPiece(string json)
    {
        var r = Read<PieceRequest>(json);
        var (held, others) = Held(r.Terrain, r.PieceId, r.At);
        if (held.Volumes.Count == 0) { var flat = new Point3(r.To.X, r.To.Y, 0); return Write(new PieceEnd(flat, flat)); }
        var there = held with { Position = new Point3(r.To.X, r.To.Y, 0) };
        return Write(new PieceEnd(new Point3(r.To.X, r.To.Y, Collision.Hover(there.WorldVolumes(), others)),
            Collision.Land(held.WorldVolumes(), r.To, ImpassableOf(others), others).Position));
    }

    public static string TurnPiece(string json)
    {
        var r = Read<TurnRequest>(json);
        var others = OthersOf(r.Terrain, r.PieceId);
        var turned = PieceOf(r.Terrain, r.PieceId) with { Yaw = r.Yaw };
        return Write(turned.Volumes.Count == 0 ? turned.Position : Collision.Clear(turned.WorldVolumes(), ImpassableOf(others), others).Position);
    }

    public static string ModelSurfaces(string json)
    {
        var r = Read<ModelRestRequest>(json);
        return Write(Collision.Surfaces(r.Model, Volumes(r.Terrain)).ToArray());
    }

    public static string RestModel(string json)
    {
        var r = Read<ModelRestRequest>(json);
        return Write(Collision.RestNear(r.Model, Volumes(r.Terrain), r.Level ?? double.PositiveInfinity));
    }

    public static string PieceSurfaces(string json)
    {
        var r = Read<PieceRestRequest>(json);
        var (held, others) = Held(r.Terrain, r.PieceId, r.At);
        return Write(held.Volumes.Count == 0 ? [0.0] : Collision.Surfaces(held.WorldVolumes(), others).ToArray());
    }

    public static string RestPiece(string json)
    {
        var r = Read<PieceRestRequest>(json);
        var (held, others) = Held(r.Terrain, r.PieceId, r.At);
        return Write(held.Volumes.Count == 0 ? 0.0 : Collision.RestNear(held.WorldVolumes(), others, r.Level ?? double.PositiveInfinity));
    }

    public static string Contacts(string json)
    {
        var r = Read<ContactsRequest>(json);
        return Write(Geometry.Contacts.Of(r.Models, r.Proposed, Volumes(r.Terrain), r.Terms).Select(kv => new ContactFound(kv.Key, kv.Value.Kind, kv.Value.UnitId)).ToArray());
    }

    public static string OverlapBases(string json) { var r = Read<PairRequest>(json); return Write(Overlap.Bases(r.A, r.B)); }
    public static string EdgeToEdge(string json) { var r = Read<PairRequest>(json); return Write(Distance.EdgeToEdge(r.A, r.B)); }
    public static string BodyToBody(string json) { var r = Read<PairRequest>(json); return Write(Distance.BodyToBody(r.A, r.B)); }
    public static string EdgeToPoint(string json) { var r = Read<PointRequest>(json); return Write(Distance.EdgeToEdge(r.Model, r.Point)); }
    public static string EdgeToMarker(string json) { var r = Read<MarkerRequest>(json); return Write(Distance.EdgeToMarker(r.Model, r.Centre, r.Diameter)); }

    public static string NearestPair(string json)
    {
        var r = Read<NearestRequest>(json);
        var best = (Distance: double.PositiveInfinity, From: -1, To: -1);
        for (var i = 0; i < r.From.Count; i++)
            for (var j = 0; j < r.To.Count; j++)
            {
                var d = Distance.EdgeToEdge(r.From[i], r.To[j]);
                if (d < best.Distance) best = (d, i, j);
            }
        if (best.From < 0) throw new JsonException("NearestPair needs a model on each side.");
        return Write(new Nearest(best.Distance, best.From, best.To));
    }

    public static string RangeOutline(string json)
    {
        var r = Read<RingRequest>(json);
        return Write((r.Ranges is { } each ? Geometry.RangeOutline.Of(r.Models, each) : Geometry.RangeOutline.Of(r.Models, r.Range)).Select(s => new Segment(s.A, s.B)).ToArray());
    }

    /// <summary>Coherency.Gaps: why each model of the unit is out of coherency, empty when it is in.</summary>
    public static string CoherencyGaps(string json)
    {
        var r = Read<CoherencyRequest>(json);
        return Write(Coherency.Gaps(r.Models, r.Chain, r.Elevated, r.Spread).ToArray());
    }

    /// <summary>Clearance.Outline: the area a placed base's edge may not enter.</summary>
    public static string ClearanceOutline(string json)
    {
        var r = Read<ClearanceRequest>(json);
        return Write(Clearance.Outline(r.From, r.Over, r.Lifted ?? [], r.LiftedWithin).Select(s => new Segment(s.A, s.B)).ToArray());
    }

    /// <summary>Clearance.Breaks: the index into From the placed base comes within the distance of, or -1.</summary>
    public static string ClearanceBreaks(string json)
    {
        var r = Read<ClearanceRequest>(json);
        return Write(Clearance.Breaks(r.Placed ?? throw new JsonException("ClearanceBreaks needs a placed model."), r.From, r.Over, r.Lifted ?? [], r.LiftedWithin));
    }

    public static string ZonePolygons(string json)
    {
        var r = Read<ZoneRequest>(json);
        return Write(ZoneStyles.Resolve(r.Shape, r.Size, r.Legs).Select(p => p.Vertices.ToArray()).ToArray());
    }

    public static string ZoneContains(string json)
    {
        var r = Read<ZoneRequest>(json);
        return Write(ZoneStyles.Contains(r.Shape, r.Size, r.Point ?? throw new JsonException("ZoneContains needs a point."), r.Legs));
    }

    public static string ZoneHoldsBase(string json)
    {
        var r = Read<ZoneRequest>(json);
        var model = r.Model ?? throw new JsonException("ZoneHoldsBase needs a model.");
        return Write(r.Reach is > 0 ? ZoneStyles.BaseFullyWithin(r.Shape, r.Size, model, r.Reach.Value, r.Legs) : ZoneStyles.BaseFullyWithin(r.Shape, r.Size, model, r.Legs));
    }

    /// <summary>ZoneReach.Outline: the zone grown by Reach, cut to the table, as outline segments.</summary>
    public static string ZoneReachOutline(string json)
    {
        var r = Read<ZoneRequest>(json);
        return Write(ZoneReach.Outline(ZoneStyles.Resolve(r.Shape, r.Size, r.Legs), r.Reach ?? 0, r.Size).Select(s => new Segment(s.A, s.B)).ToArray());
    }

    /// <summary>Containment.ExitYaw over the terrain's volumes the Ask names Impassable: a facing the exit position is legal at, or null.</summary>
    public static string ExitYaw(string json)
    {
        var r = Read<ExitRequest>(json);
        var volumes = Volumes(r.Terrain);
        var impassable = volumes.Where(v => r.Impassable.Contains(v.Id)).ToList();
        return Containment.ExitYaw(r.Body, r.Container, r.Within, r.At, impassable, r.Size, volumes, r.Level) is { } yaw ? Write(yaw) : "null";
    }

    /// <summary>Each held model's path as the server measures it (Movement.Measured over the Ask's volumes, the standing models and the table; the
    /// steep volumes it starts outside difficult), the path MoveReach.Route draws in the Godot client; `Capped`, the shortest within the cap. Each with
    /// its base swept along it (SweptPath: footprints and the volumes dangerous to the path its base enters or crosses, as the server tests it).
    /// A model that jumped (RouteModel.Jump) is measured with that jump in its path.</summary>
    public static string MoveRoutes(string json)
    {
        var r = Read<RoutesRequest>(json);
        var volumes = Volumes(r.Terrain);
        List<WorldVolume> Named(IReadOnlyList<Guid>? ids) => ids is null ? [] : volumes.Where(v => ids.Contains(v.Id)).ToList();
        var (impassable, difficult, steep, dangerous, unstable) = (Named(r.Impassable), Named(r.Difficult), Named(r.Steep), Named(r.Dangerous), Named(r.Unstable));
        return Write(r.Models.Select(m =>
        {
            var allowance = Math.Max(0, r.Allowance - (m.Slowed ?? 0));
            var climb = r.Climb is { } step ? new Climb(step, m.Level) : null;
            var path = r.Capped
                ? Movement.Check(m.Start, m.To, Math.Min(allowance, r.DifficultCap ?? allowance), impassable, [], null, r.Size, r.Stationary, volumes, units: r.Units, jump: m.Jump, climb: climb)
                : Movement.Measured(m.Start, m.To, allowance, impassable, difficult, r.DifficultCap, r.Size, r.Stationary, volumes, dangerous,
                    unstable, r.UnstableOver ?? 0, steep, r.Units, m.Jump, climb);
            var swept = SweptPath.Of(m.Start, path.Track, path.Path, path.Jump, SweptPath.DangerousTo(path.Distance, dangerous, unstable, r.UnstableOver ?? 0));
            return new RouteFound(m.Id, [.. path.Path], path.Distance, path.EntersDifficult, [.. swept.Footprints], [.. swept.Dangerous], [.. swept.Stretches], path.Jump);
        }).ToArray());
    }

    /// <summary>Keeps a move Ask's reaches under its key (MoveAsks) for MoveAskArea and MoveAskFrame; reopening a key starts it afresh.</summary>
    public static string MoveAskOpen(string json)
    {
        var r = Read<MoveAskRequest>(json);
        MoveAsks.Put(r.Key, new MoveAsk(r));
        return Write(true);
    }

    /// <summary>A kept Ask's area for one model, as far as it walks (MoveReach.Bands), or one share of it, as flat coordinates.</summary>
    public static string MoveAskArea(string json)
    {
        var r = Read<MoveAreaRequest>(json);
        return Write(Flat(MoveAsks.Get(r.Key).Area(r.Id, r.Part, r.Parts)));
    }

    /// <summary>The area of several of a kept Ask's models as one with the jumps it offers them, in four bands (MoveReach.JumpUnion), or one share of its walk;
    /// the shares are of one walk, so every asker names the models in the same order.</summary>
    public static string MoveAskJumpArea(string json)
    {
        var r = Read<MoveJumpAreaRequest>(json);
        return Write(Flat(MoveAsks.Get(r.Key).JumpArea(r.Ids, r.Part, r.Parts)));
    }

    static FlatBands Flat(MoveBands bands) => new(Flat(bands.Clear), Flat(bands.Difficult), Flat(bands.Dangerous), bands.Jump is { } jump ? Flat(jump) : null);

    static double[] Flat(IReadOnlyList<Point2> points)
    {
        var flat = new double[points.Count * 2];
        for (var i = 0; i < points.Count; i++) { flat[2 * i] = points[i].X; flat[2 * i + 1] = points[i].Y; }
        return flat;
    }

    /// <summary>A kept Ask's drag frame (MoveAsk.Frame): the unit's allowance, each moved model's route and the landings' contacts.</summary>
    public static string MoveAskFrame(string json)
    {
        var r = Read<MoveFrameRequest>(json);
        return Write(MoveAsks.Get(r.Key).Frame(r.Proposed, r.Contacts));
    }

    /// <summary>Drops a kept Ask; false when none was kept under the key.</summary>
    public static string MoveAskClose(string json) => Write(MoveAsks.Remove(Read<MoveKeyRequest>(json).Key));

    public static string TableHoldsBase(string json) { var r = Read<TableRequest>(json); return Write(Table.ContainsBase(r.Size, r.Model)); }

    /// <summary>Standing.Measure over the volumes of Terrain each id list names: the terrain standing preview's measure.</summary>
    public static string StandingMeasure(string json)
    {
        var r = Read<StandingRequest>(json);
        var volumes = Volumes(r.Terrain);
        List<WorldVolume> Of(IReadOnlyList<Guid> ids) => volumes.Where(v => ids.Contains(v.Id)).ToList();
        return Write(Standing.Measure(r.Models, Of(r.Cover), r.WholeBase, Of(r.Difficult), Of(r.Dangerous)));
    }
}
