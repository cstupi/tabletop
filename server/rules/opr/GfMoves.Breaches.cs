using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Rules;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>The move answer's geometry breaches (IGameRules.AnswerBreach): each move judged along the path its base takes.</summary>
public static partial class GfMoves
{
    /// <summary>The models on the table a moving model's path goes round, with each one's unit (MoveUnits.Of runs over Models).</summary>
    internal sealed record Others(IReadOnlyList<PlacedModel> Models, IReadOnlyList<Guid> Units)
    {
        public static readonly Others None = new([], []);

        /// <summary>Every model on the table but these, with its unit.</summary>
        public static Others Except(GameState state, IReadOnlySet<Guid> moving)
        {
            var standing = state.Projection.Models.Values.Where(x => !moving.Contains(x.Id) && x.Location is OnTable).ToList();
            return new([.. standing.Select(x => Battlefield.Placed(state, x.Id)!.Value)], [.. standing.Select(x => x.UnitId)]);
        }

        /// <summary>p.7 as the path holds it: the mover's own unit and `bases` (a charge's target) as their models' bases, every other unit as its
        /// perimeter.</summary>
        public MoveUnits For(Guid unit, IReadOnlyList<Guid>? bases) => new(Units, unit, bases);
    }

    /// <summary>
    /// p.7 "may never move through other models or units": the models on the table this answer does not move, which a moving model's path goes round;
    /// none for a region that PassesModels (p.13 Flying, Aircraft).
    /// </summary>
    static Others Standing(GameState state, MoveRegion region, IReadOnlyList<ModelRelocation> moves) =>
        region.PassesModels ? Others.None : Others.Except(state, moves.Select(m => m.ModelId).ToHashSet());

    /// <summary>The units of a charge's target (MoveRegion.ContactWith's models), which a path reaches as their models' bases; null for any other move.</summary>
    internal static IReadOnlyList<Guid>? TargetUnits(GameState state, MoveRegion region) =>
        region.ContactWith is { Count: > 0 } contact
            ? [.. contact.Where(state.Projection.Models.ContainsKey).Select(id => state.Projection.Models[id].UnitId).Distinct()]
            : null;

    /// <summary>
    /// One model's move along the path its base takes (Movement.Check), against the region's own parameters: its impassable volumes, its difficult
    /// volumes and cap (or, with `limit`, that length and no cap: the unit is held to it), the standing models in plan and height over the terrain,
    /// each other unit as its perimeter (`bases`, a charge's target, as its models' bases; p.7 "may never move through other models or units", owner
    /// ruling: along the whole path, while the 1" is held at the landing only, so a path may pass within it), and the table. p.5:
    /// "always measure so that no part of its base moves further than the total distance". The region's steep volumes are difficult for a model that
    /// starts outside one (Movement.SteepEntering, 3.6.0 p.12 Steep); with `limit` they are left out as the difficult ones are. A `leap` in it is walked
    /// to and on from, for what the model may walk (Walks), and where it lands is ground the move enters. `end` is the settled landing: over terrain with levels its height says which one the path ends on.
    /// </summary>
    static MoveCheck Route(GameState state, MoveRegion region, Guid model, PlacedModel start, Placement end, Others standing, IReadOnlyList<Guid>? bases,
        Leap? leap, double? limit = null)
    {
        var (terrain, to) = (Battlefield.Terrain(state), end.Position.Horizontal);
        var impassable = terrain.Where(v => region.ImpassableVolumeIds.Contains(v.Id)).ToList();
        var difficult = limit is null ? terrain.Where(v => region.DifficultVolumeIds.Contains(v.Id)).ToList() : [];
        var steep = limit is null && region.SteepVolumeIds is { Count: > 0 } ids ? terrain.Where(v => ids.Contains(v.Id)).ToList() : null;
        return Movement.Check(start, to, limit ?? Walks(region, model, leap), impassable, difficult, limit is null ? region.DifficultCap : null, state.Board.Table.Size,
            standing.Models, terrain, steep: steep, units: standing.For(state.Projection.Models[model].UnitId, bases), jump: leap?.Over, climb: ClimbTo(region.Climb, end));
    }

