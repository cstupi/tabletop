using Tabletop.Ai;
using Tabletop.Ai.Armies;
using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Computer;

/// <summary>Tabletop.Ai seated here. This file, its registration and the project reference are all the host has of it.</summary>
public sealed class ShippedComputers : IComputerOpponents
{
    static readonly RuleSet Plays = RuleSets.Gf360;

    public ComputerOffer Offer { get; } = Offered();

    static ComputerOffer Offered()
    {
        var army = ComputerArmies.For(Plays.Id);
        return new([ComputerSeats.Easy, ComputerSeats.Normal], Plays.Id, RuleSets.DisplayName(Plays), army.Name, ComputerArmies.Points(army));
    }

    public Army Army() => ComputerArmies.For(Plays.Id);

    public IComputerOpponent Seat(string level, ulong seed) => new Seated(new ComputerPlayer(level == ComputerSeats.Easy ? ComputerLevel.Easy : ComputerLevel.Normal, seed));

    sealed class Seated(ComputerPlayer player) : IComputerOpponent
    {
        public void Receive(SocketMessage message) => player.Receive(message);
        public bool Owes => player.Owes;
        public ComputerAction? Decide(TimeSpan limit, CancellationToken stop) => Of(player.Decide(limit, stop));
        public ComputerAction? Fallback() => Of(player.Fallback());
        static ComputerAction? Of(ComputerMove? move) => move is null ? null : new(move.Command, move.Reason);
    }
}
