using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>A team's chip in the top bar: its colour by ordinal, its title, its state and the state's icon; the tooltip names its players.</summary>
public sealed record TeamChip(Guid TeamId, int Ordinal, string Title, ColumnState State, string Icon, string Tooltip);

/// <summary>
/// The top bar of lobby and setup (spec 2026-11-21-setup-screen-layout-design.md → Top bar): a chip per team, the Still to do lines that lack a
/// player or an army with their count (null at none), and in setup the creator's End setup (with the pieces off the table it will remove) or,
/// for everyone else, who takes it. The lobby's Start setup sits at the foot of Game settings (LobbyPanel), not here.
/// </summary>
public sealed record TopBarView(IReadOnlyList<TeamChip> Teams, IReadOnlyList<ToDoLine> ToDo, string? ToDoText, string? Action, string? ActionTip,
    LobbyEdit? Edit, string? Waiting)
{
    /// <summary>Null outside lobby and setup.</summary>
    public static TopBarView? Of(GameInfo game, bool isCreator, TableState? draft)
    {
        if (game.Status is not (GameStatus.Lobby or GameStatus.Setup)) return null;
        var columns = TeamColumns.Of(game, null, isCreator).Where(c => c.TeamId is not null);
        var chips = columns.Select(c => new TeamChip(c.TeamId!.Value, c.Ordinal, c.Title, c.State, c.State == ColumnState.Ready ? "ready" : "warning",
            c.Members.Count == 0 ? $"{c.Title}: {c.StateText}" : $"{c.Title}: {c.StateText} · {TeamColumns.Line(c)}")).ToList();
        var todo = TeamColumns.StillToDo(game, isCreator).Where(l => l.Missing).ToList();
        var who = TeamColumns.CreatorName(game);
        var lobby = game.Status == GameStatus.Lobby;
        string? action = null, tip = null, waiting = null; LobbyEdit? edit = null;
        if (lobby) { }
        else if (isCreator)
        {
            var off = draft is { } d ? d.Terrain.Count(t => !Tabletop.Geometry.Table.ContainsPoint(d.Size, t.Position.Horizontal)) : 0;
            action = off == 0 ? "End setup" : $"End setup ({off} off the table)";
            tip = LobbyView.EndSetupText(draft); edit = LobbyEdits.EndSetup();
        }
        else waiting = $"{who} ends setup";
        return new(chips, todo, todo.Count == 0 ? null : $"{todo.Count} to do", action, tip, edit, waiting);
    }
}

/// <summary>The game menu's items, top to bottom.</summary>
public enum GameMenuItem { Resume, Options, Leave, Exit }

/// <summary>What an Esc press does in lobby, setup and play: nothing here (Pass), open the game menu, or close it.</summary>
public enum EscPress { Pass, Open, Close }

/// <summary>Everything that may use an Esc before the game menu: a text field with the key, an overlay (Options, the key overlay, the Game
/// over message), the open Ask's Cancel (clear targets, reset a move or a deploy, widen a narrowed choice), the table's selection, held
/// pieces (a drag, a box), picked models and a measurement.</summary>
public sealed record EscState(bool MenuOpen = false, bool TextFocus = false, bool Overlay = false, bool AskCancel = false, bool Selection = false,
    bool Holding = false, bool Picks = false, bool Measuring = false, bool Arming = false);

/// <summary>The game menu (spec → Game menu): ☰, and Esc when nothing else takes Esc.</summary>
public static class GameMenuView
{
    /// <summary>The same for everyone, watchers and replays too. Leave game closes the game to Home and keeps the seat (Home's ▸ Leave gives
    /// a seat up); Exit game asks, then quits the application.</summary>
    public static IReadOnlyList<GameMenuItem> Items { get; } = [GameMenuItem.Resume, GameMenuItem.Options, GameMenuItem.Leave, GameMenuItem.Exit];

    public static string Text(GameMenuItem item) => item switch
    {
        GameMenuItem.Resume => "Resume", GameMenuItem.Options => "Options", GameMenuItem.Leave => "Leave game", _ => "Exit game",
    };

    /// <summary>The open menu closes on Esc; a closed one opens only when the Esc would do nothing else.</summary>
    public static EscPress OnEsc(EscState s) =>
        s.MenuOpen ? EscPress.Close
        : s.TextFocus || s.Overlay || s.AskCancel || s.Selection || s.Holding || s.Picks || s.Measuring || s.Arming ? EscPress.Pass
        : EscPress.Open;

    /// <summary>The open menu takes every key press, so none acts on the game behind it. A release passes: the ruler's Ctrl and sight's L, held
    /// as the menu opened, still let go.</summary>
    public static bool TakesKey(bool menuOpen, bool pressed) => menuOpen && pressed;
}

/// <summary>Everything on Home that may use an Esc before the exit prompt: the prompt itself, a text field with the key, an open dialog or
/// popup (a ▸ menu, the account menu, Create game, Rename, a confirm), an overlay (Options).</summary>
/// <summary>What an Esc press does on Home: nothing here (Pass), leave the focused field, open the exit prompt, or close it.</summary>
public enum HomeEsc { Pass, Unfocus, Open, Close }

public sealed record HomeEscState(bool PromptOpen = false, bool TextFocus = false, bool WindowOpen = false, bool Overlay = false);

/// <summary>The exit prompt: Esc on Home asks it, and so does the game menu's Exit game; Exit quits the application.</summary>
public static class ExitPrompt
{
    public const string Title = "Exit Tabletop?", Ok = "Exit", Cancel = "Cancel";

    /// <summary>The open prompt closes on Esc; a dialog, popup or Options takes its own Esc; a focused field (the name filter) lets go of the
    /// key, so the next Esc asks; otherwise the prompt opens.</summary>
    public static HomeEsc OnHomeEsc(HomeEscState s) =>
        s.PromptOpen ? HomeEsc.Close : s.WindowOpen || s.Overlay ? HomeEsc.Pass : s.TextFocus ? HomeEsc.Unfocus : HomeEsc.Open;
}
