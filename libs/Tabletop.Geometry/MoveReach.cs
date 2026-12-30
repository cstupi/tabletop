using System.Runtime.CompilerServices;
using System.Collections.Concurrent;

namespace Tabletop.Geometry;

/// <summary>A path for the base centre from its start, the length walked, and whether the base goes in or through a difficult volume on it. `Jump`: the
/// index of the point a jump starts at, the next being where it lands; null for a walk all the way. The jump is no part of Distance, and what it
/// passes over is not gone through; where it lands is. Over terrain with levels (Climb), `Level` is the height it ends at and `Track` the same way with its
/// heights; null on any other table, where a model rests on the highest
/// surface under it.</summary>
public sealed record MovePath(IReadOnlyList<Point2> Points, double Distance, bool EntersDifficult, int? Jump = null, double? Level = null, MoveTrack? Track = null);

/// <summary>What reaching a point costs (MoveReach.BandAt): nothing; only difficult ground, the cap holding the unit; only a volume dangerous to the
/// path; or nothing but the jump (JumpTerms).</summary>
public enum MoveBand { Clear, Difficult, Dangerous, Jump }

/// <summary>The reachable area in disjoint parts, each as triangles (three points each); together they cover MoveReach.Triangles' area, or with the
/// jump's (MoveReach.JumpBands) all it reaches.</summary>
public sealed record MoveBands(IReadOnlyList<Point2> Clear, IReadOnlyList<Point2> Difficult, IReadOnlyList<Point2> Dangerous, IReadOnlyList<Point2>? Jump = null);

/// <summary>
/// Where one base can go from where it stands, measured along the path (rulebook p.5: "no part of its base moves further than the total
/// distance"): built once for a move Ask and asked many times by the client's drag, ruler and region. A destination counts as reached without
/// entering difficult terrain when a path round every difficult volume fits the allowance; otherwise a path through one must fit the cap (p.11).
/// Walls, the other models (in plan and height) and the table edge hold every path. The same choice <see cref="Movement.Check"/> makes, settled for
/// every corner at once rather than searched per destination. The bands (Bands, BandAt) split that area by what reaching a point costs.
/// </summary>
public sealed partial class MoveReach
{
    readonly MoveSpace _space;
    readonly MoveSpace.Field? _avoiding;
    readonly MoveSpace.Field _any;
    /// <summary>What a path through difficult ground is held to: the cap where it binds, else the allowance. `_held`: what every path is once another
    /// model has taken the unit into such ground (p.11), whether or not any is in this one's reach.</summary>
    readonly double _capLimit, _held;
    readonly double _unstableOver;
    readonly Lazy<BandLevels> _levels;
    readonly ConcurrentDictionary<(int Mask, double Limit), Lazy<MoveSpace.Field>> _fields = new();
    readonly Leap? _leap;

    MoveReach(MoveSpace space, double allowance, double held, bool capBinds, double unstableOver, JumpTerms? jump, PlacedModel start, IReadOnlyList<WorldVolume>? surfaces)
    {
        _space = space;
        (_start, _surfaces) = (start, surfaces ?? []);
        Origin = space.Origin;
        Allowance = allowance;
        (_capLimit, _held) = (capBinds ? held : allowance, held);
        _unstableOver = unstableOver;
        var walls = MoveSpace.Held;
        _any = space.Settle(walls, allowance);
        if (capBinds) _avoiding = space.Settle(walls | MoveSpace.Difficult, allowance);
        _levels = new Lazy<BandLevels>(() => new BandLevels(this));
        if (jump is { Within: > 0 } j) _leap = new Leap(this, j, capBinds, start, surfaces);
    }

    public Point2 Origin { get; }
    public double Allowance { get; }
    /// <summary>The cap binds somewhere: a difficult volume is within reach and the cap is under the allowance.</summary>
    public bool CappedByDifficultTerrain => _up?.Capped ?? _avoiding is not null;

