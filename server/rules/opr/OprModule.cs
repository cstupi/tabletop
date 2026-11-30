using System.Reflection;
using Tabletop.Content;
using Tabletop.Engine.Modules;
using Tabletop.Engine.Rules;

namespace Tabletop.Rules.Opr;

/// <summary>One Page Rules: a GrimdarkFutureRules per OPR rule set (GrimdarkFutureRules.All); content embedded in this assembly.</summary>
public sealed class OprModule : IGameModule
{
    public IReadOnlyList<RuleSet> RuleSets { get; } = GrimdarkFutureRules.All.Select(r => r.RuleSet.RuleSet).ToList();

    public IGameRules Rules(string ruleSetId) => GrimdarkFutureRules.Of(ruleSetId);

    public Assembly Content => typeof(OprModule).Assembly;
}
