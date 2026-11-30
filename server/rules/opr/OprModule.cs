using System.Reflection;
using Tabletop.Content;
using Tabletop.Engine.Modules;
using Tabletop.Engine.Rules;

namespace Tabletop.Rules.Opr;

/// <summary>One Page Rules: Grimdark Future 3.5.1 and 3.6.0 and Age of Fantasy 3.6.1, each a GrimdarkFutureRules over its GfEdition; content embedded in this assembly.</summary>
public sealed class OprModule : IGameModule
{
    public IReadOnlyList<string> RuleSetIds { get; } = [RuleSets.Gf351.Id, RuleSets.Gf360.Id, RuleSets.Aof36.Id];

    public IGameRules Rules(string ruleSetId) => ruleSetId switch
    {
        RuleSets.Ids.Gf351 => GrimdarkFutureRules.V351,
        RuleSets.Ids.Gf360 => GrimdarkFutureRules.V360,
        RuleSets.Ids.Aof36 => GrimdarkFutureRules.Aof36,
        _ => throw new UnknownGameRulesException(ruleSetId),
    };

    public Assembly Content => typeof(OprModule).Assembly;
}