    /// <summary>`models` stop the base where its body meets theirs, in plan and in height, the base rested on `surfaces` where it is; one it starts on
    /// does not. With `units`, each other unit stops it at its perimeter (MoveUnits). `dangerous` volumes are dangerous to any path that enters them, `unstable` ones only to a path longer than `unstableOver`; they
    /// change the bands (Bands, BandAt) and the route (a path goes round them when that fits, as Movement.Check's does), never what is reached or the
    /// clamp. `jump`: one jump at any point of the move (MoveReach.Jump.cs), which widens what is reached, the clamp, the route and BandAt; Triangles, Bands
    /// and Union stay the walk's own, and JumpBands is the whole. `climb`: where terrain with levels is in reach (Levels.Apply) the move climbs no step higher than its
    /// Step and what it goes beneath or stands on is judged by height; Climb.To is each question's own (`level`).</summary>
    public static MoveReach Build(PlacedModel start, double allowance, IReadOnlyList<WorldVolume> impassable, IReadOnlyList<WorldVolume> difficult,
        double? difficultCap, TableSize? table, IReadOnlyList<PlacedModel>? models = null, IReadOnlyList<WorldVolume>? surfaces = null,
        IReadOnlyList<WorldVolume>? dangerous = null, IReadOnlyList<WorldVolume>? unstable = null, double unstableOver = 0, MoveUnits? units = null,
        JumpTerms? jump = null, Climb? climb = null)
    {
        allowance = Math.Max(0, allowance);
        // A cap below zero is overspent (MoveRegion.DifficultCap): no way in or through difficult ground is left, however short, and a jump may pass over it only.
        if (difficultCap < -Tolerance.Distance) (impassable, difficult, difficultCap) = ([.. impassable, .. difficult], [], null);
        var binds = difficultCap is { } cap && cap < allowance;
        var held = binds ? Math.Max(0, difficultCap!.Value) : allowance;
        unstableOver = Math.Max(0, unstableOver);
        // No path within the allowance is longer than it, so an unstable volume is then never dangerous.
        if (unstableOver >= allowance - Tolerance.Distance) unstable = null;
        var reach = jump is null ? allowance : Math.Max(allowance, allowance - jump.Less + jump.Within);
        if (climb is not null && Levels.Apply(start, reach, surfaces ?? [], impassable))
            return new MoveReach(new LevelReach(new LevelSpace(start, reach, impassable, binds ? difficult : [], dangerous ?? [], table, models, surfaces ?? [], climb.Step, unstable, units),
                allowance, held, binds, unstableOver, jump), start, surfaces ?? []);
        var space = new MoveSpace(start, reach, impassable, binds ? difficult : [], dangerous ?? [], table, models, surfaces, unstable, units);
        // The cap binds only where a difficult volume is in reach: one listed out of reach caps nothing (Movement.Check fits round it within the allowance).
        binds &= (space.Present & MoveSpace.Difficult) != 0;
        return new MoveReach(space, allowance, held, binds, unstableOver, jump, start, surfaces);
    }

    /// <summary>
    /// The path a move to `to` is measured along, in Movement.Check's order: round every difficult and dangerous volume within the allowance; round
    /// every difficult one within it; round every dangerous one within the cap; else the shortest; the straight line when no path within the allowance
    /// reaches it (then its length says how far over it is). An unstable volume counts as dangerous once the path is longer than `unstableOver` and
    /// enters a dangerous or unstable one: the path is then chosen again, round both (Movement.Measured). `shortest`: the shortest whatever it enters,
    /// for a unit the cap already holds (p.11), which is judged by its shortest path.
    /// </summary>
    public MovePath Route(Point2 to, bool shortest = false, double? level = null)
    {
        if (_up is { } up) return up.Route(to, shortest, level);
        if (_leap is { } leap) return leap.Route(to, shortest);
        if (shortest) return Shortest(to);
        var path = RouteRound(to, MoveSpace.Dangerous);
        if ((_space.Present & MoveSpace.Unstable) != 0 && path.Distance > _unstableOver + Tolerance.Distance
            && _space.Touched(path.Points, MoveSpace.Dangerous | MoveSpace.Unstable).Count > 0)
            path = RouteRound(to, MoveSpace.Dangerous | MoveSpace.Unstable);
        return path;
    }

