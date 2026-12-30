namespace Tabletop.Geometry;

/// <summary>
/// What one move may do, as the move rules judge each model's: its allowance along the path its base takes round the impassable volumes and the
/// standing models (none when it passes models), the difficult volumes and their cap (held over the whole unit once one path enters, as p.11
/// holds it), the table, a landing on no other base and in no landing volume, and the unit's coherency after it (a chain within `Chain`, or
/// `Elevated` between models at different heights, every model within `Spread` of the rest). `Steep` volumes are difficult for a model whose move
/// starts outside them (Movement.SteepEntering). `ContactVertical`, when set, holds a contact landing to that height from the target's base, the
/// landing resting on its open surface nearest the target's level (Collision.RestNear); null judges contact in plan. `Units`, the standing models'
/// units (MoveUnits: Of runs over Standing): each path goes round every other unit's perimeter, and the contact paths too. `Jumps`, by model: the jump
/// its move may have in it. `Slowed`, by model: the inches it walks less than the allowance. `Climb`: what a move may climb where terrain with levels is in reach (its
/// `To` is not read): each landing is then on a level the model's own move gets to.
/// </summary>
public sealed record FormationTerms(double Allowance, IReadOnlyList<WorldVolume> Impassable, IReadOnlyList<WorldVolume> Difficult, double? DifficultCap,
    IReadOnlyList<WorldVolume> Landing, IReadOnlyList<WorldVolume> Volumes, TableSize Table, IReadOnlyList<PlacedModel> Standing, bool PassesModels,
    double Chain, double Elevated, double Spread, IReadOnlyList<WorldVolume>? Steep = null,
    IReadOnlyList<PlacedModel>? Apart = null, double Separation = 0, double? ContactVertical = null, MoveUnits? Units = null,
    IReadOnlyDictionary<Guid, JumpTerms>? Jumps = null, IReadOnlyDictionary<Guid, double>? Slowed = null, Climb? Climb = null);

/// <summary>
/// A unit moved together: one model to a chosen landing and the rest formed up on it. Deterministic, so whoever asks gets the same answer: the
/// game server asks whether a charge could have reached base contact in coherency (p.9 "or as close as possible, whilst still maintaining unit
/// coherency"), and the simulator's policy moves that way.
/// </summary>
public static class UnitFormation
{
    /// <summary>How far short of touching a trial landing stands, so a rest and float noise never read it as on the base it touches.</summary>
    public const double ContactGap = 0.05;

    /// <summary>The gaps a following model tries beside one already placed, inside the 1" chain.</summary>
    static readonly double[] Gaps = [0.3, 0.7];

    /// <summary>How many lead landings InContact forms up on before it gives up: bounded work for a crowd.</summary>
    const int Attempts = 8;

    /// <summary>
    /// The unit (`unit`, every model on the table, in order) with one model in base contact with a `targets` model and every model's move within
    /// the terms, or null when the attempts find none. Leads are tried nearest a target first, each at the first trial landing in contact
    /// (Movement.ContactPoints, ContactGap clear) its own move reaches, against each target nearest first, up to `Attempts` landings; each is
    /// formed up on (Follow). `members` are the unit's models that do not move, held where they stand for coherency. With `ContactVertical` the
    /// lead rests on its open surface nearest the target's level, and a landing whose rest is farther than that from the target's base is no
    /// contact. Each landing is given with the height it rests at.
    /// </summary>
    public static IReadOnlyDictionary<Guid, Point3>? InContact(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyList<PlacedModel> members,
        IReadOnlyList<PlacedModel> targets, FormationTerms t) => InContact(unit, members, targets, t, new Paths(t, unit));

