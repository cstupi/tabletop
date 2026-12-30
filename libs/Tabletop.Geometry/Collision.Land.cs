namespace Tabletop.Geometry;

/// <summary>The models a landing is drawn into base contact with, and how near it must already end (a charge: MoveRegion.ContactWith and ContactGrace).
/// `Vertical`, when set, is how far a landing's rest may be above or below a model's base for it to be drawn against that model (a charge:
/// MoveRegion.ContactVertical); null is any height.</summary>
public sealed record Abutment(IReadOnlyList<PlacedModel> Models, double Within, double? Vertical = null)
{
    /// <summary>Whether a body resting at `z` is within the vertical reach of the model's base.</summary>
    public bool Reaches(PlacedModel model, double z) => Vertical is not { } v || Math.Abs(model.Bottom() - z) <= v + Tolerance.Distance;
}

/// <summary>A model of another unit, where it stands.</summary>
public sealed record UnitBody(Guid UnitId, PlacedModel At);

/// <summary>The gap a move Ask's landings keep from other units (MoveRegion.Separation, p.7), as <see cref="Contacts.Of"/> judges it: `Others` are the
/// other units' models, `Starts` where each held model began its move, in drag order (null off the table); a unit a model began within the gap of is
/// not kept from. `Farthest`, when set, is how far from its start in a straight line each held model may be moved to keep the gap, a jump the move offers it
/// counted in (a drag no reach holds).</summary>
public sealed record LandGap(double Within, IReadOnlyList<PlacedModel?> Starts, IReadOnlyList<UnitBody> Others, IReadOnlyList<double>? Farthest = null)
{
    /// <summary>Whether the held model `index`, rested at `at`, keeps the gap.</summary>
    internal Func<PlacedModel, bool> Keeps(int index)
    {
        var start = Starts[index];
        var near = start is { } s ? Others.Where(o => Contacts.Closer(s, o.At, Within)).Select(o => o.UnitId).ToHashSet() : [];
        var others = Others.Where(o => !near.Contains(o.UnitId)).Select(o => o.At).ToList();
        var far = Farthest?[index] ?? double.PositiveInfinity;
        return at => (start is not { } from || from.Placement.Position.Horizontal.DistanceTo(at.Placement.Position.Horizontal) <= far + Tolerance.Distance)
            && !others.Exists(o => Contacts.Closer(at, o, Within));
    }
}

public static partial class Collision
{
    /// <summary>How far over the highest thing under it a lifted piece is drawn (held pieces lift over spec → Lifted).</summary>
    public const double Lift = 0.5;

    /// <summary>How far from its target a lifted model's landing is searched: a drag frame's work stays bounded in a crowd (about 30,000 spots at most).</summary>
    const double LandReach = 24;

    /// <summary>How far from its target a landing is moved to keep a <see cref="LandGap"/>: farther would surprise, and a drag among units with no such
    /// spot near stays within its frame.</summary>
    const double GapReach = 6;

    /// <summary>
    /// Held pieces lift over spec → Landing: a lifted model lands at the nearest spot to its target (rings outward, as <see cref="Clear"/> searches)
    /// where its base enters no Solid wall, it overlaps no model's body rested there (<see cref="Overlap.Bases"/>), and `within` takes it (inside a
    /// move step, the model's reach). It rests on its open surface there nearest `level` (null: the highest); over raised Solids a wall counts by height
    /// (<see cref="Levels.LandsIn"/>) and a spot partly off a floor is not free (<see cref="Levels.Supported"/>). The target, rested, when nothing within <see cref="LandReach"/> is free.
    /// With `abut` (a charge's target), a landing that ends near one of its models is drawn flush against it (<see cref="Abut"/>).
    /// </summary>
    public static Point3 Land(PlacedModel moving, Point2 to, IReadOnlyList<PlacedModel> models, IReadOnlyList<WorldVolume> walls, IReadOnlyList<WorldVolume> volumes,
        Func<Point3, bool>? within = null, Abutment? abut = null, double? level = null)
    {
        return Land(moving, to, models, new LandGround(volumes, walls, level), within, abut);
    }

    static Point3 Land(PlacedModel moving, Point2 to, IReadOnlyList<PlacedModel> models, LandGround ground,
        Func<Point3, bool>? within, Abutment? abut, Func<PlacedModel, bool>? keeps = null)
    {
        bool Clear(Point2 by) => Free(moving, to + by, models, ground, within);
        Point2? clear = null, kept = null;   // the nearest free spot; the nearest that keeps the gap too
        if (keeps is not null)
            kept = Ring(by =>
            {
                if (!Clear(by)) return false;
                clear ??= by;
                return keeps(moving with { Placement = moving.Placement with { Position = Rested(moving, to + by, ground) } });
            }, GapReach);
        var spot = kept ?? clear ?? Ring(Clear, LandReach) ?? new Point2(0, 0);
        var landed = Rested(moving, to + spot, ground);
        return abut is null ? landed : Abut(moving, landed, abut, models, ground, within);
    }

