using Tabletop.Content;
using Tabletop.Engine.Modules;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Modules;

/// <summary>The game modules the server plays, checked against the rule-set catalog: every catalogued rule set is played by exactly one module and
/// every module's rule set is the catalog's record, and every module gives exactly one document per rule set it plays, else construction
/// throws naming the id.</summary>
public sealed class GameModules
{
    private readonly Dictionary<string, IGameModule> _byId = new(StringComparer.Ordinal);

    public GameModules(IEnumerable<IGameModule> modules, IEnumerable<RuleSet> catalog)
    {
        var list = modules.ToList();
        var known = catalog.ToList();
        foreach (var m in list)
            foreach (var r in m.RuleSets)
            {
                if (!known.Contains(r)) throw new InvalidOperationException($"A game module plays '{r.Id}', which is not in the rule-set catalog.");
                if (!_byId.TryAdd(r.Id, m)) throw new InvalidOperationException($"Two game modules play '{r.Id}'.");
            }
        if (known.FirstOrDefault(r => !_byId.ContainsKey(r.Id)) is { } unplayed)
            throw new InvalidOperationException($"No game module plays '{unplayed.Id}'.");
        Documents = list.SelectMany(Checked).ToList();
    }

    /// <summary>The module's documents, exactly one per rule set it plays and none for another.</summary>
    static IReadOnlyList<PropertySetDocument> Checked(IGameModule module)
    {
        var docs = module.Documents();
        if (docs.FirstOrDefault(d => !module.RuleSets.Any(r => r.Id == d.GameRules)) is { } foreign)
            throw new InvalidOperationException($"A game module's document names '{foreign.GameRules}', which is not one of its rule sets.");
        if (module.RuleSets.FirstOrDefault(r => docs.Count(d => d.GameRules == r.Id) != 1) is { } off)
            throw new InvalidOperationException($"A game module has {docs.Count(d => d.GameRules == off.Id)} documents for '{off.Id}', not one.");
        return docs;
    }

    /// <summary>The modules that ship: OPR over RuleSets.All.</summary>
    public static GameModules Shipped { get; } = new([new OprModule()], RuleSets.All);

    /// <summary>Every module's documents, for PropertiesSeeder.</summary>
    public IReadOnlyList<PropertySetDocument> Documents { get; }

    public IGameRules Resolve(string ruleSetId) =>
        _byId.TryGetValue(ruleSetId, out var m) ? m.Rules(ruleSetId) : throw new UnknownGameRulesException(ruleSetId);
}