    /// <summary>
    /// InContact with as many models at the targets as this search brings there: the lead InContact finds, then each other model, nearest a target first, at the
    /// nearest free landing in base contact with a target that keeps it in the chain, else beside a model already placed as near a target as it gets. InContact's own
    /// formation when the crowd breaks a term, null when that is.
    /// </summary>
    public static IReadOnlyDictionary<Guid, Point3>? Engaged(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyList<PlacedModel> members,
        IReadOnlyList<PlacedModel> targets, FormationTerms t)
    {
        var paths = new Paths(t, unit);
        var formed = InContact(unit, members, targets, t, paths);
        if (formed is null || unit.Count == 1) return formed;
        double Off(Point2 at) => targets.Min(x => x.Placement.Position.Horizontal.DistanceTo(at) - x.Body.Reach());
        var touching = unit.Where(u => targets.Any(x => Distance.EdgeToEdge(At(u.Start, formed[u.Id]), x) <= 2 * ContactGap)).ToList();
        if (touching.Count == 0) return formed;
        var lead = touching[0];
        var beside = formed[lead.Id].Z;
        var result = new Dictionary<Guid, Point3> { [lead.Id] = formed[lead.Id] };
        var placed = new List<PlacedModel> { At(lead.Start, formed[lead.Id]) };
        foreach (var (id, from) in unit.Where(u => u.Id != lead.Id).OrderBy(u => Off(u.Start.Placement.Position.Horizontal)))
        {
            var here = from.Placement.Position.Horizontal;
            var far = paths.Farthest(from) + Tolerance.Distance;
            bool Joins(Point2 p) => At(from, new Point3(p.X, p.Y, 0)) is var there && placed.Concat(members).Any(o => Distance.EdgeToEdge(there, o) <= t.Chain - Tolerance.Distance);
            var at = targets.SelectMany(x => Movement.Contacts(from, x, ContactGap, 16)).Where(p => here.DistanceTo(p) <= far && Joins(p)).OrderBy(here.DistanceTo)
                .Concat(placed.SelectMany(o => Movement.Contacts(from, o, ContactGap, 16)).Append(here).Where(p => here.DistanceTo(p) <= far).OrderBy(Off))
                .Select(p => (Point2?)p).FirstOrDefault(p => Fits(from, p!.Value, t, placed, paths, beside: beside));
            if (at is not { } to) return formed;
            var rest = Rest(from, to, t, paths, beside: beside);
            placed.Add(rest);
            result[id] = new Point3(to.X, to.Y, rest.Bottom());
        }
        return Coherency.Check([.. placed, .. members], t.Chain, t.Elevated, t.Spread).Coherent && WithinCap(unit, id => result[id], t, paths) ? result : formed;
    }

    static PlacedModel At(PlacedModel start, Point3 to) => start with { Placement = start.Placement with { Position = to } };

    static IReadOnlyDictionary<Guid, Point3>? InContact(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyList<PlacedModel> members,
        IReadOnlyList<PlacedModel> targets, FormationTerms t, Paths paths)
    {
        var tries = 0;
        foreach (var lead in unit.OrderBy(u => targets.Min(x => Distance.EdgeToEdge(u.Start, x))))
            foreach (var target in targets.OrderBy(x => Distance.EdgeToEdge(lead.Start, x)))
            {
                if (paths.Jump(lead.Start) is not null || paths.Climbs(lead.Start) ? Distance.EdgeToEdge(lead.Start, target) > paths.Farthest(lead.Start) + Tolerance.Distance
                    : Movement.ContactDistance(lead.Start, target, paths.Allowance(lead.Start), t.Impassable, t.Table, Models(t), Units(t), t.Volumes) is null) continue;
                double? level = t.ContactVertical is null ? null : target.Bottom();
                foreach (var at in Movement.Contacts(lead.Start, target, ContactGap))
                {
                    if (t.ContactVertical is { } reach && Math.Abs(Rest(lead.Start, at, t, paths, level, target.Bottom()).Bottom() - target.Bottom()) > reach + Tolerance.Distance) continue;
                    if (!Fits(lead.Start, at, t, [], paths, level, target.Bottom())) continue;
                    if (Follow(unit, members, lead.Id, at, t, paths, leadLevel: level, beside: target.Bottom()) is { } formed) return formed;
                    if (++tries >= Attempts) return null;
                    break;
                }
            }
        return null;
    }

    /// <summary>
    /// The lead at `leadAt`, and each other model in order at the first landing its move reaches: its start moved as the lead moved, else beside a
    /// model already placed (the newest first) or a standing member, at each of Gaps on 16 bearings (Movement.ContactPoints, the side facing the
    /// model first). Null when a model has nowhere, the unit is out of coherency, or the difficult cap over the unit is broken. The lead rests on
    /// its open surface nearest `leadLevel` (the highest when null), every other model on its highest.
    /// </summary>
    public static IReadOnlyDictionary<Guid, Point3>? Follow(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyList<PlacedModel> members, Guid lead,
        Point2 leadAt, FormationTerms t, double? leadLevel = null) => Follow(unit, members, lead, leadAt, t, new Paths(t, unit), leadLevel, leadLevel);

