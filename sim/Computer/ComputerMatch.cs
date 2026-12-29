using Microsoft.Extensions.Logging.Abstractions;
using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Engine;
using Tabletop.Engine.Log;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Scheduler;
using Tabletop.GameServer.Configuration;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Session;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Sim.Drivers;
using Tabletop.Sim.Recording;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Computer;

/// <summary>One game's result. Winner is "a", "b" or null for a draw; Failure is why it did not end, null when it did.</summary>
public sealed record ComputerResult(ulong Seed, string? Winner, int Rounds, int Commands, TimeSpan LongestActivation, TimeSpan LongestAnswer,
    IReadOnlyList<string> Refusals, IReadOnlyList<string> Fallbacks, string? Failure)
{
    /// <summary>The final score, A's less B's.</summary>
    public int Margin { get; init; }
    /// <summary>How long each activation took to decide, by player.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<TimeSpan>> Activations { get; init; } = new Dictionary<string, IReadOnlyList<TimeSpan>>();
}

/// <summary>A game of the shipped army against itself on a predefined table, both seats held by computer players connected as clients.</summary>
public static class ComputerMatch
{
    static readonly string[] Tables = ["death", "hospitable", "ruins", "wasteland"];
    const int MostCommands = 5000;

    public static async Task<ComputerResult> PlayAsync(ulong seed, string a, string b, CancellationToken ct, Func<Army>? armyB = null, Func<Army>? armyA = null, string? recordings = null, Weights? weightsA = null, ComputerTrace? trace = null)
    {
        var swapped = seed % 2 == 0;
        var game = Compile(seed, armyA, armyB, swapped);
        var log = new InMemoryEventLog();
        var services = new SessionServices(new ScenarioRows(game), log,
            new RulesEngineFactory(new InMemoryPropertiesStore().Add(game.Properties), new DiceSource(), new SchedulerFactory(), acceptsSetDice: true),
            new GameServerOptions { DbConnection = "", StytchProjectId = "sim", StytchJwksUrl = "unused" }, NullLoggerFactory.Instance, GameModules.Shipped);
        var session = await Hydrator.HydrateAsync(game.Info.Id, services, ct);
        var seats = new[]
        {
            new ComputerSeat(swapped ? b : a, game, 0, seed, swapped ? null : weightsA, trace?.Of(seed, swapped ? "B" : "A", 0, swapped ? b : a)),
            new ComputerSeat(swapped ? a : b, game, 1, seed + 1_000_003, swapped ? weightsA : null, trace?.Of(seed, swapped ? "A" : "B", 1, swapped ? a : b)),
        };
        var commands = 0;
        string? failure = null;
        try
        {
            await session.StartAsync();
            foreach (var seat in seats) await session.ConnectAsync(seat);
            while (session.Play!.Projection.Ended is null)
            {
                ct.ThrowIfCancellationRequested();
                if (++commands > MostCommands) throw new InvalidOperationException($"no end after {MostCommands} commands");
                var played = false;
                foreach (var seat in seats)
                {
                    if (seat.Closed is { } why) throw new InvalidOperationException($"the server closed {seat.Name}: {why}");
                    if (played = await seat.PlayAsync(session)) break;
                }
                // The mailbox is first in, first out: a marker at its back means every queued turn has run.
                await session.RunAsync(() => Task.FromResult(0));
                if (!played && session.Play!.Projection.Ended is null && !seats.Any(s => s.Owes)) throw new InvalidOperationException($"nobody owes an answer: {Waiting(session)}");
            }
        }
        catch (Exception e) when (e is not OperationCanceledException) { failure = e.ToString(); }
        var p = session.Play!.Projection;
        var winner = p.Ended is { Winners: [var won] } ? (won == game.TeamIds[0]) != swapped ? "a" : "b" : null;
        var result = new ComputerResult(seed, winner, p.Scheduler.Round, commands, seats.Max(s => s.LongestActivation), seats.Max(s => s.LongestAnswer),
            [.. seats.SelectMany(s => s.Refusals)], [.. seats.SelectMany(s => s.Fallbacks)], failure)
            { Margin = Margin(seats[0].Scores, game.TeamIds[swapped ? 1 : 0]), Activations = seats.Select((s, i) => (Side: (i == 0) != swapped ? "A" : "B", s.Activations)).ToDictionary(x => x.Side, x => (IReadOnlyList<TimeSpan>)x.Activations) };
        trace?.Ended(result);
        if (recordings is not null) await RecordAsync(await log.ReadAsync(game.Info.Id, 0, ct), session.Play!.Projection, game, result, [seats[0].Name, seats[1].Name], recordings, ct);
        await session.DrainAsync("match finished");
        return result;
    }

