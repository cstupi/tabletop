using System.Collections.Concurrent;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>A move's area on one level: the floor's height and what of it the models get to.</summary>
public sealed record LevelArea(double Height, MoveBands Area);

/// <summary>
/// One move Ask's reach, per model from where it stands (MoveReach: measured along the path the base takes, p.5): the area drawn round each held
/// model, a minimum cutting its middle out, the point a drag is held to, and the path a ruler shows. The area is wherever the model gets by going
/// round difficult terrain within the allowance or through it within the cap (p.11), drawn in bands by what getting there costs (MoveReach.Bands: clear,
/// only through difficult ground, only into ground the Ask names dangerous to the move). Each reach is built the first time it is asked for and kept for
/// the Ask. The unit's allowance is the one thing read from where every model is going (Allowance): p.11 holds all of them to the cap once any one
/// of them goes in or through difficult terrain. Safe across threads: the decision box draws the areas off the main thread (AreaAsync) while a
/// drag clamps and routes on it; each reach and area is still built once. `units`, the others' units as the server's Route reads them (p.7: each other
/// unit's perimeter, grown by the Ask's Separation; DragBodies.Units). A model the Ask offers a jump (MoveRegion.Jumps) reaches as far as its walk and jump
/// go together, and its Route says where the jump lies; the ground only jumps reach is a fourth band of a second area (JumpArea), which takes longer than
/// the walk's and is asked for after it.
/// </summary>
public sealed class MoveRegions(IReadOnlyDictionary<Guid, PlacedModel> starts, MoveRegion legal, IReadOnlyList<WorldVolume> volumes, TableSize size, IReadOnlyList<PlacedModel> others,
    MoveUnits? units = null)
{
    readonly ConcurrentDictionary<Guid, Lazy<MoveReach>> _reaches = new();
    readonly ConcurrentDictionary<Guid, Lazy<MoveBands>> _areas = new();
    readonly IReadOnlyDictionary<Guid, JumpOffer> _offers = (legal.Jumps ?? []).SelectMany(o => o.ModelIds.Select(m => (Model: m, Offer: o))).GroupBy(x => x.Model)
        .ToDictionary(g => g.Key, g => g.Select(x => x.Offer).MaxBy(o => o.Within - o.Less)!);

    /// <summary>The Ask's models on the table; the others stand where the projection has them.</summary>
    public static MoveRegions Of(Projection p, MoveRegion legal, IReadOnlyList<WorldVolume> volumes, TableSize size) =>
        new(legal.ModelIds.Where(id => p.Models.GetValueOrDefault(id)?.Location is OnTable).ToDictionary(id => id, id =>
        {
            var m = p.Models[id];
            return new PlacedModel(new ModelBody(m.Slot.Base, m.Slot.Height), ((OnTable)m.Location).Placement);
        }), legal, volumes, size, DragBodies.Stationary(p, legal.ModelIds), DragBodies.Units(p, legal, DragBodies.StationaryUnits(p, legal.ModelIds)));

    public bool Has(Guid id) => starts.ContainsKey(id);

    /// <summary>Where the model stands; null for one the Ask does not move.</summary>
    public Placement? Start(Guid id) => starts.TryGetValue(id, out var at) ? at.Placement : null;

    /// <summary>The jump this model may take in the move, null when none; offered several, the one that carries it farthest, as the server's own search reads
    /// them.</summary>
    public JumpOffer? Jump(Guid id) => _offers.GetValueOrDefault(id);

    /// <summary>Whether any of these models may jump, so the area has a fourth band (JumpArea).</summary>
    public bool Jumps(IEnumerable<Guid> ids) => ids.Any(id => Has(id) && _offers.ContainsKey(id));

    /// <summary>What the model may walk of the Ask's allowance: less what a jump earlier in the move took off it.</summary>
    double Own(Guid id) => Math.Max(0, legal.Allowance - (legal.Slowed?.GetValueOrDefault(id) ?? 0));

    /// <summary>The enemy units a jump had better leave to the walk (JumpOffer.WalkOver), each as its models.</summary>
    IReadOnlyList<IReadOnlyList<PlacedModel>>? Walked(JumpOffer offer) => offer.WalkOver is { Count: > 0 } over && units is { } u
        ? [.. over.Select(unit => (IReadOnlyList<PlacedModel>)[.. others.Where((_, i) => u.Of[i] == unit)])] : null;

    /// <summary>The model's reach from the Ask's parameters: its allowance, its impassable and difficult volumes by id (with the steep ones it starts outside,
    /// Movement.SteepEntering), its cap and the volumes dangerous to the move (at any length, or unstable over UnstableOver); the other models stop
    /// it where the bodies meet in plan and height, each other unit at its perimeter grown by the Ask's Separation (unless the Ask PassesModels), the
    /// mover rested on the board's volumes; the table edge; and the jump it may take.</summary>
    MoveReach ReachOf(Guid id) => _reaches.GetOrAdd(id, key => new Lazy<MoveReach>(() =>
    {
        var impassable = volumes.Where(v => legal.ImpassableVolumeIds.Contains(v.Id)).ToList();
        var difficult = volumes.Where(v => legal.DifficultVolumeIds.Contains(v.Id)).ToList();
        if (legal.SteepVolumeIds is { Count: > 0 } steep) difficult.AddRange(Movement.SteepEntering(starts[key], volumes.Where(v => steep.Contains(v.Id)).ToList()));
        var dangerous = volumes.Where(v => legal.DangerousVolumeIds?.Contains(v.Id) == true).ToList();
        var unstable = volumes.Where(v => legal.UnstableVolumeIds?.Contains(v.Id) == true).ToList();
        return MoveReach.Build(starts[key], Own(key), impassable, difficult, legal.DifficultCap, size,
            legal.PassesModels ? null : others, volumes, dangerous, unstable, legal.UnstableOver ?? 0, legal.PassesModels ? null : units,
            Jump(key) is { } jump ? new JumpTerms(jump.Within, jump.Less, Walked(jump)) : null, legal.Climb is { } step ? new Climb(step) : null);
    })).Value;

    /// <summary>The area this model walks to, in its bands, as triangles; a minimum (Minimum) cuts its middle out.</summary>
    public MoveBands Bands(Guid id) => _areas.GetOrAdd(id, key => new Lazy<MoveBands>(() => ReachOf(key).Bands(Least(key)))).Value;

    /// <summary>These models' areas drawn as one (MoveReach.Union: each band wherever any of them reaches a point in it), the ones the Ask moves;
    /// kept per set of models, in any order. One model's is its own Bands.</summary>
    public MoveBands Area(IReadOnlyList<Guid> ids)
    {
        // By id, so a set's area (and the grid it is cut on, its first model's) is the same in whatever order the models are held.
        var moved = ids.Where(Has).Distinct().Order().ToList();
        if (moved.Count == 1) return Bands(moved[0]);
        return _unions.GetOrAdd(string.Join(',', moved), _ => new Lazy<MoveBands>(() =>
            MoveReach.Union(moved.Select(ReachOf).ToList(), legal.MinDistance is null ? null : moved.Select(Least).ToList()))).Value;
    }

    readonly ConcurrentDictionary<string, Lazy<MoveBands>> _unions = new(), _jumpAreas = new();

    /// <summary>These models' area on each level any of them gets to (MoveReach.Floors), each with its height, the table's first; one at 0 where no terrain in reach has
    /// levels. `jumps`: with the jumps the Ask offers (JumpArea).</summary>
    public IReadOnlyList<LevelArea> Levels(IReadOnlyList<Guid> ids, bool jumps = false)
    {
        var moved = ids.Where(Has).Distinct().Order().ToList();
        var reaches = moved.Select(ReachOf).ToList();
        if (reaches.All(r => !r.Climbs)) return [new(0, jumps ? JumpArea(moved) : Area(moved))];
        return _levels.GetOrAdd((string.Join(',', moved), jumps), _ => new Lazy<IReadOnlyList<LevelArea>>(() =>
        {
            var areas = new List<LevelArea>();
            foreach (var height in reaches.SelectMany(r => r.Floors).Order())
            {
                if (areas.Count > 0 && height - areas[^1].Height <= 1e-6) continue;
                var on = reaches.Select((r, i) => (Reach: r.OnFloor(height), Least: Least(moved[i]))).Where(r => r.Reach is not null).ToList();
                var least = legal.MinDistance is null ? null : on.Select(r => r.Least).ToList();
                var area = jumps ? MoveReach.JumpUnion([.. on.Select(r => r.Reach!)], least) : MoveReach.Union([.. on.Select(r => r.Reach!)], least);
                if (areas.Count == 0 || area.Clear.Count + area.Difficult.Count + area.Dangerous.Count + (area.Jump?.Count ?? 0) > 0) areas.Add(new(height, area));
            }
            return areas;
        })).Value;
    }

    readonly ConcurrentDictionary<(string Ids, bool Jumps), Lazy<IReadOnlyList<LevelArea>>> _levels = new();

    /// <summary>The same with the jumps the Ask offers (MoveReach.JumpUnion), in four bands: Clear is the walk's own, Jump what a jump alone adds, and the other
    /// two what is left to them. Several times the work of Area.</summary>
    public MoveBands JumpArea(IReadOnlyList<Guid> ids)
    {
        var moved = ids.Where(Has).Distinct().Order().ToList();
        return _jumpAreas.GetOrAdd(string.Join(',', moved), _ => new Lazy<MoveBands>(() =>
            MoveReach.JumpUnion(moved.Select(ReachOf).ToList(), legal.MinDistance is null ? null : moved.Select(Least).ToList()))).Value;
    }

    /// <summary>Levels with the jumps, on the thread pool, each model's jump fields settled on its own pool thread first. Kept, as AreaAsync's.</summary>
    public async Task<IReadOnlyList<LevelArea>> JumpAreaAsync(IReadOnlyList<Guid> ids)
    {
        var moved = ids.Where(Has).Distinct().ToList();
        await Task.WhenAll(moved.Select(id => Task.Run(() => { var reach = ReachOf(id); reach.PrepareBands(); reach.PrepareJump(); }))).ConfigureAwait(false);
        return await Task.Run(() => Levels(moved, jumps: true)).ConfigureAwait(false);
    }

    Func<Point2, double>? Least(Guid id) => legal.MinDistance is null ? null : p => Minimum(id, p) ?? 0;

    /// <summary>Levels on the thread pool: each model's reach and band fields built on its own pool thread at once (those Prepare has not built
    /// yet), then the one area walked, its coarse cells on several threads; it stays on the pool throughout (no step waits for the main thread's
    /// next turn). Kept, so a set Prepare has drawn returns at once.</summary>
    public async Task<IReadOnlyList<LevelArea>> AreaAsync(IReadOnlyList<Guid> ids)
    {
        var moved = ids.Where(Has).Distinct().ToList();
        await Task.WhenAll(moved.Select(id => Task.Run(() => ReachOf(id).PrepareBands()))).ConfigureAwait(false);
        return await Task.Run(() => Levels(moved)).ConfigureAwait(false);
    }

    /// <summary>Every model's reach built on the thread pool, one task each, with the fields its route reads round dangerous ground
    /// (MoveReach.PrepareRoute), its bands read (PrepareBands) and its jump's routes read (PrepareJump); `first`'s area (the lead's, which the Ask's opening draws) before the rest; then
    /// the whole unit's area (Area), what a plain drag picks up. The decision box starts it when the Ask opens, so a pickup's first drag frame
    /// (which clamps and routes each held model on the main thread) finds the reaches built, and the unit's area is drawn from the pickup's first
    /// frame, without the unit's area taking the pool from the lead's.</summary>
    public async Task Prepare(Guid? first = null)
    {
        var reaches = Task.WhenAll(starts.Keys.Select(id => Task.Run(() => { var reach = ReachOf(id); reach.PrepareRoute(); reach.PrepareBands(); reach.PrepareJump(); })));
        if (first is { } lead && Has(lead)) await Task.Run(() => Levels([lead])).ConfigureAwait(false);
        await reaches.ConfigureAwait(false);
        await Task.Run(() => Levels([.. starts.Keys])).ConfigureAwait(false);
    }

    /// <summary>Whether this model's reach is built.</summary>
    public bool Built(Guid id) => _reaches.TryGetValue(id, out var reach) && reach.IsValueCreated;

    /// <summary>The least this model must move going towards `toward` (MoveRuler.Minimum; with no direction, the farthest the table allows), or
    /// null when the Ask sets none.</summary>
    public double? Minimum(Guid id, Point2? toward = null) => MoveRuler.Minimum(starts[id], legal, size, toward);

    /// <summary>The path a move of this model to `to` is measured along (MoveReach.Route: the server's order, round dangerous ground the Ask names when
    /// that fits, each with the jump the model may take tried after the walk), the shortest when the unit is `capped` (Allowance); null for a model the Ask
    /// does not move. `to`'s height is the level it ends on, the one nearest it there. Its Jump is where the jump lies among its points, and its Distance leaves the jump out.</summary>
    public MovePath? Route(Guid id, Point3 to, bool capped = false)
    {
        if (!starts.ContainsKey(id)) return null;
        // A drag frame asks each model's route three times (the ruler, the readout, the move path), and a ghost not in hand the same route every
        // frame: the last answer per model and cap stands while the point does.
        if (_routes.TryGetValue((id, capped), out var last) && last.To == to) return last.Path;
        var path = ReachOf(id).Route(to.Horizontal, capped, to.Z);
        _routes[(id, capped)] = (to, path);
        return path;
    }

    readonly ConcurrentDictionary<(Guid Id, bool Capped), (Point3 To, MovePath Path)> _routes = new();

    /// <summary>What a move of this model to `to` reads, its walk against what it may walk of `unit` (the unit's allowance as it stands, Allowance) and the
    /// jump it takes; nothing for a model where it stands, whose reach is then not built.</summary>
    public RulerReadout Readout(Guid id, Point3 to, double unit)
    {
        if (!Moves(id, to, 1e-9)) return MoveRuler.Read(0, unit, Minimum(id, to.Horizontal), own: Own(id));
        var route = Route(id, to, unit < Math.Max(0, legal.Allowance))!;
        if (route.Jump is not { } at || Jump(id) is not { } offer) return MoveRuler.Read(route.Distance, unit, Minimum(id, to.Horizontal), own: Own(id));
        return MoveRuler.Read(route.Distance, unit, Minimum(id, to.Horizontal), new RulerJump(offer.Rule, route.Points[at].DistanceTo(route.Points[at + 1])), Math.Max(0, Own(id) - offer.Less));
    }

    /// <summary>Whether going to `to` moves the model: elsewhere on the table, or to another level where it stands (Geometry's Levels.Moves), as the server's GfMoves.Moves.</summary>
    public bool Moves(Guid id, Point3 to, double within = 1e-6) => starts.TryGetValue(id, out var start) && Geometry.Levels.Moves(start, to, volumes, within);

    /// <summary>
    /// The unit's allowance with its models going to these points (from where each stands; a model missing from the map, or not moved, is where it
    /// stands): the Ask's, or its DifficultCap once any model's path goes in or through one of its difficult volumes. p.11: "If any model in a unit
    /// moves in or through difficult terrain at any point of its move, then all models in the unit may not move more than 6" for that movement."
    /// </summary>
    public double Allowance(IReadOnlyDictionary<Guid, Point3> at)
    {
        var allowance = Math.Max(0, legal.Allowance);
        if (legal.DifficultCap is not { } cap || cap >= allowance) return allowance;
        return starts.Any(kv => at.TryGetValue(kv.Key, out var to) && Moves(kv.Key, to)
            && Route(kv.Key, to)!.EntersDifficult) ? cap : allowance;
    }

    /// <summary>The target held to this model's reach (MoveReach.Clamp), and to `cap` when the unit is held to one (Allowance); a model the Ask does not
    /// move is not held. `level`: the height it means to end at; null is any.</summary>
    public Point2 Clamp(Guid id, Point2 target, double? cap = null, double? level = null) => starts.ContainsKey(id) ? ReachOf(id).Clamp(target, cap, level) : target;

    /// <summary>Whether Clamp leaves the target where it is (MoveReach.Reaches): the drag's landing test, without the nearest-point search.</summary>
    public bool Reaches(Guid id, Point2 target, double? cap = null, double? level = null) => !starts.ContainsKey(id) || ReachOf(id).Reaches(target, cap, level);
}
