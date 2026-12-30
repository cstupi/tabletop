using System.Runtime.CompilerServices;

namespace Tabletop.Geometry;

/// <summary>
/// A reach with one jump in it (JumpTerms: Teleport, Ethereal). A move takes the first of these that gets there, each walking before it jumps:
/// round difficult and dangerous ground; round difficult ground; round dangerous ground, within the cap; any way within the cap. So the jump is spent
/// before the cap or a test is taken, and never where a clean walk will do. A move that jumps walks `Less` less; its jump counts toward neither
/// the walk nor the cap. Ground only a long walk makes dangerous (unstable) counts as dangerous for a move that jumps, whatever it walks.
/// </summary>
public sealed partial class MoveReach
{
    /// <summary>How far the move goes at most, the jump with it.</summary>
    public double Farthest => _up is { } up ? up.Farthest : _leap is { } leap ? Math.Max(Allowance, leap.Limit + leap.Terms.Within) : Allowance;

    /// <summary>Settles now what the jump's routes and area read, so no drag frame settles one; nothing without a jump.</summary>
    public void PrepareJump() { if (_up is { } up) up.PrepareJump(); else _leap?.Prepare(); }

    /// <summary>The whole area with the jump, in its four bands (BandAt): Clear is the walk's own (Bands), Jump what a jump alone adds at no cost, and
    /// Difficult and Dangerous what is left to them. `least` as Bands takes it.</summary>
    public MoveBands JumpBands(Func<Point2, double>? least = null) => JumpUnion([this], least is null ? null : [least]);

    /// <summary>Several models' whole areas as one (Union), those without a jump by their walk; with `share`, only the coarse cells' quarters Part modulo Parts.</summary>
    public static MoveBands JumpUnion(IReadOnlyList<MoveReach> reaches, IReadOnlyList<Func<Point2, double>?>? least = null, (int Part, int Parts)? share = null)
    {
        var live = Enumerable.Range(0, reaches.Count).Where(k => reaches[k].Farthest > Tolerance.Distance).ToArray();
        if (live.Length == 0) return new MoveBands([], [], [], []);
        var models = live.Select(k => reaches[k]).ToArray();
        var floors = live.Select(k => least?[k]).ToArray();
        foreach (var m in models) { m.PrepareBands(); m.PrepareJump(); }
        var min = new Point2(models.Min(m => m.Origin.X - m.Farthest), models.Min(m => m.Origin.Y - m.Farthest));
        var max = new Point2(models.Max(m => m.Origin.X + m.Farthest), models.Max(m => m.Origin.Y + m.Farthest));
        var fine = ReachMesh.Fine(models.Max(m => m.Farthest));
        var deep = ReachMesh.Deep(fine);
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        void Values(Point2 p, Span<double> into)
        {
            Span<double> straight = stackalloc double[models.Length];
            Span<int> order = stackalloc int[models.Length];
            Span<double> one = stackalloc double[4];
            for (var k = 0; k < models.Length; k++) { order[k] = k; straight[k] = models[k].Origin.DistanceTo(p) - models[k].Farthest; }
            straight.Sort(order);
            into.Fill(deep);
            for (var n = 0; n < models.Length; n++)
            {
                var worst = Math.Max(Math.Max(into[0], into[1]), Math.Max(into[2], into[3]));
                if (straight[n] >= worst) break;
                models[order[n]].FourBands(p, floors[order[n]], worst, one);
                for (var b = 0; b < 4; b++) into[b] = Math.Min(into[b], one[b]);
            }
            for (var b = 0; b < 4; b++) into[b] = Math.Max(into[b], -deep);
        }
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        MoveSpace.Cover Cover(Point2 centre, double half)
        {
            var covered = true;
            foreach (var m in models)
                switch (m._up?.Space.Straddles(centre, half, m._floor) ?? m._space.Straddles(centre, half, MoveSpace.Held | MoveSpace.Difficult | MoveSpace.Dangerous | MoveSpace.Unstable, MoveSpace.Walls))
                {
                    case MoveSpace.Cover.Edge: return MoveSpace.Cover.Edge;
                    case MoveSpace.Cover.Free: covered = false; break;
                }
            return covered ? MoveSpace.Cover.Covered : MoveSpace.Cover.Free;
        }
        var bands = ReachMesh.Build(models[0].Origin, min, max, fine, 4, Values, Cover, share);
        return new MoveBands(bands[0], bands[1], bands[2], bands[3]);
    }

