using Tabletop.Ai;
using Tabletop.Ai.Armies;
using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Computer;

/// <summary>Tabletop.Ai seated here. This file, its registration and the project reference are all the host has of it.</summary>
public sealed class ShippedComputers : IComputerOpponents
{
    static readonly RuleSet Plays = RuleSets.Gf360;

    public ComputerOffer Offer { get; } = new([ComputerSeats.Easy, ComputerSeats.Medium, ComputerSeats.Hard], Plays.Id, RuleSets.DisplayName(Plays),
        [.. ComputerArmies.All(Plays.Id).Select(a => new ComputerArmy(a.Name, $"{a.Style}", a.Points))]);

    public Army Army(string name) => ComputerArmies.For(Plays.Id, name);

    public IComputerOpponent Seat(string level, ulong seed) => new Seated(new ComputerPlayer(level switch
    {
        ComputerSeats.Easy => ComputerLevel.Easy, ComputerSeats.Hard => ComputerLevel.Hard, _ => ComputerLevel.Medium,
    }, seed));

    sealed class Seated(ComputerPlayer player) : IComputerOpponent
    {
        public void Receive(SocketMessage message) => player.Receive(message);
        public bool Owes => player.Owes;
        public ComputerAction? Decide(TimeSpan limit, CancellationToken stop) => Of(player.Decide(limit, stop));
        public ComputerAction? Fallback() => Of(player.Fallback());
        static ComputerAction? Of(ComputerMove? move) => move is null ? null : new(move.Command, move.Reason);
    }
}
