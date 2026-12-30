using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>One model's move path: where it stood (its base at the start's facing, as the server sweeps it), the route its move is measured along
/// (Movement.Measured, MoveRegions.Route), the base swept along it (SweptPath: footprints and the dangerous volumes it enters or crosses) and the
/// facing it ends at, where known (the ghost's or the answer's). With a jump in it (`JumpAt`, the point of Route it leaves from, the next where it lands, by
/// `Rule`), it is swept along the walk either side of the jump alone. `Track`: the same way with the heights it goes at, over terrain with levels.</summary>
public sealed record ModelPath(Guid ModelId, PlacedModel Start, IReadOnlyList<Point2> Route, SweptBase Swept, Yaw? End = null, int? JumpAt = null, string? Rule = null, MoveTrack? Track = null)
{
    /// <summary>The height the base rests at `station` inches along its walk: the start's where the terrain has no levels.</summary>
    public double HeightAt(double station)
    {
        if (Track is not { Points: [var first, ..] points } track) return Start.Placement.Position.Z;
        var (walked, height) = (0.0, first.Z);
        for (var i = 0; i + 1 < points.Count; i++)
        {
            if (i != track.Jump) walked += points[i].Horizontal.DistanceTo(points[i + 1].Horizontal);
            if (walked > station + 1e-9) return height;
            height = points[i + 1].Z;
        }
        return height;
    }

    public PathJump? Jump => JumpAt is { } at && Rule is { } rule ? new(rule, Route[at], Route[at + 1]) : null;
    public IReadOnlyList<PathFootprint> Footprints => Swept.Footprints;
    public IReadOnlyList<Guid> Dangerous => Swept.Dangerous;
    public IReadOnlyList<PathStretch> Stretches => Swept.Stretches;
}

/// <summary>A jump on a path: the rule it is by, where it leaves from and where it lands.</summary>
public sealed record PathJump(string Rule, Point2 From, Point2 To)
{
    public double Length => From.DistanceTo(To);
    /// <summary>What is written on it: `Teleport 6"`.</summary>
    public string Label => $"{Rule} {DecisionCard.Inches(Length)}";
}

/// <summary>One answered move Ask: its parameters and the models it moved, from where to where (the move step's Destinations), and the jumps they took, as the
/// server recorded them.</summary>
public sealed record MoveSegment(MoveRegion Legal, IReadOnlyList<ModelRelocation> Moves, IReadOnlyList<ModelJump>? Jumps = null);

/// <summary>
/// The move path drawn as marks (PathMarks) and the dangerous terrain warning (spec 2026-11-21-move-path-and-dangerous-warning-design; owner ruling:
/// "Any part of the base counts"): each moving model's route, its base's footprints along it and the volumes the Ask lists as dangerous (the
/// unstable ones past UnstableOver) that its swept base enters or crosses, by SweptPath over Movement.VolumesOnPath, the geometry the server's
/// ApplyMove tests with, so the warning and the server's test agree. Drawn while a move Ask is open (Proposed) and, after it, for the unit's last
/// move until the next activation starts (Last, Measured), for every player and in a replay.
/// </summary>
public static class MovePaths
{
    public const string TestWords = "Dangerous terrain test";
    /// <summary>A mark where the base touches dangerous ground: the terrain's dangerous colour (TerrainEffects, the dangerous band's) at this opacity.</summary>
    public const float DangerousAlpha = 0.9f;

    /// <summary>The team colour lifted halfway to white: the trace is drawn over the move's clear band, which is the team colour itself.</summary>
    static Rgba Light(Rgba team) => new((team.R + 1) / 2, (team.G + 1) / 2, (team.B + 1) / 2);

    /// <summary>The marks' look (PathMarks): Fantasy stamps them in an ink of the team colour (`ink`), Sci-fi traces them in the team colour lifted
    /// halfway to white, both at these opacities; a mark where the base touches dangerous ground in the dangerous colour at DangerousAlpha; the kept
    /// last move's marks at KeptFade of those, so a mark over its rim draws at about half the live opacity. Under every mark a dark rim (the shape at RimScale, RimAlpha black), so a light trace reads on a light
    /// print and a dangerous mark on the dangerous band.</summary>
    public const float InkAlpha = 0.7f, TraceAlpha = 0.75f, InkShade = 0.4f, KeptFade = 0.42f, RimScale = 1.45f, RimAlpha = 0.35f;

