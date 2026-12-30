using System.Numerics;
using System.Runtime.CompilerServices;

namespace Tabletop.Geometry;

/// <summary>
/// JumpField over terrain with levels: where a base gets by a walk, one jump and a walk. A jump leaves whatever level the walk is on and lands on any that is open. A line
/// serves when all between what is walked from its one end and what is walked back from its other lies within the jump. The points gone through are the graph's corners; a
/// way through a gap or past an end no corner marks may be missed, and a way found is one there is.
/// </summary>
internal sealed class LevelJump
{
    /// <summary>`On`: before the jump, the level; after it, every level it may be on. `Before`: the state it is reached from; after the jump −1 where it lands. `From`: where it
    /// lands, the state before the jump its line leaves.</summary>
    readonly record struct Node(Point2 At, ulong On, double Walk, int Before, int From);

    /// <summary>How far outside what it passes a jump starts and ends.</summary>
    const double Margin = 1e-3;

    readonly LevelSpace _space;
    readonly int _mask;
    readonly Node[] _before, _after;

    public double Limit { get; }
    public double Jump { get; }

    public LevelJump(LevelSpace space, LevelSpace.Field walk, int mask, double limit, double jump)
    {
        (_space, _mask, Limit, Jump) = (space, mask, limit, jump);
        _before = [new(space.Origin, space.Starts, 0, -1, -1), .. walk.States.Select((s, i) => (s, i)).Where(x => x.s.Length <= limit).Select(x => new Node(x.s.At, 1UL << x.s.Level, x.s.Length, x.i, -1))];
        _after = Settle();
    }

    Node[] Settle()
    {
        var at = _space.OpenCorners(_mask).Where(p => p.At.DistanceTo(_space.Origin) <= Limit + Jump).ToArray();
        var node = new Node[at.Length];
        void Land(int i) => node[i] = Hop(at[i].At, at[i].Open, Limit, shortest: false) is var (walk, from) ? new(at[i].At, at[i].Open, walk, -1, from) : new(at[i].At, 0, double.PositiveInfinity, -1, -1);
        if (OperatingSystem.IsBrowser()) for (var i = 0; i < at.Length; i++) Land(i);
        else Parallel.For(0, at.Length, Land);
        var open = new PriorityQueue<int, (double, int)>();
        for (var i = 0; i < at.Length; i++) if (node[i].Walk <= Limit) open.Enqueue(i, (node[i].Walk, i));
        var closed = new bool[at.Length]; var index = new int[at.Length];
        var settled = new List<Node>();
        while (open.TryDequeue(out var u, out var key))
        {
            if (closed[u] || key.Item1 > node[u].Walk) continue;
            closed[u] = true;
            index[u] = settled.Count;
            settled.Add(node[u] with { Before = node[u].Before < 0 ? -1 : index[node[u].Before] });
            for (var k = 0; k < at.Length; k++)
            {
                var cost = node[u].Walk + at[u].At.DistanceTo(at[k].At);
                if (closed[k] || cost >= node[k].Walk || cost > Limit) continue;
                if ((_space.Walk(at[u].At, node[u].On, at[k].At, _mask) & at[k].Open) is var on && on == 0) continue;
                node[k] = new(at[k].At, on, cost, u, -1);
                open.Enqueue(k, (cost, k));
            }
        }
        return [.. settled];
    }

    /// <summary>How far down the line n–p is walked from n, and from where on it is walked to p on one of `ends`; null when one jump does not span what is between.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    (double Leaves, double Lands)? Serves(int n, Point2 p, ulong ends)
    {
        var from = _before[n];
        var length = from.At.DistanceTo(p);
        if (length < 1e-9) return (0, 0);
        var there = _space.Far(from.At, from.On, p, _mask, n == 0) * length;
        var back = length - _space.Far(p, ends, from.At, _mask, false) * length;
        if (there >= length) return (length, 0);
        (there, back) = (Math.Max(0, there - Margin), back <= 0 ? 0 : Math.Min(length, back + Margin));
        return back - there <= Jump ? (there, back) : null;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    (double Walk, int From)? Hop(Point2 p, ulong ends, double bound, bool shortest, double under = double.PositiveInfinity)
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
            if (walk > bound || value >= least || Serves(i, p, ends) is null) continue;
            best = (walk, i); least = value;
        }
        return best;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    (double Walk, int From)? After(Point2 p, ulong ends, double under)
    {
        (double, int)? best = null;
        for (var i = 0; i < _after.Length && _after[i].Walk < under; i++)
        {
            var walk = _after[i].Walk + _after[i].At.DistanceTo(p);
            if (walk >= under || (_space.Walk(_after[i].At, _after[i].On, p, _mask) & ends) == 0) continue;
            best = (walk, i); under = walk;
        }
        return best;
    }