    MovePath RouteRound(Point2 to, int danger)
    {
        const int walls = MoveSpace.Held;
        danger &= _space.Present;
        if (_avoiding is not null)
        {
            if (danger != 0 && FieldOf(walls | MoveSpace.Difficult | danger, Allowance).Path(to) is { } both && both.Length <= Allowance + Tolerance.Distance)
                return new MovePath(both.Path, both.Length, false);
            if (_avoiding.Path(to) is { } round && round.Length <= Allowance + Tolerance.Distance) return new MovePath(round.Path, round.Length, false);
        }
        if (danger != 0 && FieldOf(walls | danger, _capLimit).Path(to) is { } safe && safe.Length <= _capLimit + Tolerance.Distance)
            return new MovePath(safe.Path, safe.Length, Enters(safe.Path));
        return Shortest(to);
    }

    MovePath Shortest(Point2 to)
    {
        if (_any.Path(to) is { } any) return new MovePath(any.Path, any.Length, Enters(any.Path));
        List<Point2> straight = [Origin, to];
        return new MovePath(straight, Origin.DistanceTo(to), Enters(straight));
    }

    /// <summary>Settles now the fields Route reads round dangerous and unstable ground (the decision box asks it on the pool when the Ask opens, so a
    /// drag frame never settles one); nothing when none is in reach.</summary>
    public void PrepareRoute()
    {
        if (_up is { } up) { up.PrepareRoute(); up.PrepareJump(); return; }
        const int walls = MoveSpace.Held;
        foreach (var danger in new[] { MoveSpace.Dangerous, MoveSpace.Dangerous | MoveSpace.Unstable })
        {
            if ((danger & _space.Present) == 0) continue;
            if (_avoiding is not null) _ = FieldOf(walls | MoveSpace.Difficult | danger, Allowance);
            _ = FieldOf(walls | danger, _capLimit);
        }
        _leap?.Prepare();
    }

    /// <summary>The field round these groups (those not in reach dropped) within `limit`, settled once on first use, from any thread; the reach's own
    /// (settled within the allowance) for its groups. A field within the allowance serves a smaller limit too.</summary>
    MoveSpace.Field FieldOf(int mask, double limit)
    {
        const int walls = MoveSpace.Held;
        mask = (mask & _space.Present & ~walls) | walls;
        if (mask == walls) return _any;
        if (_avoiding is not null && mask == (walls | MoveSpace.Difficult)) return _avoiding;
        if (_fields.TryGetValue((mask, Allowance), out var whole)) return whole.Value;
        return _fields.GetOrAdd((mask, limit), k => new Lazy<MoveSpace.Field>(() => _space.Settle(k.Mask, k.Limit))).Value;
    }

    bool Enters(IReadOnlyList<Point2> path) => _avoiding is not null && _space.Touched(path, MoveSpace.Difficult).Count > 0;

    /// <summary>
    /// The target held to the reach: untouched when a path within the allowance (or, through difficult terrain, within the cap) gets there, else the
    /// point nearest it that one does. With `cap`, every path is held to it (the unit is capped: p.11 "all models in the unit may not move more than 6"").
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public Point2 Clamp(Point2 target, double? cap = null, double? level = null)
    {
        if (_up is { } up) return up.Clamp(target, cap, level);
        if (_leap is { } leap) return leap.Clamp(target, cap);
        if (cap is { } c)
        {
            var limit = Math.Min(Allowance, c);
            return _any.Distance(target) <= limit + Tolerance.Distance ? target : _any.Nearest(target, limit)?.At ?? Origin;
        }
        if (Excess(target) <= Tolerance.Distance) return target;
        var best = _any.Nearest(target, _capLimit);
        if (_avoiding?.Nearest(target, Allowance) is { } round && (best is null || round.Gap < best.Value.Gap)) best = round;
        return best?.At ?? Origin;
    }

    /// <summary>Whether a path within the allowance (through difficult terrain, within the cap; with `cap`, within it) gets to the point: exactly where
    /// <see cref="Clamp"/> leaves it as it is, without searching for the nearest point when it does not.</summary>
    public bool Reaches(Point2 target, double? cap = null, double? level = null) => _up is { } up ? up.Reaches(target, cap, level) : (cap is { } c
        ? _any.Distance(target) <= Math.Min(Allowance, c) + Tolerance.Distance
        : Excess(target) <= Tolerance.Distance) || _leap?.Reaches(target, cap) == true;

    /// <summary>Past the limit by more than a mesh cell's diagonal a value only has to say "outside" (ReachMesh), so no search looks farther.</summary>
    const double Beyond = 2.5;

