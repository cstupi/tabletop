using System.Diagnostics;
using System.Net.WebSockets;
using Tabletop.Ai;
using Tabletop.Ai.Thinking;
using Tabletop.GameServer.Session;
using Tabletop.Protocol;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Computer;

/// <summary>A computer player connected to an in-process game as a client, and what it did there.</summary>
sealed class ComputerSeat(string name, CompiledScenario game, int side, ulong seed, Weights? weights = null, Action<Decided>? watch = null) : ISessionClient
{
    readonly ComputerPlayer _player = new(Level(name), seed, weights ?? BaseOf(name)) { Watch = watch };
    readonly RandomPlayer? _random = name == "random" ? new(game, game.TeamIds[side], seed) : null;
    Refused? _refused;

    static ComputerLevel Level(string name) => name switch { "easy" => ComputerLevel.Easy, "hard" => ComputerLevel.Hard, _ => ComputerLevel.Medium };
    /// <summary>The weights a player starts from: "first" is the AI as first released.</summary>
    public static Weights BaseOf(string name) => name == "first" ? Weights.First : Weights.Of(Level(name));

    public string Name { get; } = name;
    public Guid ConnectionId { get; } = Guid.CreateVersion7();
    public Guid ParticipantId { get; } = game.ParticipantIds[side];
    public bool Owes => _player.Owes;
    /// <summary>The score as the server last told it.</summary>
    public ScoreLine? Scores { get; private set; }
    public string? Closed { get; private set; }
    public List<TimeSpan> Activations { get; } = [];
    public TimeSpan LongestActivation => Activations.DefaultIfEmpty().Max();
    public TimeSpan LongestAnswer { get; private set; }
    public List<string> Refusals { get; } = [];
    /// <summary>Times it had no answer of its own and gave the fallback's.</summary>
    public List<string> Fallbacks { get; } = [];

    public ValueTask SendAsync(SocketMessage message)
    {
        if (message is ModelFacts { Scores: { } scores }) Scores = scores;
        if (message is Refused refused) _refused = refused; else _player.Receive(message);
        return ValueTask.CompletedTask;
    }

    public ValueTask CloseAsync(WebSocketCloseStatus status, string reason) { Closed = $"{status} {reason}"; return ValueTask.CompletedTask; }

    /// <summary>Pays what it owes, if anything: its own answer, or the fallback's when that fails or is refused. False when it owed nothing.</summary>
    public async Task<bool> PlayAsync(GameSession session)
    {
        if (!_player.Owes) return false;
        if (_random is not null)
        {
            if (_random.Decide(session.Play!.Projection) is { } any && await SendAsync(session, new ComputerMove(any, null, false))) return true;
            Refusals.Clear();       // a random answer may be an illegal one; only the AI's are held against it
        }
        else if (Name != "fallback")
        {
            var clock = Stopwatch.StartNew();
            ComputerMove? move = null;
            try { move = _player.Decide(TimeSpan.FromSeconds(10), default); }
            catch (Exception e) { Fallbacks.Add(e.ToString()); }
            if (move is { Activation: true }) Activations.Add(clock.Elapsed); else if (clock.Elapsed > LongestAnswer) LongestAnswer = clock.Elapsed;
            if (move is not null && await SendAsync(session, move)) return true;
            if (move is null && Fallbacks.Count == 0) Fallbacks.Add("no answer");
        }
        if (_player.Fallback() is not { } fallback) throw new InvalidOperationException($"{Name} owes the game something and has no answer");
        if (!await SendAsync(session, fallback)) throw new InvalidOperationException($"the fallback was refused: {Refusals[^1]}");
        return true;
    }

    async Task<bool> SendAsync(GameSession session, ComputerMove move)
    {
        _refused = null;
        await session.ReceiveAsync(this, new CommandMessage(Guid.CreateVersion7(), move.Command is AnswerAsk answer ? answer with { Reason = move.Reason } : move.Command));
        if (_refused is not { } refused) return true;
        Refusals.Add($"{move.Command}: {refused.Reason} {refused.Detail}");
        return false;
    }
}
