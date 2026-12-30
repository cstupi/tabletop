namespace Tabletop.Geometry;

/// <summary>Moves into base contact: a charge's landings about its target, and whether one is in reach.</summary>
public static partial class Movement
{
    /// <summary>
    /// The shortest path from the start to base contact with `target` (its base touching the target's, in plan), on the table and meeting no
    /// impassable volume, when it is at most `limit`; null otherwise. Rulebook p.9: a charge target is valid when a model "is within charge distance
    /// of one model from the target unit, and has a clear path to reach it", and "charge moves don't have to be in a straight line". The contact point
    /// is the nearest one to the start, or to a corner of a way round; 0 when the bases already touch or overlap. Given `models` (the target among
    /// them left out), the path goes round them as Check's does, in plan and height over `surfaces`, and with `units` round each other unit's
    /// perimeter (MoveUnits; the target's unit among its Bases).
    /// </summary>
    public static double? ContactDistance(PlacedModel start, PlacedModel target, double limit, IReadOnlyList<WorldVolume> impassable, TableSize? table,
        IReadOnlyList<PlacedModel>? models = null, MoveUnits? units = null, IReadOnlyList<WorldVolume>? surfaces = null)
    {
        var origin = start.Placement.Position.Horizontal;
        var contact = MoveShape.Of(target.BaseOutline(), start.BaseOutline(), origin);
        if (contact.Depth(origin) <= Tolerance.Distance) return 0;
        var first = contact.Nearest(origin);
        if (origin.DistanceTo(first) > limit + Tolerance.Distance) return null;
        if (models is { Count: > 0 } && models.Contains(target))
        {
            var keep = Enumerable.Range(0, models.Count).Where(i => !models[i].Equals(target)).ToList();
            units = units is null ? null : units with { Of = [.. keep.Select(i => units.Of[i])] };
            models = [.. keep.Select(i => models[i])];
        }
        var space = new MoveSpace(start, limit, impassable, [], [], table, models, surfaces, units: units);
        if (space.Clear(origin, first, MoveSpace.Held, fromStart: true)) return origin.DistanceTo(first);
        var field = space.Settle(MoveSpace.Held, limit);
        double? best = null;
        foreach (var corner in field.Corners)
        {
            var touch = contact.Nearest(corner.At);
            var length = corner.G + corner.At.DistanceTo(touch);
            if (length <= limit + Tolerance.Distance && (best is null || length < best) && space.Clear(corner.At, touch, MoveSpace.Held)) best = length;
        }
        return best;
    }

    /// <summary>
    /// Whether the start has a path within `limit` to a landing in base contact with `target` (ContactDistance) that rests within `vertical` of the
    /// target's base: the landing on its open surface nearest the target's level (Collision.RestNear, as a move settles a landing sent at that
    /// level), on one of 16 bearings about the target (ContactPoints, UnitFormation.ContactGap clear), on a path round the impassable volumes and on
    /// the table. Where no volume near the target has a surface above `vertical` and the target stands within it of the table, every landing is in
    /// reach and only the plan path is measured. With `difficult` volumes and a `difficultCap` (and `steep` ones, difficult when the start is off them,
    /// SteepEntering), each landing's path is judged as Check judges a move: round the difficult ground within the limit, else through it within the
    /// cap. Only where the shortest plan path is over the cap and difficult ground lies within the limit of the start is the landing search needed.
    /// Given `models` and `units`, every path goes round them as ContactDistance's and Check's do.
    /// `jump`: one jump at any point of the move (JumpTerms), which counts toward neither the limit nor the cap and meets nothing on its way: a landing
    /// is then one MoveReach reaches with it, so what is offered is what the drag, and UnitFormation, can do.
    /// `climb`: where terrain with levels is in reach, a landing is one the move may end at on some level within `vertical` of the target's base.
    /// </summary>
    public static bool ContactInReach(PlacedModel start, PlacedModel target, double limit, IReadOnlyList<WorldVolume> impassable, TableSize? table,
        IReadOnlyList<WorldVolume> volumes, double vertical, IReadOnlyList<WorldVolume>? difficult = null, double? difficultCap = null,
        IReadOnlyList<WorldVolume>? steep = null, IReadOnlyList<PlacedModel>? models = null, MoveUnits? units = null, JumpTerms? jump = null, Climb? climb = null)
    {
        if (jump is not null || Climbs(start, limit, volumes, impassable, climb)) return ContactInReach(start, [target], limit, impassable, table, volumes, vertical, difficult, difficultCap, steep, models, units, jump, climb);
        if (ContactDistance(start, target, limit, impassable, table, models, units, volumes) is not { } shortest) return false;
        var slowing = Slowing(start, limit, shortest, difficult, difficultCap, steep);
        var cap = slowing.Count > 0 ? difficultCap + UnitFormation.ContactGap : null;
        var level = target.Bottom();
        var near = AboutTarget(start, target, volumes);
        if (slowing.Count == 0 && level <= vertical + Tolerance.Distance
            && near.All(v => (v.Volume.Kind == VolumeKind.Solid ? v.WorldTop() : v.WorldBottom()) <= vertical + Tolerance.Distance))
            return true;
        var reach = limit + UnitFormation.ContactGap;
        foreach (var at in ContactLandings(start, target, limit, volumes, vertical))
            if (Check(start, at, reach, impassable, slowing, cap, table, models, volumes, units: units)
                is { WithinAllowance: true, CrossesImpassable: false, LeavesTable: false, CrossesModels: false }) return true;
        return false;
    }

