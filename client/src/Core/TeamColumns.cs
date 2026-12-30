using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>A column's state: a player and an army (Ready), no player, players but no army; Watching is the column of everyone without a team.</summary>
public enum ColumnState { Ready, NeedsPlayer, NeedsArmy, Watching }

/// <summary>One participant row in a column. Army is "Name · 3.6", null with none; NoArmyWarns when the team has no army at all. MyArmy is my
/// picker on my own row. Moves are the targets this viewer may send the row to (spec 2026-11-07-lobby-and-setup-redesign-design.md).</summary>
public sealed record ColumnMember(Guid ParticipantId, string Name, string? Army, bool NoArmyWarns, bool You, ArmySeat? MyArmy,
    IReadOnlyList<ColumnMove> Moves, ComputerRow? Computer = null);

/// <summary>A row's move (its Move to menu entry, or on my row Leave team) and drop: the menu text and its edit (PickTeam, or LeaveTeam on my row while I hold several); TeamId null is Watching.</summary>
public sealed record ColumnMove(Guid? TeamId, string Text, LobbyEdit Edit);

/// <summary>A column's one button: Join (or Watch on Watching), enabled or not with the line that says why.</summary>
public sealed record ColumnJoin(string Text, PickTeam? Edit, string? Why)
{
    public bool Enabled => Edit is not null;
}

/// <summary>One entry of a level menu: its word and what picking it sends.</summary>
public sealed record ComputerChoice(string Text, LobbyEdit Edit);

/// <summary>A column's Add AI, the creator's on a team no one holds (AI opponent spec → In the lobby): a menu of levels, each at either size where the
/// server has large armies ("Hard · 2,000 pts"), or the line that says why not.</summary>
public sealed record ColumnComputer(Guid TeamId, ComputerOffer Offer, string? Why)
{
    public IReadOnlyList<ComputerChoice> Levels => Offer is { LargePoints: { } large, Armies: [var usual, ..] }
        ? [.. new[] { (Points: usual.Points, Large: false), (Points: large, Large: true) }.SelectMany(s =>
            Offer.Levels.Select(l => new ComputerChoice($"{ComputerSeats.Word(l)} · {TeamColumns.Points(s.Points)}", new AddComputer(TeamId, l, s.Large))))]
        : [.. Offer.Levels.Select(l => new ComputerChoice(ComputerSeats.Word(l), new AddComputer(TeamId, l)))];
}

/// <summary>What the creator may do on the AI's row: its level's menu, its army's size until play starts, and Remove.</summary>
public sealed record ComputerRow(Guid ParticipantId, string Level, ComputerOffer Offer, bool Large = false, bool Resizable = true)
{
    /// <summary>The usual size, then the large one; empty where there is no choice.</summary>
    public IReadOnlyList<ComputerChoice> Sizes => Resizable && Offer is { LargePoints: { } large, Armies: [var usual, ..] }
        ? [new(TeamColumns.Points(usual.Points), new SetComputerSize(ParticipantId, false)), new(TeamColumns.Points(large), new SetComputerSize(ParticipantId, true))] : [];
    public IReadOnlyList<ComputerChoice> Levels => [.. Offer.Levels.Select(l => new ComputerChoice(ComputerSeats.Word(l), new SetComputerLevel(ParticipantId, l)))];
    public RemoveComputer Remove => new(ParticipantId);
}

/// <summary>One Still to do line; Missing for a team that lacks a player or an army (or no teams at all), drawn as a warning.</summary>
public sealed record ToDoLine(string Text, bool Missing);

/// <summary>One column: a team by ordinal (Ordinal 0 and TeamId null for Watching), its members and its button.</summary>
public sealed record TeamColumn(Guid? TeamId, int Ordinal, string Title, ColumnState State, string StateText, IReadOnlyList<ColumnMember> Members,
    ColumnJoin? Join, ColumnComputer? Computer = null);

/// <summary>
/// The lobby's and setup's team columns (spec 2026-11-07-lobby-and-setup-redesign-design.md): one column per team, then Watching. Every move is a
/// PickTeam (or LeaveTeam) the game server's lobby authority accepts. A column's Join takes the team for my teamless row or adds a seat for my
/// account (one account, several teams), on a team other accounts hold as on an empty one; it never moves a seat. Moving a seat is its row's Move to menu or drag; the creator places anyone anywhere.
/// Nothing is offered that the server would refuse.
/// </summary>
public static class TeamColumns
{
    public const string Watching = "Watching", WatchingState = "Watches once play starts", Join = "Join", Watch = "Watch",
        JoinCompact = "+", NoArmy = "no army yet", AddTeam = "+ Add team", AddTeamCompact = "+ Team", You = "(you)",
        MoveMenu = "Move to…", LeaveTeam = "Leave team", LeaveCompact = "Leave",
        AddComputer = "Add AI", AddComputerCompact = "+ AI", RemoveComputer = "Remove";

