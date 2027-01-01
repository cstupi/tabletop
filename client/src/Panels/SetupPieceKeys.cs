using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Screens;
using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.Client.Panels;

/// <summary>Setup's piece edits from the table, whichever tool is open: Delete or Backspace removes the selected terrain piece or setup marker,
/// Ctrl+C copies the selected terrain piece, Ctrl+V pastes the copy under the pointer and Ctrl+D puts one beside the selected piece, unless a
/// text field has the key. A piece added this way is selected. Its other edits are the terrain card's.</summary>
public partial class SetupPieceKeys : Node
{
    readonly GameScreen _screen = null!;
    Session _s = null!;
    Action<Intent>? _onIntent;
    TerrainPlacement? _copied;   // as it stood when copied: it outlives the piece

    public SetupPieceKeys() { }
    public SetupPieceKeys(GameScreen screen) => _screen = screen;

    public override void _Ready()
    {
        _s = Main.Instance.Session;
        _onIntent = Act;
        _screen.Input.IntentPressed += _onIntent;
    }

    void Act(Intent intent)
    {
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit || _s.Draft is not { } draft) return;
        var selected = _screen.Input.Selected?.PieceId;
        var piece = draft.Terrain.FirstOrDefault(t => t.Id == selected);
        switch (intent)
        {
            case Intent.Remove when selected is { } id && MenuModel.RemoveFromDraft(draft, id) is { } remove: Guarded.Send(_s, remove); break;
            case Intent.Copy when piece is not null: _copied = piece; break;
            case Intent.Paste when _copied is { } copied:
                if (_screen.Input.TableAtPointer() is { } at && at.X >= 0 && at.X <= draft.Size.Width && at.Y >= 0 && at.Y <= draft.Size.Length)
                    Add(draft, () => SetupEdits.Paste(copied, draft, at.Horizontal));
                break;
            case Intent.Duplicate when piece is not null: Add(draft, () => SetupEdits.Duplicate(piece, draft)); break;
        }
    }

    void Add(TableState draft, Func<AddTerrain> edit)
    {
        if (SetupLimits.CannotAddTerrain(draft) is { } why) { _screen.Toast(why); return; }
        var add = edit();
        Guarded.Send(_s, add);
        _screen.Input.SelectTerrain(add.Placement.Id);
    }

    public override void _ExitTree()
    {
        if (_s is null || !IsInstanceValid(_screen.Input)) return;
        _screen.Input.IntentPressed -= _onIntent;
    }
}