    static IReadOnlyDictionary<Guid, Point3>? Follow(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyList<PlacedModel> members, Guid lead,
        Point2 leadAt, FormationTerms t, Paths paths, double? leadLevel, double? beside)
    {
        var start = unit.Single(u => u.Id == lead).Start;
        var shift = leadAt - start.Placement.Position.Horizontal;
        var result = new Dictionary<Guid, Point2> { [lead] = leadAt };
        var placed = new List<PlacedModel> { Rest(start, leadAt, t, paths, leadLevel, beside) };
        beside = placed[0].Bottom();
        foreach (var (id, from) in unit.Where(u => u.Id != lead))
        {
            var moved = from.Placement.Position.Horizontal + shift;
            Point2? at = Fits(from, moved, t, placed, paths, beside: beside) ? moved : null;
            at ??= ((IEnumerable<PlacedModel>)placed).Reverse().Concat(members)
                .SelectMany(o => Gaps.SelectMany(gap => Movement.Contacts(from, o, gap, 16)))
                .Select(p => (Point2?)p).FirstOrDefault(p => Fits(from, p!.Value, t, placed, paths, beside: beside));
            if (at is not { } there) return null;
            result[id] = there;
            placed.Add(Rest(from, there, t, paths, beside: beside));
        }
        if (!Coherency.Check([.. placed, .. members], t.Chain, t.Elevated, t.Spread).Coherent) return null;
        var rests = placed.Zip(unit.Where(u => u.Id != lead).Select(u => u.Id).Prepend(lead)).ToDictionary(x => x.Second, x => x.First.Bottom());
        var landed = result.ToDictionary(kv => kv.Key, kv => new Point3(kv.Value.X, kv.Value.Y, rests[kv.Key]));
        return WithinCap(unit, id => landed[id], t, paths) ? landed : null;
    }

    /// <summary>The difficult cap holds over the whole unit once one model's way enters difficult ground.</summary>
    static bool WithinCap(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, Func<Guid, Point3> to, FormationTerms t, Paths paths)
    {
        if (t.DifficultCap is { } cap && cap < t.Allowance)
        {
            var enters = unit.Select(u => paths.Holds(u.Start, to(u.Id), cap)?.Enters ?? Path(u.Start, to(u.Id).Horizontal, t, paths.Allowance(u.Start), t.Difficult, cap, t.Steep).EntersDifficult).ToList();
            if (enters.Any(e => e) && unit.Any(u => !(paths.Holds(u.Start, to(u.Id), cap)?.Within
                    ?? Path(u.Start, to(u.Id).Horizontal, t, cap, [], null, null).Distance <= cap + Tolerance.Distance))) return false;
        }
        return true;
    }

    /// <summary>The body at a point, rested on its highest surface there, or with a `level` on its open surface nearest it (Collision.RestNear),
    /// over the volumes that can be under it (Paths.Under). A move over terrain with levels ends on the level it gets to nearest `beside`, else its own height.</summary>
    static PlacedModel Rest(PlacedModel start, Point2 at, FormationTerms t, Paths paths, double? level = null, double? beside = null)
    {
        if (paths.Climbs(start)) return At(start, new Point3(at.X, at.Y, paths.Height(start, at, beside ?? start.Bottom()) ?? start.Bottom()));
        var there = start with { Placement = start.Placement with { Position = new Point3(at.X, at.Y, 0) } };
        var under = paths.Under(there);
        var z = level is { } l ? Collision.RestNear(there, under, l) : Levels.StandAt(there, under);
        return there with { Placement = there.Placement with { Position = new Point3(at.X, at.Y, z) } };
    }

    static MoveCheck Path(PlacedModel start, Point2 to, FormationTerms t, double allowance, IReadOnlyList<WorldVolume> difficult, double? cap, IReadOnlyList<WorldVolume>? steep) =>
        Movement.Check(start, to, allowance, t.Impassable, difficult, cap, t.Table, Models(t), t.Volumes, steep: steep, units: Units(t));

