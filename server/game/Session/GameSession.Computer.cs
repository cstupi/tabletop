using System.Net.WebSockets;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Computer;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Session;

/// <summary>A computer player's seat (AI opponent spec): the lobby's edits of it, and from playing on the client that plays it.</summary>
public sealed partial class GameSession : IComputerTable
{
    /// <summary>The creator's edits of a computer's seat, in the lobby, during setup and while deployment waits for players.</summary>
    private async Task HandleComputerEditAsync(ISessionClient from, Guid editId, LobbyEdit edit)
    {
        var rows = _services.Rows; var ct = CancellationToken.None;
        Task Refuse(RefusalReason reason, string detail) => RefuseEdit(from, editId, reason, detail);
        if (!IsCreator(from)) { await Refuse(RefusalReason.NotPermitted, "only the creator seats the AI"); return; }
        if (_services.Computers is not { } computers) { await Refuse(RefusalReason.Unknown, "this server has no computer opponent"); return; }
        var offer = computers.Offer(Info.GameRules);
        if (edit is AddComputer { Level: var added } && !offer.Levels.Contains(added)) { await Refuse(RefusalReason.Unknown, $"no level {added}"); return; }
        if (edit is SetComputerLevel { Level: var next } && !offer.Levels.Contains(next)) { await Refuse(RefusalReason.Unknown, $"no level {next}"); return; }

        if (edit is AddComputer { Large: true } or SetComputerSize { Large: true } && offer.LargePoints is null) { await Refuse(RefusalReason.Unknown, "the AI has no large army"); return; }

        if (edit is AddComputer add)
        {
            if (Info.Teams.All(t => t.Id != add.TeamId)) { await Refuse(RefusalReason.Unknown, $"no team {add.TeamId}"); return; }
            if (Info.Participants.Any(p => p.TeamId == add.TeamId)) { await Refuse(RefusalReason.NotPermitted, "someone holds that team"); return; }
            if (ComputerSeats.ProblemOn(Info, offer, add.TeamId) is { } problem) { await Refuse(RefusalReason.NotPermitted, problem); return; }
            var seat = new Participant(Guid.CreateVersion7(), null, ComputerSeats.NameOf(add.Level), add.TeamId, null) { Computer = add.Level, ComputerLarge = add.Large };
            await rows.AddComputerSeatAsync(seat.Id, GameId, add.TeamId, add.Level, add.Large, ct);
            if (Play is null) await ReloadInfoAsync(); else await JoinArmyAsync(seat, null, ArmyOf(computers, Info.GameRules, seat));
            return;
        }

        var id = edit switch { SetComputerLevel s => s.ParticipantId, SetComputerSize s => s.ParticipantId, RemoveComputer r => r.ParticipantId, _ => Guid.Empty };
        if (Info.Participants.All(p => p.Id != id || p.Computer is null)) { await Refuse(RefusalReason.Unknown, $"no computer seat {id}"); return; }
        if (edit is SetComputerLevel set) { await rows.SetComputerLevelAsync(id, set.Level, ct); await ReloadInfoAsync(); await SeatComputersAsync(); return; }
        if (edit is SetComputerSize size)
        {
            if (Play is not null) { await Refuse(RefusalReason.WrongStatus, "the AI has brought its army: remove it and add it again"); return; }
            await rows.SetComputerSizeAsync(id, size.Large, ct); await ReloadInfoAsync(); return;
        }
        await rows.RemoveSeatAsync(id, ct);
        if (Play is null) await ReloadInfoAsync(); else await ReopenAsync(Play.Board.Armies.Where(a => a.ParticipantId != id));
    }

    /// <summary>The army drawn for a computer's seat: the one the lobby names on its row.</summary>
    private static Content.Army ArmyOf(IComputerOpponents computers, string gameRules, Participant seat) =>
        computers.Army(gameRules, ComputerSeats.ArmyOf(computers.Offer(gameRules), seat)!.Name, seat.ComputerLarge);

    /// <summary>A configuration or a team just written that a computer cannot play under takes its seat away. Info is not read again here.</summary>
    private async Task DropMisplacedComputersAsync()
    {
        if (Info.Participants.All(p => p.Computer is null)) return;
        var game = await _services.Rows.ReadGameAsync(GameId, CancellationToken.None) ?? throw new GameNotFoundException(GameId);
        if (_services.Computers is { } computers && ComputerSeats.Problem(game, computers.Offer(game.GameRules)) is null) return;
        foreach (var seat in game.Participants.Where(p => p.Computer is not null)) await _services.Rows.RemoveSeatAsync(seat.Id, CancellationToken.None);
    }