    /// <summary>My row's Leave team tooltip: the seat goes (Leave Team N, while I hold several), or my only seat watches.</summary>
    public static string LeaveTip(ColumnMove leave, string team) => leave.Edit is LeaveTeam ? $"Give up {team}; your other teams stay" : $"Leave {team} and watch";

    public static string StateText(ColumnState s) => s switch
    {
        ColumnState.Ready => "Ready",
        ColumnState.NeedsPlayer => "Needs a player",
        ColumnState.NeedsArmy => "Needs an army",
        _ => WatchingState,
    };

    /// <summary>A team's state from the lobby rows: WaitingForPlayers' rule (a player, and an army on one of its seats).</summary>
    public static ColumnState StateOf(GameInfo game, Guid teamId)
    {
        var seats = game.Participants.Where(p => p.TeamId == teamId).ToList();
        return seats.Count == 0 ? ColumnState.NeedsPlayer : seats.Any(p => p.HasArmy) ? ColumnState.Ready : ColumnState.NeedsArmy;
    }

    /// <summary>The creator's name from the participant rows; "the creator" once they have left.</summary>
    public static string CreatorName(GameInfo game) => game.Participants.FirstOrDefault(p => p.AccountId == game.CreatedBy)?.Name ?? "the creator";

    /// <summary>"2,000 pts", in every locale.</summary>
    public static string Points(int points) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{points:N0} pts");

    /// <summary>The army line: its name and the game's display name ("Iron Legion · Grimdark Future 3.6"; the server clears an army of another
    /// system or edition), the name alone when the game's display name is unknown, null with no army. The AI's is the army drawn for its seat, how it plays it and its points.</summary>
    public static string? ArmyText(GameInfo game, Participant p, ComputerOffer? computers = null)
    {
        if (p.Computer is not null) return computers is null || ComputerSeats.ArmyOf(computers, p) is not { } army ? null : $"{army.Name} · {army.Style} · {Points(army.Points)}";
        var name = p.ArmyName ?? (p.ArmyId is null ? null : "army");
        if (name is null) return null;
        return game.RuleSetFacts?.DisplayName is { } rules ? $"{name} · {rules}" : name;
    }

    /// <summary>The teams by ordinal, then Watching. <paramref name="compact"/> (setup's side column) leaves Watching out while no one watches.</summary>
    public static IReadOnlyList<TeamColumn> Of(GameInfo game, Guid? participantId, bool isCreator, bool compact = false, ComputerOffer? computers = null)
    {
        var mine = Seats.Mine(game, participantId);
        var account = mine.FirstOrDefault()?.AccountId;
        var held = mine.Where(p => p.TeamId is not null).ToList();
        var columns = new List<TeamColumn>();
        foreach (var t in game.Teams.OrderBy(t => t.Ordinal))
        {
            var state = StateOf(game, t.Id);
            var members = game.Participants.Where(p => p.TeamId == t.Id).Select(p => Member(game, p, participantId, isCreator, state == ColumnState.NeedsArmy, computers)).ToList();
            ColumnJoin? join = null;
            if (account is not null && mine.All(p => p.TeamId != t.Id) && !HasComputer(game, t.Id))
                join = new ColumnJoin(Join, new PickTeam(t.Id), null);                   // takes my teamless row, or adds a seat; never moves one. A team others hold too.
            columns.Add(new TeamColumn(t.Id, t.Ordinal, $"Team {t.Ordinal}", state, StateText(state), members, join,
                isCreator && computers is not null && members.Count == 0 ? new ColumnComputer(t.Id, computers, ComputerSeats.ProblemOn(game, computers, t.Id)) : null));
        }
        var watching = game.Participants.Where(p => p.TeamId is null).Select(p => Member(game, p, participantId, isCreator, false, computers)).ToList();
        if (!compact || watching.Count > 0)
            columns.Add(new TeamColumn(null, 0, Watching, ColumnState.Watching, WatchingState, watching,
                held.Count > 0 ? new ColumnJoin(Watch, LobbyEdits.Watch(), null) : null));
        return columns;
    }

    /// <summary>The AI plays its team alone.</summary>
    static bool HasComputer(GameInfo game, Guid teamId) => game.Participants.Any(p => p.TeamId == teamId && p.Computer is not null);

