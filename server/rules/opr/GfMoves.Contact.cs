using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Rules;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

public static partial class GfMoves
{
    /// <summary>
    /// p.7's contact clauses for a move answer, read as the steps apply it, the landing judged where it rests. "Or be placed in physically
    /// impossible locations": move_overlap, a landing on any other model's base, the moving unit's own landings included. "May never be within 1” of
    /// models from other units, unless they are taking a Charge action": move_separation, a landing within the region's Separation of another
    /// unit's model (Distance.BodyToBody), which a Charge's regions leave null; judged before the path, so a landing too close is never read as a
    /// path through. Owner ruling (2026-12-10, #102): the 1" is held at the landing only, so a path may pass within 1" of a unit on the way. Then the
    /// path (Route; owner ruling: "never move through" holds along the whole path): "may never move through other models or units (friendly or
    /// enemy), even if they are taking a Charge action": move_through_models, when no path round every other unit's perimeter and the models of the
    /// mover's own unit and a charge's target fits the move but one through them does; not for a region that PassesModels (p.13 Flying, Aircraft).
    /// Owner ruling: movement takes elevation into account, so all are judged in three dimensions and a model can cross above a model on a lower
    /// level. A game without melee separation (p.10: "players may agree not to separate units by 1" ... units can still freely activate, move,
    /// shoot, charge, etc. despite being in contact") holds no model to the 1" from a unit the mover was in contact with, within that 1", when the
    /// move started. A jump in the move (LeapOf) passes over models; on the way it lands on none, and inside no other unit, as a path crosses none, and
    /// the 1" is not held there (owner ruling: "only when move ends").
    /// </summary>
    public static AnswerBreachFound? ContactBreach(GameState state, MoveRegion region, Destinations answer) => ContactBreach(state, region, answer, TargetUnits(state, region));

    /// <summary>ContactBreach with a charge's target units given (`bases`): a charge judged without its draw-in has no ContactWith.</summary>
    internal static AnswerBreachFound? ContactBreach(GameState state, MoveRegion region, Destinations answer, IReadOnlyList<Guid>? bases)
    {
        var read = GfAnswers.Reading(state, region, answer);
        var exempt = region.Separation is { } gap && !GfOptions.Of(state).MeleeSeparation ? InContact(state, read.Moves, gap) : [];
        return Contact(state, read, region.Separation, region.PassesModels, exempt, region, bases);
    }

    /// <summary>The other units with a model within gap of a moving model where it stands now.</summary>
    static HashSet<Guid> InContact(GameState state, IReadOnlyList<ModelRelocation> moves, double gap)
    {
        var p = state.Projection;
        var movers = moves.Where(m => p.Models.ContainsKey(m.ModelId)).Select(m => Battlefield.Placed(state, m.ModelId)).OfType<PlacedModel>().ToList();
        var units = moves.Where(m => p.Models.ContainsKey(m.ModelId)).Select(m => p.Models[m.ModelId].UnitId).ToHashSet();
        return p.Models.Values.Where(o => !units.Contains(o.UnitId) && Battlefield.Placed(state, o.Id) is { } at
                && movers.Any(m => Distance.BodyToBody(m, at) < gap - 1e-6)).Select(o => o.UnitId).ToHashSet();
    }

    /// <summary>A hand placement (IGameRules.PlacementBreach) is held to "physically impossible locations" only.</summary>
    public static AnswerBreachFound? OverlapBreach(GameState state, IReadOnlyList<ModelRelocation> moves) => Contact(state, new Destinations(moves), null, passesModels: true, new HashSet<Guid>(), null, null);

    /// <summary>p.7 as well: a model placed by hand rests its whole base on something (Levels.Held), not on a wall's top or over a floor's edge.</summary>
    public static AnswerBreachFound? FootingBreach(GameState state, IReadOnlyList<ModelRelocation> moves)
    {
        var terrain = Battlefield.Terrain(state);
        foreach (var m in moves)
            if (m.To is OnTable to && state.Projection.Models.TryGetValue(m.ModelId, out var model)
                && !Levels.Held(Battlefield.At(state, m.ModelId, Battlefield.Settle(state, m.ModelId, to.Placement)), terrain))
                return new(GfNames.MoveImpassableRule, $"{model.Slot.Name} would stand partly off a floor");
        return null;
    }

    static AnswerBreachFound? Contact(GameState state, Destinations read, double? separation, bool passesModels, IReadOnlySet<Guid> separationExempt,
        MoveRegion? region, IReadOnlyList<Guid>? bases)
    {
        var p = state.Projection;
        var moves = read.Moves.Where(m => m.To is OnTable && p.Models.ContainsKey(m.ModelId)).DistinctBy(m => m.ModelId).ToList();
        var moving = moves.Select(m => m.ModelId).ToHashSet();
        var landed = moves.ToDictionary(m => m.ModelId, m => Battlefield.At(state, m.ModelId, Battlefield.Settle(state, m.ModelId, ((OnTable)m.To).Placement)));
        var standing = p.Models.Values.Where(x => !moving.Contains(x.Id) && x.Location is OnTable)
            .Select(x => (x.Id, x.UnitId, At: Battlefield.Placed(state, x.Id)!.Value)).ToList();
        var everyone = standing.Concat(landed.Select(kv => (Id: kv.Key, p.Models[kv.Key].UnitId, At: kv.Value))).ToList();
        var others = new Others([.. standing.Select(o => o.At)], [.. standing.Select(o => o.UnitId)]);
        string UnitName(Guid? id) => id is { } u && p.Units.TryGetValue(u, out var found) ? found.Definition.Name : "another unit";
        var leaps = moves.Where(_ => region is not null).Select(m => (m.ModelId, Leap: LeapOf(state, region!, read, m))).Where(x => x.Leap is not null).ToDictionary(x => x.ModelId, x => x.Leap);
        foreach (var m in moves.Where(m => leaps.ContainsKey(m.ModelId) || Battlefield.Placed(state, m.ModelId) is not { } from || Moves(state, from, landed[m.ModelId])))
        {                                                                                  // a model answered where it stands has not moved
            var (name, unit, at) = (p.Models[m.ModelId].Slot.Name, p.Models[m.ModelId].UnitId, landed[m.ModelId]);
            if (everyone.Any(o => o.Id != m.ModelId && Overlap.Bases(at, o.At)))
                return new(GfNames.MoveOverlapRule, $"{name} would be placed on another model's base: models may never be placed in physically impossible locations");
            if (separation is { } gap && everyone.Any(o => o.UnitId != unit && !separationExempt.Contains(o.UnitId) && Distance.BodyToBody(at, o.At) < gap - 1e-6))
                return new(GfNames.MoveSeparationRule, $"{name} would end within {gap:0.#}\" of another unit's model: models may never be within 1\" of models from other units");
            if (passesModels || region is null || Battlefield.Placed(state, m.ModelId) is not { } start) continue;
            var path = Route(state, region, m.ModelId, start, at.Placement, others, bases, leaps.GetValueOrDefault(m.ModelId));
            if (path.CrossesModels)
                return new(GfNames.MoveThroughModelsRule, $"{name} would move through {UnitName(path.Unit)}: models may never move through other models or units");
        }
        return null;
    }
}
