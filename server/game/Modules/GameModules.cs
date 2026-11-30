using System.Reflection;
using Tabletop.Content;
using Tabletop.Engine.Modules;
using Tabletop.Engine.Rules;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Modules;

/// <summary>The game modules the server plays, checked against the rule-set catalog: every catalogued id is played by exactly one module and
/// every module's id is catalogued, else construction throws naming the id.</summary>
public sealed class GameModules
{
    private readonly Dictionary<string, IGameModule> _byId = new(StringComparer.Ordinal);

    public GameModules(IEnumerable<IGameModule> modules, IEnumerable<string> catalog)
    {
        var list = modules.ToList();
        var known = catalog.ToHashSet(StringComparer.Ordinal);
        foreach (var m in list)
            foreach (var id in m.RuleSetIds)
            {
                if (!known.Contains(id)) throw new InvalidOperationException($"A game module plays '{id}', which is not in the rule-set catalog.");
                if (!_byId.TryAdd(id, m)) throw new InvalidOperationException($"Two game modules play '{id}'.");
            }
        if (known.FirstOrDefault(id => !_byId.ContainsKey(id)) is { } unplayed)
            throw new InvalidOperationException($"No game module plays '{unplayed}'.");
        ContentAssemblies = list.Select(m => m.Content).Distinct().ToList();
    }

    /// <summary>The modules that ship: OPR over RuleSets.All.</summary>
    public static GameModules Shipped { get; } = new([new OprModule()], RuleSets.All.Select(r => r.Id));

    /// <summary>The assemblies embedding the modules' content, for PropertiesSeeder.</summary>
    public IReadOnlyList<Assembly> ContentAssemblies { get; }

    public IGameRules Resolve(string ruleSetId) =>
        _byId.TryGetValue(ruleSetId, out var m) ? m.Rules(ruleSetId) : throw new UnknownGameRulesException(ruleSetId);
}
