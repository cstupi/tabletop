using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Computer;

/// <summary>The computer opponents this server seats. The host knows no other thing about them; with none registered it offers none.</summary>
public interface IComputerOpponents
{
    /// <summary>The levels, the game rules played and the armies brought, as the lobby shows them.</summary>
    ComputerOffer Offer { get; }

    /// <summary>The army the offer names so, with ids of its own.</summary>
    Army Army(string name);

    /// <summary>A player for one seat. The seed settles its random choices.</summary>
    IComputerOpponent Seat(string level, ulong seed);
}

/// <summary>One seat's player. It is given the messages a player's client is given and gives back the commands a client sends. Its calls come one at a
/// time, but for a Decide that overran its time, which may still be running.</summary>
public interface IComputerOpponent
{
    void Receive(SocketMessage message);
    /// <summary>A question to its team waits on an answer, or a unit it picked waits on a place.</summary>
    bool Owes { get; }
    /// <summary>What to send now, found within the limit; null when it has nothing. Told to stop, it returns soon, and what it returns is not sent.</summary>
    ComputerAction? Decide(TimeSpan limit, CancellationToken stop);
    /// <summary>A legal answer at once, for when Decide fails or its answer is refused.</summary>
    ComputerAction? Fallback();
}

/// <summary>Reason: one line for the log, or null.</summary>
public sealed record ComputerAction(Command Command, string? Reason);
