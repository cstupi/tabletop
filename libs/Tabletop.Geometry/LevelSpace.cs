using System.Numerics;
using System.Runtime.CompilerServices;

namespace Tabletop.Geometry;

/// <summary>
/// One base's moves over terrain with levels (Levels.Apply), as MoveSpace is on a table without. A position is a point and a level. Level 0 is the
/// table with every Solid that starts there; each height raised floors stand at is another, held by base centres on those floors (Levels.Joint closes a gap),
/// with the Solids standing on them. At a point of a level the base rests at one height, and whatever its body there does not meet in height does not hold it:
/// a deck overhead, a lintel, another unit on another floor. LevelSpace.Walk.cs says which levels a straight line gets to, LevelSpace.Search.cs finds
/// the shortest way. A set of levels is a bit each.
/// </summary>
internal sealed partial class LevelSpace
{
    /// <summary>How far outside an obstacle its graph corners stand.</summary>
    const double Margin = 1e-3;
    /// <summary>Bases of one unit resting within this of each other share a perimeter.</summary>
    const double OneLevel = 0.5;
    /// <summary>The group of each other model's own base, whether or not its unit's perimeter holds a path too: what holds a base set down there (Lands).</summary>
    const int Members = 32;
    /// <summary>The most levels one search tells apart; floors higher than that many are left out.</summary>
    const int Most = 64;

    /// <summary>What holds the base, or costs it something, where its body meets it in height. `Closes`: the levels it meets the base on at every height there; `Reaches`: at any.</summary>
    internal sealed record Obstacle(MoveShape Shape, int Group, Guid Id, double Bottom, double Top, bool StartInside, bool Area, ulong Closes = 0, ulong Reaches = 0);

    /// <summary>A raised floor: its outline, that grown by half of Levels.Joint, and the centres the base meets it at. `Rest`: the sides of the centres the whole base is on it at;
    /// null for a round one. `StartOn`: the base starts on it with its centre past its edge.</summary>
    internal sealed record Deck(Outline Outline, MoveShape Edge, MoveShape Span, MoveShape Body, double Bottom, double Top, int Level, bool StartOn, bool StartInside, (Point2 N, double D)[]? Rest)
    {
        /// <summary>The body at some height of the level does not fit past the floor.</summary>
        public bool Closes(LevelSpace space, int level) => space.HeightsOf(level).Any(h => Overlap.IntervalsOverlap(h, h + space._height, Bottom, Top));
    }

    /// <summary>A Solid from its piece's base, standing on a level: the base rests on its top wherever it touches it. `Started`: the base starts on it.</summary>
    internal sealed record Hill(MoveShape Shape, double Bottom, double Top, int Level, bool Started, bool StartInside);

    readonly PlacedModel _mover;
    readonly Outline _base;
    readonly double _height, _step, _across;
    readonly (double X0, double X1, double Y0, double Y1)? _box;
    readonly List<Obstacle> _obstacles = [];
    readonly List<Deck> _decks = [];
    readonly List<Hill> _hills = [];
    readonly double[] _floors;

    public Point2 Origin { get; }
    public int Present { get; private set; }
    public bool HasTable => _box is not null;
    /// <summary>The level the base starts on, and the levels it may go on from there: a base half off a floor may step down as it stands.</summary>
    public int Start { get; }
    readonly ulong _starts;
    public ulong Starts => _starts;

