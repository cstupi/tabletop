using System.Runtime.CompilerServices;

namespace Tabletop.Geometry;

/// <summary>A placement a rule allows once in a move, at any point of it ("place this model anywhere fully within" a distance): over whatever stands
/// between, `Within` long at most and no part of the walk. `Less`: what a move that takes it walks less (Ethereal's -6"), never more than `Within`. `Walked`: units, each its models,
/// that this one had better walk over than jump, for a rule that acts on what a walk crosses (Crossing Attack, Strafing).</summary>
public sealed record JumpTerms(double Within, double Less = 0, IReadOnlyList<IReadOnlyList<PlacedModel>>? Walked = null);

/// <summary>
/// Where a base can go from its start by a walk, one jump and a walk, round the obstacles of some groups: every point's least walk, settled once and
/// asked many times (MoveReach). Two layers of nodes. Before the jump: the start, the corners a walk settles (MoveSpace.Field) and points EdgeStep
/// apart along every obstacle's edge, each with its walk. After it: the corners and edge points again, each with the least walk that lands there or
/// goes on to it. A jump leaves a node somewhere on the straight line to where it leads, so the line is walked but for one stretch: it serves when all
/// that holds the base on that line lies within one jump. The end of a jump is always clear of the groups; only where the move ends may it be among
/// another unit's models (MoveSpace.Lands). A route found is a route there is; one that fits by less than the sampling may be missed, so the drag
/// stops a little short there. Every search of one Ask (the offer, the drag, a charge that must make contact) uses this one, so they agree.
/// </summary>
internal sealed class JumpField
{
    /// <summary>Closer finds no more to speak of (spots a plain search finds: none missed up to 4" apart) and costs the area in proportion.</summary>
    const double EdgeStep = 1;
    /// <summary>How far outside what it passes a jump starts and ends, as MoveSpace's corners stand.</summary>
    const double Margin = 1e-3;
    /// <summary>A leg shorter than this is none: the exact segment tests cannot tell so short a one beside an edge from one across it.</summary>
    const double Least = 1e-5;

    /// <summary>`Corner`: before the jump, the settled corner (−1 the start, −2 an edge point); after it, the node before (−1 when the jump lands here).
    /// `From`: after the jump, the node the jump's line leaves.</summary>
    readonly record struct Node(Point2 At, double Walk, int Before, int From = -1);

    readonly MoveSpace _space;
    readonly int _mask;
    readonly MoveSpace.Field _walk;
    readonly Node[] _before, _after;                   // each nearest first
    /// <summary>The nodes that last gave a least walk near a point (Bucket), tried first: a guess that saves time and changes no answer, so threads may
    /// overwrite each other's.</summary>
    readonly (int Before, int After)[] _guess = new (int, int)[Buckets * Buckets];
    const int Buckets = 32;
    [ThreadStatic] static List<(double T0, double T1)>? _stretches;
    [ThreadStatic] static (int, int) _stopped;         // MoveSpace.Stretch's `last`
    [ThreadStatic] static double[]? _keys;
    [ThreadStatic] static int[]? _order;

    /// <summary>The most it walks, and the jump's length.</summary>
    public double Limit { get; }
    public double Jump { get; }

    /// <summary>`walk`: the walk's own field round the same groups, settled within at least `limit`.</summary>
    public JumpField(MoveSpace space, MoveSpace.Field walk, int mask, double limit, double jump)
    {
        (_space, _walk, _mask, Limit, Jump) = (space, walk, mask, limit, jump);
        var before = new List<Node> { new(space.Origin, 0, -1) };
        for (var i = 0; i < walk.Corners.Count; i++) if (walk.Corners[i].G <= limit) before.Add(new(walk.Corners[i].At, walk.Corners[i].G, i));
        var edges = Edges();
        foreach (var p in edges) if (walk.Distance(p, limit) is var d && d <= limit) before.Add(new(p, d, -2));
        _before = [.. before.OrderBy(n => n.Walk)];
        _after = Settle([.. space.Nodes.Where(n => (n.Inside & mask) == 0 && Near(n.At)).Select(n => n.At)], edges);
    }

    bool Near(Point2 p) => _space.Origin.DistanceTo(p) <= Limit + Jump;

