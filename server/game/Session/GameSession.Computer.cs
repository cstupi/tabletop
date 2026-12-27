using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Session;

/// <summary>A computer player's seat (AI opponent spec → In the lobby).</summary>
public sealed partial class GameSession
{
    /// <summary>The creator's edits of a computer's seat, in the lobby, during setup and while deployment waits for players.</summary>
    private async Task HandleComputerEditAsync(ISessionClient from, Guid editId, LobbyEdit edit)
    {
        var rows = _services.Rows; var ct = CancellationToken.None;
        Task Refuse(RefusalReason reason, string detail) => RefuseEdit(from, editId, reason, detail);
        if (!IsCreator(from)) { await Refuse(RefusalReason.NotPermitted, "only the creator seats the AI"); return; }
        if (_services.Computers is not { } computers) { await Refuse(RefusalReason.Unknown, "this server has no computer opponent"); return; }
        if (edit is AddComputer { Level: var added } && !computers.Offer.Levels.Contains(added)) { await Refuse(RefusalReason.Unknown, $"no level {added}"); return; }
        if (edit is SetComputerLevel { Level: var next } && !computers.Offer.Levels.Contains(next)) { await Refuse(RefusalReason.Unknown, $"no level {next}"); return; }

        if (edit is AddComputer add)
        {
            if (Info.Teams.All(t => t.Id != add.TeamId)) { await Refuse(RefusalReason.Unknown, $"no team {add.TeamId}"); return; }
            if (Info.Participants.Any(p => p.TeamId == add.TeamId)) { await Refuse(RefusalReason.NotPermitted, "someone holds that team"); return; }
            if (ComputerSeats.ProblemOn(Info, computers.Offer, add.TeamId) is { } problem) { await Refuse(RefusalReason.NotPermitted, problem); return; }
            var seat = new Participant(Guid.CreateVersion7(), null, ComputerSeats.NameOf(add.Level), add.TeamId, null) { Computer = add.Level };
            await rows.AddComputerSeatAsync(seat.Id, GameId, add.TeamId, add.Level, ct);
            if (Play is null) await ReloadInfoAsync(); else await JoinArmyAsync(seat, null, computers.Army());
            return;
        }

        var id = edit switch { SetComputerLevel s => s.ParticipantId, RemoveComputer r => r.ParticipantId, _ => Guid.Empty };
        if (Info.Participants.All(p => p.Id != id || p.Computer is null)) { await Refuse(RefusalReason.Unknown, $"no computer seat {id}"); return; }
        if (edit is SetComputerLevel set) { await rows.SetComputerLevelAsync(id, set.Level, ct); await ReloadInfoAsync(); return; }
        await rows.RemoveSeatAsync(id, ct);
        if (Play is null) await ReloadInfoAsync(); else await ReopenAsync(Play.Board.Armies.Where(a => a.ParticipantId != id));
    }

    /// <summary>A configuration or a team just written that a computer cannot play under takes its seat away. Info is not read again here.</summary>
    private async Task DropMisplacedComputersAsync()
    {
        if (Info.Participants.All(p => p.Computer is null)) return;
        var game = await _services.Rows.ReadGameAsync(GameId, CancellationToken.None) ?? throw new GameNotFoundException(GameId);
        if (_services.Computers is { } computers && ComputerSeats.Problem(game, computers.Offer) is null) return;
        foreach (var seat in game.Participants.Where(p => p.Computer is not null)) await _services.Rows.RemoveSeatAsync(seat.Id, CancellationToken.None);
    }

    /// <summary>An answer's reason is a computer seat's alone, and one short line.</summary>
    private Command ReasonAllowed(Command command, Actor actor)
    {
        if (command is not AnswerAsk { Reason: { } reason } answer) return command;
        if (Info.Participants.All(p => p.Id != actor.ParticipantId || p.Computer is null)) return answer with { Reason = null };
        return reason.Length <= ComputerSeats.LongestReason ? answer : answer with { Reason = reason[..ComputerSeats.LongestReason] };
    }
}