    /// <summary>The four bands' fields at a point, each at most zero inside it: four nested levels (a clean walk; a clean way with the jump; round danger;
    /// reached at all), a band one less the one inside it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void FourBands(Point2 p, Func<Point2, double>? least, double enough, Span<double> into)
    {
        if (_up is { } up)
        {
            var (r1, i1, j1, c1) = up.Four(p, least, _floor);
            into[0] = Finite(c1); into[1] = Finite(Math.Max(i1, -j1)); into[2] = Finite(Math.Max(r1, -i1)); into[3] = Finite(Math.Max(j1, -c1));
            return;
        }
        var (r, i, c) = Nested(p, least);
        var j = c;
        if (_leap is { } leap)
        {
            var floor = least is null ? double.NegativeInfinity : least(p) - Origin.DistanceTo(p);
            // Where a clean walk gets there the jump's value is read by no band: Jump is outside by c, and the others lie outside both.
            if (c > Math.Max(0, floor)) j = Math.Max(floor, Math.Min(c, leap.Clean(p)));
            if (j > floor) { i = Math.Max(floor, Math.Min(Math.Min(i, j), j > Tolerance.Distance ? leap.Round(p) : i)); r = Math.Max(floor, Math.Min(Math.Min(r, i), j > Tolerance.Distance ? leap.Any(p) : r)); }
            else i = r = j;
        }
        into[0] = Finite(c);
        into[1] = Finite(Math.Max(i, -j));
        into[2] = Finite(Math.Max(r, -i));
        into[3] = Finite(Math.Max(j, -c));
    }

    /// <summary>The fields of the ways with the jump in them, each settled on first use, from any thread.</summary>
    sealed class Leap
    {
        readonly MoveReach _reach;
        readonly MoveSpace _space;
        readonly double _cap;
        /// <summary>In the order a move takes them: clean; round difficult ground; round dangerous ground within the cap; any way within it. Those that
        /// avoid nothing more than the one after them are the same field.</summary>
        readonly Lazy<JumpField> _clean, _roundDifficult, _roundDanger, _any;
        readonly int _difficult, _danger;
        readonly Lazy<MoveSpace[]> _walked;                // JumpTerms.Walked, each unit's models alone

        public JumpTerms Terms { get; }
        /// <summary>The most a move that jumps walks.</summary>
        public double Limit { get; }

        public Leap(MoveReach reach, JumpTerms terms, bool capBinds, PlacedModel start, IReadOnlyList<WorldVolume>? surfaces)
        {
            _walked = new(() => [.. (terms.Walked ?? []).Select(u => new MoveSpace(start, reach.Allowance + terms.Within, [], [], [], null, u, surfaces))]);
            (_reach, _space, Terms) = (reach, reach._space, terms);
            Limit = Math.Max(0, reach.Allowance - terms.Less);
            _cap = capBinds ? Math.Min(Limit, reach._capLimit) : Limit;
            _difficult = capBinds ? MoveSpace.Difficult : 0;
            _danger = _space.Present & (MoveSpace.Dangerous | MoveSpace.Unstable);
            Lazy<JumpField> Of(int avoid, double limit) => new(() => new JumpField(_space, reach.FieldOf(MoveSpace.Held | avoid, reach.Allowance), MoveSpace.Held | avoid, limit, terms.Within));
            _any = Of(0, _cap);
            _roundDanger = _danger == 0 ? _any : Of(_danger, _cap);
            _roundDifficult = _difficult == 0 ? _any : Of(_difficult, Limit);
            _clean = _danger == 0 ? _roundDifficult : _difficult == 0 ? _roundDanger : Of(_difficult | _danger, Limit);
        }

        public void Prepare()
        {
            _ = _clean.Value; _ = _roundDifficult.Value; _ = _roundDanger.Value; _ = _any.Value;
        }

        static double Over(Lazy<JumpField> field, Point2 p) => field.Value.Walk(p, field.Value.Limit + Beyond) - field.Value.Limit;

        /// <summary>How far past what it may walk each way with the jump is, at most zero where one gets there.</summary>
        public double Clean(Point2 p) => Over(_clean, p);
        public double Round(Point2 p) => ReferenceEquals(_roundDanger, _clean) ? double.PositiveInfinity : Over(_roundDanger, p);
        public double Any(Point2 p)
        {
            var any = ReferenceEquals(_any, _roundDanger) ? double.PositiveInfinity : Over(_any, p);
            return ReferenceEquals(_roundDifficult, _clean) || ReferenceEquals(_roundDifficult, _any) ? any : Math.Min(any, Over(_roundDifficult, p));
        }