    public LevelSpace(PlacedModel start, double reach, IReadOnlyList<WorldVolume> impassable, IReadOnlyList<WorldVolume> difficult, IReadOnlyList<WorldVolume> dangerous,
        TableSize? table, IReadOnlyList<PlacedModel>? models, IReadOnlyList<WorldVolume> surfaces, double step, IReadOnlyList<WorldVolume>? unstable = null, MoveUnits? units = null)
    {
        (_mover, _height, _step) = (start, start.Body.Height, step + Tolerance.Distance);
        Origin = start.Placement.Position.Horizontal;
        _base = start.BaseOutline();
        var (centre, bound) = _base.BoundingCircle();
        _across = bound + centre.DistanceTo(Origin);
        if (table is { } t)
        {
            var (x0, x1, y0, y1) = MoveSpace.Extent(_base, Origin);
            var box = (X0: -x0, X1: t.Width - x1, Y0: -y0, Y1: t.Length - y1);
            if (Origin.X >= box.X0 - Tolerance.Distance && Origin.X <= box.X1 + Tolerance.Distance && Origin.Y >= box.Y0 - Tolerance.Distance && Origin.Y <= box.Y1 + Tolerance.Distance)
                _box = box;
        }
        _floors = Floors(surfaces, reach);
        Start = StartLevel();
        var at = HeightAt(Origin, Start);
        var off = !_decks.Any(d => d.Level == Start && d.Edge.Depth(Origin) < 0);
        for (var i = 0; i < _decks.Count; i++)
            if (_decks[i] is var d) _decks[i] = d with { StartOn = off && d.Level == Start && d.Body.Holds(Origin), StartInside = d.Body.Holds(Origin) && Overlap.IntervalsOverlap(at, at + _height, d.Bottom, d.Top) };
        for (var i = 0; i < _hills.Count; i++)
            if (_hills[i] is var h) _hills[i] = h with
            {
                Started = h.Level == Start && h.Shape.Holds(Origin),
                StartInside = h.Level != Start && h.Shape.Holds(Origin) && Overlap.IntervalsOverlap(at, at + _height, h.Bottom, h.Top),
            };
        void Add(IEnumerable<WorldVolume> volumes, int group)
        {
            foreach (var v in volumes)
            {
                var shape = MoveShape.Of(v.WorldOutline(), _base, Origin);
                if (Beyond(shape, reach)) continue;
                var o = new Obstacle(shape, group, v.Id, v.WorldBottom(), v.WorldTop(), false, v.Volume.Kind == VolumeKind.Area);
                Add1(group == MoveSpace.Walls && shape.Holds(Origin) && Meets(o, at, Start) ? o with { StartInside = true } : o);
            }
        }
        Add(impassable, MoveSpace.Walls);
        Add(difficult, MoveSpace.Difficult);
        Add(dangerous, MoveSpace.Dangerous);
        Add(unstable ?? [], MoveSpace.Unstable);
        if (models is { Count: > 0 }) AddModels(models, units, reach, at);
        _starts = StartLevels();
    }

    void Add1(Obstacle o)
    {
        ulong closes = 0, reaches = 0;
        for (var l = 0; l < _floors.Length; l++)
        {
            if (HeightsOf(l).All(h => Meets(o, h, l))) closes |= 1UL << l;
            if (HeightsOf(l).Any(h => Meets(o, h, l))) reaches |= 1UL << l;
        }
        _obstacles.Add(o with { Closes = closes, Reaches = reaches });
        Present |= o.Group;
    }

    IEnumerable<double> HeightsOf(int level) => _hills.Where(h => h.Level == level).Select(h => h.Top).Prepend(_floors[level]);

    bool Beyond(MoveShape shape, double reach) => shape.Centre.DistanceTo(Origin) > reach + shape.Bound + Tolerance.Distance;

    /// <summary>The floors and Solids in reach, each with its level; the levels' heights, the table's first.</summary>
    double[] Floors(IReadOnlyList<WorldVolume> surfaces, double reach)
    {
        var none = new CircleOutline(Origin, 0);
        var joint = new CircleOutline(Origin, Levels.Joint / 2);
        var near = surfaces.Where(v => v.Volume.Kind == VolumeKind.Solid && !v.Impassable()).Select(v => (Volume: v, Outline: v.WorldOutline()))
            .Select(x => (x.Volume, x.Outline, Shape: MoveShape.Of(x.Outline, _base, Origin))).Where(x => !Beyond(x.Shape, reach)).ToList();
        var floors = new List<double> { 0 };
        foreach (var top in near.Where(x => x.Volume.IsRaised()).Select(x => x.Volume.WorldTop()).Order())
            if (top - floors[^1] > Tolerance.Distance && floors.Count < Most) floors.Add(top);
        int LevelOf(double top) => floors.FindIndex(1, f => Math.Abs(f - top) <= Tolerance.Distance);
        foreach (var (v, outline, shape) in near)
        {
            if (!v.IsRaised() || LevelOf(v.WorldTop()) is var level && level < 0) continue;
            _decks.Add(new Deck(outline, MoveShape.Of(outline, none, Origin), MoveShape.Of(outline, joint, Origin), shape, v.WorldBottom(), v.WorldTop(), level, false, false, RestSides(outline)));
        }
        // What a Solid stands on: a floor at its foot, else the Solid it is stacked on, else the table.
        var placed = new List<(Outline Outline, double Top, int Level)>();
        foreach (var (v, outline, shape) in near.Where(x => !x.Volume.IsRaised()).OrderBy(x => x.Volume.WorldBottom()))
        {
            var foot = v.WorldBottom();
            var level = 0;
            if (foot > Tolerance.Distance)
                level = _decks.FirstOrDefault(d => Math.Abs(d.Top - foot) <= Tolerance.Distance && Outline.InteriorsIntersect(d.Outline, outline))?.Level
                    ?? placed.Where(p => Math.Abs(p.Top - foot) <= Tolerance.Distance && Outline.InteriorsIntersect(p.Outline, outline)).Select(p => p.Level).FirstOrDefault();
            placed.Add((outline, v.WorldTop(), level));
            _hills.Add(new Hill(shape, foot, v.WorldTop(), level, false, false));
        }
        return [.. floors];
    }