    /// <summary>How far past what it may reach a point is: negative inside.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    double Excess(Point2 p)
    {
        var any = _any.Distance(p, _capLimit + Beyond) - _capLimit;
        // A path round the difficult ground is no shorter than the straight line: when that alone cannot beat the value, it is not searched.
        if (_avoiding is null || any <= Origin.DistanceTo(p) - Allowance) return any;
        return Math.Min(any, _avoiding.Distance(p, Allowance + Beyond) - Allowance);
    }

    /// <summary>
    /// The reachable area as triangles (three points each), for drawing (ReachMesh). With `least`, the area is also held to at least that far from
    /// the start in a straight line (a minimum move, rulebook p.13 Aircraft), so it is a ring.
    /// </summary>
    public IReadOnlyList<Point2> Triangles(Func<Point2, double>? least = null)
    {
        if (Allowance <= Tolerance.Distance) return [];
        if (_up is { } up) return ReachMesh.Build(Origin, Allowance, p => Finite(up.Nested(p, least, double.PositiveInfinity, _floor).R), (centre, half) => up.Space.Straddles(centre, half, _floor));
        double Value(Point2 p)
        {
            var v = Excess(p);
            if (least is not null) v = Math.Max(v, least(p) - Origin.DistanceTo(p));
            return double.IsFinite(v) ? v : 1e9;
        }
        var walls = MoveSpace.Held | (_avoiding is null ? 0 : MoveSpace.Difficult);
        return ReachMesh.Build(Origin, Allowance, Value, (centre, half) => _space.Straddles(centre, half, walls, MoveSpace.Walls));
    }

    /// <summary>
    /// What reaching the point costs, or null when no path within the allowance (through difficult ground, within the cap) gets there. Clear: a path
    /// within the allowance round every difficult volume (when the cap binds) and every volume dangerous to it. Difficult: else a path within the cap
    /// through difficult ground, round every volume dangerous to it. Dangerous: else. An unstable volume is dangerous only to a path longer than
    /// `unstableOver`, so a path no longer than that may enter it.
    /// </summary>
    public MoveBand? BandAt(Point2 p, double? level = null)
    {
        if (_up is { } up) return up.BandAt(p, level);
        if (_leap is { } leap) return leap.BandAt(p);
        if (Excess(p) > Tolerance.Distance) return null;
        var levels = _levels.Value;
        var clear = levels.Clear(p);
        return clear <= Tolerance.Distance ? MoveBand.Clear : levels.Inner(p) <= Tolerance.Distance ? MoveBand.Difficult : MoveBand.Dangerous;
    }

    /// <summary>The reachable area (Triangles) split by BandAt, each band as triangles; `least` as Triangles takes it. A band nothing in reach gives is
    /// empty: with no difficult volume binding there is no Difficult band, with no volume dangerous to a path in reach no Dangerous band.</summary>
    public MoveBands Bands(Func<Point2, double>? least = null) => Bands(least, ReachMesh.Build);

    /// <summary>One share of Bands: the triangles of the coarse cells' quarters q ≡ part (mod parts) of its walk, so several walkers (the browser's workers, one
    /// thread each) build one area; every share's triangles together are Bands'.</summary>
    public MoveBands Bands(Func<Point2, double>? least, int part, int parts)
    {
        if (parts < 1 || part < 0 || part >= parts) throw new ArgumentOutOfRangeException(nameof(part), $"share {part} of {parts}");
        return Bands(least, (origin, reach, bands, fields, cover) => ReachMesh.Build(origin, reach, bands, fields, cover, (part, parts)));
    }

    /// <summary>A walk of an area's square (ReachMesh.Build's): the tests hold it to the plain walk it replaced.</summary>
    internal delegate List<Point2>[] Walk(Point2 origin, double reach, int bands, ReachMesh.Fields fields, Func<Point2, double, MoveSpace.Cover> cover);

    internal MoveBands Bands(Func<Point2, double>? least, Walk walk)
    {
        if (Allowance <= Tolerance.Distance) return new MoveBands([], [], []);
        PrepareBands();
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        void Values(Point2 p, Span<double> into)
        {
            var (r, i, c) = Nested(p, least);
            Write(r, i, c, into);
        }
        var bands = walk(Origin, Allowance, 3, Values, Cover);
        return new MoveBands(bands[0], bands[1], bands[2]);
    }