    /// <summary>A lifted group lands in drag order: each against the stationary models and the held ones already landed. With `gap`, each at the
    /// nearest such spot within <see cref="GapReach"/> that also keeps it from other units; where none does, at the nearest without it. `levels`: the height each
    /// held model keeps to, in their order; null is the highest surface.</summary>
    public static IReadOnlyList<Point3> Land(IReadOnlyList<(PlacedModel Moving, Point2 To, Func<Point3, bool>? Within)> held, IReadOnlyList<PlacedModel> stationary,
        IReadOnlyList<WorldVolume> walls, IReadOnlyList<WorldVolume> volumes, Abutment? abut = null, LandGap? gap = null,
        IReadOnlyList<double?>? levels = null)
    {
        var placed = stationary.ToList();
        var ends = new List<Point3>(held.Count);
        var ground = new LandGround(volumes, walls);
        foreach (var (moving, to, within) in held)
        {
            var end = Land(moving, to, placed, ground.At(levels?[ends.Count]), within, abut, gap?.Keeps(ends.Count));
            ends.Add(end);
            placed.Add(moving with { Placement = moving.Placement with { Position = end } });
        }
        return ends;
    }

    /// <summary>
    /// A landing whose base ends apart from the nearest of `abut.Models` by no more than `abut.Within`, moved straight toward that model by the gap
    /// between their closest points (<see cref="Outline.Separation"/>), so the bases touch, when that spot is free as a landing's is (no Solid wall,
    /// no model overlapped, `within` takes it); otherwise where it landed. With `abut.Vertical` only the models within it of the landing's rest are
    /// drawn against, and only when the flush spot's rest is still within it.
    /// </summary>
    public static Point3 Abut(PlacedModel moving, Point3 landed, Abutment abut, IReadOnlyList<PlacedModel> models, IReadOnlyList<WorldVolume> walls,
        IReadOnlyList<WorldVolume> volumes, Func<Point3, bool>? within = null) =>
        Abut(moving, landed, abut, models, new LandGround(volumes, walls, landed.Z), within);

    static Point3 Abut(PlacedModel moving, Point3 landed, Abutment abut, IReadOnlyList<PlacedModel> models,
        LandGround volumes, Func<Point3, bool>? within)
    {
        var reached = abut.Models.Where(m => abut.Reaches(m, landed.Z)).ToList();
        if (reached.Count == 0) return landed;
        var outline = (moving with { Placement = moving.Placement with { Position = landed } }).BaseOutline();
        var (target, nearest) = reached.Select(m => (Model: m, Gap: Outline.Separation(outline, m.BaseOutline()))).MinBy(s => s.Gap.Distance);
        if (nearest.Distance <= Tolerance.Distance || nearest.Distance > abut.Within + Tolerance.Distance) return landed;
        var flush = landed.Horizontal + (nearest.OnB - nearest.OnA);
        if (!Free(moving, flush, models, volumes, within)) return landed;
        var rested = Rested(moving, flush, volumes);
        return abut.Reaches(target, rested.Z) ? rested : landed;
    }

    static PlacedModel There(PlacedModel moving, Point2 at) => moving with { Placement = moving.Placement with { Position = new Point3(at.X, at.Y, 0) } };

    static Point3 Rested(PlacedModel moving, Point2 at, LandGround volumes)
    {
        var there = There(moving, at);
        return new(at.X, at.Y, volumes.Rest(there, there.BaseOutline()));
    }

    /// <summary>A landing search's volumes and Solid walls with their outlines built once: a search tries up to thousands of spots against the same terrain.</summary>
    sealed class LandGround
    {
        readonly (double Height, Outline Outline, WorldVolume Volume)[] _rests;
        readonly (WorldVolume Volume, Outline Outline)[] _walls;
        readonly IReadOnlyList<WorldVolume> _volumes;
        readonly double? _level;
        /// <summary>Terrain with levels: a raised Solid, or one lifted off the table, whose undersides a model may stand beneath.</summary>
        readonly bool _raised;

        public LandGround(IReadOnlyList<WorldVolume> volumes, IReadOnlyList<WorldVolume> walls, double? level = null) : this(
            volumes, volumes.Select(v => (v.Volume.Kind == VolumeKind.Solid ? v.WorldTop() : v.WorldBottom(), v.WorldOutline(), v)).ToArray(),
            walls.Where(w => w.Volume.Kind == VolumeKind.Solid).Select(w => (w, w.WorldOutline())).ToArray(), volumes.Any(v => v.IsRaised()), level) { }

        LandGround(IReadOnlyList<WorldVolume> volumes, (double, Outline, WorldVolume)[] rests, (WorldVolume, Outline)[] walls, bool raised, double? level) =>
            (_volumes, _rests, _walls, _raised, _level) = (volumes, rests, walls, raised, level);

