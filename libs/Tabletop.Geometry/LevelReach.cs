using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Tabletop.Geometry;

/// <summary>
/// MoveReach over terrain with levels: the same choices, limits and bands, each asked of LevelSpace's fields. A destination counts on the levels a move may end on there
/// (LevelSpace.Ends); with a height asked for, on the one nearest it alone, else on whichever costs least.
/// </summary>
internal sealed partial class LevelReach
{
    readonly LevelSpace _space;
    readonly LevelSpace.Field _any;
    readonly LevelSpace.Field? _avoiding;
    readonly double _capLimit, _held, _unstableOver;
    readonly ConcurrentDictionary<(int Mask, double Limit), Lazy<LevelSpace.Field>> _fields = new();
    readonly Lazy<((LevelSpace.Field Field, double Limit)[] Clear, (LevelSpace.Field Field, double Limit)[] Inner)> _bands;
    /// <summary>MoveReach.Beyond.</summary>
    const double Beyond = 2.5;

    public double Allowance { get; }
    public Point2 Origin => _space.Origin;
    public bool Capped => _avoiding is not null;
    public LevelSpace Space => _space;

    public LevelReach(LevelSpace space, double allowance, double held, bool capBinds, double unstableOver, JumpTerms? jump)
    {
        (_space, Allowance, _unstableOver) = (space, allowance, unstableOver);
        capBinds &= (space.Present & MoveSpace.Difficult) != 0;
        (_capLimit, _held) = (capBinds ? held : allowance, held);
        _any = space.Settle(MoveSpace.Held, allowance);
        if (capBinds) _avoiding = space.Settle(MoveSpace.Held | MoveSpace.Difficult, allowance);
        _bands = new(() =>
        {
            var difficult = Capped ? MoveSpace.Difficult : 0;
            int dangerous = space.Present & MoveSpace.Dangerous, unstable = space.Present & MoveSpace.Unstable;
            List<(LevelSpace.Field, double)> clear = [Term(difficult | dangerous | unstable, Allowance)], inner = [];
            if (unstable != 0) clear.Add(Term(difficult | dangerous, Math.Min(Allowance, _unstableOver)));
            if (difficult != 0)
            {
                inner.Add(Term(dangerous | unstable, _capLimit));
                if (unstable != 0) inner.Add(Term(dangerous, Math.Min(_capLimit, _unstableOver)));
            }
            return ([.. clear], [.. inner]);
        });
        if (jump is { Within: > 0 } j) _leap = new Leap(this, j);
    }

    (LevelSpace.Field, double) Term(int avoid, double limit) => (FieldOf(avoid, limit), limit);

    public LevelSpace.Field FieldOf(int avoid, double limit)
    {
        avoid &= _space.Present & ~MoveSpace.Held;
        if (avoid == 0) return _any;
        if (avoid == MoveSpace.Difficult && _avoiding is not null) return _avoiding;
        if (_fields.TryGetValue((avoid, Allowance), out var whole)) return whole.Value;
        return _fields.GetOrAdd((avoid, limit), k => new(() => _space.Settle(MoveSpace.Held | k.Mask, k.Limit))).Value;
    }

    public void Prepare() => _ = _bands.Value;

    public void PrepareRoute()
    {
        foreach (var danger in new[] { MoveSpace.Dangerous, MoveSpace.Dangerous | MoveSpace.Unstable })
        {
            if ((danger & _space.Present) == 0) continue;
            if (Capped) _ = FieldOf(MoveSpace.Difficult | danger, Allowance);
            _ = FieldOf(danger, _capLimit);
        }
    }

    public ulong Ends(Point2 p, double? level) => _space.Ends(p, MoveSpace.Held, level);

    /// <summary>Ends for a move whose jump ends there.</summary>
    ulong Landings(Point2 p, double? level) => _space.Ends(p, MoveSpace.Held, level, lands: true);

    /// <summary>MoveReach.Route's order.</summary>
    public MovePath Route(Point2 to, bool shortest, double? level)
    {
        var ends = Ends(to, level);
        if (_leap is { } leap) return leap.Route(to, ends, Landings(to, level), shortest, level);
        if (shortest) return Shortest(to, ends, level);
        var path = Round(to, ends, MoveSpace.Dangerous, level);
        if ((_space.Present & MoveSpace.Unstable) != 0 && path.Distance > _unstableOver + Tolerance.Distance
            && _space.Touched(path.Track!, MoveSpace.Dangerous | MoveSpace.Unstable).Count > 0)
            path = Round(to, ends, MoveSpace.Dangerous | MoveSpace.Unstable, level);
        return path;
    }