    /// <summary>A mark's colour for the moving team's colour, in the theme's look.</summary>
    public static Rgba MarkColour(PathMark m, Rgba team, bool ink, bool kept)
    {
        var c = m.Dangerous ? TerrainEffects.Of(TerrainDeclarations.Dangerous).Colour with { A = DangerousAlpha }
            : ink ? new Rgba(team.R * InkShade, team.G * InkShade, team.B * InkShade, InkAlpha) : Light(team) with { A = TraceAlpha };
        return kept ? c with { A = c.A * KeptFade } : c;
    }

    /// <summary>The rim under a mark.</summary>
    public static Rgba RimColour(bool kept) => new(0, 0, 0, kept ? RimAlpha * KeptFade : RimAlpha);

    /// <summary>Whether the model is a vehicle (ModelSlot.Vehicle, from the army list), whose path is drawn as treads.</summary>
    public static bool Vehicle(Projection p, Guid modelId) => p.Models.GetValueOrDefault(modelId)?.Slot.Vehicle == true;

    /// <summary>The Ask's models where they stand on the table, as MoveRegions.Of reads them.</summary>
    public static IReadOnlyDictionary<Guid, PlacedModel> Starts(Projection p, MoveRegion legal) =>
        legal.ModelIds.Where(id => p.Models.GetValueOrDefault(id)?.Location is OnTable).ToDictionary(id => id, id =>
        {
            var m = p.Models[id];
            return new PlacedModel(new ModelBody(m.Slot.Base, m.Slot.Height), ((OnTable)m.Location).Placement);
        });

    /// <summary>The path of a model from its start along a route of this length, against the Ask's dangerous and unstable volumes, ending at `end`; with the
    /// jump by `rule` from the route's point `jump`, which the length leaves out.</summary>
    public static ModelPath Of(Guid id, PlacedModel start, IReadOnlyList<Point2> route, double distance, MoveRegion legal, IReadOnlyList<WorldVolume> volumes,
        Yaw? end = null, int? jump = null, string? rule = null, MoveTrack? track = null)
    {
        var dangerous = volumes.Where(v => legal.DangerousVolumeIds?.Contains(v.Id) == true).ToList();
        var unstable = volumes.Where(v => legal.UnstableVolumeIds?.Contains(v.Id) == true).ToList();
        return new ModelPath(id, start, route, SweptPath.Of(start, track, route, jump, SweptPath.DangerousTo(distance, dangerous, unstable, legal.UnstableOver ?? 0)), end, jump, rule, track);
    }

    /// <summary>The path a move of this model to `to` takes (MoveRegions.Route); null when it stays where it stands.</summary>
    public static ModelPath? To(MoveRegions regions, Guid id, PlacedModel start, Point3 to, MoveRegion legal, IReadOnlyList<WorldVolume> volumes, bool capped, Yaw? end) =>
        !Levels.Moves(start, to, volumes) || regions.Route(id, to, capped) is not { } route ? null
            : Of(id, start, route.Points, route.Distance, legal, volumes, end, route.Jump, regions.Jump(id)?.Rule, route.Track);

    /// <summary>An open move Ask's paths: each of its models a ghost has moved from where it stands, along MoveRegions.Route (`capped`: the unit held to
    /// the cap, MoveRegions.Allowance), in the Ask's order, each ending at its ghost's facing in `facings`.</summary>
    public static IReadOnlyList<ModelPath> Proposed(MoveRegions regions, IReadOnlyDictionary<Guid, PlacedModel> starts, MoveRegion legal,
        IReadOnlyList<WorldVolume> volumes, IReadOnlyDictionary<Guid, Point3> to, bool capped = false, IReadOnlyDictionary<Guid, Yaw>? facings = null)
    {
        var paths = new List<ModelPath>();
        foreach (var id in legal.ModelIds)
        {
            if (!starts.TryGetValue(id, out var start) || !to.TryGetValue(id, out var end)) continue;
            if (To(regions, id, start, end, legal, volumes, capped, facings?.GetValueOrDefault(id)) is { } path) paths.Add(path);
        }
        return paths;
    }

    /// <summary>The jumps that carry their label: each rule's longest, so a unit that jumps reads once and not once a model.</summary>
    public static IReadOnlyList<PathJump> Labels(IEnumerable<PathJump> jumps) => [.. jumps.GroupBy(j => j.Rule).Select(g => g.MaxBy(j => j.Length)!)];

