using System.Numerics;
using System.Runtime.CompilerServices;

namespace Tabletop.Geometry;

/// <summary>
/// A straight line over the levels. It is cut wherever the base comes onto or off anything that matters to it; between two cuts each level is open or not, at one
/// height; at a cut the base may change level:
/// - over a floor's edge, its centre on the outline of the higher floor (not at a joint, which is no edge);
/// - against a floor or Solid it does not fit beneath, where it first touches it: it steps up on it instead, as onto a hill.
/// Either is a step no higher than the limit, with room for the body between the two heights, and from a raised floor only where the base can stand on that.
/// </summary>
internal sealed partial class LevelSpace
{
    readonly record struct Span(double T0, double T1)
    {
        public bool Has(double t) => t > T0 && t < T1;
        public static readonly Span None = new(1, 0);
    }

    readonly record struct OnDeck(Deck Deck, Span Edge, Span Floor, Span Body);
    readonly record struct OnHill(Hill Hill, Span Body);
    readonly record struct OnObstacle(Obstacle Obstacle, Span Body);

    /// <summary>One line's working room, kept per thread.</summary>
    sealed class Scratch
    {
        public readonly List<OnDeck> Decks = [];
        public readonly List<OnHill> Hills = [];
        public readonly List<OnObstacle> Obstacles = [];
        public readonly List<double> Cuts = [];
        public ulong[] Open = new ulong[16], Alive = new ulong[16];
        public double[] Heights = new double[64];
        public ulong[] BlockedBy = new ulong[64];
        public bool[] Free = new bool[64];

        public void Size(int zones, int levels)
        {
            if (Open.Length < zones) { Array.Resize(ref Open, zones * 2); Array.Resize(ref Alive, zones * 2); }
            if (Heights.Length < zones * levels)
            {
                Array.Resize(ref Heights, zones * levels * 2); Array.Resize(ref BlockedBy, zones * levels * 2); Array.Resize(ref Free, zones * levels * 2);
            }
        }
    }

    [ThreadStatic] static Scratch? _scratch;

    /// <summary>Cuts nearer than this, in inches, are one: the shapes' own tolerance either side of a shared edge.</summary>
    const double OneCut = 1e-5;

    int Count => _floors.Length;

    /// <summary>The levels open at p: a floor (or the table) under the base's centre, and nothing of these groups met in height.</summary>
    public ulong Open(Point2 p, int mask)
    {
        if (!InBox(p)) return 0;
        var s = _scratch ??= new Scratch();
        Gather(s, p, p, mask, false);
        s.Size(1, Count);
        Zone(s, 0, 0.5, false);
        return s.Open[0];
    }

    /// <summary>The levels open to a base set down at p that stays there: as Open, but among another unit's models, where only their bases hold it (MoveSpace.Lands).</summary>
    public ulong Lands(Point2 p, int mask) => Open(p, (mask & MoveSpace.Bodies) == 0 ? mask : (mask & ~MoveSpace.Bodies) | Members);

    /// <summary>The levels a base on one of `from` at a stands on at b, gone straight there clear of these groups.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public ulong Walk(Point2 a, ulong from, Point2 b, int mask, bool fromStart = false)
    {
        if (!InBox(a) || !InBox(b)) return 0;
        var s = _scratch ??= new Scratch();
        if (!Gather(s, a, b, mask, fromStart, stops: true)) return 0;
        if (s.Decks.Count == 0 && s.Hills.Count == 0)
        {
            // Nothing but the table under the whole line.
            if ((from & 1) == 0) return 0;
            foreach (var o in s.Obstacles) if (Meets(o.Obstacle, 0, 0)) return 0;
            return 1;
        }
        var zones = Cut(s, a, b);
        return March(s, zones, a, b, from, mask, fromStart);
    }