    /// <summary>The sides of the centres the whole base is on a polygon floor at: each edge's line drawn in by the base's reach that way.</summary>
    (Point2 N, double D)[]? RestSides(Outline outline)
    {
        if (outline is not PolygonOutline p) return null;
        var sides = new List<(Point2, double)>();
        for (int i = 0, j = p.Vertices.Count - 1; i < p.Vertices.Count; j = i++)
        {
            var e = p.Vertices[i] - p.Vertices[j];
            if (e.Length < Tolerance.Distance) continue;
            var n = new Point2(e.Y, -e.X) * (1 / e.Length);
            var out_ = _base switch
            {
                CircleOutline c => n.Dot(c.Centre - Origin) + c.Radius,
                PolygonOutline b => b.Vertices.Max(v => n.Dot(v - Origin)),
                _ => throw new ArgumentOutOfRangeException(nameof(outline)),
            };
            sides.Add((n, n.Dot(p.Vertices[i]) - out_ + Tolerance.Distance));
        }
        return [.. sides];
    }

    /// <summary>The level whose rest under the start is nearest the start's own height, the higher on a tie: a raised one wherever the base touches a floor of it.</summary>
    int StartLevel()
    {
        var (best, off) = (0, Math.Abs(HeightAt(Origin, 0) - _mover.Bottom()));
        for (var l = 1; l < _floors.Length; l++)
        {
            if (!_decks.Any(d => d.Level == l && d.Body.Holds(Origin)) && !_hills.Any(h => h.Level == l && h.Shape.Holds(Origin))) continue;
            var gap = Math.Abs(HeightAt(Origin, l) - _mover.Bottom());
            if (gap <= off + Tolerance.Distance) (best, off) = (l, gap);
        }
        return best;
    }

    /// <summary>The start's own level, and where its centre stands off the floor it is on, each level a step under it that is open there.</summary>
    ulong StartLevels()
    {
        var own = 1UL << Start;
        if (Start == 0 || _decks.Any(d => d.Level == Start && d.Edge.Depth(Origin) < 0)) return own;
        var open = Open(Origin, MoveSpace.Held);
        for (var l = 0; l < Start; l++)
            if ((open >> l & 1) != 0 && HeightAt(Origin, Start) - HeightAt(Origin, l) <= _step) own |= 1UL << l;
        return own;
    }