    MovePath Round(Point2 to, ulong ends, int danger, double? level)
    {
        danger &= _space.Present;
        if (Capped)
        {
            if (danger != 0 && FieldOf(MoveSpace.Difficult | danger, Allowance).Path(to, ends) is { } both && both.Length <= Allowance + Tolerance.Distance) return Path(both, false);
            if (_avoiding!.Path(to, ends) is { } round && round.Length <= Allowance + Tolerance.Distance) return Path(round, false);
        }
        if (danger != 0 && FieldOf(danger, _capLimit).Path(to, ends) is { } safe && safe.Length <= _capLimit + Tolerance.Distance) return Path(safe, Enters(safe));
        return Shortest(to, ends, level);
    }

    MovePath Shortest(Point2 to, ulong ends, double? level)
    {
        if (_any.Path(to, ends) is { } any) return Path(any, Enters(any));
        // No way: the straight line, on the level it starts on and ends nearest.
        var from = _space.HeightAt(Origin, _space.Start);
        var at = _space.Ends(to, MoveSpace.Walls, level ?? from);
        var height = at == 0 ? from : _space.HeightAt(to, BitOperations.TrailingZeroCount(at));
        List<Point3> points = [new(Origin.X, Origin.Y, from), new(to.X, to.Y, from)];
        if (height != from) points.Add(new(to.X, to.Y, height));
        var track = new MoveTrack(points);
        return new MovePath([Origin, to], Origin.DistanceTo(to), Capped && _space.Touched(track, MoveSpace.Difficult).Count > 0) { Level = height, Track = track };
    }

    static MovePath Path(LevelPath way, bool enters) => new(way.Points, way.Length, enters) { Level = way.Height, Track = way.Way };

    bool Enters(LevelPath way) => Capped && _space.Touched(way.Way, MoveSpace.Difficult).Count > 0;

    public bool Reaches(Point2 p, double? cap, double? level) => Walks(p, Ends(p, level), cap) || _leap?.Reaches(p, Landings(p, level), cap) == true;

    bool Walks(Point2 p, ulong ends, double? cap) => ends != 0 && (cap is { } c
        ? Math.Min(Allowance, c) is var limit && _any.Distance(p, ends, limit + 1e-3) <= limit + Tolerance.Distance
        : Excess(p, ends) <= Tolerance.Distance);

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    double Excess(Point2 p, ulong ends)
    {
        if (ends == 0) return double.PositiveInfinity;
        var any = _any.Distance(p, ends, _capLimit + Beyond) - _capLimit;
        if (_avoiding is null || any <= Origin.DistanceTo(p) - Allowance) return any;
        return Math.Min(any, _avoiding.Distance(p, ends, Allowance + Beyond) - Allowance);
    }

    /// <summary>The heights a move within the limits may end at there, ascending.</summary>
    public IReadOnlyList<double> LevelsAt(Point2 p)
    {
        var heights = new List<double>();
        for (var rest = _leap is null ? Ends(p, null) : Landings(p, null); rest != 0; rest &= rest - 1)
        {
            var one = rest & ~(rest - 1);
            if (Walks(p, one & Ends(p, null), null) || _leap?.Reaches(p, one, null) == true) heights.Add(_space.HeightAt(p, BitOperations.TrailingZeroCount(one)));
        }
        heights.Sort();
        return heights;
    }