    /// <summary>How much of a–b, from 0 to 1, a base on one of `from` at a goes straight along, clear of these groups.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public double Far(Point2 a, ulong from, Point2 b, int mask, bool fromStart)
    {
        if (!InBox(a)) return 0;
        if (!InBox(b))
        {
            // The table is convex: as far as it holds the base.
            double lo = 0, hi = 1;
            for (var k = 0; k < 30; k++) { var mid = (lo + hi) / 2; if (InBox(a + (b - a) * mid)) lo = mid; else hi = mid; }
            return lo * Far(a, from, a + (b - a) * lo, mask, fromStart);
        }
        var s = _scratch ??= new Scratch();
        Gather(s, a, b, mask, fromStart);
        var zones = Cut(s, a, b);
        if (March(s, zones, a, b, from, mask, fromStart) != 0) return 1;
        for (var i = 0; i < zones; i++) if (s.Alive[i] == 0) return i == 0 ? 0 : s.Cuts[i - 1];
        return 1;
    }

    /// <summary>The way Walk goes from one level at a to another at b, as points with the height the base rests at: a new one wherever that changes, two at one
    /// point for a step. The first is left out when `into` already ends there.</summary>
    public void Trace(Point2 a, ulong from, Point2 b, int to, int mask, bool fromStart, List<Point3> into)
    {
        var s = _scratch ??= new Scratch();
        Gather(s, a, b, mask, fromStart);
        var zones = Cut(s, a, b);
        March(s, zones, a, b, from, mask, fromStart);
        var levels = new int[zones];
        levels[^1] = to;
        for (var i = zones - 1; i > 0; i--)
        {
            var l = levels[i];
            var before = s.Alive[i - 1];
            if ((before >> l & 1) == 0 || !Steps(s, i, l))
                for (var rest = before; rest != 0; rest &= rest - 1)
                {
                    var m = BitOperations.TrailingZeroCount(rest);
                    if ((Cross(s, i, zones, a, b, 1UL << m) >> l & 1) != 0) { l = m; break; }
                }
            levels[i - 1] = l;
        }
        void Add(Point2 p, double z) { var at = new Point3(p.X, p.Y, z); if (into.Count == 0 || into[^1] != at) into.Add(at); }
        for (var i = 0; i < zones; i++)
        {
            var z = s.Heights[i * Count + levels[i]];
            var starts = a + (b - a) * (i == 0 ? 0 : s.Cuts[i - 1]);
            if (i > 0 && s.Heights[(i - 1) * Count + levels[i - 1]] is var last && last != z) { Add(starts, last); Add(starts, z); }
            else if (i == 0) Add(starts, z);
        }
        Add(b, s.Heights[(zones - 1) * Count + to]);
    }

    /// <summary>What the line a–b passes over, with the stretch of it each holds. `stops`: false as soon as something closes every level the line could be on.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    bool Gather(Scratch s, Point2 a, Point2 b, int mask, bool fromStart, bool stops = false)
    {
        s.Decks.Clear(); s.Hills.Clear(); s.Obstacles.Clear();
        var box = new Box(a, b);
        ulong passed = 1;
        foreach (var d in _decks)
        {
            if (box.Misses(d.Body) || Far(d.Body, a, b)) continue;
            passed |= 1UL << d.Level;
            var body = On(d.Body, a, b); var floor = On(d.Span, a, b);
            if (body == Span.None && floor == Span.None) continue;
            s.Decks.Add(new(d, On(d.Edge, a, b), floor, body));
        }
        foreach (var o in _obstacles)
        {
            if ((o.Group & mask) == 0 || box.Misses(o.Shape) || Far(o.Shape, a, b)) continue;
            if (o.StartInside && fromStart && HeadsOut(o.Shape, a, b)) continue;
            if (stops && (passed & ~o.Closes) == 0) { if (o.Shape.Blocks(a, b)) return false; continue; }
            if (o.Shape.Interval(a, b) is var (t0, t1)) s.Obstacles.Add(new(o, new(t0, t1)));
        }
        foreach (var h in _hills)
            if (!box.Misses(h.Shape) && !Far(h.Shape, a, b) && h.Shape.Interval(a, b) is var (t0, t1)) s.Hills.Add(new(h, new(t0, t1)));
        return true;
    }

