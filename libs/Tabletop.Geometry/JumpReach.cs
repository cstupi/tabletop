namespace Tabletop.Geometry;

/// <summary>
/// A move with one placement in it (a rule that places the model "anywhere fully within" a distance partway through its move): a path of at most a
/// limit from the start to a landing, broken once by a jump that meets nothing between its ends. The ends of the shortest such path are the shortest
/// path's own (MoveSpace.Settle, from the start and back from the landing), so what is left to find is the jump between a corner u of the one and a
/// corner v of the other. Where neither end of the jump is held against an obstacle, u, the two ends and v lie on one line; else one end or both
/// stand at an obstacle's edge, and the edges are sampled every EdgeStep. A path found is a path there is; one that fits by less than the sampling
/// may be missed.
/// </summary>
internal static class JumpReach
{
    const double EdgeStep = 0.25;

    readonly record struct Corner(Point2 At, double Length, bool Start);

    /// <summary>Whether some landing is reached: round the difficult ground within `limit` (the landing of the jump clear of it too), or through it
    /// within `cap`, both walking lengths, the jump not counted.</summary>
    public static bool Any(PlacedModel start, IEnumerable<Point2> landings, double limit, double jump, IReadOnlyList<WorldVolume> impassable,
        IReadOnlyList<WorldVolume> difficult, double? cap, TableSize? table, IReadOnlyList<PlacedModel>? models, MoveUnits? units, IReadOnlyList<WorldVolume> surfaces)
    {
        var space = new MoveSpace(start, limit + jump + 1e-3, impassable, difficult, [], table, models, surfaces, units: units);
        if (space.Present == 0) return false;                                   // nothing in the way: a jump goes no farther than the straight line
        var slowed = cap is not null && (space.Present & MoveSpace.Difficult) != 0;
        (int Mask, double Limit)[] ways = slowed
            ? [(MoveSpace.Held | MoveSpace.Difficult, limit), (MoveSpace.Held, Math.Min(limit, cap!.Value))] : [(MoveSpace.Held, limit)];
        var searches = ways.Select(w => new Search(space, w.Mask, w.Limit, jump)).ToList();
        return landings.Any(at => searches.Any(s => s.Reaches(at)));
    }

    sealed class Search
    {
        readonly MoveSpace _space;
        readonly int _mask;
        readonly double _limit, _jump;
        readonly List<Corner> _out;
        /// <summary>The edge points a base can stand at, with the walk from the start to each (infinite where there is none).</summary>
        readonly Lazy<List<(Point2 At, double Walk)>> _edges;

        public Search(MoveSpace space, int mask, double limit, double jump)
        {
            (_space, _mask, _limit, _jump) = (space, mask, limit, jump);
            _out = [new Corner(space.Origin, 0, true), .. space.Settle(mask, limit).Corners.Select(c => new Corner(c.At, c.G, false))];
            _edges = new(() => Edges().Select(p => (p, Walk(_out, p, limit))).ToList());
        }

        public bool Reaches(Point2 landing)
        {
            if (_space.Origin.DistanceTo(landing) > _limit + _jump + Tolerance.Distance || _space.Blocked(landing, _mask)) return false;
            List<Corner> back = [new Corner(landing, 0, false), .. _space.Settle(_mask, _limit, landing).Corners.Select(c => new Corner(c.At, c.G, false))];
            return AlongOneLine(back) || AtAnEdge(back);
        }

        /// <summary>u, the jump and v on one line: how far u can walk toward v and v toward u, and the jump spans what is between.</summary>
        bool AlongOneLine(List<Corner> back)
        {
            foreach (var u in _out)
                foreach (var v in back)
                {
                    var across = u.At.DistanceTo(v.At);
                    if (u.Length + v.Length + Math.Max(0, across - _jump) > _limit + Tolerance.Distance) continue;
                    var from = _space.Reach(u.At, v.At, _mask, u.Start).DistanceTo(u.At);
                    var to = _space.Reach(v.At, u.At, _mask, false).DistanceTo(v.At);
                    if (across - from - to <= _jump) return true;
                }
            return false;
        }

        /// <summary>One end of the jump, or both, at an edge: the other end then lies at the jump's length toward a corner, or at an edge itself.</summary>
        bool AtAnEdge(List<Corner> back)
        {
            var landing = back[0].At;
            var takeoffs = _edges.Value.Where(e => e.Walk + Math.Max(0, e.At.DistanceTo(landing) - _jump) <= _limit + Tolerance.Distance).ToList();
            foreach (var (p, walked) in takeoffs)
                foreach (var v in back)
                {
                    var across = p.DistanceTo(v.At);
                    if (walked + v.Length + Math.Max(0, across - _jump) > _limit + Tolerance.Distance) continue;
                    var q = across <= _jump ? v.At : p + (v.At - p) * (_jump / across);
                    if (_space.Clear(q, v.At, _mask)) return true;
                }
            foreach (var (q, _) in _edges.Value)
            {
                // No walk to a point is shorter than the straight line to it, so most landings are left out before the walk on from them is measured.
                if (_space.Origin.DistanceTo(q) - _jump + q.DistanceTo(landing) > _limit + Tolerance.Distance) continue;
                var on = Walk(back, q, _limit);
                if (double.IsInfinity(on)) continue;
                foreach (var u in _out)
                {
                    var across = u.At.DistanceTo(q);
                    if (u.Length + on + Math.Max(0, across - _jump) > _limit + Tolerance.Distance) continue;
                    var p = across <= _jump ? u.At : q + (u.At - q) * (_jump / across);
                    if (p.Equals(u.At) || _space.Clear(u.At, p, _mask, u.Start)) return true;
                }
                foreach (var (p, walked) in takeoffs)
                    if (walked + on <= _limit + Tolerance.Distance && p.DistanceTo(q) <= _jump) return true;
            }
            return false;
        }

        double Walk(List<Corner> corners, Point2 to, double limit)
        {
            var best = double.PositiveInfinity;
            foreach (var c in corners)
            {
                var length = c.Length + c.At.DistanceTo(to);
                if (length < best && length <= limit + Tolerance.Distance && _space.Clear(c.At, to, _mask, c.Start)) best = length;
            }
            return best;
        }

        IEnumerable<Point2> Edges()
        {
            foreach (var o in _space.Obstacles.Where(o => (o.Group & _mask) != 0))
            {
                var ring = o.Shape.Ring(1e-3);
                for (var i = 0; i < ring.Count; i++)
                {
                    var (a, b) = (ring[i], ring[(i + 1) % ring.Count]);
                    var steps = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / EdgeStep));
                    for (var k = 0; k < steps; k++)
                    {
                        var p = a + (b - a) * ((double)k / steps);
                        if (_space.Origin.DistanceTo(p) <= _limit + _jump && !_space.Blocked(p, _mask)) yield return p;
                    }
                }
            }
        }
    }
}