    /// <summary>
    /// p.11: "If any model in a unit moves in or through difficult terrain at any point of its move, then all models in the unit may not move more than 6"
    /// for that movement." The region's DifficultCap is what is left of that cap in this segment (null for Strider, Flying and Aircraft, which it does not
    /// bind). A model moves in or through difficult terrain when no path round every listed difficult volume fits the allowance (Route: a player going
    /// round a wood never chose to enter it). Once one does, or an earlier segment of the same move did (the move step's EnteredDifficultKey), every
    /// model moving on the table is held to the cap along its shortest path. A jump's own length is no part of what the cap holds; where it lands in
    /// difficult ground the model moved in it (owner ruling), and over it, it did not. Null when none is over. A disembark (no start to measure from) and an
    /// embark are not moves on the table and are not judged.
    /// </summary>
    public static AnswerBreachFound? DifficultCapBreach(GameState state, Ask ask, MoveRegion region, Destinations answer) =>
        DifficultCapBreach(state, state.Projection.Stack.FirstOrDefault(f => f.Id == ask.FrameId)?.Steps.Any(s => s.Values?.GetValueOrDefault(GfNames.EnteredDifficultKey) > 0) ?? false,
            region, answer, TargetUnits(state, region));

    /// <summary>The cap's breach with `earlier` saying whether an earlier segment of the move entered difficult ground; `bases`, a charge's target units.</summary>
    internal static AnswerBreachFound? DifficultCapBreach(GameState state, bool earlier, MoveRegion region, Destinations answer, IReadOnlyList<Guid>? bases)
    {
        if (region.DifficultCap is not { } cap || region.Containment?.ExitingId is not null) return null;
        var read = GfAnswers.Reading(state, region, answer);
        var standing = Standing(state, region, read.Moves);
        var starts = read.Moves.Where(m => m.To is OnTable && Battlefield.Placed(state, m.ModelId) is not null)
            .Select(m => (m.ModelId, Start: Battlefield.Placed(state, m.ModelId)!.Value, To: Battlefield.Settle(state, m.ModelId, ((OnTable)m.To).Placement), Leap: LeapOf(state, region, read, m)))
            .Where(m => m.Leap is not null || Moves(state, m.Start, Battlefield.At(state, m.ModelId, m.To))).ToList();
        if (!earlier && !starts.Any(m => Route(state, region, m.ModelId, m.Start, m.To, standing, bases, m.Leap).EntersDifficult)) return null;
        if (cap < -1e-6)
            return new(GfNames.DifficultCapRule, $"the unit moved more than {GfNames.DifficultCap:0.#}\" before, so no model may move in or through difficult terrain");
        foreach (var (id, start, to, leap) in starts)
            if (Math.Min(Walks(region, id, leap), cap) is var limit && Route(state, region, id, start, to, standing, bases, leap, limit) is { } check && check.Distance > limit + 1e-6)
                return new(GfNames.DifficultCapRule, $"the unit moved in or through difficult terrain, so no model may move more than {limit:0.#}\"{(cap < GfNames.DifficultCap - 1e-6 ? " more" : "")}; {state.Projection.Models[id].Slot.Name} moved {check.Distance:0.0}\"");
        return null;
    }

    /// <summary>
    /// The least this model must move under a minimum (MinimumBreach). Where the table has room for the minimum in some direction, the minimum:
    /// p.13 "Aircraft can't move into the table edges to move less than 30"". Where it has room in none (p.6 allows "smaller areas", p.7 keeps
    /// every base on the table), owner ruling: it moves as far as it can in the direction taken, the room towards `toward` (Movement.RoomAlong);
    /// with no direction taken, as far as the table lets its whole base go (Movement.FarthestOnTable).
    /// </summary>
    public static double Minimum(GameState state, PlacedModel start, double minimum, Point2? toward = null)
    {
        var size = state.Board.Table.Size;
        var farthest = Movement.FarthestOnTable(start, size).Distance;
        if (farthest >= minimum) return minimum;
        return toward is { } t && t.DistanceTo(start.Placement.Position.Horizontal) > 1e-6 ? Movement.RoomAlong(start, t, size) : farthest;
    }

    /// <summary>The table has room for this model's minimum in some direction (Minimum).</summary>
    static bool HasRoomFor(GameState state, PlacedModel start, double minimum) => Movement.FarthestOnTable(start, state.Board.Table.Size).Distance >= minimum;

