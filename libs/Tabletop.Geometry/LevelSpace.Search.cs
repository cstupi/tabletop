using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Tabletop.Geometry;

/// <summary>A way over the levels: its points, the same with the height the base rests at wherever that changes, its length in plan, and the level and height it ends at.</summary>
internal sealed record LevelPath(List<Point2> Points, List<Point3> Track, double Length, int Level, double Height)
{
    public MoveTrack Way => new(Track);
}

/// <summary>
/// Shortest paths over the levels, as MoveSpace.Search finds them on one. A state is a graph point and a level there. The points are the corners round what holds the
/// base, the corners where two floors of one height meet, and joins: points along each floor's edge, where a path turns back the way it came on another level (out from
/// beneath a floor and in again on top). A straight line changes level by itself (Walk), so a join is only for that turn.
/// </summary>
internal sealed partial class LevelSpace
{
    /// <summary>How far apart joins stand on an edge, and the most of them: past that they stand further apart.</summary>
    const double JoinStep = 0.25;
    const int MostJoins = 600;

    /// <summary>`Join`: the way out over the edge it stands on, zero for a corner. `Prev`, `Next`: a corner's neighbours on its ring, itself for a floor's.</summary>
    readonly record struct Node(Point2 At, Point2 Prev, Point2 Next, Point2 Join)
    {
        public bool IsJoin => Join.X != 0 || Join.Y != 0;
    }

    /// <summary>The nodes of one set of groups: those open on some level, the levels, and for a join what each level leads to there (Links[k·levels + l]).</summary>
    sealed record Graph(Node[] Nodes, ulong[] Open, ulong[] Links, int Joins);

    Node[]? _nodes;
    readonly object _building = new();
    readonly ConcurrentDictionary<int, Graph> _graphs = new();

    Node[] Nodes
    {
        get
        {
            lock (_building) return _nodes ??= [.. Corners(), .. Joins()];
        }
    }

    IEnumerable<Node> Corners()
    {
        bool Closes(double bottom, double top) => _floors.Concat(_hills.Select(h => h.Top)).Any(h => Overlap.IntervalsOverlap(h, h + _height, bottom, top));
        var shapes = _obstacles.Where(o => o.Group != Members).Select(o => o.Shape)
            .Concat(_decks.Where(d => Closes(d.Bottom, d.Top)).Select(d => d.Body))
            .Concat(_hills.Where(h => h.Top - _floors[h.Level] > _step || Closes(h.Bottom, h.Top)).Select(h => h.Shape));
        foreach (var shape in shapes)
        {
            var ring = shape.Ring(Margin);
            for (var i = 0; i < ring.Count; i++)
                if (InBox(ring[i])) yield return new(ring[i], ring[(i + ring.Count - 1) % ring.Count], ring[(i + 1) % ring.Count], default);
        }
        // Where the edges of two floors of one height cross, a way along the top of both turns.
        for (var i = 0; i < _decks.Count; i++)
            for (var j = i + 1; j < _decks.Count; j++)
                if (_decks[i].Level == _decks[j].Level && _decks[i].Outline is PolygonOutline a && _decks[j].Outline is PolygonOutline b
                    && _decks[i].Edge.Centre.DistanceTo(_decks[j].Edge.Centre) <= _decks[i].Span.Bound + _decks[j].Span.Bound)
                    foreach (var at in Crossings(a.Vertices, b.Vertices)) if (InBox(at)) yield return new(at, at, at, default);
    }

    /// <summary>The points two polygons' edges, each drawn out by a little under half the joint, cross at.</summary>
    static IEnumerable<Point2> Crossings(IReadOnlyList<Point2> a, IReadOnlyList<Point2> b)
    {
        const double by = Levels.Joint / 2 - 5 * Margin;
        static List<(Point2 From, Point2 To)> Out(IReadOnlyList<Point2> v) => [.. Enumerable.Range(0, v.Count).Select(i =>
        {
            var (p, q) = (v[i], v[(i + 1) % v.Count]);
            var along = (q - p) * (1 / Math.Max(1e-9, (q - p).Length));
            var off = new Point2(along.Y, -along.X) * by;
            return (p + off - along * by, q + off + along * by);
        })];
        foreach (var (p, q) in Out(a))
            foreach (var (r, s) in Out(b))
            {
                var (d, e) = (q - p, s - r);
                var det = d.Cross(e);
                if (Math.Abs(det) < 1e-9) continue;
                double t = (r - p).Cross(e) / det, u = (r - p).Cross(d) / det;
                if (t is >= 0 and <= 1 && u is >= 0 and <= 1) yield return p + d * t;
            }
    }