    /// <summary>The least walk to p, on one of `ends`, with a jump in it; infinite when none under `bound` gets there.</summary>
    public double Walk(Point2 p, ulong ends, double bound)
    {
        if (ends == 0 || _space.Origin.DistanceTo(p) - Jump > bound || (ends &= _space.Lands(p, _mask)) == 0) return double.PositiveInfinity;
        var best = Hop(p, ends, bound, shortest: false)?.Walk ?? double.PositiveInfinity;
        return After(p, ends, Math.Min(bound + 1e-9, best))?.Walk ?? best;
    }

    /// <summary>JumpField.Route: the way to p walking at most `within`, its jump on the line that needs it, no longer than clearing that and the walk's limit ask.</summary>
    public MovePath? Route(Point2 p, ulong ends, double within)
    {
        if ((ends &= _space.Lands(p, _mask)) == 0) return null;
        List<Point2> on = [p];
        double rest = 0;
        int from;
        if (Hop(p, ends, within, shortest: true) is { } hop) from = hop.From;
        else if (After(p, ends, within + 1e-9) is { } after)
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
        var landed = on.Count == 1 ? ends : _space.Open(landing, _mask);
        var (there, back) = Serves(from, landing, landed)!.Value;
        var length = start.At.DistanceTo(landing);
        var need = Math.Clamp(start.Walk + length + rest - within, 0, Math.Min(Jump, length));
        // Held nowhere, the jump comes last; else it leaves where the way is first held.
        var (a, b) = there >= length - 1e-9 ? (length - need, length) : (there, Math.Max(back, there));
        if (b - a < need) b = Math.Min(length, a + need);
        if (b - a < need) a = b - need;
        Point2 At(double inches) => length < 1e-9 || inches <= 0 ? start.At : inches >= length ? landing : start.At + (landing - start.At) * (inches / length);
        var (leaves, lands) = (At(a), At(b));
        // The two walks, each found as any is: the ground between them is what the jump goes over.
        var walk = start.Walk + length - (b - a) + rest;
        if (_space.Route(leaves, _space.Open(leaves, _mask), _mask, walk + 1e-3) is not { } first) return null;
        return (lands.DistanceTo(p) < 1e-9 ? _space.Landing(p, ends) : _space.Route(p, ends, _mask, walk + 1e-3, (lands, _space.Open(lands, _mask)))) is { } second ? Joined(first, second) : null;
    }

    public static MovePath Joined(LevelPath first, LevelPath second)
    {
        static List<Point2> Trim(List<Point2> way) => way.Count == 2 && way[0].DistanceTo(way[1]) < 1e-9 ? [way[0]] : way;
        var (before, after) = (Trim(first.Points), Trim(second.Points));
        return new MovePath([.. before, .. after], first.Length + second.Length, false, before.Count - 1)
        {
            Level = second.Height, Track = new MoveTrack([.. first.Track, .. second.Track], first.Track.Count - 1),
        };
    }

    /// <summary>The points on each way's last line to `target` it gets to walking at most `within`, a stride apart from the far end: candidates for the nearest.</summary>
    public IEnumerable<(Point2 From, double Left)> Sources(double within) =>
        _before.Where(n => n.Walk <= within).Select(n => (n.At, within - n.Walk + Jump)).Concat(_after.Where(n => n.Walk <= within).Select(n => (n.At, within - n.Walk)));
}