    /// <summary>
    /// A relocation of a listed model that the move steps do not read (GfAnswers.Unread): an Inside the Ask did not offer, a move out of a container
    /// the Ask is not exiting, a move farther than the table's diagonal, or one to the shelf. Refused under strict instead of applied as nothing. So is a
    /// jump they do not read (GfAnswers.UnreadJump): a rule the Ask does not offer the model, or farther than the rule places it.
    /// </summary>
    public static AnswerBreachFound? NotOfferedBreach(GameState state, MoveRegion region, Destinations answer)
    {
        if (GfAnswers.Unread(state, region, answer) is { } m)
            return new(GfNames.MoveNotOfferedRule, $"the move Ask does not offer {state.Projection.Models[m.ModelId].Slot.Name} that relocation");
        if (GfAnswers.UnreadJump(state, region, answer) is not { } jump) return null;
        var name = state.Projection.Models.GetValueOrDefault(jump.ModelId)?.Slot.Name ?? "a model";
        return new(GfNames.MoveNotOfferedRule, Offer(region, jump) is { } offer && GfAnswers.Length(jump) > offer.Within + 1e-6
            ? $"{offer.Rule} places {name} within {offer.Within:0.#}\" of where it is, not {GfAnswers.Length(jump):0.0}\" away"
            : $"the move Ask does not offer {name} that {jump.Rule}");
    }

    /// <summary>
    /// The geometry of each move on the table, against the Ask's own parameters, read as the steps apply it (GfAnswers.Moves), along the shortest
    /// path the base can take (Movement.Check; p.5 "always measure so that no part of its base moves further than the total distance"). In order:
    /// p.7 "models may also never move outside of the battlefield (no part of them, at any point)" (a model already standing off the table, which only a
    /// hand move can do, is not judged for it); p.11 "Units may not move through impassable terrain" (the volumes the Ask lists, refused when no path
    /// round them fits and the straight line meets one; one the model's base already touches where it stands, which again only a hand move can do,
    /// it may head out of but not move along or deeper into); p.7 "as long as no part of their bases
    /// move further than the total movement distance" (the Ask's Allowance); and p.11 "may not end their move partially overhanging gaps or terrain"
    /// with p.7 "physically impossible locations" (LandsInImpassable, against every impassable volume on the table, whether or not the Ask lists it:
    /// a Flying unit's Ask lists none, p.13). An Aircraft's move, its action's or another team's (the region's IgnoresTerrain), is exempt from the
    /// landing: p.13 "Aircraft ignore all units and terrain when moving and stopping". Over terrain with levels the landing also has its
    /// whole base on a raised floor (Levels.Supported), and no step on the way is more than the region's Climb (3.6.1 p.12 Climbable). A model answered where it stands has not moved and is not judged. A disembark is
    /// judged by ExitPlacement instead: p.15 "must stay fully within 6" of it when exiting" and p.7's table edge. p.7's contact
    /// clauses are ContactBreach's; coherency is not judged. A jump in the move (LeapOf) is over what lies between: the walk to it and the walk on are
    /// judged together, for what the model may walk (Walks), and neither end of it is off the table or in what the walk may not meet.
    /// </summary>
    public static AnswerBreachFound? PathBreach(GameState state, MoveRegion region, Destinations answer)
    {
        var terrain = Battlefield.Terrain(state);
        var impassable = terrain.Where(v => region.ImpassableVolumeIds.Contains(v.Id)).ToList();
        var landing = region.IgnoresTerrain ? [] : Declared(terrain, TerrainDeclarations.Impassable);
        var size = state.Board.Table.Size;
        var read = GfAnswers.Reading(state, region, answer);
        foreach (var m in read.Moves)
        {
            if (m.To is not OnTable to) continue;
            var name = state.Projection.Models[m.ModelId].Slot.Name;
            if (m.From is Inside from)
            {
                if (ExitPlacement(state, m.ModelId, from.ContainerId, to.Placement, region.Containment?.ExitWithin ?? GfNames.ExitWithin) is null)
                    return new(GfNames.MoveExitRule, $"{name} must be placed fully within {region.Containment?.ExitWithin ?? GfNames.ExitWithin:0.#}\" of the transport, on the table and clear of impassable terrain");
                continue;
            }
            // A placement from the shelf (GfReserves: "fully within 6" of it") is held to the region's anchor as a disembark is to its transport.
            if (m.From is OnShelf && region.Containment is { ExitingId: { } anchor, ExitWithin: { } reach })
            {
                if (ExitPlacement(state, m.ModelId, anchor, to.Placement, reach) is null)
                    return new(GfNames.MoveExitRule, $"{name} must be placed fully within {reach:0.#}\" of {state.Projection.Models[anchor].Slot.Name}, on the table and clear of impassable terrain");
                continue;
            }
            if (Battlefield.Placed(state, m.ModelId) is not { } start) continue;
            var destination = to.Placement.Position.Horizontal;
            var leap = LeapOf(state, region, read, m);
            var settled = Battlefield.Settle(state, m.ModelId, to.Placement);
            var landed = Battlefield.At(state, m.ModelId, settled);
            if (leap is null && !Moves(state, start, landed)) continue;
            var allowed = Walks(region, m.ModelId, leap);
            var climb = ClimbTo(region.Climb, settled);
            MoveCheck Path(IReadOnlyList<WorldVolume> walls) => Movement.Check(start, destination, allowed, walls, [], null, size, surfaces: terrain, jump: leap?.Over, climb: climb);
            var check = Path(impassable);
            if (check.LeavesTable && Table.ContainsBase(size, start))
                return new(GfNames.MoveOffTableRule, $"{name} would leave the table: models may never move outside of the battlefield");
            if (check.Level is not null && LandsInImpassable(state, m.ModelId, settled, landing))
                return new(GfNames.MoveImpassableRule, $"{name} would end its move in impassable terrain");
            if (!region.IgnoresTerrain && !Levels.Supported(landed, terrain))
                return new(GfNames.MoveImpassableRule, $"{name} would end its move partly off a floor");
            // Over levels, a straight line that meets a floor is no wall: what stops the move is the step, the length or the impassable terrain, in that order.
            if (check is { CrossesImpassable: true, Level: not null } && Path([]) is var open && (open.CrossesImpassable || open.Distance > allowed + 1e-6))
            {
                if (open is { CrossesImpassable: true } && open.Distance <= allowed + 1e-6)
                    return new(GfNames.MoveImpassableRule, $"{name} would climb more than {region.Climb:0.#}\" in one step");
                check = open with { CrossesImpassable = false };
            }
            if (check.CrossesImpassable)
                return new(GfNames.MoveImpassableRule, $"{name} would move through impassable terrain");
            if (LandsInImpassable(state, m.ModelId, settled, landing))
                return new(GfNames.MoveImpassableRule, $"{name} would end its move in impassable terrain");
            if (check.Distance > allowed + 1e-6)
                return new(GfNames.MoveAllowanceRule, $"{name} moved {check.Distance:0.##}\", more than the {allowed:0.#}\" allowed{(leap?.Offer.Less > 0 ? $" with {leap.Offer.Rule}" : "")}");
        }
        return null;
    }