    /// <summary>The standing models a path goes round, and their units: none when the move passes models.</summary>
    static IReadOnlyList<PlacedModel>? Models(FormationTerms t) => t.PassesModels ? null : t.Standing;
    static MoveUnits? Units(FormationTerms t) => t.PassesModels ? null : t.Units;

    /// <summary>One model's landing: on no standing or placed base, in no landing volume, on a path within the allowance (and cap) that goes round
    /// what it may not pass and stays on the table.</summary>
    static bool Fits(PlacedModel start, Point2 at, FormationTerms t, IReadOnlyList<PlacedModel> placed, Paths paths, double? level = null, double? beside = null)
    {
        if (paths.Climbs(start) && paths.Height(start, at, beside ?? start.Bottom()) is null) return false;
        var landed = Rest(start, at, t, paths, level, beside);
        if (t.Standing.Any(o => Overlap.BasesFacing(landed, o)) || placed.Any(o => Overlap.BasesFacing(landed, o))) return false;
        if (t.Apart is { } apart && apart.Any(o => Distance.BodyToBody(landed, o) < t.Separation - 1e-6)) return false;   // other units' models a landing keeps Separation from
        if (paths.InLanding(landed, at) || !Levels.Supported(landed, t.Volumes)) return false;
        return paths.Climbs(start) || paths.Of(start).Fits(at);
    }

    /// <summary>
    /// The unit back in coherency by this move (p.7: a model out of coherency "must use an action so that the model gets back into coherency"):
    /// the models of one of its chains where they stand (the largest that does), and each model outside it at the first landing its own move reaches beside a model
    /// already in the chain (nearest first, at each of Gaps on 16 bearings). `unit` are the models that may move, `members` the unit's models
    /// that do not. Null when for every chain a model outside it does not move or has no such landing: this search finds none, which is not proof that
    /// none exists. A unit already in coherency is returned as it stands.
    /// </summary>
    public static IReadOnlyDictionary<Guid, Point2>? Regroup(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyList<PlacedModel> members, FormationTerms t)
    {
        var paths = new Paths(t, unit);
        IReadOnlyList<PlacedModel> all = [.. unit.Select(u => u.Start), .. members];
        return Coherency.OutOfEach(all, t.Chain, t.Elevated, t.Spread).Select(o => RegroupedOn(unit, members, o.ToHashSet(), t, paths)).FirstOrDefault(r => r is not null);
    }

    /// <summary>Regroup with the models not listed (by index, the moving ones first) where they stand.</summary>
    static Dictionary<Guid, Point2>? RegroupedOn(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyList<PlacedModel> members, HashSet<int> outOf, FormationTerms t, Paths paths)
    {
        if (outOf.Any(i => i >= unit.Count)) return null;
        var result = new Dictionary<Guid, Point2>();
        var chain = new List<PlacedModel>(members);
        for (var i = 0; i < unit.Count; i++)
            if (!outOf.Contains(i)) { result[unit[i].Id] = unit[i].Start.Placement.Position.Horizontal; chain.Add(unit[i].Start); }
        if (chain.Count == 0) return null;
        foreach (var (id, from) in outOf.Order().Select(i => unit[i]).OrderBy(u => chain.Min(o => Distance.EdgeToEdge(u.Start, o))))
        {
            var here = from.Placement.Position.Horizontal;
            var far = paths.Farthest(from);
            (Point2 At, double Beside)? at = chain.OrderBy(o => Distance.EdgeToEdge(from, o))
                .SelectMany(o => Gaps.SelectMany(gap => Movement.Contacts(from, o, gap, 16)).Select(p => (At: p, Beside: o.Bottom())))
                .Where(p => here.DistanceTo(p.At) <= far + Tolerance.Distance)          // a straight line is the shortest path: beyond it, no path fits
                .Select(p => ((Point2, double)?)p).FirstOrDefault(p => Fits(from, p!.Value.Item1, t, chain, paths, beside: p.Value.Item2));
            if (at is not var (there, beside)) return null;
            result[id] = there;
            chain.Add(Rest(from, there, t, paths, beside: beside));
        }
        return Coherency.Check(chain, t.Chain, t.Elevated, t.Spread).Coherent ? result : null;
    }