    static ColumnMember Member(GameInfo game, Participant p, Guid? participantId, bool isCreator, bool teamNeedsArmy, ComputerOffer? computers)
    {
        var you = Seats.Mine(game, participantId).Any(s => s.Id == p.Id);
        var army = you ? LobbyView.Armies(game, participantId).FirstOrDefault(a => a.TeamId == p.TeamId) : null;
        return new ColumnMember(p.Id, p.Name, ArmyText(game, p, computers), teamNeedsArmy, you, army, Moves(game, participantId, isCreator, p.Id),
            isCreator && computers is not null && p.Computer is { } level ? new ComputerRow(p.Id, level, computers, p.ComputerLarge, game.Status != GameStatus.Playing) : null);
    }

    /// <summary>Where this viewer may send a row: the creator any row, anyone else their own; another column, never one the row's account already
    /// holds (a team other accounts hold is open to it), nor the AI's; the AI's own row goes nowhere. Last, for a row on a team: "Leave Team N" (LeaveTeam) on my row while my
    /// account holds several teams, else "Watch".</summary>
    public static IReadOnlyList<ColumnMove> Moves(GameInfo game, Guid? participantId, bool isCreator, Guid rowId)
    {
        if (game.Participants.FirstOrDefault(p => p.Id == rowId) is not { Computer: null } row) return [];
        var mine = Seats.Mine(game, participantId);
        if (mine.Count == 0 || (!isCreator && mine.All(s => s.Id != rowId))) return [];
        var moves = new List<ColumnMove>();
        foreach (var t in game.Teams.OrderBy(t => t.Ordinal))
        {
            if (row.TeamId == t.Id || HasComputer(game, t.Id) || game.Participants.Any(p => p.TeamId == t.Id && p.SameHolder(row))) continue;
            moves.Add(new ColumnMove(t.Id, $"Move to Team {t.Ordinal}", new PickTeam(t.Id, rowId)));
        }
        if (row.TeamId is { } at)
        {
            var several = row.SameHolder(mine[0]) && mine.Count(s => s.TeamId is not null) > 1;
            var ordinal = game.Teams.FirstOrDefault(t => t.Id == at)?.Ordinal;
            moves.Add(several ? new ColumnMove(null, $"Leave Team {ordinal}", new LeaveTeam(at)) : new ColumnMove(null, Watch, new PickTeam(null, rowId)));
        }
        return moves;
    }

    /// <summary>A row dropped on a column (null: Watching): the move it makes, or null when the row may not go there.</summary>
    public static LobbyEdit? MoveTo(GameInfo game, Guid? participantId, bool isCreator, Guid rowId, Guid? teamId) =>
        Moves(game, participantId, isCreator, rowId).FirstOrDefault(m => m.TeamId == teamId)?.Edit;

    /// <summary>The Still to do lines (spec → Still to do), from the lobby rows alone; empty outside lobby and setup.</summary>
    public static IReadOnlyList<ToDoLine> StillToDo(GameInfo game, bool isCreator)
    {
        if (game.Status is not (GameStatus.Lobby or GameStatus.Setup)) return [];
        var who = CreatorName(game);
        var lines = new List<ToDoLine>();
        if (game.Teams.Count == 0) lines.Add(new(isCreator ? "Add a team for each side" : $"{who} adds the teams", true));
        var teams = game.Teams.OrderBy(t => t.Ordinal).Select(t => (t.Ordinal, State: StateOf(game, t.Id))).ToList();
        lines.AddRange(teams.Where(t => t.State == ColumnState.NeedsPlayer).Select(t => new ToDoLine($"Team {t.Ordinal} needs a player", true)));
        lines.AddRange(teams.Where(t => t.State == ColumnState.NeedsArmy).Select(t => new ToDoLine($"Team {t.Ordinal} needs an army", true)));
        if (game.Status == GameStatus.Lobby) lines.Add(new(isCreator ? "You start setup" : $"{who} starts setup", false));
        else { lines.Add(new("Anyone may edit the table", false)); lines.Add(new(isCreator ? "You end setup" : $"{who} ends setup", false)); }
        return lines;
    }

    /// <summary>A column folded to one line for setup's head (spec 2026-11-07-ux-redesign-1-client-shell.md → Setup): each member as "Name · Army",
    /// "Name · no army yet" while the team has no army, a teammate without one as the name alone; "No players yet" for an empty team.</summary>
    public static string Line(TeamColumn column) => column.Members.Count == 0 ? "No players yet"
        : string.Join(", ", column.Members.Select(m => m.Army is { } army ? $"{m.Name} · {army}" : m.NoArmyWarns ? $"{m.Name} · {NoArmy}" : m.Name));

    /// <summary>The participants whose presence selects or holds a piece: who is editing the table now.</summary>
    public static IReadOnlySet<Guid> Editing(IEnumerable<Presence> presences) =>
        presences.Where(p => p.Selection is not null || p.Placements.Count > 0).Select(p => p.ParticipantId).ToHashSet();
}
