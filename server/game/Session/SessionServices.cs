using Tabletop.Engine.Log;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Configuration;
using Tabletop.GameServer.Persistence;

namespace Tabletop.GameServer.Session;

/// <summary>Current: each game rules' current set, which hydration moves a game that has not ended to; null moves nothing.</summary>
public sealed record SessionServices(IGameRows Rows, IEventLog Log, IRulesEngineFactory Engines, GameServerOptions Options, ILoggerFactory Logging,
    CurrentProperties? Current = null);
