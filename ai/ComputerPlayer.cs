using Tabletop.Ai.Answers;
using Tabletop.Ai.Thinking;
using Tabletop.Protocol;

namespace Tabletop.Ai;

public enum ComputerLevel { Easy, Normal }

/// <summary>What the AI sends next. Reason is the line the logs show for an activation, null for any other answer; Activation says it opens one.</summary>
public sealed record ComputerMove(Command Command, string? Reason, bool Activation);

/// <summary>
/// One seat of a game played by the computer. It is a client: the messages the server sends a client go in through <see cref="Receive"/>, commands
/// come out of <see cref="Decide"/>, and it reads nothing else. Receive and Decide may run on different threads: Decide thinks on a copy of the
/// position taken as it starts.
/// </summary>
public sealed class ComputerPlayer(ComputerLevel level, ulong seed)
{
    readonly object _gate = new();
    readonly Following _following = new();

    public ComputerLevel Level { get; } = level;
    internal ulong Seed { get; } = seed;

    public void Receive(SocketMessage message) { lock (_gate) _following.Receive(message); }

    /// <summary>A question to its team waits on an answer, or a unit it picked waits on a place.</summary>
    public bool Owes { get { lock (_gate) return _following.Owed() is not null; } }

    /// <summary>What to send now; null when it owes nothing, or has no legal way to pay it.</summary>
    public ComputerMove? Decide(TimeSpan limit, CancellationToken stop) => Fallback();

    /// <summary>A legal answer read off the shape of the question alone, for when thinking fails or runs out of time.</summary>
    public ComputerMove? Fallback()
    {
        Situation situation;
        lock (_gate) { if (_following.Owed() is not { } owed) return null; situation = _following.Position(owed); }
        return FallbackAnswers.For(situation) is { } command ? new ComputerMove(command, null, false) : null;
    }
}