    /// <summary>
    /// ContactInReach of any of these targets, models of one unit: `models` and `units` are the same for each. Each is tried without the jump first,
    /// the cheap way; then one MoveReach, much the dearest part, answers for them all.
    /// </summary>
    public static bool ContactInReach(PlacedModel start, IReadOnlyList<PlacedModel> targets, double limit, IReadOnlyList<WorldVolume> impassable, TableSize? table,
        IReadOnlyList<WorldVolume> volumes, double vertical, IReadOnlyList<WorldVolume>? difficult, double? difficultCap, IReadOnlyList<WorldVolume>? steep,
        IReadOnlyList<PlacedModel>? models, MoveUnits? units, JumpTerms? jump, Climb? climb = null)
    {
        if (Climbs(start, limit + (jump?.Within ?? 0), volumes, impassable, climb))
        {
            // Every landing is judged by its level, so the reach over the levels answers for them all.
            double gap = UnitFormation.ContactGap, near = limit + (jump?.Within ?? 0);
            var close = targets.Where(t => Distance.EdgeToEdge(start, t) <= near + Tolerance.Distance).ToList();
            if (close.Count == 0) return false;
            var over = MoveReach.Build(start, limit + gap, impassable, [.. difficult ?? [], .. steep is { Count: > 0 } ? SteepEntering(start, steep) : []], difficultCap + gap, table, models, volumes,
                units: units, jump: jump, climb: climb);
            return close.Any(t => Contacts(start, t, gap, 16).Any(at => over.LevelsAt(at).Any(h => Math.Abs(h - t.Bottom()) <= vertical + Tolerance.Distance)));
        }
        if (targets.Any(t => ContactInReach(start, t, limit, impassable, table, volumes, vertical, difficult, difficultCap, steep, models, units))) return true;
        if (jump is null || targets.Count == 0) return false;
        var reached = MoveReach.Build(start, limit, impassable, [.. difficult ?? [], .. steep is { Count: > 0 } ? SteepEntering(start, steep) : []],
            difficultCap, table, models, volumes, units: units, jump: jump);
        return targets.Any(t => Distance.EdgeToEdge(start, t) <= reached.Farthest + Tolerance.Distance
            && ContactLandings(start, t, reached.Farthest, volumes, vertical).Any(at => reached.Reaches(at)));
    }

    /// <summary>The volumes a landing touching the target can meet.</summary>
    static List<WorldVolume> AboutTarget(PlacedModel start, PlacedModel target, IReadOnlyList<WorldVolume> volumes)
    {
        var (centre, bound) = start.BaseOutline().BoundingCircle();
        var across = 2 * (bound + centre.DistanceTo(start.Placement.Position.Horizontal));
        return volumes.Where(v => Distance.EdgeToEdge(target, v) <= across + UnitFormation.ContactGap + Tolerance.Distance).ToList();
    }

