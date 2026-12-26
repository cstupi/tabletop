using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;

namespace Tabletop.Rules.Opr;

/// <summary>
/// "The closest valid target" (AoF army-book rules; army-books spec → A, main spec → Rulings 3): judged for the unit; distance is unit to unit; units
/// tied for closest are all the closest. `declare-targets` and `charge-target` record `closest_&lt;target&gt;` on their frame for each picked target
/// among the closest, and only for a unit whose rules read `closest_target`, so a game of rules that do not writes nothing. `AttackInteraction`
/// reads the key off the nearest enclosing shooting or charge frame of the same actor; a frame without it (a log written before) reads false.
/// </summary>
public static class GfTargets
{
    const string KeyPrefix = "closest_";
    const double Tie = 0.01;

    /// <summary>Every candidate within 0.01" of the least unit-to-unit distance.</summary>
    public static IReadOnlyList<Guid> Closest(GameState state, Guid unit, IReadOnlyList<Guid> candidates)
    {
        // A unit charging out of its Transport has no position of its own: its distances are the Transport's, as its charge reach is (GfMelee.ChargeTargets).
        double? From(Guid target) => Lookup.ContainerOf(state, unit) is not { } container ? Battlefield.UnitDistance(state, unit, target)
            : Lookup.LivingModels(state, target).Select(m => (double?)Battlefield.Distance(state, container, m)).Min();
        var distances = candidates.Select(c => (Unit: c, Distance: From(c))).Where(x => x.Distance is not null).ToList();
        if (distances.Count == 0) return [];
        var least = distances.Min(x => x.Distance!.Value);
        return [.. distances.Where(x => x.Distance!.Value <= least + Tie).Select(x => x.Unit)];
    }

    /// <summary>Some entry on the unit's living models, their weapons, the unit or its grants reads `closest_target` (grants of grants included).</summary>
    public static bool ReadsClosest(StepContext ctx, Guid unit)
    {
        var models = Lookup.AliveModels(ctx.State, unit).Select(m => ctx.Projection.Models[m].Slot).ToList();
        var names = models.SelectMany(m => m.Properties.Concat(m.Weapons.SelectMany(w => w.Properties))).Select(p => p.Name)
            .Concat(Lookup.UnitProperties(ctx.State, ctx.Properties, unit).Select(p => p.Name))
            .Concat(ctx.Projection.Units[unit].Grants.Select(g => g.EntryName));
        return ctx.Properties.Reads(ConditionKind.ClosestTarget, names);
    }

    /// <summary>The closest of the candidates for a unit that reads it; null otherwise (the target Asks' `Closest`).</summary>
    public static IReadOnlyList<Guid>? Offered(StepContext ctx, Guid unit, IReadOnlyList<Guid> candidates) =>
        ReadsClosest(ctx, unit) ? Closest(ctx.State, unit, candidates) : null;

    /// <summary>The keys for the picked targets the Ask listed as closest; null when none, so the step records no values.</summary>
    public static IReadOnlyDictionary<string, int>? Keys(IReadOnlyList<Guid>? closest, IEnumerable<Guid> picked)
    {
        if (closest is null) return null;
        var keys = picked.Where(closest.Contains).Distinct().ToDictionary(Key, _ => 1);
        return keys.Count == 0 ? null : keys;
    }

    /// <summary>The attack's target is the actor's closest valid target, read off the nearest enclosing shooting or charge frame.</summary>
    public static bool IsClosest(FrameView? frame, Guid actor, Guid target)
    {
        for (var f = frame; f is not null; f = f.Parent)
            if (f.Frame.Sequence is GfNames.Shooting or GfNames.ChargeSeq)
                return f.Frame.Context.ActorUnitId == actor && f.Values.GetValueOrDefault(Key(target)) == 1;
        return false;
    }

    static string Key(Guid target) => $"{KeyPrefix}{target:N}";
}