    /// <summary>
    /// Whether some model outside the unit's largest chain can end this move nearer it ("or as close as possible", p.7): a landing part of the
    /// way along the straight line to the chain's nearest model that its move reaches. False for a unit in coherency or one that cannot move.
    /// </summary>
    public static bool CanClose(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyList<PlacedModel> members, FormationTerms t) => Closer(unit, members, t) is not null;

    /// <summary>The landing CanClose finds: a model outside the chain and where it ends nearer it, the unit's Coherency.Shortfall lower for it (a
    /// landing that joins two stragglers into a rival chain as large as the first can raise it). Null when there is none.</summary>
    public static (Guid Id, Point2 At)? Closer(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyList<PlacedModel> members, FormationTerms t)
    {
        IReadOnlyList<PlacedModel> all = [.. unit.Select(u => u.Start), .. members];
        var outOf = Coherency.Check(all, t.Chain, t.Elevated, t.Spread).OutOfCoherency.ToHashSet();
        var chain = all.Where((_, i) => !outOf.Contains(i)).ToList();
        if (chain.Count == 0 || t.Allowance <= Tolerance.Distance) return null;
        var others = all.Where((_, i) => outOf.Contains(i)).ToList();
        var paths = new Paths(t, unit);
        var shortfall = Coherency.Shortfall(all, t.Chain, t.Elevated, t.Spread);
        bool Lowers(int i, Point2 at) =>
            Coherency.Shortfall([.. all.Select((m, j) => j == i ? Rest(m, at, t, paths) : m)], t.Chain, t.Elevated, t.Spread) < shortfall - Tolerance.Distance;
        foreach (var i in outOf.Where(i => i < unit.Count))
        {
            var from = unit[i].Start; var here = from.Placement.Position.Horizontal;
            var nearest = chain.MinBy(o => Distance.EdgeToEdge(from, o));
            var gap = Distance.EdgeToEdge(from, nearest);
            if (gap <= ContactGap) continue;
            var to = nearest.Placement.Position.Horizontal; var line = here.DistanceTo(to);
            if (line <= Tolerance.Distance) continue;
            foreach (var share in (double[])[1, 0.5, 0.25])
            {
                var step = Math.Min(paths.Allowance(from), gap - ContactGap) * share;
                var at = new Point2(here.X + (to.X - here.X) / line * step, here.Y + (to.Y - here.Y) / line * step);
                if (Fits(from, at, t, [.. chain, .. others.Where(o => o != from)], paths) && Lowers(i, at)) return (unit[i].Id, at);
            }
        }
        return null;
    }

    /// <summary>The height a model's move ends at where Regroup or Closer put it: the level it gets to nearest `beside`, else its highest surface there.</summary>
    public static double RestOf(PlacedModel start, Point2 at, FormationTerms t, double beside) => Rest(start, at, t, new Paths(t, [(Guid.Empty, start)]), beside: beside).Bottom();

    /// <summary>One search's moves judged per model against one MoveSpace each (Movement.Fitting), built on the model's first landing.</summary>
    sealed class Paths(FormationTerms t, IReadOnlyList<(Guid Id, PlacedModel Start)> unit)
    {
        readonly Dictionary<PlacedModel, JumpTerms> _jumps = ByStart(unit, t.Jumps);
        readonly Dictionary<PlacedModel, double> _slowed = ByStart(unit, t.Slowed);

        static Dictionary<PlacedModel, T> ByStart<T>(IReadOnlyList<(Guid Id, PlacedModel Start)> unit, IReadOnlyDictionary<Guid, T>? of) => of is not { Count: > 0 } ? []
            : unit.Where(u => of.ContainsKey(u.Id)).DistinctBy(u => u.Start).ToDictionary(u => u.Start, u => of[u.Id]);

        /// <summary>The jump of the model that stands here (FormationTerms.Jumps); null when it has none.</summary>
        public JumpTerms? Jump(PlacedModel start) => _jumps.GetValueOrDefault(start);

        /// <summary>What the model that stands here walks at most (FormationTerms.Slowed).</summary>
        public double Allowance(PlacedModel start) => Math.Max(0, t.Allowance - _slowed.GetValueOrDefault(start));

        /// <summary>How far its move goes at most, the jump with it when it has one.</summary>
        public double Farthest(PlacedModel start) => Allowance(start) is var walk && Jump(start) is { } jump ? Math.Max(walk, walk - jump.Less + jump.Within) : walk;

