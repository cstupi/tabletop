namespace Tabletop.Sim.Computer;

/// <summary>The `computer` verb: games between two computer players on the predefined tables, one per seed.</summary>
public sealed record ComputerArguments(ulong FromSeed, ulong ToSeed, string A, string B, string? Out)
{
    public const string Verb = "computer";
    public static readonly IReadOnlyList<string> Players = ["normal", "easy", "fallback"];

    public static string Usage => $"""
        dotnet run --project sim -c Release -- computer [options]

          --seeds A..B     one game per seed (default 1..10); A and B swap sides every seed
          --seed N         one game
          --a PLAYER       {string.Join(", ", Players)} (default normal)
          --b PLAYER       the other side (default normal)
          --out DIR        write each game's recording there, for the viewer
        """;

    public static ComputerArguments Parse(string[] args)
    {
        var (from, to, a, b, output) = (1ul, 10ul, "normal", "normal", (string?)null);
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
                case "--out": output = Next(); break;
                default: throw new UsageException(Usage);
            }
        }
        return new ComputerArguments(from, to, a, b, output);
    }
}
