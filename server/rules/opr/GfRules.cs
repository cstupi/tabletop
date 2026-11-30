using Tabletop.Content;
using Tabletop.Engine.Rules;

namespace Tabletop.Rules.Opr;

/// <summary>
/// Only OPR's GameRules is built (architecture.md → Rules as data), one instance per OPR rule set. Partial: identity and the table of rule sets here
/// (OprModule derives from All); the scheduler plan's members in GfRules.Scheduling.cs and GfRules.Deployment.cs, the interpreter plan's in
/// GfRules.Sequences.cs, dispatch's answer judge in GfRules.Moves.cs.
/// </summary>
public sealed partial class GrimdarkFutureRules : IGameRules
{
    public static GrimdarkFutureRules V351 { get; } = new(new(RuleSets.Gf351, OprCore.V351, new(RuleSets.GrimdarkFuture), "grimdark-future-3.5.1"));
    public static GrimdarkFutureRules V360 { get; } = new(new(RuleSets.Gf360, OprCore.V36, new(RuleSets.GrimdarkFuture), "grimdark-future-3.6"));
    public static GrimdarkFutureRules Aof36 { get; } = new(new(RuleSets.Aof36, OprCore.V36, new(RuleSets.AgeOfFantasy), "age-of-fantasy-3.6"));

    /// <summary>Every OPR rule set's rules: the module's table.</summary>
    public static IReadOnlyList<GrimdarkFutureRules> All { get; } = [V351, V360, Aof36];

    /// <summary>The 3.5.1 rules, which every game created before 3.6.0 plays.</summary>
    public static GrimdarkFutureRules Instance => V351;

    /// <summary>The rules of the rule set named ruleSetId; UnknownGameRulesException for an id outside All.</summary>
    public static GrimdarkFutureRules Of(string ruleSetId) => All.FirstOrDefault(r => r.Id == ruleSetId) ?? throw new UnknownGameRulesException(ruleSetId);

    private GrimdarkFutureRules(OprRuleSet ruleSet)
    {
        RuleSet = ruleSet;
        _sequences = new(BuildSequences);
    }

    public OprRuleSet RuleSet { get; }
    public OprCore Core => RuleSet.Core;
    public string Id => RuleSet.RuleSet.Id;
}