    static int Margin(ScoreLine? scores, Guid a) => scores?.Teams.Sum(t => t.Key == a ? t.Value : -t.Value) ?? 0;

    /// <summary>The game as the viewer opens it, from its log.</summary>
    static async Task RecordAsync(IReadOnlyList<GameEvent> log, Projection final, CompiledScenario game, ComputerResult result, string[] players, string directory, CancellationToken ct)
    {
        var frames = new FrameProjector(game);
        foreach (var e in log) frames.Add(e);
        var ended = final.Ended;
        var info = game.Info;
        await RecordingJson.WriteAsync(frames.Build(new RecordingMeta($"computer {players[0]} v {players[1]}", result.Seed, "in-process", info.GameRules, info.PropertiesHash, "alternating_activation",
            "strict", null, [.. info.Teams.Select((t, i) => new RecordedTeam(t.Id, t.Ordinal, $"{players[i]}: {game.Board.Armies[i].Snapshot.Name}", [players[i]]))],
            ended is null ? "stuck" : "ended", result.Failure, ended is { Winners: [var won] } ? won : null, result.Rounds, final.LastSeq, DateTimeOffset.UtcNow, 0, info.RuleSet)
            { Zones = game.Zones, TerrainWords = game.TerrainWords }), Path.Combine(directory, $"computer-{players[0]}-{players[1]}-{result.Seed}.json"), ct);
    }

    static string Waiting(GameSession session) =>
        string.Join(", ", session.Play!.Projection.OpenAsks.Values.Select(x => x.Ask.Question).DefaultIfEmpty($"no question, phase {session.Play.Projection.Scheduler.Phase}"));

    /// <summary>The game a seed gives: its table, its three to five markers over 9" apart and outside the zones, and its dice.</summary>
    static CompiledScenario Compile(ulong seed, Func<Army>? armyA, Func<Army>? armyB, bool swapped)
    {
        var table = Table(Tables[seed % (ulong)Tables.Length]);
        var random = new Random(unchecked((int)seed));
        // The game plays what the army named plays; the other side then brings that rule set's usual one.
        var (ownA, ownB) = (armyA?.Invoke(), armyB?.Invoke());
        var rules = (ownB ?? ownA) is { } named ? MatchArmies.RulesOf(named) : RuleSets.DefaultId;
        if (ownA is not null && MatchArmies.RulesOf(ownA) != rules) throw new ArgumentException($"{ownA.Name} and {ownB!.Name} play different games");
        var compiled = ScenarioCompiler.Compile(new ScenarioBuilder("computer", seed).Rules(rules).Army("A", 1, 1).Army("B", 1, 1).Build());
        var snapshot = table with
        {
            Markers = Markers(random, table.Size),
            Zones = [.. ZoneStyles.ShapesOf(ZoneStyles.Frontline).Select((s, i) => new DeploymentZone(Guid.CreateVersion7(), s, i + 1))],
        };
        var armies = compiled.ParticipantIds.Select((p, i) => new ArmyInPlay(p, ArmySnapshot.Of(((i == 1) != swapped ? ownB : ownA) ?? MatchArmies.Usual(rules), Guid.CreateVersion7()))).ToList();
        // A computer's seat has no account, which is how each knows there is no person to leave a round's end to, and its reasons are kept.
        var info = compiled.Info with { Participants = [.. compiled.Info.Participants.Select(p => p.TeamId is null ? p : p with { AccountId = null, Computer = ComputerSeats.Medium })] };
        return compiled with { Info = info, Board = new Board(snapshot, armies), Snapshot = snapshot };
    }

    static List<Marker> Markers(Random random, TableSize size)
    {
        var (count, at) = (random.Next(3, 6), new List<Point2>());
        for (var tries = 0; at.Count < count && tries < 1000; tries++)
        {
            var p = new Point2(3 + random.NextDouble() * (size.Width - 6), 13 + random.NextDouble() * (size.Length - 26));
            if (at.All(o => o.DistanceTo(p) > 9)) at.Add(p);
        }
        return [.. at.Select((p, i) => new Marker(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(p.X, p.Y, 0), new Yaw(0), 1.57, $"{i + 1}", VisualRef.OfBuiltin("objective")))];
    }

    static TableState Table(string name)
    {
        using var stream = typeof(ComputerMatch).Assembly.GetManifestResourceStream($"computer-table-{name}.json")!;
        using var reader = new StreamReader(stream);
        return ContentJson.Deserialize<TableState>(reader.ReadToEnd())!;
    }
}
