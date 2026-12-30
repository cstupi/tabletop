namespace Tabletop.Geometry.Wasm;

/// <summary>
/// One move Ask's reaches, kept between calls (the Godot client's MoveRegions, for the browser): each model's MoveReach built the first time it is
/// asked for, from the Ask's parameters, and kept until the Ask is closed. The area (Area, in shares for several workers), each drag frame's routes,
/// the unit's allowance and the contacts (Frame) read the kept reaches, so no drag frame searches a path a reach already answers. A model offered a jump
/// reaches as far as its walk and jump go together; what only jumps reach is in a second area (JumpArea), several times the work of the first.
/// </summary>
public sealed class MoveAsk
{
    readonly MoveAskRequest _r;
    readonly List<WorldVolume> _volumes;
    readonly List<WorldVolume> _impassable, _difficult, _steep, _dangerous, _unstable;
    readonly Dictionary<Guid, AskModel> _models;
    readonly Dictionary<Guid, MoveReach> _reaches = new();

    public MoveAsk(MoveAskRequest r)
    {
        _r = r;
        _volumes = r.Terrain.SelectMany(p => p.WorldVolumes()).ToList();
        List<WorldVolume> Named(IReadOnlyList<Guid>? ids) => ids is null ? [] : _volumes.Where(v => ids.Contains(v.Id)).ToList();
        (_impassable, _difficult, _steep, _dangerous, _unstable) = (Named(r.Impassable), Named(r.Difficult), Named(r.Steep), Named(r.Dangerous), Named(r.Unstable));
        _models = r.Models.ToDictionary(m => m.Id);
        if (r.Prepare) foreach (var m in r.Models) { var reach = ReachOf(m.Id); reach.PrepareRoute(); reach.PrepareJump(); }
    }

    double Allowance => Math.Max(0, _r.Allowance);

    /// <summary>MoveRegions.ReachOf: the steep volumes the model starts outside are difficult for it (Movement.SteepEntering); it walks the allowance less what an
    /// earlier jump took off it, and may take its jump.</summary>
    MoveReach ReachOf(Guid id)
    {
        if (_reaches.TryGetValue(id, out var known)) return known;
        var model = _models[id];
        var start = model.Start;
        var units = _r.PassesModels ? null : _r.Units;
        var difficult = _difficult.ToList();
        if (_steep.Count > 0) difficult.AddRange(Movement.SteepEntering(start, _steep));
        return _reaches[id] = MoveReach.Build(start, Math.Max(0, _r.Allowance - (model.Slowed ?? 0)), _impassable, difficult, _r.DifficultCap, _r.Size, _r.Stationary,
            _volumes, _dangerous, _unstable, _r.UnstableOver ?? 0, units, model.Jump is { } jump ? new JumpTerms(jump.Within, jump.Less, Walked(jump, units)) : null,
            _r.Climb is { } step ? new Climb(step) : null);
    }

    /// <summary>MoveRegions.Walked: the units a jump had better leave to the walk, each as its models.</summary>
    IReadOnlyList<IReadOnlyList<PlacedModel>>? Walked(JumpTake jump, MoveUnits? units) => jump.WalkOver is { Count: > 0 } over && units is not null
        ? [.. over.Select(unit => (IReadOnlyList<PlacedModel>)[.. _r.Stationary.Where((_, i) => units.Of[i] == unit)])] : null;

    /// <summary>MoveRuler.Minimum as the area reads it: the Ask's MinDistance where the table has room for it, else as far as it allows that way.</summary>
    Func<Point2, double>? Least(Guid id)
    {
        if (_r.MinDistance is not { } m) return null;
        var start = _models[id].Start;
        var origin = start.Placement.Position.Horizontal;
        var farthest = Movement.FarthestOnTable(start, _r.Size).Distance;
        return p => farthest >= m ? m : p.DistanceTo(origin) > 1e-6 ? Movement.RoomAlong(start, p, _r.Size) : farthest;
    }

