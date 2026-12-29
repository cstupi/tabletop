using Tabletop.Ai.Answers;
using Tabletop.Ai.Armies;
using Tabletop.Ai.Thinking;
using Tabletop.Protocol;

namespace Tabletop.Ai;

public enum ComputerLevel { Easy, Medium, Hard }

/// <summary>What the AI sends next. Reason is the line the logs show for an activation, null for any other answer; Activation says it opens one.</summary>
public sealed record ComputerMove(Command Command, string? Reason, bool Activation);

/// <summary>
/// One seat of a game played by the computer. It is a client: the messages the server sends a client go in through <see cref="Receive"/>, commands
/// come out of <see cref="Decide"/>, and it reads nothing else. Receive and Decide may run on different threads: Decide thinks on a copy of the
/// position taken as it starts.
/// </summary>
public sealed class ComputerPlayer(ComputerLevel level, ulong seed, Weights? weights = null)
{
    readonly object _gate = new();
    readonly Following _following = new();

    /// <summary>The time any answer but an activation's gets.</summary>
    static readonly TimeSpan Short = TimeSpan.FromSeconds(0.4);

    readonly Weights _own = weights ?? Weights.Of(level);
    /// <summary>The level's, as the army it brought is played.</summary>
    Weights? _styled;
    Plan? _plan;
    /// <summary>The position the plan was made in: an undo to it or before takes the activation, and its plan, away.</summary>
    long _planned;
    /// <summary>The move question the plan steered: any later move in the activation (a consolidation) is weighed afresh.</summary>
    Guid? _steered;

    public ComputerLevel Level { get; } = level;

    /// <summary>Told how each activation was decided, when anyone asks: it decides the same watched and unwatched.</summary>
    public Action<Decided>? Watch { get; init; }

    public void Receive(SocketMessage message)
    {
        lock (_gate)
        {
            _following.Receive(message);
            if (message is EventsMessage { Events: { } events } && events.Any(e => e.Payload is Undone u && u.ToSeq <= _planned)) _plan = null;
        }
    }

    /// <summary>A question to its team waits on an answer, or a unit it picked waits on a place.</summary>
    public bool Owes { get { lock (_gate) return _following.Owed() is not null; } }

    internal Situation Position(Owed owed) { lock (_gate) return _following.Position(owed); }

    /// <summary>What to send now; null when it owes nothing, or has no legal way to pay it. It answers within the limit, and returns null soon after it
    /// is told to stop.</summary>
    public ComputerMove? Decide(TimeSpan limit, CancellationToken stop)
    {
        Situation s;
        Weights weighed;
        lock (_gate)
        {
            if (_following.Owed() is not { } owed) return null;
            s = _following.Position(owed);
            weighed = _styled ??= _own.For(ComputerArmies.StyleOf(_following.Army ?? ""));
        }
        if (s.Owed is OwedAnswer { Ask: { Legal: Options { Choices: { Count: > 0 } choices } } activate } && activate.Question == AskQuestions.Activate)
        {
            var battle = new Battle(s);
            var deadline = Deadline.In(limit, stop);
            var ranked = Planner.Rank(battle, weighed, choices, deadline, broad: Level == ComputerLevel.Hard);
            if (stop.IsCancellationRequested) return null;      // the position is gone: this plan must not steer the next one
            if (ranked.Count == 0) return Fallback();
            var asWeighed = ranked;
            List<(Plan Plan, Glance Glance)>? seen = Watch is null ? null : [];
            if (weighed.Plays > 0) ranked = Foresight.Rank(battle, weighed, ranked, unchecked((int)seed ^ (int)s.Seq), deadline, seen);
            if (stop.IsCancellationRequested) return null;
            _steered = null;
            _planned = s.Seq;
            _plan = Levels.Pick(ranked, Level, weighed, new Random(unchecked((int)(seed * 0x9E3779B97F4A7C15 >> 33) ^ (int)s.Seq)));
            Watch?.Invoke(Decided.By(battle, asWeighed, _plan, seen!));
            // Offered Activate alone, the unit has a choice to make first: its action is asked after it, and carries the reason.
            var acts = $"{_plan.Unit.Id:N}/{_plan.Action}";
            var offered = choices.Any(c => c.Id == acts);
            return new ComputerMove(new AnswerAsk(activate.Id, new Chosen(offered ? acts : $"{_plan.Unit.Id:N}/{Actions.Activate}"), s.Team), offered ? Reasons.Of(battle, _plan) : null, true);
        }
        var plan = _plan;
        if (s.Owed is OwedAnswer { Ask: { Legal: MoveRegion } move } && (_steered ??= move.Id) != move.Id) plan = null;
        return Answering.For(s, weighed, plan, Deadline.In(limit < Short ? limit : Short, stop)) is { } command ? new ComputerMove(command, null, false) : Fallback();
    }

    /// <summary>A legal answer read off the shape of the question alone, for when thinking fails or runs out of time.</summary>
    public ComputerMove? Fallback()
    {
        Situation situation;
        lock (_gate) { if (_following.Owed() is not { } owed) return null; situation = _following.Position(owed); }
        return FallbackAnswers.For(situation) is { } command ? new ComputerMove(command, null, false) : null;
    }
}