    /// <summary>Points along the edge of every obstacle a base can stand at, thinned where round shapes' corners crowd.</summary>
    List<Point2> Edges()
    {
        var edges = new List<Point2>();
        foreach (var o in _space.Obstacles)
        {
            if ((o.Group & _mask) == 0) continue;
            var ring = o.Shape.Ring(Margin);
            for (var i = 0; i < ring.Count; i++)
            {
                var (a, b) = (ring[i], ring[(i + 1) % ring.Count]);
                var steps = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / EdgeStep));
                for (var k = 0; k < steps; k++)
                {
                    var p = a + (b - a) * ((double)k / steps);
                    if (Near(p) && !Crowded(edges, p) && !_space.Blocked(p, _mask)) edges.Add(p);
                }
            }
        }
        return edges;
    }

    static bool Crowded(List<Point2> edges, Point2 p)
    {
        foreach (var q in edges) if (q.DistanceTo(p) < EdgeStep * 0.6) return true;
        return false;
    }

    /// <summary>The layer after the jump: the least walk that lands at each point, then on from each round the corners (the first `corners` of them).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    Node[] Settle(Point2[] corners, List<Point2> edges)
    {
        Point2[] at = [.. corners, .. edges];
        var g = new double[at.Length]; var from = new int[at.Length]; var parent = new int[at.Length]; var closed = new bool[at.Length];
        void Land(int i)
        {
            (g[i], from[i], parent[i]) = _space.Blocked(at[i], _mask) || Hop(at[i], Limit, shortest: false) is not { } hop ? (double.PositiveInfinity, -1, -1) : (hop.Walk, hop.From, -1);
        }
        if (OperatingSystem.IsBrowser()) for (var i = 0; i < at.Length; i++) Land(i);
        else Parallel.For(0, at.Length, Land);
        var open = new PriorityQueue<int, (double, int)>();
        for (var i = 0; i < at.Length; i++) if (g[i] <= Limit) open.Enqueue(i, (g[i], i));
        var settled = new List<Node>(); var index = new int[at.Length];
        while (open.TryDequeue(out var u, out var key))
        {
            if (closed[u] || key.Item1 > g[u]) continue;
            closed[u] = true;
            index[u] = settled.Count;
            settled.Add(new(at[u], g[u], parent[u] < 0 ? -1 : index[parent[u]], from[u]));
            for (var k = 0; k < corners.Length; k++)
            {
                if (closed[k]) continue;
                var cost = g[u] + at[u].DistanceTo(at[k]);
                if (cost >= g[k] || cost > Limit || !_space.Clear(at[u], at[k], _mask)) continue;
                (g[k], from[k], parent[k]) = (cost, -1, u);
                open.Enqueue(k, (cost, k));
            }
        }
        return [.. settled];
    }

    /// <summary>Where the jump on the line a–b must reach from and to, in inches from a, to clear what holds the base there; null when nothing does. The
    /// ends stand Margin outside it, but never past a or b.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    (double From, double To)? Held(Point2 a, Point2 b, double length) =>
        _space.Stretch(a, b, _mask, double.PositiveInfinity, ref _stopped) is var (t0, t1) && t0 <= t1 ? Ends(t0, t1, length) : null;

    static (double From, double To) Ends(double t0, double t1, double length) => (Snap(t0 * length - Margin, length), Snap(t1 * length + Margin, length));

    /// <summary>A distance along a line of this length, held to it, and at its end when Least from it.</summary>
    static double Snap(double at, double length) => at < Least ? 0 : at > length - Least ? length : at;

    /// <summary>One jump clears all that holds the base on a–b.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    bool Serves(Point2 a, Point2 b)
    {
        var length = a.DistanceTo(b);
        if (length <= Jump) return true;
        // What the obstacles hold is never longer than the jump over it, so past the jump's own length none serves.
        if (_space.Stretch(a, b, _mask, Jump / length, ref _stopped) is not var (t0, t1)) return false;
        if (t0 > t1) return true;
        var (from, to) = Ends(t0, t1, length);
        return to - from <= Jump;
    }

    /// <summary>The node before the jump that p is reached from on one line, walking at most `bound` in all: the one with the least walk, or, `shortest`,
    /// the one with the least walk and jump together. Null too when none does better than `under`.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    (double Walk, int From)? Hop(Point2 p, double bound, bool shortest, double under = double.PositiveInfinity)
    {
        (double, int)? best = null;
        bound += 1e-9;
        var least = shortest ? double.PositiveInfinity : Math.Min(bound, under);
        for (var i = 0; i < _before.Length; i++)
        {
            var n = _before[i];
            if (n.Walk >= least || n.Walk > bound) break;
            var length = n.At.DistanceTo(p);
            var walk = n.Walk + Math.Max(0, length - Jump);
            var value = shortest ? n.Walk + length : walk;
            if (walk > bound || value >= least || !Serves(n.At, p)) continue;
            best = (walk, i); least = value;
        }
        return best;
    }

    /// <summary>The least walk to p with a jump in it; infinite when none under `bound` gets there.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public double Walk(Point2 p, double bound)
    {
        var straight = _space.Origin.DistanceTo(p) - Jump;
        if (straight > bound || !_space.Lands(p, _mask)) return double.PositiveInfinity;
        if (Serves(_space.Origin, p)) return Math.Max(0, straight);           // no way is shorter than the straight one
        ref var guess = ref _guess[((int)Math.Floor(p.X) & (Buckets - 1)) * Buckets + ((int)Math.Floor(p.Y) & (Buckets - 1))];
        var (before, after) = guess;
        var best = double.PositiveInfinity;
        if (before < _before.Length && _before[before] is var b && b.Walk + Math.Max(0, b.At.DistanceTo(p) - Jump) is var w && w <= bound && Serves(b.At, p)) best = w;
        if (after < _after.Length && _after[after] is var a && a.Walk + a.At.DistanceTo(p) is var v && v < best && v <= bound && _space.Clear(a.At, p, _mask)) best = v;
        if (Hop(p, bound, shortest: false, best) is { } hop) (best, before) = hop;
        if (After(p, Math.Min(bound + 1e-9, best)) is { } on) (best, after) = on;
        guess = (before, after);
        return best;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    (double Walk, int From)? After(Point2 p, double under)
    {
        (double, int)? best = null;
        for (var i = 0; i < _after.Length; i++)
        {
            var n = _after[i];
            if (n.Walk >= under) break;
            var walk = n.Walk + n.At.DistanceTo(p);
            if (walk >= under || !_space.Clear(n.At, p, _mask)) continue;
            best = (walk, i); under = walk;
        }
        return best;
    }

    /// <summary>
    /// The way to p walking at most `within`: its points, the index of the jump's start among them, and the walk's length. The jump is on the last
    /// line when one there serves, starts where the way is first held, or in the open comes last, and is no longer than clearing that and keeping
    /// the walk within the limit need. With `walked` (a space of each unit JumpTerms names) it is put, as far as that leaves it free, where it passes
    /// over the fewest of them. Null when there is none.
    /// </summary>
    public (List<Point2> Path, int Jump, double Walk)? Route(Point2 p, double within, IReadOnlyList<MoveSpace>? walked = null)
    {
        if (!_space.Lands(p, _mask)) return null;
        var on = new List<Point2> { p };
        int from; double rest = 0;
        if (Hop(p, within, shortest: true) is { } hop) from = hop.From;
        else if (After(p, within + 1e-9) is { } after)
        {
            var k = after.From;
            for (; ; k = _after[k].Before)
            {
                rest += _after[k].At.DistanceTo(on[^1]);
                on.Add(_after[k].At);
                if (_after[k].Before < 0) break;
            }
            from = _after[k].From;
        }
        else return null;
        on.Reverse();
        var (start, landing) = (_before[from], on[0]);
        var length = start.At.DistanceTo(landing);
        var need = Math.Clamp(start.Walk + length + rest - within, 0, Math.Min(Jump, length));
        var over = Held(start.At, landing, length);
        var (a, b) = over ?? (length - need, length);
        if (b - a < need) b = Math.Min(length, a + need);
        if (b - a < need) a = b - need;
        if (walked is { Count: > 0 }) (a, b) = Fewest(start.At, landing, length, a, b - a, over, walked);
        (a, b) = (Snap(a, length), Snap(b, length));
        Point2 On(double inches) => inches <= 0 ? start.At : inches >= length ? landing : start.At + (landing - start.At) * (inches / length);
        var path = Before(start);
        void Add(Point2 at) { if (path[^1].DistanceTo(at) >= Least) path.Add(at); }
        Add(On(a));
        var jump = path.Count - 1;
        path.Add(On(b));
        foreach (var at in on) Add(at);
        return (path, jump, start.Walk + length - (b - a) + rest);
    }

    /// <summary>The jump of `size` on the line a–b, still over all that holds it (`over`), that passes over the fewest units: where it was going to start
    /// (`from`), else as near that as a start just past or just before some model's stretch of the line.</summary>
    (double From, double To) Fewest(Point2 a, Point2 b, double length, double from, double size, (double From, double To)? over, IReadOnlyList<MoveSpace> units)
    {
        var (low, high) = over is var (o0, o1) ? (Math.Max(0, o1 - size), Math.Min(o0, length - size)) : (0, length - size);
        var stretches = units.Select(u =>
        {
            var of = new List<(double T0, double T1)>();
            u.Stretches(a, b, MoveSpace.Bodies, of);
            return of.Select(s => (From: s.T0 * length, To: s.T1 * length)).ToList();
        }).Where(of => of.Count > 0).ToList();
        // A unit is jumped when the walk on this line meets none of its models.
        int Jumped(double at) => stretches.Count(of => of.All(s => s.From >= at - Tolerance.Distance && s.To <= at + size + Tolerance.Distance));
        var best = from;
        foreach (var at in stretches.SelectMany(of => of).SelectMany(s => new[] { s.To + Margin, s.From - Margin - size }).Select(at => Math.Clamp(at, Math.Min(low, high), high))
            .OrderBy(at => Math.Abs(at - from)))
            if (Jumped(at) < Jumped(best)) best = at;
        return (best, best + size);
    }

    /// <summary>The walk to a node before the jump.</summary>
    List<Point2> Before(Node n)
    {
        if (n.Before == -1) return [_space.Origin];
        if (n.Before == -2) return _walk.Path(n.At)!.Value.Path;
        var path = new List<Point2>();
        for (var k = n.Before; k >= 0; k = _walk.Corners[k].Parent) path.Add(_walk.Corners[k].At);
        path.Add(_space.Origin);
        path.Reverse();
        return path;
    }

    /// <summary>
    /// The point nearest `target` a way walking at most `within` reaches, nearer than `under`: the nodes in the order of the nearest each could come,
    /// until none could come nearer than what is found. Null when none does.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public (Point2 At, double Gap)? Nearest(Point2 target, double within, double under = double.PositiveInfinity)
    {
        var count = _before.Length + _after.Length;
        if (_keys is null || _keys.Length < count) (_keys, _order) = (new double[count], new int[count]);
        var (keys, order) = (_keys, _order!);
        for (var i = 0; i < count; i++)
        {
            var early = i < _before.Length;
            var n = early ? _before[i] : _after[i - _before.Length];
            keys[i] = n.Walk > within ? double.PositiveInfinity : Math.Max(0, n.At.DistanceTo(target) - (within - n.Walk + (early ? Jump : 0)));
            order[i] = i;
        }
        Array.Sort(keys, order, 0, count);
        (Point2, double)? best = null;
        for (var q = 0; q < count && keys[q] < under - 1e-6; q++)
        {
            var early = order[q] < _before.Length;
            var n = early ? _before[order[q]] : _after[order[q] - _before.Length];
            var length = n.At.DistanceTo(target);
            if (length < 1e-9) continue;
            var jump = early ? Jump : 0;
            // To come nearer than what is found, all that holds the line up to there must lie within the jump: most lines fail that at once.
            if (length - under is > 0 and var needed && _space.Stretch(n.At, n.At + (target - n.At) * (needed / length), _mask, jump / needed, ref _stopped) is null) continue;
            var far = Farthest(n.At, target, length, Math.Min(length, within - n.Walk + jump), jump);
            if (length - far >= under - 1e-9) continue;
            var to = n.At + (target - n.At) * (far / length);
            if (_space.Blocked(to, _mask)) continue;
            best = (to, length - far); under = length - far;
        }
        return best;
    }

    /// <summary>How far along a–target, at most `most`, the base can stand with one jump of `jump` over what holds it on the way.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    double Farthest(Point2 a, Point2 target, double length, double most, double jump)
    {
        if (most <= 0) return 0;
        var stretches = _stretches ??= [];
        _space.Stretches(a, a + (target - a) * (most / length), _mask, stretches);
        if (stretches.Count == 0) return most;
        var first = double.PositiveInfinity;
        for (var i = 0; i < stretches.Count; i++)
        {
            stretches[i] = (stretches[i].T0 * most - Margin, stretches[i].T1 * most + Margin);
            first = Math.Min(first, stretches[i].T0);
        }
        first = Math.Max(0, first);
        if (jump <= 0) return first;
        for (var at = most; at > first;)
        {
            double inside = double.PositiveInfinity, last = first;
            foreach (var (t0, t1) in stretches)
                if (t0 < at && at < t1) inside = Math.Min(inside, t0);
                else if (t1 <= at) last = Math.Max(last, t1);
            if (inside < at) { at = inside; continue; }
            if (last - first <= jump) return at;
            // Too far for one jump: this side of the last stretch.
            var back = first;
            foreach (var (t0, t1) in stretches) if (t1 <= at && t1 >= last - 1e-9) back = Math.Max(back, t0);
            at = back;
        }
        return first;
    }
}
