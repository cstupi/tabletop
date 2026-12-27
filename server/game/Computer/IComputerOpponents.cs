using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Computer;

/// <summary>The computer opponents this server seats. The host knows no other thing about them; with none registered it offers none.</summary>
public interface IComputerOpponents
{
    /// <summary>The levels, the game rules played and the army brought, as the lobby shows them.</summary>
    ComputerOffer Offer { get; }

    /// <summary>The army a seat brings, with ids of its own.</summary>
    Army Army();
}
