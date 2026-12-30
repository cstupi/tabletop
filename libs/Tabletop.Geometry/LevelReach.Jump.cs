namespace Tabletop.Geometry;

/// <summary>The ways with a jump in them, in MoveReach.Leap's order and with its limits.</summary>
internal sealed partial class LevelReach
{
    readonly Leap? _leap;

    public double Farthest => _leap is { } leap ? Math.Max(Allowance, leap.Limit + leap.Within) : Allowance;

    public void PrepareJump() => _leap?.Prepare();

    /// <summary>MoveReach.FourBands.</summary>
    public (double R, double I, double J, double C) Four(Point2 p, Func<Point2, double>? least, int? only)
    {
        var (r, i, c) = Nested(p, least, double.PositiveInfinity, only);
        var j = c;
        if (_leap is not { } leap) return (r, i, j, c);
        var ends = Landings(p, null);
        if (only is { } l) ends &= 1UL << l;
        var floor = least is null ? double.NegativeInfinity : least(p) - Origin.DistanceTo(p);
        if (c > Math.Max(0, floor)) j = Math.Max(floor, Math.Min(c, leap.Clean(p, ends)));
        if (j <= floor) return (j, j, j, c);
        if (j > Tolerance.Distance) (i, r) = (Math.Min(i, leap.Round(p, ends)), Math.Min(r, leap.Any(p, ends)));
        i = Math.Max(floor, Math.Min(i, j));
        return (Math.Max(floor, Math.Min(r, i)), i, j, c);
    }

    sealed class Leap
    {
        readonly LevelReach _reach;
        readonly double _cap;
        readonly int _difficult, _danger;
        readonly Lazy<LevelJump> _clean, _roundDifficult, _roundDanger, _any;

        public double Within { get; }
        public double Limit { get; }

        public Leap(LevelReach reach, JumpTerms terms)
        {
            (_reach, Within) = (reach, terms.Within);
            Limit = Math.Max(0, reach.Allowance - terms.Less);
            _cap = reach.Capped ? Math.Min(Limit, reach._capLimit) : Limit;
            _difficult = reach.Capped ? MoveSpace.Difficult : 0;
            _danger = reach._space.Present & (MoveSpace.Dangerous | MoveSpace.Unstable);
            Lazy<LevelJump> Of(int avoid, double limit) => new(() => new LevelJump(reach._space, reach.FieldOf(avoid, reach.Allowance), MoveSpace.Held | avoid, limit, terms.Within));
            _any = Of(0, _cap);
            _roundDanger = _danger == 0 ? _any : Of(_danger, _cap);
            _roundDifficult = _difficult == 0 ? _any : Of(_difficult, Limit);
            _clean = _danger == 0 ? _roundDifficult : _difficult == 0 ? _roundDanger : Of(_difficult | _danger, Limit);
        }

        public void Prepare() { _ = _clean.Value; _ = _roundDifficult.Value; _ = _roundDanger.Value; _ = _any.Value; }

        static double Over(Lazy<LevelJump> field, Point2 p, ulong ends) => field.Value.Walk(p, ends, field.Value.Limit + Beyond) - field.Value.Limit;

        public double Clean(Point2 p, ulong ends) => Over(_clean, p, ends);
        public double Round(Point2 p, ulong ends) => Over(_roundDanger, p, ends);
        public double Any(Point2 p, ulong ends) => Math.Min(Over(_any, p, ends), Over(_roundDifficult, p, ends));

        public bool Reaches(Point2 p, ulong ends, double? cap) => cap is { } c
            ? Math.Min(_cap, c) is var most && _any.Value.Walk(p, ends, most) <= most + Tolerance.Distance
            : Any(p, ends) <= Tolerance.Distance;

        public MoveBand? BandAt(Point2 p, ulong ends, ulong lands)
        {
            var (clear, inner) = _reach._bands.Value;
            var walk = _reach.Excess(p, ends) <= Tolerance.Distance;
            if (walk && _reach.Least(clear, p, ends) <= Tolerance.Distance) return MoveBand.Clear;
            if (Clean(p, lands) <= Tolerance.Distance) return MoveBand.Jump;
            if ((walk && _reach.Least(inner, p, ends) <= Tolerance.Distance) || Round(p, lands) <= Tolerance.Distance) return MoveBand.Difficult;
            return walk || Any(p, lands) <= Tolerance.Distance ? MoveBand.Dangerous : null;
        }

        public IEnumerable<(Point2 From, double Left)> Sources(double? cap)
        {
            var any = _any.Value.Sources(cap is { } c ? Math.Min(_cap, c) : _cap);
            return cap is null && !ReferenceEquals(_any, _roundDifficult) ? any.Concat(_roundDifficult.Value.Sources(Limit)) : any;
        }

        public MovePath Route(Point2 to, ulong ends, ulong lands, bool capped, double? level)
        {
            if (capped)
            {
                var (walk, jump) = (_reach._held, Math.Min(Limit, _reach._held));
                return Walked(0, walk) ?? Jumped(_roundDanger, jump) ?? Jumped(_any, jump) ?? _reach.Shortest(to, ends, level);
            }
            return Clean(_difficult, _reach.Allowance) ?? Jumped(_clean, Limit) ?? Walked(_difficult, _reach.Allowance) ?? Jumped(_roundDifficult, Limit)
                ?? Clean(0, _reach._capLimit) ?? Jumped(_roundDanger, _cap) ?? Walked(0, _reach._capLimit) ?? Jumped(_any, _cap) ?? _reach.Shortest(to, ends, level);

            // A walk round what is dangerous to it: unstable ground only to one longer than UnstableOver.
            MovePath? Clean(int difficult, double limit)
            {
                if ((_danger & MoveSpace.Unstable) != 0 && Walked(difficult | (_danger & MoveSpace.Dangerous), limit) is { } path
                    && (path.Distance <= _reach._unstableOver + Tolerance.Distance || _reach._space.Touched(path.Track!, MoveSpace.Unstable).Count == 0)) return path;
                return Walked(difficult | _danger, limit);
            }
            MovePath? Walked(int avoid, double limit) =>
                _reach.FieldOf(avoid, _reach.Allowance).Path(to, ends) is { } walk && walk.Length <= limit + Tolerance.Distance ? Path(walk, _reach.Enters(walk)) : null;
            MovePath? Jumped(Lazy<LevelJump> field, double limit)
            {
                if (field.Value.Route(to, lands, limit) is not { } way) return null;
                return way with { EntersDifficult = _reach.Capped && _reach._space.Touched(way.Track!, MoveSpace.Difficult).Count > 0 };
            }
        }
    }
}
