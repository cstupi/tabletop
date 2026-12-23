using Godot;
using Tabletop.Client.Screens;
using Tabletop.Client.Table;

namespace Tabletop;

/// <summary>
/// A development build's hand on the table (spec 2026-12-16-client-shot-script-design.md → Structure): real input events through the window,
/// as a player gives them, and where a unit stands on screen. <see cref="PerfScript"/> and <see cref="ShotRunner"/> drive the game screen with it.
/// </summary>
public sealed class TableDriver(GameScreen screen)
{
    public GameScreen Screen => screen;

    /// <summary>Whether the table stands and every mesh it is loading has loaded.</summary>
    public bool Ready => screen.Table.SlabReady && (screen.Table.MeshProgress is not { } m || m.Done >= m.Total);

    /// <summary>The table's viewport container in window pixels (it stretches its viewport 1:1).</summary>
    public Rect2 Box() => screen.FindChildren("*", "SubViewportContainer", true, false).OfType<SubViewportContainer>().First().GetGlobalRect();

    /// <summary>A point of the empty table near its far edge, where the pointer rests between steps.</summary>
    public Vector2 EmptyTable() => Box().Position + new Vector2(Box().Size.X * 0.5f, Box().Size.Y * 0.08f);

    IEnumerable<PieceNode> Nodes(Guid unit) => screen.Table.Pieces.OfType<PieceNode>().Where(n => n.UnitId == unit && !n.IsQueuedForDeletion());

    /// <summary>The centre of a unit's models in the world; null with none on the table.</summary>
    public Vector3? Centre(Guid unit)
    {
        var nodes = Nodes(unit).ToList();
        return nodes.Count == 0 ? null : nodes.Aggregate(Vector3.Zero, (a, n) => a + n.Bounds.GetCenter()) / nodes.Count;
    }

    /// <summary>A unit's first model's centre in window pixels; null off the table or behind the camera.</summary>
    public Vector2? At(Guid unit)
    {
        if (Nodes(unit).FirstOrDefault() is not { } node || screen.Table.Camera.IsPositionBehind(node.Bounds.GetCenter())) return null;
        return Box().Position + screen.Table.Camera.UnprojectPosition(node.Bounds.GetCenter());
    }

    /// <summary>Where the pointer holding a unit by its first model (<see cref="At"/>) must be for that model to stand over the table point; null
    /// off the table or behind the camera.</summary>
    public Vector2? Over(Guid unit, float x, float y)
    {
        if (Nodes(unit).FirstOrDefault() is not { } node) return null;
        var at = node.Bounds.GetCenter() + new Vector3(x - node.GlobalPosition.X, 0, -y - node.GlobalPosition.Z);   // the table's Y is Godot's -Z
        return screen.Table.Camera.IsPositionBehind(at) ? null : Box().Position + screen.Table.Camera.UnprojectPosition(at);
    }

    /// <summary>A unit's models' centre in window pixels; null off the table or behind the camera.</summary>
    public Vector2? CentreOnScreen(Guid unit) =>
        Centre(unit) is { } c && !screen.Table.Camera.IsPositionBehind(c) ? Box().Position + screen.Table.Camera.UnprojectPosition(c) : null;

    public static void Motion(Vector2 at, bool left = false) =>
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at, ButtonMask = left ? MouseButtonMask.Left : 0 });

    public static void Button(Vector2 at, bool down) =>
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at, ButtonMask = down ? MouseButtonMask.Left : 0 });

    /// <summary>A click on a unit's first model; where it clicked, or null when the unit is not on screen.</summary>
    public Vector2? Click(Guid unit)
    {
        if (At(unit) is not { } at) return null;
        Motion(at); Button(at, true); Button(at, false);
        return at;
    }

    public static void Key(Key k) { Hold(k, true); Hold(k, false); }
    public static void Hold(Key k, bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = down });

    /// <summary>The visible Hud button with this text, pressed as a click would; false when there is none.</summary>
    public bool Press(string text)
    {
        if (screen.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && (b.Text == text || b.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == text))) is not { } button) return false;
        button.EmitSignal(BaseButton.SignalName.Pressed);
        return true;
    }
}
