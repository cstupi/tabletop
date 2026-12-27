using Tabletop.Ai;
using Tabletop.Protocol;

namespace Tabletop.Sim.Lifecycle;

public sealed partial class LifecycleGame
{
    /// <summary>The creator adds the AI on the empty team at the first level the server offers, then sets each of the others: the seat keeps its army.</summary>
    async Task AddComputerAsync(CancellationToken ct)
    {
        _step = "computer";
        var offer = CreatorSocket.Welcome.Computers;
        Check(offer is { Levels.Count: > 0, Armies.Count: > 0 }, "the Welcome offers no computer opponent");
        var team = TeamId(CreatorSocket.Game, shape.Teams);
        Participant Seat(GameInfo g) => g.Participants.Single(p => p.TeamId == team && p.Computer is not null);
        await CreatorSocket.EditAsync(new AddComputer(team, offer!.Levels[0]), g => g.Participants.Any(p => p.TeamId == team && p.Computer == offer.Levels[0]), ct);
        var seat = Seat(CreatorSocket.Game);
        foreach (var level in offer.Levels.Skip(1))
        {
            await CreatorSocket.EditAsync(new SetComputerLevel(seat.Id, level), g => Seat(g).Computer == level, ct);
            var now = Seat(CreatorSocket.Game);
            Check(now.Id == seat.Id && now.Name == ComputerSeats.NameOf(level), $"at {level} the computer's seat is {now.Name} ({now.Id}), not {ComputerSeats.NameOf(level)} ({seat.Id})");
        }
        await StatusAsync(GameStatus.Lobby, Participants(), ct);
    }

    /// <summary>
    /// The game against the AI, at the last level the lobby set: the creator reconnects, as a page reload does, and a computer player of this process
    /// answers for it. Every answer of either side is taken, the game ends by its rules, and the server's AI took turns and said why.
    /// </summary>
    async Task<Projection> PlayComputerAsync(CancellationToken ct)
    {
        _step = "play against the computer";
        var player = new ComputerPlayer(ComputerLevel.Easy, Seed);
        await _sockets[0].DisposeAsync();
        _sockets.Remove(0);
        var socket = await ConnectAsync(0, ct, player.Receive);
        var (info, board) = (socket.Game, socket.Board!);
        var army = ComputerSeats.ArmyOf(socket.Welcome.Computers!, info.Participants.Single(p => p.Computer is not null).Id)!;
        var brought = board.Armies.Single(a => info.Participants.Single(p => p.Id == a.ParticipantId).Computer is not null).Snapshot.Name;
        Check(brought == army.Name, $"the computer brought {brought}, not the {army.Name} its seat was offered");

        bool Ended() => socket.Events.Any(e => e.Payload is GameEnded);
        while (!Ended())
        {
            await socket.UntilAsync(() => player.Owes || Ended(), "the computer's answer", ct);
            if (Ended()) break;
            var move = player.Decide(TimeSpan.FromSeconds(5), ct) ?? player.Fallback();
            Check(move is not null, "the player's side owes an answer and has none");
            await socket.CommandAsync(move!.Command, ct);
        }

        var applier = new EventApplier(board, info);
        foreach (var e in socket.Events) applier.Apply(e);
        var said = socket.Events.Select(e => e.Payload).OfType<AskAnswered>().Where(a => a.Reason is not null).ToList();
        Check(said.Count > 0, "the computer gave a reason for none of its activations");
        return applier.Projection;
    }
}
