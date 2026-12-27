using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Rules;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// Reanimation (army-book rules spec, batch 7): "When a unit where all models have this rule is activated, roll as many dice as the max. number of
/// models/wounds it could restore. For each 5+ you may restore one model/wound. Note that new models may only be restored if they can be placed in
/// coherency with non-restored models." Read: the dice are the unit's killed models plus the wounds its models in play carry; each success restores a
/// killed model first (placed by the engine within 1" of a model in play, on no base: p.7's coherency), then a wound.
/// </summary>
public static class GfReanimation
{
    public const string Reanimation = "Reanimation";
    const int Threshold = 5;

    /// <summary>The unit's Reanimation roll as its activation starts (activation-terrain's first run): the number of 5+ results; 0 when it rolls
    /// nothing or none succeed.</summary>
    public static int Roll(StepContext ctx, Guid unit)
    {
        if (!Lookup.UnitHas(ctx.State, ctx.Properties, unit, Reanimation)) return 0;
        var inPlay = Lookup.LivingModels(ctx.State, unit);
        if (inPlay.Count == 0) return 0;
        var killed = ctx.Projection.Units[unit].Definition.Models.Count(m => ctx.Projection.Models[m.Id].Location is OnShelf);
        var dice = Math.Min(killed + inPlay.Sum(m => ctx.Projection.Models[m].Wounds), GfRuleHits.MaxDealt);
        if (dice == 0) return 0;
        var record = ctx.Roll(new Tabletop.Engine.Dice.RollPlan(Reanimation, Threshold, [], ctx.Rules.RollSpec(GfNames.Hit).Convention, null, new HashSet<int>()), dice);
        ctx.Applied.Add(Reanimation);
        return Tabletop.Engine.Dice.RollOutcome.Successes(record);
    }

    /// <summary>
    /// "For each 5+ you may restore one model/wound": the activation-terrain repeats restore the roll's successes, killed models first, then wounds.
    /// The owning team is asked which (`reanimation`, one option per kind) only while the models left outnumber the successes and are not alike: an
    /// answer restores one, and the step repeats with what is left. Null when nothing can be restored.
    /// </summary>
    public static StepOutcome? Offer(StepContext ctx, Guid unit, int successes)
    {
        if (ctx.History.LastClosed(Question) is { } closed)
        {
            // Restore or No, which older logs asked for the whole roll.
            if (closed.Single is Chosen { OptionId: "restore" }) return Restored(Restores(ctx, unit, successes).Changes, 0);
            if (closed.Ask.Legal is Options { Choices: [{ Id: "restore" }, ..] }) return Restored([], 0);
            var picked = GfAnswers.Option(closed) is { } option && Guid.TryParseExact(option.Id, "N", out var id) ? id : (Guid?)null;
            return Restored(Restores(ctx, unit, 1, picked).Changes, successes - 1);
        }
        var inPlay = Lookup.LivingModels(ctx.State, unit);
        var standing = Standing(ctx);
        var killed = Killed(ctx, unit).Where(m => Spot(ctx.State, m.Id, inPlay, standing) is not null).ToList();
        if (killed.Count > successes && Kinds(killed) is { Count: > 1 } models) return Pick(ctx, unit, "model to restore", models, successes);
        // The models come back first; a choice between the wounded is asked once they have.
        var (changes, back) = Restores(ctx, unit, killed.Count > 0 ? Math.Min(successes, killed.Count) : 0);
        if (back > 0 && back < successes) return Restored(changes, successes - back);
        if (back > 0) return Restored(changes, 0);
        var wounded = Wounded(ctx, unit);
        if (wounded.Sum(m => m.Wounds) > successes && Kinds(wounded) is { Count: > 1 } hurt) return Pick(ctx, unit, "model to heal a wound on", hurt, successes);
        return Restores(ctx, unit, successes).Changes is { Count: > 0 } healed ? Restored(healed, 0) : null;
    }

    public const string Question = "reanimation";

    /// <summary>The changes, and how many successes the next repeat still has; none left closes the rule for this activation.</summary>
    static Complete Restored(IReadOnlyList<StateChange> changes, int left) =>
        new(changes, new Dictionary<string, int> { ["reanimation_restores"] = left, ["reanimation_asked"] = left > 0 ? 0 : 1 }, Repeat: true);

    static OpenAsks Pick(StepContext ctx, Guid unit, string what, IReadOnlyList<ModelInPlay> kinds, int left) =>
        new([ctx.Ask(Question, $"{Reanimation}: pick a {what}{(left > 1 ? $" ({left} left)" : "")}", ctx.TeamOf(unit)!.Value, new Options([.. kinds.Select(m => new AskOption(m.Id.ToString("N"), Label(m, kinds), m.Location is OnTable ? [m.Id] : []))]), rule: Reanimation)]);

