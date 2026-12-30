using Tabletop.Ai;
using Tabletop.Ai.Armies;
using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Computer;

/// <summary>Tabletop.Ai seated here. This file, its registration and the project reference are all the host has of it.</summary>
public sealed class ShippedComputers : IComputerOpponents
{
    static readonly string Played = string.Join(" or ", ComputerArmies.RuleSetsPlayed.Select(RuleSets.DisplayName));
    static readonly IReadOnlyDictionary<string, ComputerOffer> Offers = ComputerArmies.RuleSetsPlayed.ToDictionary(r => r.Id, r => new ComputerOffer(
        [ComputerSeats.Easy, ComputerSeats.Medium, ComputerSeats.Hard], r.Id, Played, [.. ComputerArmies.All(r.Id).Select(a => new ComputerArmy(a.Name, $"{a.Style}", a.Points))]) { LargePoints = ComputerArmies.Sizes(r.Id)[1] });

    public ComputerOffer Offer(string gameRules) => Offers.GetValueOrDefault(gameRules) ?? Offers[RuleSets.DefaultId];

    public Army Army(string gameRules, string name, bool large) => ComputerArmies.For(gameRules, name, ComputerArmies.Sizes(gameRules)[large ? 1 : 0]);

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