    /// <summary>
    /// Several models' areas drawn as one (the held models of a move): each band the union of that band of every model's area (Bands), so a band
    /// drawn over another (MoveBandLook's order: clear, difficult, dangerous on top) shows every model's, and no two triangles of one band overlap.
    /// One walk over a box holding every area, each band's field the least of the models' at a point, held within ReachMesh.Deep of zero (the walk
    /// reads nothing more there, so the triangles are those of the exact least), a model whose straight line cannot bring any band under the least so
    /// far (nor one whose reach alone stays past it) not searched; a point the straight line reaches takes it for every field. Cut on the first model's grid, so its own area is cut
    /// where its Bands cuts it (`least` per model, as Bands takes it, or null).
    /// </summary>
    public static MoveBands Union(IReadOnlyList<MoveReach> reaches, IReadOnlyList<Func<Point2, double>?>? least = null)
    {
        var live = Enumerable.Range(0, reaches.Count).Where(k => reaches[k].Allowance > Tolerance.Distance).ToArray();
        if (live.Length == 0) return new MoveBands([], [], []);
        if (live.Length == 1) return reaches[live[0]].Bands(least?[live[0]]);
        var models = live.Select(k => reaches[k]).ToArray();
        var floors = live.Select(k => least?[k]).ToArray();
        foreach (var m in models) m.PrepareBands();
        var min = new Point2(models.Min(m => m.Origin.X - m.Allowance), models.Min(m => m.Origin.Y - m.Allowance));
        var max = new Point2(models.Max(m => m.Origin.X + m.Allowance), models.Max(m => m.Origin.Y + m.Allowance));
        var fine = ReachMesh.Fine(models.Max(m => m.Allowance));
        var deep = ReachMesh.Deep(fine);
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        void Values(Point2 p, Span<double> into)
        {
            Span<double> straight = stackalloc double[models.Length];
            Span<int> order = stackalloc int[models.Length];
            Span<double> one = stackalloc double[3];
            for (var k = 0; k < models.Length; k++) { order[k] = k; straight[k] = models[k].Origin.DistanceTo(p) - models[k].Allowance; }
            straight.Sort(order);
            into[0] = into[1] = into[2] = deep;
            for (var n = 0; n < models.Length; n++)
            {
                // No band of a model is under its straight line less its allowance: past every band's least so far, it changes none.
                if (straight[n] >= Math.Max(into[0], Math.Max(into[1], into[2]))) break;
                var (r, i, c) = models[order[n]].Nested(p, floors[order[n]], enough: Math.Max(into[0], Math.Max(into[1], into[2])));
                Write(r, i, c, one);
                for (var b = 0; b < 3; b++) into[b] = Math.Min(into[b], one[b]);
            }
            for (var b = 0; b < 3; b++) into[b] = Math.Max(into[b], -deep);
        }
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        MoveSpace.Cover Cover(Point2 centre, double half)
        {
            var covered = true;
            foreach (var m in models)
                switch (m.Cover(centre, half))
                {
                    case MoveSpace.Cover.Edge: return MoveSpace.Cover.Edge;
                    case MoveSpace.Cover.Free: covered = false; break;
                }
            return covered ? MoveSpace.Cover.Covered : MoveSpace.Cover.Free;
        }
        var bands = ReachMesh.Build(models[0].Origin, min, max, fine, 3, Values, Cover);
        return new MoveBands(bands[0], bands[1], bands[2]);
    }

    /// <summary>Three nested levels at a point, each at most zero inside: reached at all (r), reached round danger (i), reached clear (c); r ≤ i ≤ c.
    /// Where the straight line from the start meets no obstacle of any group, every level is that line less the allowance (each field's own
    /// first answer), so it is not asked of each field.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal (double R, double I, double C) Nested(Point2 p, Func<Point2, double>? least, bool direct = true, double enough = double.PositiveInfinity)
    {
        if (_up is { } up) return up.Nested(p, least, enough, _floor);
        var levels = _levels.Value;
        double r, i, c;
        const int every = MoveSpace.Held | MoveSpace.Difficult | MoveSpace.Dangerous | MoveSpace.Unstable;
        var straight = Origin.DistanceTo(p);
        if (direct && straight <= Allowance + Beyond && !_space.Blocked(p, every) && _space.Clear(Origin, p, every, fromStart: true)) r = i = c = straight - Allowance;
        else
        {
            r = Excess(p);
            // Well outside the area only "outside" matters, and both are at least r; and at or past `enough` (the least a union has so far), nothing.
            if (r > Beyond || r >= enough) i = c = r;
            else
            {
                c = Math.Max(levels.Clear(p), r);
                i = Math.Max(Math.Min(c, levels.Inner(p)), r);
            }
        }
        if (least is not null)
        {
            var floor = least(p) - straight;
            r = Math.Max(r, floor); i = Math.Max(i, floor); c = Math.Max(c, floor);
        }
        return (r, i, c);
    }

