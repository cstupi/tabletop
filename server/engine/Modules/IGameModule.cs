using System.Reflection;
using Tabletop.Content;
using Tabletop.Engine.Rules;

namespace Tabletop.Engine.Modules;

/// <summary>One game's rules and content: the rule sets it plays, the rules of each, and the assembly whose embedded Content/ holds its
/// property documents (PropertiesSeeder).</summary>
public interface IGameModule
{
    /// <summary>The records of RuleSets.All this module plays.</summary>
    IReadOnlyList<RuleSet> RuleSets { get; }

    /// <summary>The rules of one of RuleSets; UnknownGameRulesException for any other id.</summary>
    IGameRules Rules(string ruleSetId);

    Assembly Content { get; }
}
