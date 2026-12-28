using System.Text.Json;
using System.Text.Json.Nodes;
using Tabletop.Ai.Thinking;

namespace Tabletop.Sim.Computer;

/// <summary>The `computer` verb: games between two computer players on the predefined tables, one per seed.</summary>
public sealed record ComputerArguments(ulong FromSeed, ulong ToSeed, string A, string B, string? Out, string? Army = null, Weights? WeightsA = null, string? ArmyA = null)
{
    public const string Verb = "computer";
    public static readonly IReadOnlyList<string> Players = ["hard", "medium", "easy", "first", "random", "fallback"];

    public static string Usage => $"""
        dotnet run --project sim -c Release -- computer [options]

          --seeds A..B     one game per seed (default 1..10); A and B swap sides every seed
          --seed N         one game
          --a PLAYER       {string.Join(", ", Players)} (default medium)
          --b PLAYER       the other side (default medium)
          --army ARMY      what B brings: {string.Join(", ", MatchArmies.Names)}; without it the balanced army of the game A plays, battle-brothers when neither is named
          --army-a ARMY    what A brings, from the same
          --weights W=N   A's weights where they differ from the shipped ones, e.g. Taken=0.5,Help=0.3
          --out DIR        write each game's recording there, for the viewer
        """;

    public static ComputerArguments Parse(string[] args)
    {
        var (from, to, a, b, output, army, weights, armyA) = (1ul, 10ul, "medium", "medium", (string?)null, (string?)null, (string?)null, (string?)null);
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => ++i < args.Length ? args[i] : throw new UsageException(Usage);
            ulong Number(string s) => ulong.TryParse(s, out var n) ? n : throw new UsageException(Usage);
            string Player(string s) => Players.Contains(s) ? s : throw new UsageException(Usage);
            switch (args[i])
            {
                case "--seed": from = to = Number(Next()); break;
                case "--seeds":
                    var parts = Next().Split("..");
                    if (parts.Length != 2) throw new UsageException(Usage);
                    (from, to) = (Number(parts[0]), Number(parts[1]));
                    if (from > to) throw new UsageException(Usage);
                    break;
                case "--a": a = Player(Next()); break;
                case "--b": b = Player(Next()); break;
                case "--army": army = Next() is var name && MatchArmies.Names.Contains(name) ? name : throw new UsageException(Usage); break;
                case "--army-a": armyA = Next() is var its && MatchArmies.Names.Contains(its) ? its : throw new UsageException(Usage); break;
                case "--weights": weights = Next(); break;
                case "--out": output = Next(); break;
                default: throw new UsageException(Usage);
            }
        }
        return new ComputerArguments(from, to, a, b, output, army, weights is null ? null : Changed(ComputerSeat.BaseOf(a), weights), armyA);
    }

    /// <summary>A player's weights with those named changed; a list of numbers is joined by '/'.</summary>
    static Weights Changed(Weights from, string changes)
    {
        var json = JsonSerializer.SerializeToNode(from)!.AsObject();
        foreach (var change in changes.Split(','))
        {
            if (change.Split('=') is not [var name, var value] || json[name] is not { } was) throw new UsageException($"--weights: {change} names no weight; they are {string.Join(", ", json.Select(w => w.Key))}");
            json[name] = JsonNode.Parse(was is JsonArray ? $"[{value.Replace('/', ',')}]" : value);
        }
        return json.Deserialize<Weights>()!;
    }
}
