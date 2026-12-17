using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// Feats ("Once per game, when this unit attacks, you may use this rule so that …": Piercing Feat, Precision Feat): an entry whose acting rows (no roll,
/// no at_point) carry `usage_count lt 1 [game]`. The attacking unit's team is asked `use_rule` (Yes or No, a pass is No) for each such entry it holds
/// that acts on this attack and that no earlier frame used: the shooter at shooting's attack-start, the charger at melee-start, the defender in counter
/// before a Counter strike or in strike-choice once it strikes back. The answer rides the shooting or melee frame as `use_&lt;unit&gt;_&lt;entry&gt;`. Every interaction inside the frame names the Feats it did not take (Interaction.OnceUnused),
/// so a Yes acts on each of the frame's attacks and nothing else does.
/// </summary>
public static partial class GfAttack
{
    public static bool IsFeat(CatalogEntry e) =>
        e.Effects.Any(f => f.Kind != EffectKind.Roll && OncePerGame(f) && !f.Conditions.Any(c => c.Kind == ConditionKind.AtPoint));

    /// <summary>`use_&lt;unit&gt;_&lt;entry&gt;`: a unit's answer to a "you may use this rule" Ask, on the frame that asked (a Feat on the shooting or melee frame, an
    /// optional roll on the activation's frame, GfHooks.OptionalRoll). FeatUsed scans the whole log for it, so a Feat and an optional roll must never share
    /// an entry name. Protection Feat's `use_&lt;entry&gt;` on its deal-wounds frame is another key.</summary>
    public static string FeatKey(Guid unit, string entry) => $"use_{unit:N}_{entry}";

    /// <summary>A rule's own die read by its raw face against the row's threshold (Unpredictable's table, Reckless Piercing's 2+): never modified, so p.5's natural 1 does not decide it.
    /// `picks`: the roll is a table, each face stamped (Die.Triggered) with what it picks (Picks).</summary>
    public static RollRecord RawRoll(StepContext ctx, string entry, Effect row, bool picks = false) =>
        ctx.Roll(new Tabletop.Engine.Dice.RollPlan(entry, row.Threshold, [], ctx.Rules.RollSpec(GfNames.Hit).Convention, RequiredRaw: row.Threshold, new HashSet<int>()), Math.Max(1, row.Amount ?? 1),
            picks ? d => Picks(entry, row, d.Raw) : null);

    /// <summary>What a table roll's face picks, for the log: each child of the row whose roll_result on the row's own roll holds against the face,
    /// in p.13's words (Unpredictable's 1-3 `AP(+1)`, its 4-6 `+1 to hit`). A child of another kind is not named.</summary>
    public static IReadOnlyList<string> Picks(string entry, Effect row, int face) =>
        row.Children.Where(ch => ch.Conditions.Where(c => c.Kind == ConditionKind.RollResult && c.Values.Count > 0 && c.Values[0] == entry).ToList() is { Count: > 0 } own && own.All(c => c.Compare(face)))
            .Select(ch => ch switch
            {
                { Kind: EffectKind.GrantProperty, TargetEntry: { } granted } => $"{granted}({ch.EffectiveAmount(null):+0;-0;0})",
                { Kind: EffectKind.ModifyRoll, TargetRoll: { } roll } => $"{ch.EffectiveAmount(null):+0;-0;0} to {roll}",
                _ => null,
            }).OfType<string>().ToList();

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

    /// <summary>The use_rule Asks for each attacking unit's Feats, one at a time; every answer in the step's history goes into `values`, read off its own
    /// Ask (the unit its Yes names, the entry its prompt names), so an answer never shifts onto another Feat. A Feat the frame already answered (a
    /// defender asked before its Counter strike) is not asked again. Null once every Feat is answered.</summary>
    public static StepOutcome? AskFeats(StepContext ctx, IReadOnlyList<(Guid Unit, IReadOnlyList<Guid> Opponents)> attackers, AttackKind kind, Dictionary<string, int> values)
    {
        var asked = new HashSet<(Guid, string)>();
        foreach (var a in ctx.History.Asks.Where(a => a.Ask.Question == UseRule))
        {
            if (FeatAsked(a.Ask) is not { } feat) continue;
            asked.Add(feat);
            if (a.Closed) values[FeatKey(feat.Unit, feat.Entry)] = a.Single is Chosen { OptionId: "yes" } ? 1 : 0;
        }
        var next = attackers.SelectMany(a => FeatsOffered(ctx, a.Unit, a.Opponents, kind).Select(e => (a.Unit, Entry: e)))
            .FirstOrDefault(o => !asked.Contains(o) && !ctx.Frame.Values.ContainsKey(FeatKey(o.Unit, o.Entry)));
        if (next.Entry is null) return null;
        return new OpenAsks([UseAsk(ctx, next.Unit, next.Entry)]);
    }

    /// <summary>The "you may use this rule" Ask: Yes (naming the unit) or No, a pass is No.</summary>
    public static Ask UseAsk(StepContext ctx, Guid unit, string entry) =>
        ctx.Ask(UseRule, $"Use {entry}?", ctx.TeamOf(unit)!.Value, new Options([new AskOption("yes", "Yes", [unit]), new AskOption("no", "No", [])]), allowPass: true);

    static (Guid Unit, string Entry)? FeatAsked(Ask ask) =>
        ask.Legal is Options { Choices: [{ Id: "yes", Pieces: [var unit] }, ..] } && ask.Prompt.StartsWith("Use ", StringComparison.Ordinal) && ask.Prompt.EndsWith('?')
            ? (unit, ask.Prompt[4..^1]) : null;
}
