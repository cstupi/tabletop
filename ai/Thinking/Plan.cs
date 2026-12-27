using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>What a plan is for, which the log's reason names.</summary>
enum Aim { Stay, Take, Hold, Approach, Kill, Charge, Close, Safe, Help, Rest }

/// <summary>One activation: a unit, its action, where each model ends (in the unit's order), what it attacks, and what that is worth in points
/// beside doing nothing. Lead: where its lead model ends.</summary>
sealed record Plan(Force Unit, string Action, Point2 Lead, IReadOnlyList<Point2> Places, Force? Target, double Score, Aim Aim = Aim.Stay, Guid? Marker = null, Force? For = null)
{
    /// <summary>The wounds its attack deals on average.</summary>
    public double Wounds { get; init; }
    public bool Moves => Action is not (Actions.Hold or Actions.Idle);
}

/// <summary>The activation options' action words, as the option ids end.</summary>
static class Actions
{
    public const string Hold = "Hold", Advance = "Advance", Rush = "Rush", Charge = "Charge", Idle = "Idle", Activate = "Activate", Delay = "Delay";
}
