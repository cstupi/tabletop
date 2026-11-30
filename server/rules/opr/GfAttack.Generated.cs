using System.Runtime.CompilerServices;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// Attacks generated from the block roll (AoF Bloodthirsty Fighter: "this model may roll +1 attack with that weapon. This rule doesn't apply to newly
/// generated attacks"). `roll-to-block` records `added_attacks` once the attacker's team takes them; the attack-sequence's `attack-end` then records the
/// weapons (GfGroups.Freeze), the count and `generated_0` as a pushing step does and repeats, and the repeat pushes one attack-sequence of that weapon at
/// the same target, whose determine-attacks reads them (`Pushed`) and writes `generated` = 1, so its own blocks offer none. A frame that took no added
/// attacks writes nothing here.
/// </summary>
public static partial class GfAttack
{
    /// <summary>determine-attacks' `generated`: this attack-sequence holds attacks another attack generated.</summary>
    public const string GeneratedKey = "generated";

    /// <summary>roll-to-block's `added_attacks`: the attacks the attacker's team took from the block roll.</summary>
    public const string AddedAttacksKey = "added_attacks";

    /// <summary>The attack-sequence's close: pushes its generated attacks first, when its block roll recorded some. Null when there are none to push.</summary>
    static StepOutcome? Generated(StepContext ctx)
    {
        if (ctx.Frame.Frame.Steps is [.., var last] && last.Step == "attack-end" && last.Values is { } recorded && recorded.ContainsKey(StepRepeat.Key))
        {
            if (ctx.History.Children.Count == 0)
                return GfGroups.Frozen(recorded) is [var weapons, ..] ? new Push(GfNames.AttackSequence, ctx.Frame.Context with { WeaponIds = weapons }) : null;
            return ctx.History.Children[^1].Finished || ctx.History.Children[^1].Abandoned ? null : new OpenAsks([]);
        }
        if (ctx.Frame.Value(GeneratedKey) == 1 || !Generates(ctx.Properties)) return null;
        var added = AddedAttacks(ctx);
        if (added <= 0) return null;
        if (ctx.Frame.Context.TargetUnitIds is not [var target, ..] || Lookup.LivingModels(ctx.State, target).Count == 0) return null;
        // "this model may roll": a holder of the weapons must still be alive (a Hazardous self-wound can kill it after the block roll).
        var held = ctx.Frame.Context.WeaponIds;
        if (ctx.Frame.Context.ActorUnitId is not { } actor
            || !Lookup.LivingModels(ctx.State, actor).Any(m => ctx.Projection.Models[m].Slot.Weapons.Any(w => held.Contains(w.Id)))) return null;
        // A group of several Quality values rolls the added attacks at the one most of its attacks were rolled at, the better on a tie.
        var quality = ByQuality(ctx.Frame.Values, "attacks_q").OrderByDescending(x => x.Attacks).ThenBy(x => x.Quality).Select(x => (int?)x.Quality).FirstOrDefault();
        if (quality is null) return null;
        var values = new Dictionary<string, int>
        {
            ["attacks_0"] = added, [$"attacks_0_q{quality}"] = added, ["defender_models_0"] = Lookup.LivingModels(ctx.State, target).Count, [$"{GeneratedKey}_0"] = 1,
        };
        if (ctx.Frame.Values.TryGetValue("in_cover", out var cover)) values["in_cover_0"] = cover;
        GfGroups.Freeze(values, [new WeaponGroup("", ctx.Frame.Context.WeaponIds, false)]);
        return new Complete([], values, Repeat: true);
    }

    /// <summary>The set has a row that can generate attacks from the block roll (RollEffects.OpponentAttackRows' shape), so no attack-sequence of a
    /// set without one reads the log for them. Cached per set.</summary>
    static bool Generates(PropertySet props) => GeneratingSets.GetValue(props, p => new StrongBox<bool>(p.AllEffects()
        .Any(e => e is { Kind: EffectKind.AddHit, TargetQuantity: TargetQuantity.Attacks, Optional: true, Subject: EffectSubject.Opponent }))).Value!;

    static readonly ConditionalWeakTable<PropertySet, StrongBox<bool>> GeneratingSets = new();

    /// <summary>The attacks this frame's resolve-hits block roll recorded as taken (`added_attacks`), read off the log.</summary>
    static int AddedAttacks(StepContext ctx)
    {
        var log = EventApplier.EffectiveLog(ctx.State.Applier.Log).Select(e => e.Payload).ToList();
        var mine = log.FindIndex(p => p is SequenceStarted s && s.FrameId == ctx.Frame.Id);
        if (mine < 0) return 0;
        var resolve = log.Skip(mine + 1).OfType<SequenceStarted>().FirstOrDefault(s => s.Sequence == GfNames.ResolveHits);
        if (resolve is null) return 0;
        return log.OfType<StepCompleted>().Where(s => s.FrameId == resolve.FrameId && s.Step == "roll-to-block").Sum(s => s.Values?.GetValueOrDefault(AddedAttacksKey) ?? 0);
    }

    /// <summary>The frame stack's melee: an attack-sequence the melee pushed, or one generated from such an attack (its parent an attack-sequence).</summary>
    internal static bool UnderMelee(FrameView? frame)
    {
        for (var f = frame; f is not null; f = f.Parent)
            if (f.Frame.Sequence != GfNames.AttackSequence) return f.Frame.Sequence == GfNames.Melee;
        return false;
    }
}
