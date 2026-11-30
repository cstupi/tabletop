using Tabletop.Engine.Log;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Configuration;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Persistence;

namespace Tabletop.GameServer.Session;

/// <summary>Modules: the game modules a game's rules resolve through. Current: each game rules' current set, which hydration moves a game that has
/// not ended to; null moves nothing.</summary>
public sealed record SessionServices(IGameRows Rows, IEventLog Log, IRulesEngineFactory Engines, GameServerOptions Options, ILoggerFactory Logging,
    GameModules Modules, CurrentProperties? Current = null);
