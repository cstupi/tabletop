using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>
/// Which of a move's two distances the next drag spends, picked with the two bars on its card (spec 2026-12-22-teleport-in-one-drag-design.md → By hand): the
/// walk, which still takes the jump where the way needs it, or the jump alone. A move opens with the walk. Picking the other with a drag down ends that drag
/// as a stop (Destinations.Continues), and the unit's next move Ask opens with what was picked; with nothing dragged the same Ask is drawn again.
/// </summary>
public sealed class MoveHand
{
    Guid? _jump; (Guid Unit, Guid Ask)? _stopped;

    /// <summary>Whether this Ask's drags spend the jump alone.</summary>
    public bool Jump(Guid ask, Guid unit, MoveRegion legal)
    {
        if (_stopped is { } stop && stop.Ask != ask)
        {
            if (stop.Unit == unit) _jump = ask;
            _stopped = null;
        }
        return _jump == ask && legal.Jumps is { Count: > 0 };
    }

    /// <summary>Picked with nothing dragged.</summary>
    public void Take(Guid ask, bool jump) => (_jump, _stopped) = (jump ? ask : null, null);

    /// <summary>The jump picked with a drag down: that drag went as a stop of this Ask.</summary>
    public void Stopped(Guid ask, Guid unit) => _stopped = (unit, ask);

    /// <summary>The stop was refused: its Ask is open still, with what it had.</summary>
    public void Refused() => _stopped = null;

    /// <summary>The Ask as a drag of the jump alone reads it: no walk, and each jump at its whole length (what a jump takes off the walk is the walk's to lose).</summary>
    public static MoveRegion Alone(MoveRegion legal) =>
        legal with { Allowance = 0, Slowed = null, Jumps = legal.Jumps?.Select(o => o with { Less = 0 }).ToList() };

    /// <summary>Why the jump cannot be picked with the ghosts where they are; null when a model has it left. The server offers a model no jump that takes
    /// more off the walk than is left of it.</summary>
    public static string? Spent(MoveRegion legal, IReadOnlyDictionary<Guid, RulerReadout> readouts)
    {
        if (legal.Jumps is not { Count: > 0 } offers) return null;
        bool Left(Guid id, JumpOffer o) => !readouts.TryGetValue(id, out var r) || (r.Jump is null && r.Distance <= legal.Allowance - o.Less + 1e-6);
        if (offers.Any(o => o.ModelIds.Any(id => Left(id, o)))) return null;
        var offer = DecisionCard.JumpOf(legal)!;
        return readouts.Values.Any(r => r.Jump is not null) ? $"This drag already uses {offer.Rule}" : $"{offer.Rule} needs {DecisionCard.Inches(offer.Less)} of the move left";
    }

    /// <summary>The bars of a drag of the jump alone: the walk untouched, less what the jump takes off it once one is taken.</summary>
    public static AllowanceBar Bar(MoveRegion legal, IEnumerable<RulerReadout> readouts, JumpOffer offer)
    {
        var all = readouts.ToList();
        var walk = Math.Max(0, legal.Allowance - (all.Any(r => r.Jump is not null) ? offer.Less : 0));
        return DecisionCard.Bar(all.Select(r => r with { Distance = 0, OverAllowance = false, Own = null }), walk, null, offer);
    }
}
