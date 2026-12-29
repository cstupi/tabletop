using System.Text.Json;
using Tabletop.Ai.Thinking;

namespace Tabletop.Sim.Computer;

/// <summary>How the computer players decided their activations, a line of JSON each, and a line for each game's end. Off unless <see cref="Variable"/> names where the file goes; play is
/// the same with it and without. Games played side by side write their lines as they come: each line carries its seed.</summary>
public sealed class ComputerTrace(TextWriter output, string armyA, string armyB) : IDisposable
{
    /// <summary>What the file's path starts with; the armies and the seeds follow, so runs side by side write their own.</summary>
    public const string Variable = "TABLETOP_AI_TRACE";

    static readonly JsonSerializerOptions Compact = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>The trace of a run when the variable asks for one, else none.</summary>
    public static ComputerTrace? FromEnvironment(ComputerArguments a) =>
        Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } prefix ? new(new StreamWriter(PathOf(prefix, a)), a.ArmyA ?? Usual, a.Army ?? Usual) : null;

    /// <summary>Where a run's trace goes: the prefix, then A's army, B's and the seeds, an army the run did not name as "usual".</summary>
    public static string PathOf(string prefix, ComputerArguments a) => $"{prefix}{a.ArmyA ?? Usual}__{a.Army ?? Usual}__{a.FromSeed}-{a.ToSeed}.jsonl";

    const string Usual = "usual";

    /// <summary>What one seat of a game reports to: its player's side, A or B, the team it plays, 0 or 1, and the player it is.</summary>
    internal Action<Decided> Of(ulong seed, string seat, int team, string level) => d => Write(new
    {
        Seed = seed, ArmyA = armyA, ArmyB = armyB, Seat = seat, Team = team, Level = level, d.Round, d.Seq, d.Ranked, d.Tried, d.Place,
        Score = Short(d.Score), BestScore = Short(d.BestScore), d.Action, d.BestAction, d.SameUnit, d.SameMove,
        Taken = Look(d.Taken), Best = Look(d.Best), Mine = Side(d.Mine), Theirs = Side(d.Theirs), d.EachRound,
    });

    internal void Ended(ComputerResult r) => Write(new { r.Seed, ArmyA = armyA, ArmyB = armyB, Winner = r.Winner ?? "draw", r.Margin, Failed = r.Failure is not null });

    static object? Look(Glance? g) => g is null ? null : new { g.Plays, Mean = Math.Round(g.Mean, 4), Won = Math.Round(g.Won, 4) };
    static object Side(Standing s) => new { s.Markers, Points = Short(s.Points), Waiting = Short(s.Waiting), s.Units, s.ToAct, s.Score };
    static double Short(double points) => Math.Round(points, 2);

    void Write(object line)
    {
        var json = JsonSerializer.Serialize(line, Compact);
        lock (output) output.WriteLine(json);
    }

    public void Dispose() => output.Dispose();
}
