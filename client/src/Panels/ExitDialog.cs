using Godot;
using Tabletop.Client.Core;

namespace Tabletop.Client.Panels;

/// <summary>The exit prompt (ExitPrompt): Esc on Home and the game menu's Exit game. Exit quits the application; Cancel or Esc closes it.</summary>
public static class ExitDialog
{
    /// <summary>The width of Home's dialogs.</summary>
    const int Width = 440;

    public static ConfirmationDialog Open(Node parent)
    {
        var d = new ConfirmationDialog { Title = ExitPrompt.Title, OkButtonText = ExitPrompt.Ok, CancelButtonText = ExitPrompt.Cancel, DialogAutowrap = true };
        d.Confirmed += () => d.GetTree().Quit();
        d.VisibilityChanged += () => { if (!d.Visible) d.QueueFree(); };
        // A click beside the modal takes its focus, and the root drops keys while an exclusive child is up: Esc would do nothing.
        d.FocusExited += () => { if (d.Visible) d.CallDeferred(Window.MethodName.GrabFocus); };
        parent.AddChild(d); d.PopupCentered(new Vector2I(Width, 0));
        return d;
    }
}