    /// <summary>The box round a line: what lies outside it is not measured.</summary>
    readonly struct Box(Point2 a, Point2 b)
    {
        readonly double _x0 = Math.Min(a.X, b.X), _x1 = Math.Max(a.X, b.X), _y0 = Math.Min(a.Y, b.Y), _y1 = Math.Max(a.Y, b.Y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Misses(MoveShape s)
        {
            var (c, r) = (s.Centre, s.Bound + Tolerance.Distance);
            return c.X + r < _x0 || c.X - r > _x1 || c.Y + r < _y0 || c.Y - r > _y1;
        }
    }

    static Span On(MoveShape shape, Point2 a, Point2 b) => shape.Interval(a, b) is var (t0, t1) ? new(t0, t1) : Span.None;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static bool Far(MoveShape shape, Point2 a, Point2 b) => Outline.ClosestOnSegment(a, b, shape.Centre).DistanceTo(shape.Centre) > shape.Bound + Tolerance.Distance;

    static bool HeadsOut(MoveShape shape, Point2 from, Point2 to)
    {
        var d = to - from;
        var length = d.Length;
        if (length < 1e-12) return true;
        const double h = 1e-3;
        return shape.CoreSigned(from + d * (h / length)) - shape.CoreSigned(from) > 1e-9;
    }

    /// <summary>The cuts, ascending, and what lies between them read; how many zones there are.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    int Cut(Scratch s, Point2 a, Point2 b)
    {
        var cuts = s.Cuts;
        cuts.Clear();
        var length = a.DistanceTo(b);
        if (length < 1e-9) return 1;
        var one = OneCut / length;
        void Take(Span span)
        {
            if (span.T1 <= span.T0) return;
            if (span.T0 > one && span.T0 < 1 - one) cuts.Add(span.T0);
            if (span.T1 > one && span.T1 < 1 - one) cuts.Add(span.T1);
        }
        foreach (var d in s.Decks) { Take(d.Edge); Take(d.Floor); Take(d.Body); }
        foreach (var h in s.Hills) Take(h.Body);
        foreach (var o in s.Obstacles) Take(o.Body);
        cuts.Sort();
        var kept = 0;
        for (var i = 0; i < cuts.Count; i++)
            if (kept == 0 || cuts[i] - cuts[kept - 1] > one) cuts[kept++] = cuts[i];
        cuts.RemoveRange(kept, cuts.Count - kept);
        return kept + 1;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    ulong March(Scratch s, int zones, Point2 a, Point2 b, ulong from, int mask, bool fromStart)
    {
        s.Size(zones, Count);
        for (var i = 0; i < zones; i++)
        {
            double t0 = i == 0 ? 0 : s.Cuts[i - 1], t1 = i == zones - 1 ? 1 : s.Cuts[i];
            Zone(s, i, (t0 + t1) / 2, fromStart);
            if (i == 0) s.Alive[0] = from & s.Open[0];
            else
            {
                var alive = Cross(s, i, zones, a, b, s.Alive[i - 1]) & s.Open[i];
                for (var rest = alive & s.Alive[i - 1]; rest != 0; rest &= rest - 1)
                    if (BitOperations.TrailingZeroCount(rest) is var l && !Steps(s, i, l) && (Cross(s, i, zones, a, b, s.Alive[i - 1] & ~(1UL << l)) >> l & 1) == 0) alive &= ~(1UL << l);
                s.Alive[i] = alive;
            }
            if (s.Alive[i] == 0) return 0;
        }
        return s.Alive[zones - 1];
    }

    /// <summary>Staying on a level over a cut is a step no higher than the limit; off a Solid the base started on, any drop.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    bool Steps(Scratch s, int zone, int level)
    {
        int now = zone * Count + level, before = now - Count;
        return Math.Abs(s.Heights[now] - s.Heights[before]) <= _step || s.Free[now] || s.Free[before];
    }

    /// <summary>Between two cuts, at t: each level's height, whether it is open, and the levels of what it is too tall to go beneath there.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void Zone(Scratch s, int zone, double t, bool fromStart)
    {
        var row = zone * Count;
        ulong floor = 1, open = 0;
        foreach (var d in s.Decks)
            if (d.Floor.Has(t) || (fromStart && d.Deck.StartOn && d.Body.Has(t))) floor |= 1UL << d.Deck.Level;
        for (var l = 0; l < Count; l++)
        {
            var h = _floors[l];
            var free = false;
            foreach (var hill in s.Hills)
                if (hill.Hill.Level == l && hill.Hill.Top > h && hill.Body.Has(t)) (h, free) = (hill.Hill.Top, hill.Hill.Started);
            s.Heights[row + l] = h;
            s.Free[row + l] = free;
            s.BlockedBy[row + l] = 0;
            if ((floor >> l & 1) != 0 && Clear(s, row, l, h, t, fromStart)) open |= 1UL << l;
        }
        // A floor the body does not fit beneath is stepped up on where the base touches it, its centre not yet over it.
        foreach (var d in s.Decks)
        {
            var k = d.Deck.Level;
            if ((floor >> k & 1) != 0 || !d.Body.Has(t)) continue;
            for (var l = 0; l < Count; l++)
                if ((floor >> l & 1) != 0 && (s.BlockedBy[row + l] >> k & 1) != 0 && d.Deck.Top - s.Heights[row + l] <= _step && s.Heights[row + l] < d.Deck.Top)
                {
                    if (Clear(s, row, k, s.Heights[row + k], t, fromStart)) open |= 1UL << k;
                    break;
                }
        }
        s.Open[zone] = open;
    }

    /// <summary>Nothing on the line at t meets the body resting at h on the level; what it could step up on is noted (BlockedBy).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    bool Clear(Scratch s, int row, int level, double h, double t, bool fromStart)
    {
        var clear = true;
        foreach (var d in s.Decks)
            if (d.Body.Has(t) && !(fromStart && d.Deck.StartInside) && Overlap.IntervalsOverlap(h, h + _height, d.Deck.Bottom, d.Deck.Top))
            { s.BlockedBy[row + level] |= 1UL << d.Deck.Level; clear = false; }
        foreach (var hill in s.Hills)
            if (hill.Hill.Level != level && hill.Body.Has(t) && !(fromStart && hill.Hill.StartInside) && Overlap.IntervalsOverlap(h, h + _height, hill.Hill.Bottom, hill.Hill.Top))
            { s.BlockedBy[row + level] |= 1UL << hill.Hill.Level; clear = false; }
        if (!clear) return false;
        foreach (var o in s.Obstacles) if (o.Body.Has(t) && Meets(o.Obstacle, h, level)) return false;
        return true;
    }

    /// <summary>The levels a base on one of `on` before cut `zone` is on at the cut, having taken every step there is there.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    ulong Cross(Scratch s, int zone, int zones, Point2 a, Point2 b, ulong on)
    {
        if (Count == 1) return on;
        var t = s.Cuts[zone - 1];
        var one = 2 * OneCut / a.DistanceTo(b);
        var p = a + (b - a) * t;
        int before = (zone - 1) * Count, after = zone * Count;
        // Against what it does not fit beneath: open on one side of the cut, and on the other the level of what closes it.
        for (var from = on; from != 0; from &= from - 1)
        {
            var l = BitOperations.TrailingZeroCount(from);
            for (var up = s.BlockedBy[after + l] & s.Open[zone]; up != 0; up &= up - 1)
                if (BitOperations.TrailingZeroCount(up) is var k && Step(s.Heights[before + l], s.Heights[after + k]) && Foothold(p, l, k, s.Heights[before + l], s.Heights[after + k], null)) on |= 1UL << k;
            for (var rest = s.Open[zone]; rest != 0; rest &= rest - 1)
                if (BitOperations.TrailingZeroCount(rest) is var m && (s.BlockedBy[before + m] >> l & 1) != 0 && Step(s.Heights[before + l], s.Heights[after + m])
                    && Foothold(p, m, l, s.Heights[after + m], s.Heights[before + l], null)) on |= 1UL << m;
        }
        // Over an edge.
        for (var more = true; more;)
        {
            more = false;
            foreach (var d in s.Decks)
            {
                if (Math.Abs(d.Edge.T0 - t) > one && Math.Abs(d.Edge.T1 - t) > one || d.Edge == Span.None) continue;
                var k = d.Deck.Level;
                Point2 outward;
                var highK = Side(s, before, after, zone, k, out var kIs);
                if (!kIs || !IsEdge(d.Deck, p, outward = Outward(d.Deck, p))) continue;
                for (var l = 0; l < Count; l++)
                {
                    if (l == k || ((on >> l & 1) == 0) == ((on >> k & 1) == 0)) continue;
                    var low = Side(s, before, after, zone, l, out var lIs);
                    if (!lIs || low > highK + Tolerance.Distance || !Step(low, highK) || !Foothold(p, l, k, low, highK, outward) || !Room(s, t, low, highK)) continue;
                    on |= 1UL << l | 1UL << k;
                    more = true;
                }
            }
        }
        return on;
    }

    bool Step(double from, double to) => Math.Abs(from - to) <= _step;

    /// <summary>A level's height at a cut, from the side it is open on.</summary>
    double Side(Scratch s, int before, int after, int zone, int level, out bool open)
    {
        bool was = (s.Open[zone - 1] >> level & 1) != 0, now = (s.Open[zone] >> level & 1) != 0;
        open = was || now;
        return was && now ? Math.Max(s.Heights[before + level], s.Heights[after + level]) : s.Heights[(was ? before : after) + level];
    }

    /// <summary>The floor ends at p, on its outline: no other floor of its height carries on past it within the joint.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    bool IsEdge(Deck deck, Point2 p, Point2 outward)
    {
        var past = p + outward * (Levels.Joint / 2);
        foreach (var other in _decks)
            if (!ReferenceEquals(other, deck) && other.Level == deck.Level && Near(other.Span, past) && other.Span.Depth(past) <= Tolerance.Distance) return false;
        return true;
    }

    static Point2 Outward(Deck deck, Point2 p)
    {
        if (deck.Outline is CircleOutline c) { var d = p - c.Centre; return d.Length < 1e-9 ? new Point2(1, 0) : d * (1 / d.Length); }
        var v = ((PolygonOutline)deck.Outline).Vertices;
        var (best, most) = (new Point2(1, 0), double.NegativeInfinity);
        for (int i = 0, j = v.Count - 1; i < v.Count; j = i++)
        {
            var e = v[i] - v[j];
            if (e.Length < Tolerance.Distance) continue;
            var n = new Point2(e.Y, -e.X) * (1 / e.Length);
            if (n.Dot(p - v[j]) is var off && off > most) (best, most) = (n, off);
        }
        return best;
    }

    /// <summary>A step up from a raised floor, or down onto one, needs the base wholly on it: at the edge, or off it as far as beside it.</summary>
    bool Foothold(Point2 p, int lower, int upper, double low, double high, Point2? outward)
    {
        if (low > high) lower = upper;
        if (lower == 0 || Stands(p, lower)) return true;
        return outward is { } n && (Stands(p + n * (_across / 2), lower) || Stands(p + n * (_across + Margin), lower));
    }

    /// <summary>No wall, body or other floor stands between the two heights where the base climbs.</summary>
    bool Room(Scratch s, double t, double low, double high)
    {
        foreach (var o in s.Obstacles)
            if ((o.Obstacle.Group & (MoveSpace.Held | Members)) != 0 && o.Body.Has(t) && Overlap.IntervalsOverlap(low, high + _height, o.Obstacle.Bottom, o.Obstacle.Top)) return false;
        foreach (var d in s.Decks)
            if (d.Edge.Has(t) && d.Deck.Bottom > low - Tolerance.Distance && d.Deck.Top < high - Tolerance.Distance && Math.Abs(d.Edge.T0 - t) > 1e-7 && Math.Abs(d.Edge.T1 - t) > 1e-7) return false;
        return true;
    }
}