        public LandGround At(double? level) => new(_volumes, _rests, _walls, _raised, level);

        /// <summary>The highest Solid top or Area floor under the base (<see cref="RestHeight(PlacedModel, IReadOnlyList{WorldVolume})"/>); with a level, where something under it
        /// is off the table, the open surface nearest it (<see cref="RestNear(PlacedModel, IReadOnlyList{WorldVolume}, double)"/>), the walls left out: a base in a wall
        /// keeps its level and is moved clear of it (<see cref="Holds"/>), not put on the floor above.</summary>
        public double Rest(PlacedModel there, Outline outline)
        {
            var best = 0.0;
            List<WorldVolume>? under = null;
            var over = false;
            foreach (var (height, o, v) in _rests)
            {
                if (_level is null && height <= best || !Outline.InteriorsIntersect(outline, o)) continue;
                best = Math.Max(best, height);
                if (_level is null) continue;
                (under ??= []).Add(v);
                over |= v.WorldBottom() > Tolerance.Distance;
            }
            return over ? RestNear(there, [.. under!.Where(v => !_walls.Any(w => w.Volume.Id == v.Id))], _level!.Value) : best;
        }

        /// <summary>The base, rested here, enters no wall and is on a floor with the whole of it.</summary>
        public bool Holds(PlacedModel at, Outline outline)
        {
            List<WorldVolume>? met = null;
            foreach (var (wall, o) in _walls)
            {
                if (!Outline.InteriorsIntersect(outline, o)) continue;
                if (!_raised) return false;
                (met ??= []).Add(wall);
            }
            return !_raised || (met is null || !Levels.LandsIn(at, met, _volumes)) && Levels.Supported(at, _volumes);
        }
    }

    static bool Free(PlacedModel moving, Point2 at, IReadOnlyList<PlacedModel> models, LandGround volumes, Func<Point3, bool>? within)
    {
        var there = There(moving, at);
        var outline = there.BaseOutline();
        var position = new Point3(at.X, at.Y, volumes.Rest(there, outline));
        var placed = moving with { Placement = moving.Placement with { Position = position } };
        if (!volumes.Holds(placed, outline)) return false;
        foreach (var m in models) if (Overlap.Bases(placed, m)) return false;
        return within is null || within(position);
    }

    /// <summary>A lifted terrain piece lands where its footprint at the target enters no wall, else at the nearest spot that does (<see cref="Clear"/>).</summary>
    public static TerrainTransform Land(IReadOnlyList<WorldVolume> piece, Point2 to, IReadOnlyList<WorldVolume> walls, IReadOnlyList<WorldVolume> volumes) =>
        Clear(Moved(piece, to), walls, volumes);

    /// <summary>Where a lifted model is drawn: <see cref="Lift"/> over the highest top of any volume or model under its base. With a `level`, under what is overhead of its open
    /// surface nearest it: beneath a deck it is drawn beneath the deck.</summary>
    public static double Hover(PlacedModel at, IReadOnlyList<WorldVolume> volumes, IReadOnlyList<PlacedModel> models, double? level = null)
    {
        var outline = at.BaseOutline();
        var under = volumes.Where(v => Outline.InteriorsIntersect(outline, v.WorldOutline())).ToList();
        var bodies = under.Select(v => (Bottom: v.WorldBottom(), Top: v.WorldTop()))
            .Concat(models.Where(m => !Bodies.Apart(at, m, 0) && Outline.InteriorsIntersect(outline, m.BaseOutline())).Select(m => (Bottom: m.Bottom(), Top: m.Top()))).ToList();
        if (level is not { } l) return Lift + bodies.Select(b => b.Top).DefaultIfEmpty(0).Max();
        var rest = RestNear(at, under, l);
        var head = rest + at.Body.Height;
        bool Overhead((double Bottom, double Top) b) => b.Bottom >= head - Tolerance.Distance;
        var ceiling = bodies.Where(Overhead).Select(b => b.Bottom).DefaultIfEmpty(double.PositiveInfinity).Min();
        return Math.Max(rest, Math.Min(Lift + bodies.Where(b => !Overhead(b)).Select(b => b.Top).Append(rest).Max(), ceiling - at.Body.Height));
    }

    /// <summary>Where a lifted terrain piece is drawn: <see cref="Lift"/> over the highest top of any other volume under its footprints.</summary>
    public static double Hover(IReadOnlyList<WorldVolume> piece, IReadOnlyList<WorldVolume> volumes)
    {
        var shape = piece.Select(v => v.WorldOutline()).ToList();
        return Lift + Others(piece, volumes).Where(v => { var o = v.WorldOutline(); return shape.Any(s => Outline.InteriorsIntersect(s, o)); })
            .Select(v => v.WorldTop()).DefaultIfEmpty(0).Max();
    }
}