    /// <summary>A band is one level less the one inside it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void Write(double r, double i, double c, Span<double> into)
    {
        into[0] = Finite(c);
        into[1] = Finite(Math.Max(i, -c));
        into[2] = Finite(Math.Max(r, -i));
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    MoveSpace.Cover Cover(Point2 centre, double half)
    {
        if (_up is { } up) return up.Space.Straddles(centre, half, _floor);
        var walls = MoveSpace.Held | (_avoiding is null ? 0 : MoveSpace.Difficult) | MoveSpace.Dangerous | MoveSpace.Unstable;
        return _space.Straddles(centre, half, walls, MoveSpace.Walls);
    }

    /// <summary>Settles now the fields the bands read (Bands, BandAt, Union), so a later build only walks the mesh.</summary>
    public void PrepareBands()
    {
        if (_up is { } up) up.Prepare(); else _ = _levels.Value;
    }

    static double Finite(double v) => double.IsFinite(v) ? v : v > 0 ? 1e9 : -1e9;

    /// <summary>
    /// The fields the bands read, settled on first use (Bands, BandAt), each term a path length less its limit, a level the least of its terms.
    /// Clear: round difficult (when the cap binds), dangerous and unstable ground within the allowance, or round difficult and dangerous ground only
    /// within the allowance and `unstableOver`. Inner adds: round dangerous and unstable ground within the cap, or round dangerous ground only within
    /// the cap and `unstableOver`. A field whose groups add nothing in reach is the reach's own (_any, _avoiding), so a table with no dangerous or
    /// unstable volume in reach settles nothing more.
    /// </summary>
    sealed class BandLevels
    {
        readonly Point2 _origin;
        readonly (MoveSpace.Field Field, double Limit)[] _clear, _inner;

        public BandLevels(MoveReach reach)
        {
            _origin = reach.Origin;
            var space = reach._space;
            const int walls = MoveSpace.Held;
            var difficult = reach._avoiding is null ? 0 : MoveSpace.Difficult;
            int dangerous = space.Present & MoveSpace.Dangerous, unstable = space.Present & MoveSpace.Unstable;
            var wanted = new List<(int Mask, double Limit, bool Clear)> { (walls | difficult | dangerous | unstable, reach.Allowance, true) };
            if (unstable != 0) wanted.Add((walls | difficult | dangerous, Math.Min(reach.Allowance, reach._unstableOver), true));
            if (difficult != 0)
            {
                wanted.Add((walls | dangerous | unstable, reach._capLimit, false));
                if (unstable != 0) wanted.Add((walls | dangerous, Math.Min(reach._capLimit, reach._unstableOver), false));
            }
            _clear = [.. wanted.Where(w => w.Clear).Select(w => (reach.FieldOf(w.Mask, w.Limit), w.Limit))];
            _inner = [.. wanted.Where(w => !w.Clear).Select(w => (reach.FieldOf(w.Mask, w.Limit), w.Limit))];
        }

        public double Clear(Point2 p) => Least(_clear, p);

        /// <summary>The terms Inner adds to Clear's; the inner level is the least of both.</summary>
        public double Inner(Point2 p) => Least(_inner, p);

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        double Least((MoveSpace.Field Field, double Limit)[] terms, Point2 p)
        {
            var best = double.PositiveInfinity;
            var straight = _origin.DistanceTo(p);
            foreach (var (field, limit) in terms)
            {
                // No path is shorter than the straight line: a term that cannot beat the value so far is not searched.
                if (straight - limit >= best) continue;
                best = Math.Min(best, field.Distance(p, limit + Beyond) - limit);
            }
            return best;
        }
    }
}
