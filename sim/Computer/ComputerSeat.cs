using System.Diagnostics;
using System.Net.WebSockets;
using Tabletop.Ai;
using Tabletop.GameServer.Session;
using Tabletop.Protocol;

namespace Tabletop.Sim.Computer;

/// <summary>A computer player connected to an in-process game as a client, and what it did there.</summary>
sealed class ComputerSeat(string name, Guid participant, ulong seed) : ISessionClient
{
    readonly ComputerPlayer _player = new(name == "easy" ? ComputerLevel.Easy : ComputerLevel.Normal, seed);
    Refused? _refused;

    public string Name { get; } = name;
    public Guid ConnectionId { get; } = Guid.CreateVersion7();
    public Guid ParticipantId { get; } = participant;
    public bool Owes => _player.Owes;
    public string? Closed { get; private set; }
    public TimeSpan LongestActivation { get; private set; }
    public TimeSpan LongestAnswer { get; private set; }
    public List<string> Refusals { get; } = [];
    /// <summary>Times it had no answer of its own and gave the fallback's.</summary>
    public List<string> Fallbacks { get; } = [];

    public ValueTask SendAsync(SocketMessage message)
    {
        if (message is Refused refused) _refused = refused; else _player.Receive(message);
        return ValueTask.CompletedTask;
    }

    public ValueTask CloseAsync(WebSocketCloseStatus status, string reason) { Closed = $"{status} {reason}"; return ValueTask.CompletedTask; }

    /// <summary>Pays what it owes, if anything: its own answer, or the fallback's when that fails or is refused. False when it owed nothing.</summary>
    public async Task<bool> PlayAsync(GameSession session)
    {
        if (!_player.Owes) return false;
        if (Name != "fallback")
        {
            var clock = Stopwatch.StartNew();
            ComputerMove? move = null;
            try { move = _player.Decide(TimeSpan.FromSeconds(10), default); }
            catch (Exception e) { Fallbacks.Add(e.ToString()); }
            if (move is { Activation: true }) LongestActivation = Max(LongestActivation, clock.Elapsed); else LongestAnswer = Max(LongestAnswer, clock.Elapsed);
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
        await session.ReceiveAsync(this, new CommandMessage(Guid.CreateVersion7(), move.Command));
        if (_refused is not { } refused) return true;
        Refusals.Add($"{move.Command}: {refused.Reason} {refused.Detail}");
        return false;
    }

    static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
