using Tabletop.Engine.Log;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Configuration;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Persistence;

namespace Tabletop.GameServer.Session;

/// <summary>Current: each game rules' current set, which hydration moves a game that has not ended to; null moves nothing. Modules: the game
/// modules a game's rules resolve through, GameModules.Shipped when null.</summary>
public sealed record SessionServices(IGameRows Rows, IEventLog Log, IRulesEngineFactory Engines, GameServerOptions Options, ILoggerFactory Logging,
    CurrentProperties? Current = null, GameModules? Modules = null)
{
    public GameModules Modules { get; init; } = Modules ?? GameModules.Shipped;
}
