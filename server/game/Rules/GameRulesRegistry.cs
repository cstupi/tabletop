using Tabletop.Engine.Rules;
using Tabletop.GameServer.Rules.GrimdarkFuture;

namespace Tabletop.GameServer.Rules;

public static class GameRulesRegistry
{
    /// <summary>The assemblies embedding the shipped rule sets' content (PropertiesSeeder).</summary>
    public static IReadOnlyList<System.Reflection.Assembly> ContentAssemblies { get; } = [typeof(GameRulesRegistry).Assembly];

    public static IGameRules Resolve(string id) => id switch
    {
        Tabletop.Content.RuleSets.Gf351 => GrimdarkFutureRules.V351,
        Tabletop.Content.RuleSets.Gf360 => GrimdarkFutureRules.V360,
        _ => throw new UnknownGameRulesException(id),
    };
}
