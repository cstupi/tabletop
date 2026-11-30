using System.Reflection;
using Tabletop.Engine.Rules;

namespace Tabletop.Engine.Modules;

/// <summary>One game's rules and content: the rule sets it plays, the rules of each, and the assembly whose embedded Content/ holds its
/// property documents (PropertiesSeeder).</summary>
public interface IGameModule
{
    /// <summary>The ids from RuleSets.All this module plays.</summary>
    IReadOnlyList<string> RuleSetIds { get; }

    /// <summary>The rules of one of RuleSetIds; UnknownGameRulesException for any other id.</summary>
    IGameRules Rules(string ruleSetId);

    Assembly Content { get; }
}