    /// <summary>The model's area in its bands (MoveReach.Bands), or one share of it; empty for a model the Ask does not move.</summary>
    public MoveBands Area(Guid id, int part, int parts) =>
        _models.ContainsKey(id) ? ReachOf(id).Bands(Least(id), part, parts) : new MoveBands([], [], []);

    /// <summary>MoveRegions.JumpArea: the area of these models as one with the jumps they may take, in its four bands (MoveReach.JumpUnion), or one share of it.</summary>
    public MoveBands JumpArea(IReadOnlyList<Guid> ids, int part, int parts)
    {
        var moved = ids.Where(_models.ContainsKey).ToList();
        return MoveReach.JumpUnion(moved.Select(ReachOf).ToList(), _r.MinDistance is null ? null : moved.Select(Least).ToList(), (part, parts));
    }

    /// <summary>
    /// One drag frame: each moved model's route (MoveReach.Route; the shortest once the unit is capped) with its base swept along it, the unit's
    /// allowance (the Ask's, or its cap once any moved model's route goes in or through difficult ground: p.11), and the landings' contacts
    /// (ContactCheck.Move: a landing its reach takes is not searched again for a path through a model).
    /// </summary>
    public MoveFrame Frame(IReadOnlyDictionary<Guid, Placement> proposed, bool contacts)
    {
        var moved = proposed.Where(kv => _models.TryGetValue(kv.Key, out var m) && Levels.Moves(m.Start, kv.Value.Position, _volumes))
            .Select(kv => (Id: kv.Key, To: kv.Value.Position)).ToList();
        var allowance = Allowance;
        var capped = _r.DifficultCap is { } cap && cap < allowance && moved.Any(m => ReachOf(m.Id).Route(m.To.Horizontal, level: m.To.Z).EntersDifficult);
        var unit = capped ? _r.DifficultCap!.Value : allowance;
        var routes = moved.Select(m =>
        {
            var path = ReachOf(m.Id).Route(m.To.Horizontal, capped, m.To.Z);
            var swept = SweptPath.Of(_models[m.Id].Start, path.Track, path.Points, path.Jump, SweptPath.DangerousTo(path.Distance, _dangerous, _unstable, _r.UnstableOver ?? 0));
            return new RouteFound(m.Id, [.. path.Points], path.Distance, path.EntersDifficult, [.. swept.Footprints], [.. swept.Dangerous], [.. swept.Stretches], path.Jump);
        }).ToArray();
        ContactFound[] found = [];
        if (contacts && moved.Count > 0)
        {
            double? held = capped ? unit : null;
            var terms = new ContactTerms(_r.Separation, _r.PassesModels, _r.Landing, new ContactMove(_r.Allowance, _r.Impassable, _r.Difficult, _r.DifficultCap, _r.Steep, _r.Climb),
                _r.Size, held, (id, to) => _models.ContainsKey(id) && ReachOf(id).Reaches(to.Horizontal, held, to.Z), _r.Units?.Bases);
            found = Contacts.Of(_r.Bodies, proposed, _volumes, terms).Select(kv => new ContactFound(kv.Key, kv.Value.Kind, kv.Value.UnitId)).ToArray();
        }
        return new MoveFrame(unit, routes, found);
    }
}

/// <summary>The open move Asks by the caller's key; the oldest is dropped past <see cref="Cap"/>, so a page that never closes one stays bounded. A kept
/// Ask is read by one caller at a time (the browser's worker; a test).</summary>
public static class MoveAsks
{
    const int Cap = 4;
    static readonly Dictionary<string, MoveAsk> Open = new();
    static readonly List<string> Order = new();

    public static void Put(string key, MoveAsk ask)
    {
        lock (Open)
        {
            Drop(key);
            Open[key] = ask;
            Order.Add(key);
            while (Order.Count > Cap) Drop(Order[0]);
        }
    }

    public static MoveAsk Get(string key)
    {
        lock (Open) return Open.TryGetValue(key, out var ask) ? ask : throw new KeyNotFoundException($"no open move Ask '{key}'");
    }

    public static bool Remove(string key)
    {
        lock (Open) return Drop(key);
    }

    static bool Drop(string key)
    {
        Order.Remove(key);
        return Open.Remove(key);
    }
}