    /// <summary>The label each crossing model carries (beside the contact marks): the test it owes.</summary>
    public static IReadOnlyDictionary<Guid, string> Marks(IEnumerable<ModelPath> paths) =>
        paths.Where(p => p.Dangerous.Count > 0).ToDictionary(p => p.ModelId, _ => TestWords);

    /// <summary>The decision box's gate lines, one per crossing model and volume: "Flayer Cavalry 1 crosses Toxic Smog: Dangerous terrain test".</summary>
    public static IReadOnlyList<string> Lines(IEnumerable<ModelPath> paths, Func<Guid, string> model, Func<Guid, string> volume) =>
        paths.SelectMany(p => p.Dangerous.Select(v => $"{model(p.ModelId)} crosses {volume(v)}: {TestWords}")).ToList();

    /// <summary>The name of the terrain piece a volume belongs to (TerrainLabel.NameOf), "terrain" when no piece holds it.</summary>
    public static string VolumeName(TableState table, Guid volumeId) =>
        table.Terrain.FirstOrDefault(t => t.Volumes.Any(v => v.Id == volumeId)) is { } piece ? TerrainLabel.NameOf(piece) : "terrain";

    /// <summary>
    /// The last activation's move, while it stands: every move step (a StepCompleted carrying Destinations, table to table) after the last
    /// activation's start that comes before one, each with the move Ask opened before it. Empty once an activation's start follows the last move step (the
    /// next activation has started) or when no move step is in the log. A move taken back by an undo is none.
    /// </summary>
    public static IReadOnlyList<MoveSegment> Last(IReadOnlyList<GameEvent> log)
    {
        log = EventApplier.EffectiveLog(log);
        var lastMove = -1;
        for (var i = log.Count - 1; i >= 0 && lastMove < 0; i--)
        {
            if (Starts(log[i].Payload)) return [];
            if (IsMove(log[i].Payload)) lastMove = i;
        }
        if (lastMove < 0) return [];
        var from = 0;
        for (var i = lastMove; i >= 0; i--) if (Starts(log[i].Payload)) { from = i; break; }
        var segments = new List<MoveSegment>();
        MoveRegion? legal = null;
        for (var i = from; i <= lastMove; i++)
        {
            if (log[i].Payload is AskOpened { Ask.Legal: MoveRegion region }) legal = region;
            else if (legal is not null && IsMove(log[i].Payload) && log[i].Payload is StepCompleted { Answer: Destinations d })
                segments.Add(Segment(legal, d, ((StepCompleted)log[i].Payload).Changes));
        }
        return segments;
    }

    /// <summary>A move step's models and jumps: a model that jumped as the step recorded it (ModelsMoved.Rule), from where its first leg began to where its last
    /// ended, any other as the answer has it.</summary>
    static MoveSegment Segment(MoveRegion legal, Destinations answer, IReadOnlyList<StateChange> changes)
    {
        var moved = changes.OfType<ModelsMoved>().ToList();
        var jumps = moved.Where(m => m.Rule is not null).SelectMany(m => m.Moves.Where(r => r is { From: OnTable, To: OnTable })
            .Select(r => new ModelJump(r.ModelId, m.Rule!, ((OnTable)r.From).Placement, ((OnTable)r.To).Placement))).DistinctBy(j => j.ModelId).ToList();
        ModelRelocation Recorded(ModelRelocation asked)
        {
            if (jumps.All(j => j.ModelId != asked.ModelId)) return asked;
            var legs = moved.SelectMany(m => m.Moves).Where(r => r.ModelId == asked.ModelId).ToList();
            return new ModelRelocation(asked.ModelId, legs[0].From, legs[^1].To);
        }
        return new MoveSegment(legal, [.. answer.Moves.Where(m => m.From is OnTable && m.To is OnTable).Select(Recorded)], jumps.Count > 0 ? jumps : null);
    }

    /// <summary>An activation's start: its action recorded, or the activation opened before its action is picked (which its step then records).</summary>
    static bool Starts(EventPayload e) => e is ActionRecorded or SequenceStarted { Context.Action: HeaderView.Opening };

    static bool IsMove(EventPayload e) => e is StepCompleted { Answer: Destinations d } && d.Moves.Any(m => m.From is OnTable && m.To is OnTable);

