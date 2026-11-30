using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Theming;

namespace Tabletop.Client.Hud;

/// <summary>Under warn, a commit the client measures as a breach (MoveGate.Confirm) asks first: each broken rule on its own line, the commit's
/// word ("Move anyway", "Place anyway") sends, Cancel or Esc goes back to the ghosts as they stand.</summary>
public static class BreachDialog
{
    public static void Open(Node parent, string breaches, string ok, Action send)
    {
        var d = new ConfirmationDialog { Title = BreachPrompt.Title, DialogText = breaches, OkButtonText = ok, CancelButtonText = BreachPrompt.Cancel, Theme = Ui.Theme, DialogAutowrap = true };
        d.GetCancelButton().Flat = true; d.GetCancelButton().ThemeTypeVariation = Variation.FlatButton;
        d.Confirmed += send;
        d.VisibilityChanged += () => { if (!d.Visible) d.QueueFree(); };
        parent.AddChild(d); d.PopupCentered(new Vector2I(440, 0));
    }
}