    /// <summary>
    /// The target where the move gets there, else near the nearest point it does get to: as far toward the target as each way allows, back to where the base stands, and
    /// the nearest the base stands to it on each floor. With a level, on that level where one is open at the point found.
    /// </summary>
    public Point2 Clamp(Point2 target, double? cap, double? level)
    {
        if (Reaches(target, cap, level)) return target;
        (Point2 At, double Gap) best = (Origin, Origin.DistanceTo(target));
        void Try(Point2 at)
        {
            var gap = at.DistanceTo(target);
            if (gap < best.Gap - 1e-9 && Reaches(at, cap, level)) best = (at, gap);
        }
        foreach (var at in _space.Footings(target)) Try(at);
        // Down a line toward the target from the far end of what is left to walk, a stride at a time, to the first place that serves; then back up to where it stops serving.
        void Toward(Point2 from, double left, Func<Point2, bool> serves)
        {
            var d = target - from;
            var length = d.Length;
            var far = Math.Min(length, left);
            if (length < 1e-9 || length - far >= best.Gap) return;
            const double stride = 0.25;
            for (var at = far; length - at < best.Gap; at = Math.Max(0, at - stride))
            {
                if (serves(from + d * (at / length)))
                {
                    double lo = at, hi = Math.Min(far, at + stride);
                    for (var k = 0; k < 12 && hi - lo > 1e-4; k++) { var mid = (lo + hi) / 2; if (serves(from + d * (mid / length))) lo = mid; else hi = mid; }
                    best = (from + d * (lo / length), length - lo);
                    return;
                }
                if (at <= 0) return;
            }
        }
        void Along(LevelSpace.Field field, double limit)
        {
            void From(Point2 at, double left, ulong on, bool first, Point2 join)
            {
                var length = at.DistanceTo(target);
                if (length - left >= best.Gap || !LevelSpace.Inside(join, at, target)) return;
                left = Math.Min(left, length * _space.Far(at, on, target, field.Mask, first) - 1e-6);
                Toward(at, left, p => (_space.Walk(at, on, p, field.Mask, first) & Ends(p, level)) != 0);
            }
            From(Origin, limit, _space.Starts, true, default);
            foreach (var s in field.States) if (s.Length < limit) From(s.At, limit - s.Length, 1UL << s.Level, false, s.Join);
        }
        Along(_any, cap is { } c ? Math.Min(Allowance, c) : _capLimit);
        if (cap is null && _avoiding is not null) Along(_avoiding, Allowance);
        if (_leap is { } leap) foreach (var (from, left) in leap.Sources(cap)) Toward(from, left, p => Reaches(p, cap, level));
        return best.At;
    }

    public MoveBand? BandAt(Point2 p, double? level)
    {
        var ends = Ends(p, level);
        if (_leap is { } leap) return leap.BandAt(p, ends, Landings(p, level));
        if (Excess(p, ends) > Tolerance.Distance) return null;
        var (clear, inner) = _bands.Value;
        return Least(clear, p, ends) <= Tolerance.Distance ? MoveBand.Clear : Least(inner, p, ends) <= Tolerance.Distance ? MoveBand.Difficult : MoveBand.Dangerous;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    double Least((LevelSpace.Field Field, double Limit)[] terms, Point2 p, ulong ends)
    {
        var best = double.PositiveInfinity;
        var straight = Origin.DistanceTo(p);
        foreach (var (field, limit) in terms)
            if (straight - limit < best) best = Math.Min(best, field.Distance(p, ends, limit + Beyond) - limit);
        return best;
    }

    /// <summary>MoveReach.Nested; with `only`, on that level alone (MoveReach.OnFloor).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public (double R, double I, double C) Nested(Point2 p, Func<Point2, double>? least, double enough, int? only)
    {
        var straight = Origin.DistanceTo(p);
        double r, i, c;
        if (straight - Allowance > Beyond) r = i = c = straight - Allowance;
        else
        {
            var ends = Ends(p, null);
            if (only is { } l) ends &= 1UL << l;
            // The straight line clear of every group is every field's own answer.
            const int every = MoveSpace.Held | MoveSpace.Difficult | MoveSpace.Dangerous | MoveSpace.Unstable;
            var direct = ends != 0 && (_space.Walk(Origin, _space.Starts, p, every, fromStart: true) & ends) != 0;
            r = direct ? straight - Allowance : Excess(p, ends);
            if (direct) i = c = r;
            else if (r > Beyond || r >= enough) i = c = r;
            else
            {
                var (clear, inner) = _bands.Value;
                c = Math.Max(Least(clear, p, ends), r);
                i = Math.Max(Math.Min(c, Least(inner, p, ends)), r);
            }
        }
        if (least is not null)
        {
            var floor = least(p) - straight;
            r = Math.Max(r, floor); i = Math.Max(i, floor); c = Math.Max(c, floor);
        }
        return (r, i, c);
    }
}
