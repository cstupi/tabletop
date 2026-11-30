using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;

namespace Tabletop.Engine.Modules;

/// <summary>One game's rules and content: the rule sets it plays, the rules of each, and the property document of each (PropertiesSeeder).</summary>
public interface IGameModule
{
    /// <summary>The records of RuleSets.All this module plays.</summary>
    IReadOnlyList<RuleSet> RuleSets { get; }

    /// <summary>The rules of one of RuleSets; UnknownGameRulesException for any other id.</summary>
    IGameRules Rules(string ruleSetId);

    /// <summary>One composed document per rule set, its gameRules that rule set's id.</summary>
    IReadOnlyList<PropertySetDocument> Documents();
}