    /// <summary>A segment's paths as the server measured them (Movement.Measured over the Ask's volumes, as GfMoves.ApplyMove), each model's base
    /// from `bodyOf`; `standing`, the models on the table that did not move (none when the Ask PassesModels), and with `unitOf` (a model's unit) and
    /// `standingUnits` (theirs, in order) each other unit as its perimeter grown by the Ask's Separation (DragBodies.Units). A model with no body is
    /// left out.</summary>
    public static IReadOnlyList<ModelPath> Measured(MoveSegment segment, Func<Guid, ModelBody?> bodyOf, IReadOnlyList<WorldVolume> volumes, TableSize size,
        IReadOnlyList<PlacedModel> standing, IReadOnlyList<Guid>? standingUnits = null, Func<Guid, Guid?>? unitOf = null)
    {
        var legal = segment.Legal;
        List<WorldVolume> Named(IReadOnlyList<Guid>? ids) => ids is null ? [] : volumes.Where(v => ids.Contains(v.Id)).ToList();
        var (impassable, difficult, steep, dangerous, unstable) = (Named(legal.ImpassableVolumeIds), Named(legal.DifficultVolumeIds), Named(legal.SteepVolumeIds),
            Named(legal.DangerousVolumeIds), Named(legal.UnstableVolumeIds));
        MoveUnits? units = standingUnits is null || unitOf is null || segment.Moves.Count == 0 ? null
            : new(standingUnits, unitOf(segment.Moves[0].ModelId) ?? Guid.Empty,
                legal.ContactWith is { Count: > 0 } c ? [.. c.Select(unitOf).OfType<Guid>().Distinct()] : null);
        var paths = new List<ModelPath>();
        foreach (var m in segment.Moves)
        {
            if (m.From is not OnTable from || m.To is not OnTable to || bodyOf(m.ModelId) is not { } body) continue;
            var start = new PlacedModel(body, from.Placement);
            var end = to.Placement.Position.Horizontal;
            var jump = segment.Jumps?.FirstOrDefault(j => j.ModelId == m.ModelId);
            if (jump is null && !Levels.Moves(start, to.Placement.Position, volumes)) continue;
            var less = (legal.Slowed?.GetValueOrDefault(m.ModelId) ?? 0) + (jump is null ? 0 : legal.Jumps?.FirstOrDefault(o => o.Rule == jump.Rule && o.ModelIds.Contains(m.ModelId))?.Less ?? 0);
            var path = Movement.Measured(start, end, Math.Max(0, legal.Allowance - less), impassable, difficult, legal.DifficultCap, size,
                legal.PassesModels ? null : standing, volumes, dangerous, unstable, legal.UnstableOver ?? 0, steep, legal.PassesModels ? null : units,
                jump is null ? null : new MoveJump(jump.From.Position.Horizontal, jump.To.Position.Horizontal),
                climb: legal.Climb is { } step ? new Climb(step, to.Placement.Position.Z) : null);
            paths.Add(Of(m.ModelId, start, path.Path, path.Distance, legal, volumes, to.Placement.Yaw, path.Jump, jump?.Rule, path.Track));
        }
        return paths;
    }

    /// <summary>The kept segments' paths (Measured), reading the projection now and measuring later, on any thread: each moved model's base from its
    /// slot, the standing models every model on the table that none of the segments moves.</summary>
    public static Func<IReadOnlyList<ModelPath>> KeptLater(IReadOnlyList<MoveSegment> segments, Projection p, IReadOnlyList<WorldVolume> volumes, TableSize size)
    {
        var moving = segments.SelectMany(s => s.Moves.Select(m => m.ModelId)).ToHashSet();
        var bodies = moving.Where(p.Models.ContainsKey).ToDictionary(id => id, id => new ModelBody(p.Models[id].Slot.Base, p.Models[id].Slot.Height));
        var still = p.Models.Values.Where(m => !moving.Contains(m.Id) && m.Location is OnTable).ToList();
        var standing = still.Select(m => new PlacedModel(new ModelBody(m.Slot.Base, m.Slot.Height), ((OnTable)m.Location).Placement)).ToList();
        var standingUnits = still.Select(m => m.UnitId).ToList();
        var units = p.Models.Values.ToDictionary(m => m.Id, m => m.UnitId);
        return () => segments.SelectMany(s => Measured(s, id => bodies.TryGetValue(id, out var b) ? b : null, volumes, size, standing, standingUnits,
            id => units.TryGetValue(id, out var u) ? u : null)).ToList();
    }
}