        readonly Dictionary<PlacedModel, Movement.Fitting> _of = [];
        (Point2 Centre, double Radius)[]? _landing;
        (Point2 Centre, double Radius)[]? _volumes;

        /// <summary>t.Volumes less those whose circle is clear of the base's: none of those shares interior with it, so a rest never reads them.</summary>
        public IReadOnlyList<WorldVolume> Under(PlacedModel there)
        {
            _volumes ??= [.. t.Volumes.Select(v => v.WorldOutline().BoundingCircle())];
            var (centre, reach) = (there.Placement.Position.Horizontal, there.Body.Reach());
            var under = new List<WorldVolume>();
            for (var i = 0; i < _volumes.Length; i++)
                if (centre.DistanceTo(_volumes[i].Centre) <= reach + _volumes[i].Radius + Tolerance.Distance) under.Add(t.Volumes[i]);
            return under;
        }

        /// <summary>A base this far from every landing volume is in none (Movement.Check's zero move from it meets nothing).</summary>
        const double LandingClear = 0.01;

        /// <summary>The landed base is in a landing volume: Movement.Check(landed, at, 0, t.Landing, [], null, null).CrossesImpassable (Levels.LandsIn with a Climb), not asked of a
        /// base whose circle is LandingClear from every volume's.</summary>
        public bool InLanding(PlacedModel landed, Point2 at)
        {
            if (t.Landing.Count == 0) return false;
            _landing ??= [.. t.Landing.Select(v => v.WorldOutline().BoundingCircle())];
            var (centre, reach) = (landed.Placement.Position.Horizontal, landed.Body.Reach());
            return _landing.Any(v => centre.DistanceTo(v.Centre) <= reach + v.Radius + LandingClear)
                && (t.Climb is null ? Movement.Check(landed, at, 0, t.Landing, [], null, null).CrossesImpassable : Levels.LandsIn(landed, t.Landing, t.Volumes));
        }

        readonly Dictionary<PlacedModel, MoveReach?> _over = [];
        readonly Dictionary<(PlacedModel, Point2), IReadOnlyList<double>> _heights = [];

        /// <summary>The reach over terrain with levels of the model that stands here; null where none is in reach of it.</summary>
        MoveReach? Over(PlacedModel start)
        {
            if (t.Climb is null) return null;
            if (!_over.TryGetValue(start, out var over))
                _over[start] = over = !Movement.Climbs(start, Farthest(start), t.Volumes, t.Impassable, t.Climb) ? null
                    : MoveReach.Build(start, Allowance(start), t.Impassable, [.. t.Difficult, .. t.Steep is { Count: > 0 } steep ? Movement.SteepEntering(start, steep) : []], t.DifficultCap,
                        t.Table, Models(t), t.Volumes, units: Units(t), jump: Jump(start), climb: t.Climb) is { Climbs: true } reach ? reach : null;
            return over;
        }

        public bool Climbs(PlacedModel start) => Over(start) is not null;

        /// <summary>The height nearest `beside` at which the move of the model that stands here ends there; null when it does not get there.</summary>
        public double? Height(PlacedModel start, Point2 at, double beside)
        {
            if (!_heights.TryGetValue((start, at), out var heights)) _heights[(start, at)] = heights = Over(start)!.LevelsAt(at);
            return heights.Count == 0 ? null : Collision.Nearest(heights, beside);
        }

        /// <summary>Movement.Fitting.Jumping, and the same of a model whose move is over levels.</summary>
        public (bool Enters, bool Within)? Holds(PlacedModel start, Point3 to, double cap) => Over(start) is { } over
            ? (over.Route(to.Horizontal, level: to.Z).EntersDifficult, over.Reaches(to.Horizontal, cap, to.Z)) : Of(start).Jumping(to.Horizontal, cap);

        public Movement.Fitting Of(PlacedModel start)
        {
            if (!_of.TryGetValue(start, out var fitting))
                _of[start] = fitting = new Movement.Fitting(start, Allowance(start), t.Impassable, t.Difficult, t.DifficultCap, t.Table,
                    Models(t), t.Volumes, t.Steep, Units(t), Jump(start));
            return fitting;
        }
    }
}