    /// <summary>MoveSpace's bodies: a base the start is on left out, a unit its perimeter, one for each height its bases rest at.</summary>
    void AddModels(IReadOnlyList<PlacedModel> models, MoveUnits? units, double reach, double at)
    {
        void Base(PlacedModel m, Guid unit, int group = MoveSpace.Bodies | Members)
        {
            var shape = MoveShape.Of(m.BaseOutline(), _base, Origin);
            if (Beyond(shape, reach) || Overlap.Bases(_mover, m)) return;
            Add1(new Obstacle(shape, group, unit, m.Bottom(), m.Top(), false, false));
        }
        if (units is null) { foreach (var m in models) Base(m, Guid.Empty); return; }
        if (units.Of.Count != models.Count) throw new ArgumentException($"{units.Of.Count} units for {models.Count} models", nameof(units));
        foreach (var unit in Enumerable.Range(0, models.Count).GroupBy(i => units.Of[i], i => models[i]))
        {
            if (unit.Key == units.Own || units.Bases?.Contains(unit.Key) == true) { foreach (var m in unit) Base(m, unit.Key); continue; }
            foreach (var floor in ByHeight(unit))
            {
                var (core, radius) = MoveSpace.UnitCore(floor);
                var shape = MoveShape.Of(core, radius, _base, Origin);
                if (Beyond(shape, reach)) continue;
                var body = new Obstacle(shape, MoveSpace.Bodies, unit.Key, floor.Min(m => m.Bottom()), floor.Max(m => m.Top()), false, false);
                if (shape.Holds(Origin) && Overlap.IntervalsOverlap(at, at + _height, body.Bottom, body.Top)) foreach (var m in floor) Base(m, unit.Key);
                else
                {
                    Add1(floor.Count == 1 ? body with { Group = body.Group | Members } : body);
                    if (floor.Count > 1) foreach (var m in floor) Base(m, unit.Key, Members);
                }
            }
        }
    }

