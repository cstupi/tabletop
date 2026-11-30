using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// Feats ("Once per game, when this unit attacks, you may use this rule so that …": Piercing Feat, Precision Feat): an entry whose acting rows (no roll,
/// no at_point) carry `usage_count lt 1 [game]`. At the attack's start (shooting's attack-start, melee-start for each side) the attacking unit's team is
/// asked `use_rule` (Yes or No, a pass is No) for each such entry it holds that acts on this attack and that no earlier frame used; the answer rides the
/// shooting or melee frame as `use_&lt;unit&gt;_&lt;entry&gt;`. Every interaction inside the frame names the Feats it did not take (Interaction.OnceUnused),
/// so a Yes acts on each of the frame's attacks and nothing else does.
/// </summary>
public static partial class GfAttack
{
    public static bool IsFeat(CatalogEntry e) =>
        e.Effects.Any(f => f.Kind != EffectKind.Roll && OncePerGame(f) && !f.Conditions.Any(c => c.Kind == ConditionKind.AtPoint));

    static string FeatKey(Guid unit, string entry) => $"use_{unit:N}_{entry}";

    /// <summary>The nearest shooting or melee frame: the attack whose start asked the Feats.</summary>
    static FrameView? AttackFrame(FrameView? frame)
    {
        for (var f = frame; f is not null; f = f.Parent)
            if (f.Frame.Sequence is GfNames.Shooting or GfNames.Melee) return f;
        return null;
    }

    /// <summary>The Feats the unit holds (on its definition, a model's slot or a grant).</summary>
    static IEnumerable<string> FeatsHeld(GameState state, PropertySet props, Guid unit)
    {
        var u = state.Projection.Units[unit];
        return u.Definition.Properties.Select(p => p.Name)
            .Concat(u.Definition.Models.SelectMany(m => m.Properties).Select(p => p.Name))
            .Concat(u.Grants.Select(g => g.EntryName))
            .Distinct().Where(n => props.Entry(n) is { Played: true } e && IsFeat(e));
    }

    /// <summary>Both parties' Feats but those the attacker took on the frame: null when there are none, so an interaction without Feats is unchanged.</summary>
    static IReadOnlySet<string>? OnceUnused(GameState state, PropertySet props, FrameView? frame, Guid attacker, Guid defender)
    {
        var attack = AttackFrame(frame);
        var unused = FeatsHeld(state, props, attacker).Where(n => attack?.Values.GetValueOrDefault(FeatKey(attacker, n)) != 1)
            .Concat(state.Projection.Units.ContainsKey(defender) ? FeatsHeld(state, props, defender) : []).ToHashSet();
        return unused.Count == 0 ? null : unused;
    }

    /// <summary>Whether an earlier frame took the unit's Feat.</summary>
    static bool FeatUsed(GameState state, Guid unit, string entry)
    {
        var key = FeatKey(unit, entry);
        return EventApplier.EffectiveLog(state.Applier.Log).Any(e => e.Payload is StepCompleted { Values: { } v } && v.GetValueOrDefault(key) == 1);
    }

    /// <summary>The unit's unused Feats with a row acting on this attack (its other conditions holding against one of the opponents), in name order.</summary>
    static IReadOnlyList<string> FeatsOffered(StepContext ctx, Guid unit, IReadOnlyList<Guid> opponents, AttackKind kind)
    {
        if (Lookup.LivingModels(ctx.State, unit).Count == 0) return [];
        var held = FeatsHeld(ctx.State, ctx.Properties, unit).Where(n => !FeatUsed(ctx.State, unit, n)).ToHashSet();
        if (held.Count == 0) return [];
        var parties = GfHooks.HolderParties(ctx.State, ctx.Properties, unit);
        var offered = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var ix in AttackStartInteractions(ctx, unit, opponents, kind, withFaces: false).SelectMany(ix => parties.Select(p => ix with { Attacker = p, Point = null, OnceUnused = null })))
        {
            var live = LiveProperties.Settle(ix);
            foreach (var p in live.On(Side.Attacker).Where(p => held.Contains(p.Entry.Name)))
                if (p.Effects.Any(f => OncePerGame(f) && Conditions.Hold(ix, Side.Attacker, f, p, null, live))) offered.Add(p.Entry.Name);
        }
        return [.. offered];
    }

    /// <summary>The use_rule Asks for each attacking unit's Feats, one at a time; the answers so far go into `values`. Null once every Feat is answered.</summary>
    public static StepOutcome? AskFeats(StepContext ctx, IReadOnlyList<(Guid Unit, IReadOnlyList<Guid> Opponents)> attackers, AttackKind kind, Dictionary<string, int> values)
    {
        var offers = attackers.SelectMany(a => FeatsOffered(ctx, a.Unit, a.Opponents, kind).Select(e => (a.Unit, Entry: e))).ToList();
        var answers = ctx.History.Asks.Where(a => a.Closed && a.Ask.Question == UseRule).ToList();
        for (var i = 0; i < Math.Min(offers.Count, answers.Count); i++)
            values[FeatKey(offers[i].Unit, offers[i].Entry)] = answers[i].Single is Chosen { OptionId: "yes" } ? 1 : 0;
        if (answers.Count >= offers.Count) return null;
        var (unit, entry) = offers[answers.Count];
        return new OpenAsks([ctx.Ask(UseRule, $"Use {entry}?", ctx.TeamOf(unit)!.Value,
            new Options([new AskOption("yes", "Yes", [unit]), new AskOption("no", "No", [])]), allowPass: true)]);
    }
}