        public bool Reaches(Point2 p, double? cap)
        {
            if (cap is { } c) return _any.Value.Walk(p, Math.Min(_cap, c)) <= Math.Min(_cap, c) + Tolerance.Distance;
            return Over(_roundDifficult, p) <= Tolerance.Distance || (!ReferenceEquals(_any, _roundDifficult) && Over(_any, p) <= Tolerance.Distance);
        }

        public MoveBand? BandAt(Point2 p)
        {
            var walk = _reach.Excess(p) <= Tolerance.Distance;
            var levels = _reach._levels.Value;
            if (walk && levels.Clear(p) <= Tolerance.Distance) return MoveBand.Clear;
            if (Clean(p) <= Tolerance.Distance) return MoveBand.Jump;
            if ((walk && levels.Inner(p) <= Tolerance.Distance) || Round(p) <= Tolerance.Distance) return MoveBand.Difficult;
            return walk || Any(p) <= Tolerance.Distance ? MoveBand.Dangerous : null;
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public Point2 Clamp(Point2 target, double? cap)
        {
            if (_reach.Reaches(target, cap)) return target;
            (Point2 At, double Gap)? best = null;
            void Nearer((Point2 At, double Gap)? found) { if (found is { } f && (best is not { } b || f.Gap < b.Gap)) best = f; }
            var held = cap is { } c ? Math.Min(_reach.Allowance, c) : _reach._capLimit;
            // A walk alone comes no nearer: a jump over its last `Within` inches, straight, goes as far for no more walking, `Less` being no more than that.
            Nearer(_any.Value.Nearest(target, Math.Min(_cap, held)));
            if (cap is null && !ReferenceEquals(_roundDifficult, _any)) Nearer(_roundDifficult.Value.Nearest(target, Limit, best?.Gap ?? double.PositiveInfinity));
            return best?.At ?? _reach.Origin;
        }

        /// <summary>The way a move takes (the class' order); `capped`: the unit is held to the cap, and its walk judged by the shortest.</summary>
        public MovePath Route(Point2 to, bool capped)
        {
            if (capped)
            {
                // Not _cap: that is the whole Limit for a model with no difficult ground in its own reach.
                var (walk, jump) = (_reach._held, Math.Min(Limit, _reach._held));
                return Walked(0, walk, to) ?? Jumped(_roundDanger, jump, to) ?? Jumped(_any, jump, to) ?? _reach.Shortest(to);
            }
            var difficult = _reach._avoiding is null ? 0 : MoveSpace.Difficult;
            return Clean(difficult, _reach.Allowance, to) ?? Jumped(_clean, Limit, to)
                ?? Walked(difficult, _reach.Allowance, to) ?? Jumped(_roundDifficult, Limit, to)
                ?? Clean(0, _reach._capLimit, to) ?? Jumped(_roundDanger, _cap, to)
                ?? Walked(0, _reach._capLimit, to) ?? Jumped(_any, _cap, to) ?? _reach.Shortest(to);
        }

        /// <summary>A walk round what is dangerous to it: unstable ground only to one longer than UnstableOver.</summary>
        MovePath? Clean(int difficult, double limit, Point2 to)
        {
            if ((_danger & MoveSpace.Unstable) != 0 && Walked(difficult | (_danger & MoveSpace.Dangerous), limit, to) is { } path
                && (path.Distance <= _reach._unstableOver + Tolerance.Distance || _space.Touched(path.Points, MoveSpace.Unstable).Count == 0)) return path;
            return Walked(difficult | _danger, limit, to);
        }

        MovePath? Walked(int avoid, double limit, Point2 to) =>
            _reach.FieldOf(MoveSpace.Held | avoid, _reach.Allowance).Path(to) is { } walk && walk.Length <= limit + Tolerance.Distance
                ? new MovePath(walk.Path, walk.Length, _reach.Enters(walk.Path)) : null;

        /// <summary>A way with the jump in it. One round difficult ground enters none, as the walk's (RouteRound); else what it walks, and where it
        /// lands, says: not where it stands when the jump comes first, which goes out over that ground as over any.</summary>
        MovePath? Jumped(Lazy<JumpField> field, double limit, Point2 to)
        {
            if (field.Value.Route(to, limit, _walked.Value) is not var (path, jump, walk)) return null;
            var round = _difficult != 0 && (ReferenceEquals(field, _clean) || ReferenceEquals(field, _roundDifficult));
            return new MovePath(path, walk, !round && ((jump > 0 && _reach.Enters(path.GetRange(0, jump + 1))) || _reach.Enters(path.GetRange(jump + 1, path.Count - jump - 1))), jump);
        }
    }
}