    IEnumerable<Node> Joins()
    {
        var edges = _decks.Select(d => (Deck: d, Outline: d.Outline is PolygonOutline p ? p.Vertices : d.Outline.BoundaryPoints(64))).ToList();
        double Around(IReadOnlyList<Point2> v) => Enumerable.Range(0, v.Count).Sum(i => v[i].DistanceTo(v[(i + 1) % v.Count]));
        var step = Math.Max(JoinStep, edges.Sum(e => Around(e.Outline)) / MostJoins);
        foreach (var (deck, v) in edges)
            for (var i = 0; i < v.Count; i++)
            {
                var (a, b) = (v[i], v[(i + 1) % v.Count]);
                var n = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / step));
                for (var k = 0; k < n; k++)
                {
                    var on = a + (b - a) * ((k + 0.5) / n);
                    var outward = Outward(deck, on);
                    if (InBox(on) && IsEdge(deck, on, outward)) yield return new(on - outward * Margin, on, on, outward);
                }
            }
    }

    Graph GraphOf(int mask) => _graphs.GetOrAdd(mask & (Present | MoveSpace.Held), m =>
    {
        var nodes = new List<Node>(); var open = new List<ulong>(); var links = new List<ulong>();
        var joins = 0;
        foreach (var n in Nodes)
        {
            var at = Open(n.At, m);
            if (at == 0) continue;
            var row = new ulong[Count];
            if (n.IsJoin)
            {
                var past = n.At + n.Join * (2 * Margin);
                var any = false;
                for (var l = 0; l < Count; l++)
                {
                    if ((at >> l & 1) == 0) continue;
                    var one = 1UL << l;
                    row[l] = Walk(past, Walk(n.At, one, past, m) | one, n.At, m) & ~one;
                    any |= row[l] != 0;
                }
                if (!any) continue;
                joins++;
            }
            nodes.Add(n); open.Add(at); links.AddRange(row);
        }
        return new Graph([.. nodes], [.. open], [.. links], joins);
    });

    /// <summary>The corners of the search round these groups, each with the levels open there.</summary>
    public IEnumerable<(Point2 At, ulong Open)> OpenCorners(int mask)
    {
        var graph = GraphOf(mask);
        return Enumerable.Range(0, graph.Nodes.Length).Where(i => !graph.Nodes[i].IsJoin).Select(i => (graph.Nodes[i].At, graph.Open[i]));
    }

    /// <summary>A settled state: `Before` the one it is reached from (−1 the start), `Came` the level it is reached on, which at a join is not the one it goes on from.</summary>
    internal readonly record struct State(Point2 At, int Level, double Length, int Before, int Came, Point2 Join);

    /// <summary>
    /// Every state a base gets to from the start within `limit`, clear of the groups in `mask`, nearest first; or, given a `goal` and the levels it may be reached
    /// on, those on the way there. From `from` when given (where a jump lands), in place of the start.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    Field Search(int mask, double limit, (Point2 At, ulong On)? goal = null, (Point2 At, ulong On)? from = null)
    {
        var (origin, starts) = from ?? (Origin, _starts);
        var graph = GraphOf(mask);
        var (nodes, levels, count) = (graph.Nodes, Count, graph.Nodes.Length);
        double Toward(Point2 p) => goal is { } g ? p.DistanceTo(g.At) : 0;
        var length = new double[count * levels]; var before = new int[count * levels]; var came = new int[count * levels]; var closed = new bool[count * levels];
        Array.Fill(length, double.PositiveInfinity);
        // The most a state of the node still open to improvement costs; what a join is reached at without its turn.
        var worst = new double[count]; Array.Fill(worst, double.PositiveInfinity);
        var plain = graph.Joins > 0 ? new double[count * levels] : []; Array.Fill(plain, double.PositiveInfinity);
        var index = new int[count * levels];
        var settled = new List<State>();
        var open = new PriorityQueue<int, (double, int)>();
        var best = double.PositiveInfinity;
        limit += Tolerance.Distance;
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        void Relax(int state, Point2 at, ulong on, double g, Point2 leaving)
        {
            var node = state < 0 ? -1 : state / levels;
            if (goal is { } end && g + at.DistanceTo(end.At) is var whole && whole < best && whole <= limit && Inside(leaving, at, end.At)
                && (Walk(at, on, end.At, mask, node < 0 && from is null) & end.On) != 0) best = whole;
            for (var k = 0; k < count; k++)
            {
                ref readonly var n = ref nodes[k];
                var cost = g + at.DistanceTo(n.At);
                if (cost >= worst[k] || cost + Toward(n.At) > Math.Min(limit, best) || k == node) continue;
                if (!Inside(leaving, at, n.At) || (n.IsJoin && !Inside(n.Join, n.At, at))) continue;
                if (node >= 0 && !(Tangent(n, at) && Tangent(nodes[node], n.At))) continue;
                var there = Walk(at, on, n.At, mask, node < 0 && from is null) & graph.Open[k];
                if (there == 0) continue;
                for (var rest = there; rest != 0; rest &= rest - 1)
                {
                    var l = BitOperations.TrailingZeroCount(rest);
                    if (!n.IsJoin) { Set(k, l, l, cost); continue; }
                    plain[k * levels + l] = Math.Min(plain[k * levels + l], cost);
                    for (var turn = graph.Links[k * levels + l] & ~there; turn != 0; turn &= turn - 1)
                        if (BitOperations.TrailingZeroCount(turn) is var t && cost < plain[k * levels + t]) Set(k, t, l, cost);
                }
                worst[k] = 0;
                var all = graph.Open[k];
                if (n.IsJoin) { all = 0; for (var l = 0; l < levels; l++) all |= graph.Links[k * levels + l]; }
                for (; all != 0; all &= all - 1)
                    if (BitOperations.TrailingZeroCount(all) is var l) worst[k] = Math.Max(worst[k], n.IsJoin ? Math.Min(length[k * levels + l], plain[k * levels + l]) : length[k * levels + l]);
            }
            void Set(int k, int l, int by, double cost)
            {
                var s = k * levels + l;
                if (closed[s] || cost >= length[s]) return;
                (length[s], before[s], came[s]) = (cost, state, by);
                open.Enqueue(s, (cost + Toward(nodes[k].At), s));
            }
        }
        Relax(-1, origin, starts, 0, default);
        while (open.TryDequeue(out var u, out var key))
        {
            var (k, l) = (u / levels, u % levels);
            if (closed[u] || key.Item1 > length[u] + Toward(nodes[k].At) + 1e-12) continue;
            if (key.Item1 >= best) break;
            closed[u] = true;
            if (nodes[k].IsJoin && plain[u] <= length[u]) continue;
            index[u] = settled.Count;
            settled.Add(new State(nodes[k].At, l, length[u], before[u] < 0 ? -1 : index[before[u]], came[u], nodes[k].Join));
            Relax(u, nodes[k].At, 1UL << l, length[u], nodes[k].Join);
        }
        return new Field(this, mask, limit, (origin, starts), from is null, settled);
    }

    /// <summary>A line from a join, or to one, runs on the floor's side of its edge.</summary>
    internal static bool Inside(Point2 join, Point2 at, Point2 to) => (join.X == 0 && join.Y == 0) || join.Dot(to - at) < -Tolerance.Distance;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static bool Tangent(in Node n, Point2 to)
    {
        var d = to - n.At;
        return d.Cross(n.Prev - n.At) * d.Cross(n.Next - n.At) >= -1e-12;
    }

    public Field Settle(int mask, double limit) => Search(mask, limit);

    /// <summary>A jump's end at p that is the move's: no way on, on the highest of `ends`.</summary>
    public LevelPath? Landing(Point2 p, ulong ends)
    {
        if (ends == 0) return null;
        var level = BitOperations.Log2(ends);
        var height = HeightAt(p, level);
        return new LevelPath([p], [new Point3(p.X, p.Y, height)], 0, level, height);
    }

    /// <summary>The shortest way of at most `limit` to the goal on one of the levels `ends`, clear of the groups in `mask`; null when none is.</summary>
    public LevelPath? Route(Point2 goal, ulong ends, int mask, double limit, (Point2 At, ulong On)? from = null)
    {
        var (origin, starts) = from ?? (Origin, _starts);
        if (ends == 0 || origin.DistanceTo(goal) > limit + Tolerance.Distance) return null;
        if (origin.DistanceTo(goal) < 1e-9 && (starts & ends) != 0 || (Walk(origin, starts, goal, mask, from is null) & ends) != 0)
            return new Field(this, mask, limit, (origin, starts), from is null, []).Path(goal, ends);
        return Search(mask, limit, (goal, ends), from).Path(goal, ends);
    }

    /// <summary>The states a search settled, nearest first; a point's distance the least of the straight line from the start and from each.</summary>
    internal sealed class Field(LevelSpace space, int mask, double limit, (Point2 At, ulong On) start, bool fromStart, List<State> settled)
    {
        public int Mask => mask;
        public IReadOnlyList<State> States => settled;
        readonly ThreadLocal<int> _hint = new(() => -1);

        /// <summary>The state (−1 the start) p is reached from on one of `ends`, the highest of them it gets to, and its distance; null when none gets there within `bound`.</summary>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public (int From, int Level, double Distance)? Best(Point2 p, ulong ends, double bound = double.PositiveInfinity)
        {
            var straight = start.At.DistanceTo(p);
            if (ends == 0 || straight > bound) return null;
            var on = space.Walk(start.At, start.On, p, mask, fromStart) & ends;
            if (on != 0) return (-1, BitOperations.Log2(on), straight);
            (int, int, double)? best = null;
            var under = bound;
            var hint = _hint.Value;
            if (hint >= 0 && hint < settled.Count) Try(hint);
            for (var i = 0; i < settled.Count && settled[i].Length < under; i++) Try(i);
            if (best is { } found) _hint.Value = found.Item1;
            return best;
            void Try(int i)
            {
                var s = settled[i];
                var d = s.Length + s.At.DistanceTo(p);
                if (d >= under || !Inside(s.Join, s.At, p)) return;
                var there = space.Walk(s.At, 1UL << s.Level, p, mask) & ends;
                if (there == 0) return;
                (best, under) = ((i, BitOperations.Log2(there), d), d);
            }
        }

        public double Distance(Point2 p, ulong ends, double bound = double.PositiveInfinity) => Best(p, ends, bound)?.Distance ?? double.PositiveInfinity;

        public LevelPath? Path(Point2 p, ulong ends)
        {
            if (Best(p, ends) is not var (from, level, length)) return null;
            var chain = new List<State>();
            for (var k = from; k >= 0; k = settled[k].Before) chain.Add(settled[k]);
            chain.Reverse();
            List<Point2> points = [start.At];
            var track = new List<Point3>();
            var (at, on, first) = (start.At, start.On, fromStart);
            foreach (var s in chain)
            {
                space.Trace(at, on, s.At, s.Came, mask, first, track);
                if (s.Level != s.Came) track.Add(new Point3(s.At.X, s.At.Y, space.HeightAt(s.At, s.Level)));
                points.Add(s.At);
                (at, on, first) = (s.At, 1UL << s.Level, false);
            }
            space.Trace(at, on, p, level, mask, first, track);
            points.Add(p);
            return new LevelPath(points, track, length, level, space.HeightAt(p, level));
        }
    }

    /// <summary>The ids of the obstacles of these groups the base meets anywhere on a way: in plan, and in height where it is.</summary>
    public HashSet<Guid> Touched(MoveTrack way, int mask)
    {
        var touched = new HashSet<Guid>();
        if ((Present & mask) == 0) return touched;
        foreach (var (a, b, h) in way.Legs())
            foreach (var o in _obstacles)
                if ((o.Group & mask) != 0 && !touched.Contains(o.Id) && !Far(o.Shape, a, b) && Meets(o, h, -1) && (o.Shape.Holds(a) || o.Shape.Blocks(a, b))) touched.Add(o.Id);
        return touched;
    }

    /// <summary>The unit a way first goes through, or lands on: the first body it meets.</summary>
    public Guid? FirstMet(MoveTrack way)
    {
        foreach (var (a, b, h) in way.Legs())
        {
            var (first, at) = ((Guid?)null, double.PositiveInfinity);
            foreach (var o in _obstacles)
                if ((o.Group & MoveSpace.Bodies) != 0 && !Far(o.Shape, a, b) && Meets(o, h, -1) && o.Shape.Interval(a, b) is var (t, _) && t < at) (first, at) = (o.Id, t);
            if (first is not null) return first;
        }
        return null;
    }
}