    /// <summary>One model of each kind, in the unit's order: alike are models of the same weapons, rules, stats and wounds left to heal.</summary>
    static IReadOnlyList<ModelInPlay> Kinds(IReadOnlyList<ModelInPlay> models) => [.. models.DistinctBy(m => string.Join('|',
        Armed(m), Rules(m), string.Join(',', m.Slot.Stats.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => $"{s.Key}={s.Value}")), m.Location is OnTable ? m.Wounds : 0))];

    static string Armed(ModelInPlay m) => string.Join(", ", m.Slot.Weapons.GroupBy(w => w.Name).Select(g => g.Count() > 1 ? $"{g.Count()}x {g.Key}" : g.Key));
    static string Rules(ModelInPlay m) => string.Join(", ", m.Slot.Properties.Select(Named));
    static string Named(PropertyInstance p) => p.Parameter is { } x ? $"{p.Name}({x})" : p.Name;

    /// <summary>"Warrior (Rifle, Claw)": the entry's name and its weapons, the rules the other kinds lack when their weapons are the same, and the wounds on a model in play.</summary>
    static string Label(ModelInPlay m, IReadOnlyList<ModelInPlay> kinds)
    {
        var name = m.Slot.Name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd();
        var twins = kinds.Where(k => k.Id != m.Id && Armed(k) == Armed(m)).ToList();
        var own = m.Slot.Properties.Where(p => twins.Any(t => !t.Slot.Properties.Contains(p))).Select(Named);
        var words = string.Join(", ", new[] { Armed(m) }.Concat(own).Where(w => w.Length > 0));
        return (words.Length > 0 ? $"{name} ({words})" : name) + (m.Location is OnTable && m.Wounds > 0 ? $", {m.Wounds} wound{(m.Wounds == 1 ? "" : "s")}" : "");
    }

    static List<ModelInPlay> Killed(StepContext ctx, Guid unit) =>
        [.. ctx.Projection.Units[unit].Definition.Models.Select(m => ctx.Projection.Models[m.Id]).Where(m => m.Location is OnShelf)];
    static List<ModelInPlay> Wounded(StepContext ctx, Guid unit) =>
        [.. Lookup.LivingModels(ctx.State, unit).Select(m => ctx.Projection.Models[m]).Where(m => m.Wounds > 0)];
    static List<PlacedModel> Standing(StepContext ctx) =>
        [.. ctx.Projection.Models.Values.Where(m => m.Location is OnTable).Select(m => Battlefield.Placed(ctx.State, m.Id)!.Value)];

    /// <summary>What the successes restore, the picked model before the others: a killed model first ("new models may only be restored if they can be
    /// placed in coherency with non-restored models": placed by the engine within 1" of a model in play, on no base, p.7), then a wound. Models: how many came back.</summary>
    static (IReadOnlyList<StateChange> Changes, int Models) Restores(StepContext ctx, Guid unit, int restore, Guid? picked = null)
    {
        var inPlay = Lookup.LivingModels(ctx.State, unit);
        var changes = new List<StateChange>();
        var placed = Standing(ctx);
        var moves = new List<ModelRelocation>();
        foreach (var model in Killed(ctx, unit).OrderBy(m => m.Id == picked ? 0 : 1))
        {
            if (restore == 0) break;
            if (Spot(ctx.State, model.Id, inPlay, placed) is not { } at) continue;
            moves.Add(new ModelRelocation(model.Id, model.Location, new OnTable(at)));
            if (model.Wounds > 0) changes.Add(new WoundsSet(model.Id, 0));
            placed.Add(Battlefield.At(ctx.State, model.Id, at));
            restore--;
        }
        if (moves.Count > 0) changes.Insert(0, new ModelsMoved(moves));
        foreach (var model in Wounded(ctx, unit).OrderBy(m => m.Id == picked ? 0 : 1))
        {
            if (restore == 0) break;
            var back = Math.Min(restore, model.Wounds);
            changes.Add(new WoundsSet(model.Id, model.Wounds - back));
            restore -= back;
        }
        return (changes, moves.Count);
    }

    /// <summary>Within the table's edges by an inch (the frame's origin is the table's corner).</summary>
    static bool OnTable(Placement p, TableSize size) =>
        p.Position.X >= 1 && p.Position.Y >= 1 && p.Position.X <= size.Width - 1 && p.Position.Y <= size.Length - 1;

    /// <summary>A placement for a restored model within 1" of a model in play of its unit, touching no other base and on the table; null when there is none.</summary>
    static Placement? Spot(GameState state, Guid model, IReadOnlyList<Guid> unitInPlay, IReadOnlyList<PlacedModel> placed)
    {
        var size = state.Board.Table.Size;
        foreach (var anchor in unitInPlay)
        {
            var at = ((OnTable)state.Projection.Models[anchor].Location).Placement;
            for (var d = 0.5; d <= 4; d += 0.25)
                for (var a = 0; a < 360; a += 30)
                {
                    var p = new Placement(at.Position with { X = at.Position.X + d * Trig.Cos(a * Math.PI / 180), Y = at.Position.Y + d * Trig.Sin(a * Math.PI / 180) }, at.Yaw);
                    if (OnTable(at, size) && !OnTable(p, size)) continue;
                    var body = Battlefield.At(state, model, p);
                    var gap = Distance.EdgeToEdge(body, Battlefield.Placed(state, anchor)!.Value);
                    if (gap <= 0.01 || gap > 1) continue;
                    if (placed.Any(o => Distance.EdgeToEdge(body, o) <= 0.01)) continue;
                    return Battlefield.Settle(state, model, p);
                }
        }
        return null;
    }
}
