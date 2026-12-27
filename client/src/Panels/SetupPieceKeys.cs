using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Screens;

namespace Tabletop.Client.Panels;

/// <summary>Setup's piece edits from the table, whichever tool is open: Delete or Backspace removes the selected terrain piece or setup marker
/// unless a text field has the key. Its other edits are the terrain card's.</summary>
public partial class SetupPieceKeys : Node
{
    readonly GameScreen _screen = null!;
    Session _s = null!;
    Action<Intent>? _onIntent;

    public SetupPieceKeys() { }
    public SetupPieceKeys(GameScreen screen) => _screen = screen;

    public override void _Ready()
    {
        var s = _s = Main.Instance.Session;
        _onIntent = i =>
        {
            if (i == Intent.Remove && GetViewport().GuiGetFocusOwner() is not (LineEdit or TextEdit) && s.Draft is { } d && _screen.Input.Selected is { } sel
                && MenuModel.RemoveFromDraft(d, sel.PieceId) is { } remove) Guarded.Send(s, remove);
        };
        _screen.Input.IntentPressed += _onIntent;
    }

    public override void _ExitTree()
    {
        if (_s is null || !IsInstanceValid(_screen.Input)) return;
        _screen.Input.IntentPressed -= _onIntent;
    }
}