    /// <summary>ContactInReach's landings: on 16 bearings about the target, within the limit of the start in a straight line, each resting within
    /// `vertical` of the target's base.</summary>
    static IEnumerable<Point2> ContactLandings(PlacedModel start, PlacedModel target, double limit, IReadOnlyList<WorldVolume> volumes, double vertical)
    {
        var level = target.Bottom();
        var near = AboutTarget(start, target, volumes);
        var origin = start.Placement.Position.Horizontal;
        foreach (var at in Contacts(start, target, UnitFormation.ContactGap, 16))
        {
            if (origin.DistanceTo(at) > limit + UnitFormation.ContactGap + Tolerance.Distance) continue;
            var there = start with { Placement = start.Placement with { Position = new Point3(at.X, at.Y, level) } };
            if (Math.Abs(Collision.RestNear(there, near, level) - level) > vertical + Tolerance.Distance) continue;
            yield return at;
        }
    }

    /// <summary>The difficult volumes (steep ones the start is off included) that could bind a reach: none without a cap, when the cap is not under the
    /// limit, when the shortest path is within the cap, or when none lies within the limit of the start's base.</summary>
    static IReadOnlyList<WorldVolume> Slowing(PlacedModel start, double limit, double shortest, IReadOnlyList<WorldVolume>? difficult, double? cap,
        IReadOnlyList<WorldVolume>? steep)
    {
        if (cap is not { } c || c >= limit - Tolerance.Distance || shortest <= c + Tolerance.Distance) return [];
        IReadOnlyList<WorldVolume> all = [.. difficult ?? [], .. steep is { Count: > 0 } ? SteepEntering(start, steep) : []];
        return all.Where(v => Distance.EdgeToEdge(start, v) <= limit + Tolerance.Distance).ToList();
    }

    /// <summary>
    /// Where the start's base (its own facing) stands `gap` clear of the target's base, one point on each of `bearings` directions about the
    /// target's centre: the direction facing the start first, then alternately either side of it. A charge's landings in base contact (p.9);
    /// the caller judges each as a move.
    /// </summary>
    public static IReadOnlyList<Point2> ContactPoints(PlacedModel start, PlacedModel target, double gap, int bearings = 32) => [.. Contacts(start, target, gap, bearings)];

    /// <summary>ContactPoints one at a time, each found only when asked for: a caller that stops at the first that serves finds no more.</summary>
    internal static IEnumerable<Point2> Contacts(PlacedModel start, PlacedModel target, double gap, int bearings = 32)
    {
        var centre = target.Placement.Position.Horizontal;
        var facing = start.Placement.Position.Horizontal - centre;
        var bearing = facing.Length > 1e-9 ? Trig.Atan2(facing.Y, facing.X) : 0;
        var other = target.BaseOutline();
        var probe = ContactProbe.For(start, target);
        var offsets = probe is null ? start.BaseOffsets() : null;
        var radius = start.Body.Base.A / 2;
        for (var k = 0; k < bearings; k++)
        {
            var angle = bearing + (k + 1) / 2 * (k % 2 == 0 ? -1 : 1) * Math.Tau / bearings;
            var dir = new Point2(Trig.Cos(angle), Trig.Sin(angle));
            // Under gap of the target with the base centred r along dir: Distance.EdgeToEdge(start there, target) < gap, the outline built as BaseOutline builds it.
            bool Under(double r)
            {
                var at = new Point2(centre.X + dir.X * r, centre.Y + dir.Y * r);
                if (probe is not null) return probe.Under(at, gap);
                Outline there = offsets is null ? new CircleOutline(at, radius) : Bodies.BaseAt(offsets, at);
                return Outline.Separation(there, other).Distance < gap;
            }
            double lo = 0, hi = 1;
            while (Under(hi) && hi < 1024) hi *= 2;
            for (var i = 0; i < 40; i++) { var mid = (lo + hi) / 2; if (Under(mid)) lo = mid; else hi = mid; }
            yield return centre + dir * hi;
        }
    }

    internal static bool Climbs(PlacedModel start, double limit, IReadOnlyList<WorldVolume> volumes, IReadOnlyList<WorldVolume> impassable, Climb? climb) =>
        climb is not null && Levels.Apply(start, limit + UnitFormation.ContactGap, volumes, impassable);
}