    /// <summary>The computers playing here, by seat, with the level each plays at. Each is one of _clients too.</summary>
    private readonly Dictionary<Guid, (ComputerClient Client, string Level)> _computers = new();
    private ThinkingSlots? _thinking;

    /// <summary>Raised when a computer's seat has nothing left to do: the registry then releases the game if no person is connected.</summary>
    internal Action? ComputerRested { get; set; }

    /// <summary>A computer still answers a question or places a unit. A game marked ended waits for none: its people have gone.</summary>
    private bool ComputersBusy => Info.Status == GameStatus.Playing && _computers.Values.Any(c => c.Client.Busy);

    /// <summary>From playing on, a client for each computer's seat: made when a person connects, when setup ends and when a seat is added while
    /// deployment waits, replaced when its level changes, and closed when its seat goes. It is sent what a person connecting is sent.</summary>
    private async Task SeatComputersAsync()
    {
        if (Play is null || Faulted || _services.Computers is not { } computers) return;
        foreach (var (id, seated) in _computers.Where(c => Info.Participants.All(p => p.Id != c.Key || p.Computer != c.Value.Level)).ToList())
        {
            _computers.Remove(id); _clients.Remove(seated.Client);
            await seated.Client.CloseAsync(WebSocketCloseStatus.NormalClosure, "the seat changed");
        }
        foreach (var seat in Info.Participants.Where(p => p.Computer is not null && !_computers.ContainsKey(p.Id)).ToList())
        {
            var opponent = computers.Seat(seat.Computer!, BitConverter.ToUInt64(seat.Id.ToByteArray(), 8));
            var client = new ComputerClient(seat.Id, opponent, this, _services.Thinking ?? (_thinking ??= ThinkingSlots.ForThisMachine()), _services.Options.Computer, _log);
            _computers[seat.Id] = (client, seat.Computer!);
            await SendStateAsync(client, seat.Id, TeamsOf(client));
            await client.SendAsync(Rest());
            _clients.Add(client);
        }
    }

    Task<ComputerPlay> IComputerTable.PlayAsync(ComputerClient from, ComputerAction action, long seq) => PlayComputerAsync(from, seq,
        () => action.Command is AnswerAsk answer ? answer with { Reason = action.Reason } : action.Command);

    Task<ComputerPlay> IComputerTable.PlayLeastAsync(ComputerClient from, long seq) => PlayComputerAsync(from, seq, () =>
    {
        if (TeamOf(from.ParticipantId) is not { } team) return null;
        return Play!.Projection.OpenAsks.Values.Where(a => a.Ask.Teams.Contains(team) && !a.Answers.ContainsKey(team)).MinBy(a => a.Ask.Id)?.Ask switch
        {
            { AllowPass: true } ask => new AnswerAsk(ask.Id, new Passed(), team),
            { Legal: Options { Choices: [var first, ..] } } ask => new AnswerAsk(ask.Id, new Chosen(first.Id), team),
            _ => null,
        };
    });

    /// <summary>A computer's command, in the mailbox like any other, unless the log has moved on from the position it was chosen in.</summary>
    private Task<ComputerPlay> PlayComputerAsync(ComputerClient from, long seq, Func<Command?> command) => RunAsync(async () =>
    {
        if (Play is null || Play.Projection.LastSeq != seq || !_clients.Contains(from)) return ComputerPlay.Stale;
        if (command() is not { } chosen) return ComputerPlay.Refused;
        await HandleCommandAsync(from, new CommandMessage(Guid.CreateVersion7(), chosen));
        return Play.Projection.LastSeq > seq ? ComputerPlay.Taken : ComputerPlay.Refused;
    });

    void IComputerTable.Rested(ComputerClient from) => ComputerRested?.Invoke();

    /// <summary>An answer's reason is a computer seat's alone, and one short line.</summary>
    private Command ReasonAllowed(Command command, Actor actor)
    {
        if (command is not AnswerAsk { Reason: { } reason } answer) return command;
        if (Info.Participants.All(p => p.Id != actor.ParticipantId || p.Computer is null)) return answer with { Reason = null };
        return reason.Length <= ComputerSeats.LongestReason ? answer : answer with { Reason = reason[..ComputerSeats.LongestReason] };
    }
}
