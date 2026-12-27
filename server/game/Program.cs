using Npgsql;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Engine;
using Tabletop.Engine.Log;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.GameServer.Auth;
using Tabletop.GameServer.Computer;
using Tabletop.GameServer.Configuration;
using Tabletop.GameServer.Log;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Persistence;
using Tabletop.GameServer.Properties;
using Tabletop.GameServer.Session;

DotEnv.LoadForDevelopment(Directory.GetCurrentDirectory(), DotEnv.ProcessEnvironment());
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables();
StartupGuard.Enforce(builder.Environment.EnvironmentName, builder.Configuration);
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(30));
if (!builder.Environment.IsEnvironment("Test"))
    builder.Services.AddSingleton(GameServerOptions.FromEnvironment(builder.Configuration, StartupGuard.DevMode(builder.Environment.EnvironmentName, builder.Configuration)));
builder.Services.AddHttpClient<HttpJwksSource>(http => http.Timeout = HttpJwksSource.FetchTimeout);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AccountSockets>();
builder.Services.AddSingleton<IJwksSource>(sp => sp.GetRequiredService<HttpJwksSource>());
builder.Services.AddSingleton<ISessionVerifier, StytchJwtVerifier>();
builder.Services.AddSingleton(sp => NpgsqlDataSource.Create(sp.GetRequiredService<GameServerOptions>().DbConnection));
builder.Services.AddSingleton<IGameRows, PostgresGameRows>();
builder.Services.AddSingleton<IEventLog, PostgresEventLog>();
builder.Services.AddSingleton<IDiceSource, DiceSource>();
builder.Services.AddSingleton<ISchedulerFactory, SchedulerFactory>();
builder.Services.AddSingleton<IRulesEngineFactory>(sp => new RulesEngineFactory(sp.GetRequiredService<IPropertiesStore>(), sp.GetRequiredService<IDiceSource>(),
    sp.GetRequiredService<ISchedulerFactory>(), sp.GetRequiredService<GameServerOptions>().AcceptsSetDice));
builder.Services.AddSingleton<IPropertiesStore, PostgresPropertiesStore>();
builder.Services.AddSingleton<CurrentProperties>();
builder.Services.AddSingleton(GameModules.Shipped);
builder.Services.AddSingleton(sp => new PropertiesSeeder(sp.GetRequiredService<IPropertiesStore>(), sp.GetRequiredService<ILogger<PropertiesSeeder>>(),
    sp.GetRequiredService<GameModules>().Documents, sp.GetRequiredService<CurrentProperties>()));
builder.Services.AddSingleton<IComputerOpponents, ShippedComputers>();
builder.Services.AddSingleton(ThinkingSlots.ForThisMachine());
builder.Services.AddSingleton<SessionServices>();
builder.Services.AddSingleton<SessionRegistry>();
builder.Services.AddSingleton<ConnectionHandshake>();
builder.Services.AddHostedService<SessionHost>();
// Security review M2: a ceiling on open connections and upgraded sockets, so a flood is turned away by Kestrel before the handshake.
builder.Services.AddOptions<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>().Configure<GameServerOptions>((kestrel, options) =>
{
    kestrel.Limits.MaxConcurrentConnections = options.MaxConnections;
    kestrel.Limits.MaxConcurrentUpgradedConnections = options.MaxUpgradedConnections;
});

var app = builder.Build();
Roller.Log = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger<Roller>();
if (!app.Environment.IsEnvironment("Test")) await app.Services.GetRequiredService<PropertiesSeeder>().SeedEmbeddedAsync(CancellationToken.None);
var options = app.Services.GetRequiredService<GameServerOptions>();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = options.KeepAliveInterval, KeepAliveTimeout = options.KeepAliveTimeout });

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));
app.Map("/ws", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest) { context.Response.StatusCode = StatusCodes.Status400BadRequest; return; }
    // permessage-deflate when the client offers it (browsers always do; the Godot client and the sim do), with context takeover: a game's
    // JSON repeats its names and ids, so one socket's game is 11x smaller. About 300 KB of zlib state per compressing socket.
    using var socket = await context.WebSockets.AcceptWebSocketAsync(new WebSocketAcceptContext { DangerousEnableCompression = true });
    var watchOnly = context.Request.Query["watch"] == "1";       // a read-only socket: a replay, or an admin's watch
    await context.RequestServices.GetRequiredService<ConnectionHandshake>().RunAsync(socket, watchOnly, context.RequestAborted);
});

app.Run();

public partial class Program;