    static IEnumerable<List<PlacedModel>> ByHeight(IEnumerable<PlacedModel> unit)
    {
        List<PlacedModel> floor = [];
        foreach (var m in unit.OrderBy(m => m.Bottom()))
        {
            if (floor.Count > 0 && m.Bottom() - floor[0].Bottom() > OneLevel) { yield return floor; floor = []; }
            floor.Add(m);
        }
        if (floor.Count > 0) yield return floor;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public bool InBox(Point2 p) => _box is not { } b
        || (p.X >= b.X0 - Tolerance.Distance && p.X <= b.X1 + Tolerance.Distance && p.Y >= b.Y0 - Tolerance.Distance && p.Y <= b.Y1 + Tolerance.Distance);

    /// <summary>The body resting at `h` on a level meets the obstacle: a wall or a body where they share height (and on the table's level a Solid wall's top too, which
    /// is no place to stand), ground that costs something at its ends as well.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    bool Meets(Obstacle o, double h, int level)
    {
        if ((o.Group & (MoveSpace.Held | Members)) == 0) return h <= o.Top + Tolerance.Distance && h + _height >= o.Bottom - Tolerance.Distance;
        if (level == 0 && o.Group == MoveSpace.Walls && !o.Area && h > Tolerance.Distance && Math.Abs(h - o.Top) <= Tolerance.Distance) return true;
        return Overlap.IntervalsOverlap(h, h + _height, o.Bottom, o.Top);
    }

    /// <summary>Where the base centred at p rests on a level: its floor, or the highest Solid standing there that it touches.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public double HeightAt(Point2 p, int level)
    {
        var h = _floors[level];
        foreach (var hill in _hills) if (hill.Level == level && hill.Top > h && Near(hill.Shape, p) && hill.Shape.Holds(p)) h = hill.Top;
        return h;
    }

    static bool Near(MoveShape shape, Point2 p) => p.DistanceTo(shape.Centre) <= shape.Bound + Tolerance.Distance;

    /// <summary>The levels of `of` the base may end a move on at p: any on the table's, or on a Solid; else with the whole base on floors.</summary>
    public ulong Standing(Point2 p, ulong of)
    {
        var held = of & 1;
        for (var rest = of & ~1UL; rest != 0; rest &= rest - 1)
        {
            var l = BitOperations.TrailingZeroCount(rest);
            if (Stands(p, l)) held |= 1UL << l;
        }
        return held;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    bool Stands(Point2 p, int level)
    {
        if (level == 0 || HeightAt(p, level) > _floors[level] + Tolerance.Distance) return true;
        var touched = 0;
        foreach (var d in _decks)
        {
            if (d.Level != level || p.DistanceTo(d.Body.Centre) > d.Body.Bound + Levels.Joint) continue;
            touched++;
            if (d.Rest is null) { if (d.Outline.ContainsOutline(_base.Shift(p - Origin))) return true; continue; }
            var on = true;
            foreach (var (n, far) in d.Rest) if (n.Dot(p) > far) { on = false; break; }
            if (on) return true;
        }
        return touched > 1 && Levels.Holds([.. _decks.Where(d => d.Level == level).Select(d => d.Outline)], _base.Shift(p - Origin));
    }

    /// <summary>The levels a move may end on at p, no obstacle of these groups holding the base there; with a height asked for, the one nearest it (the higher on
    /// a tie) of those no wall closes, or none when a model stands in it. `lands`: set down there by a jump (Lands).</summary>
    public ulong Ends(Point2 p, int mask, double? asked = null, bool lands = false)
    {
        ulong Free() => lands ? Lands(p, mask) : Open(p, mask);
        if (asked is not { } level) return Standing(p, Free());
        var open = Standing(p, Open(p, MoveSpace.Walls));
        if (open == 0) return 0;
        var nearest = 0;
        var off = double.PositiveInfinity;
        for (var rest = open; rest != 0; rest &= rest - 1)
        {
            var l = BitOperations.TrailingZeroCount(rest);
            var gap = Math.Abs(HeightAt(p, l) - level);
            if (gap <= off + Tolerance.Distance) (nearest, off) = (l, gap);
        }
        return (1UL << nearest) & ((mask & ~MoveSpace.Walls) == 0 ? ~0UL : Free());
    }

    /// <summary>What a square of half-side `half` about `centre` holds for an area (MoveSpace.Straddles), of one level or of all: Edge where the area could break off in it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public MoveSpace.Cover Straddles(Point2 centre, double half, int? level)
    {
        var r = half * Math.Sqrt(2);
        if (_box is { } b)
        {
            if (centre.X + half < b.X0 || centre.X - half > b.X1 || centre.Y + half < b.Y0 || centre.Y - half > b.Y1) return MoveSpace.Cover.Covered;
            if (centre.X - half < b.X0 || centre.X + half > b.X1 || centre.Y - half < b.Y0 || centre.Y + half > b.Y1) return MoveSpace.Cover.Edge;
        }
        var one = level is { } only ? 1UL << only : ~0UL;
        var edge = false;
        foreach (var o in _obstacles)
        {
            if (o.Group == Members || (o.Reaches & one) == 0 || centre.DistanceTo(o.Shape.Centre) > o.Shape.Bound + r) continue;
            var depth = o.Shape.Depth(centre);
            if (depth > r) continue;
            if (depth < -r && o.Group == MoveSpace.Walls && (one & ~o.Closes) == 0) return MoveSpace.Cover.Covered;
            edge = true;
        }
        // A floor's own level ends where the base no longer stands wholly on it; another's where the body does not fit past it.
        var standing = level is null or 0;
        foreach (var d in _decks)
        {
            if (centre.DistanceTo(d.Body.Centre) > d.Body.Bound + r) continue;
            if (level is null || d.Level == level)
            {
                if (d.Rest is { } sides && sides.Max(s => s.N.Dot(centre) - s.D) < -r) { standing = true; continue; }
                if (d.Body.Depth(centre) <= r) edge = true;
            }
            else if (d.Closes(this, level.Value) && Math.Abs(d.Body.Depth(centre)) <= r) edge = true;
        }
        foreach (var h in _hills) if (centre.DistanceTo(h.Shape.Centre) <= h.Shape.Bound + r && Math.Abs(h.Shape.Depth(centre)) <= r) return MoveSpace.Cover.Edge;
        return edge ? MoveSpace.Cover.Edge : standing || level is null || _hills.Any(h => h.Level == level) ? MoveSpace.Cover.Free : MoveSpace.Cover.Covered;
    }

    /// <summary>The nearest points to `target` the base stands wholly on each floor near it.</summary>
    public IEnumerable<Point2> Footings(Point2 target)
    {
        foreach (var d in _decks)
        {
            if (target.DistanceTo(d.Body.Centre) > d.Body.Bound + 2 * _across) continue;
            var p = target;
            if (d.Rest is { } sides)
                for (var round = 0; round < 8; round++)
                {
                    var worst = sides.MaxBy(s => s.N.Dot(p) - s.D);
                    if (worst.N.Dot(p) <= worst.D) break;
                    p -= worst.N * (worst.N.Dot(p) - worst.D + 1e-6);
                }
            else if (d.Outline is CircleOutline c && p.DistanceTo(c.Centre) is var off && off > c.Radius - _across && c.Radius > _across)
                p = c.Centre + (p - c.Centre) * ((c.Radius - _across) / off);
            yield return p;
        }
    }

    /// <summary>The heights of the levels, the table's first.</summary>
    public IReadOnlyList<double> Heights => _floors;
}
