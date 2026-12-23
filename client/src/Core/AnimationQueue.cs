using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>Between the projection and the renderer. The projection has already applied everything; this only paces what the table plays out.</summary>
public sealed class AnimationQueue
{
    readonly Queue<GameEvent> _pending = new();
    public int Count => _pending.Count;
    public void Enqueue(IReadOnlyList<GameEvent> events) { foreach (var e in events) _pending.Enqueue(e); }
    public void Clear() => _pending.Clear();

    /// <summary>Not animating: everything, at once. Animating: one event per call, so the table plays them out in order.</summary>
    public IReadOnlyList<GameEvent> Take(bool animate)
    {
        if (!animate) { var all = _pending.ToList(); _pending.Clear(); return all; }
        return _pending.Count == 0 ? [] : [_pending.Dequeue()];
    }

    /// <summary>Every model an event relocates, in order: a ModelsMoved's moves, or each ModelsMoved among a step's changes. The table glides them together.</summary>
    public static IReadOnlyList<ModelRelocation> Relocations(GameEvent e) => [.. Moved(e).SelectMany(m => m.Moves)];

    /// <summary>The event's ModelsMoved, in order: itself, or those among a step's changes (a move with a jump in it has a walk, the jump by its rule, and a walk).</summary>
    public static IReadOnlyList<ModelsMoved> Moved(GameEvent e) => e.Payload switch
    {
        ModelsMoved m => [m],
        StepCompleted s => [.. s.Changes.OfType<ModelsMoved>()],
        _ => [],
    };
}
