using System.Diagnostics;
using Tabletop.Protocol;
using Tabletop.Sim.Drivers;

namespace Tabletop.Sim.Timing;

/// <summary>One submitted command's time. The kind is the question it answers (a move's with its sequence), or the command's name; a refused one ends
/// in "!". AfterSeq is the log's last event before it.</summary>
public sealed record CommandTime(string Kind, double Ms, long AfterSeq);

/// <summary>A driver that times each submitted command, from the submit to the server's rest.</summary>
public sealed class TimedDriver(IGameDriver inner) : IGameDriver
{
    private readonly List<CommandTime> _times = [];
    public IReadOnlyList<CommandTime> Times => _times;

    public string Name => inner.Name;
    public Guid GameId => inner.GameId;
    public GameInfo Info => inner.Info;
    public Board Board => inner.Board;
    public IReadOnlyList<Guid> TeamIds => inner.TeamIds;
    public Guid ParticipantFor(Guid teamId) => inner.ParticipantFor(teamId);
    public DriverMode Mode { get => inner.Mode; set => inner.Mode = value; }

    public Task StartAsync(CancellationToken ct) => inner.StartAsync(ct);
    public Task<IReadOnlyList<OpenAsk>> OpenAsksAsync(CancellationToken ct) => inner.OpenAsksAsync(ct);
    public Task<IReadOnlyList<GameEvent>> DrainEventsAsync(CancellationToken ct) => inner.DrainEventsAsync(ct);
    public Task<Projection> ProjectionAsync(CancellationToken ct) => inner.ProjectionAsync(ct);
    public Task<StepResult> StepAsync(CancellationToken ct) => inner.StepAsync(ct);
    public ValueTask DisposeAsync() => inner.DisposeAsync();

    public async Task<SubmitResult> SubmitAsync(Guid participantId, Command command, CancellationToken ct)
    {
        var before = await inner.ProjectionAsync(ct);
        var (kind, seq) = (KindOf(command, before), before.LastSeq);
        var clock = Stopwatch.StartNew();
        var result = await inner.SubmitAsync(participantId, command, ct);
        var ms = clock.Elapsed.TotalMilliseconds;
        _times.Add(new CommandTime(result is SubmitResult.Rejected ? kind + "!" : kind, ms, seq));
        return result;
    }

    private static string KindOf(Command command, Projection before)
    {
        if (command is not AnswerAsk answer || !before.OpenAsks.TryGetValue(answer.AskId, out var open)) return command.GetType().Name;
        if (open.Ask.Question != "move") return open.Ask.Question;
        return $"move:{before.Stack.FirstOrDefault(f => f.Id == open.Ask.FrameId)?.Sequence ?? "?"}";
    }
}