    /// <summary>
    /// p.13 Aircraft: "Aircraft can't move into the table edges to move less than 30"" — the move is mandatory. The region's MinDistance is that 30";
    /// every listed model on the table must move at least that far. Where the table has no room for it in any direction, the model must go as far
    /// as it can in the direction taken (Minimum): p.13 assumes 30" of room, which p.6's 6'x4' table always has, but p.6 allows "smaller areas"
    /// and p.7 keeps every base on the table. The answer is read as the move step applies it (GfAnswers.Moves): a model
    /// it leaves out, or whose relocation that reading drops, has not moved. Null when every model went far enough.
    /// </summary>
    public static AnswerBreachFound? MinimumBreach(GameState state, MoveRegion region, Destinations answer)
    {
        if (region.MinDistance is not { } minimum) return null;
        var moves = GfAnswers.Moves(state, region, answer);
        foreach (var id in region.ModelIds)
        {
            if (Battlefield.Placed(state, id) is not { } start) continue;
            var to = moves.FirstOrDefault(m => m.ModelId == id)?.To is OnTable on ? on.Placement.Position.Horizontal : start.Placement.Position.Horizontal;
            var required = Minimum(state, start, minimum, to);
            var moved = start.Placement.Position.Horizontal.DistanceTo(to);
            if (moved < required - 1e-6)
                return new(GfNames.AircraftMinimumRule, $"an Aircraft must move at least {required:0.#}\", and {state.Projection.Models[id].Slot.Name} moved {moved:0.##}\"");
        }
        return null;
    }
}
