namespace Tabletop.Ai.Thinking;

/// <summary>What the AI cares about, as data: another level or play style is another set of these. Everything is in points, as units are priced.</summary>
public sealed record Weights
{
    public static Weights Normal { get; } = new();

    /// <summary>A point of enemy removed, and a point of its own lost.</summary>
    public double Dealt { get; init; } = 1;
    public double Taken { get; init; } = 0.4;
    /// <summary>A unit removed whole is worth this share more than its points: it no longer acts or holds anything.</summary>
    public double Destroyed { get; init; } = 0.4;
    /// <summary>What a failed morale test is worth, as a share of the points still standing: Shaken, and Routed after a melee.</summary>
    public double Shaken { get; init; } = 0.3;
    public double Routed { get; init; } = 0.9;
    /// <summary>An enemy that has already acted this round threatens this share of what one still to act does.</summary>
    public double ActedThreat { get; init; } = 0.5;
    /// <summary>Several enemies reach a spot, and each may turn on another unit.</summary>
    public double Attention { get; init; } = 0.55;
    /// <summary>Wounds dealt to an enemy still to act this round are worth this share more.</summary>
    public double ActsFirst { get; init; } = 0.25;
    /// <summary>How far units in one enemy's reach share its attack, which falls on one of them: 0 each fears it alone, 1 all of it is shared.</summary>
    public double Shared { get; init; } = 1;
    /// <summary>The share of what a unit could do next activation from where it ends that counts now.</summary>
    public double Next { get; init; } = 0.4;
    /// <summary>The share that being safer counts for when the move earns nothing else: none, since leaving the fight wins nothing.</summary>
    public double Shelter { get; init; } = 0;
    /// <summary>The share of its losses a side as far behind as can be stops minding, by the last round.</summary>
    public double Bold { get; init; } = 0.6;
    /// <summary>In the last round a point removed or lost counts for this share: only the markers score.</summary>
    public double LastRoundDamage { get; init; } = 0.35;
    /// <summary>A Shaken unit's rest, as a share of its points.</summary>
    public double Rests { get; init; } = 0.3;
    /// <summary>What a unit in the enemy's reach gains by acting before it is hurt, as a share of the danger.</summary>
    public double ActNow { get; init; } = 0.15;
    /// <summary>A marker, by how the scoring pays: at the end only, by round; or every round.</summary>
    public IReadOnlyList<double> Marker { get; init; } = [90, 130, 190, 320];
    public double MarkerEachRound { get; init; } = 200;
    /// <summary>How likely an enemy that can come to a marker does, still to act this round and having acted.</summary>
    public double Comes { get; init; } = 0.5;
    public double ComesLater { get; init; } = 0.2;
    /// <summary>The share left of a marker another of its units is nearer to.</summary>
    public double Crowded { get; init; } = 0.3;
    /// <summary>The share for being on the way to a marker, at its best, and what is left of it a move farther off.</summary>
    public double Approach { get; init; } = 0.6;
    public double Farther { get; init; } = 0.55;
    /// <summary>The share of what a blocked unit would gain that the unit clearing its way is credited with.</summary>
    public double Help { get; init; } = 0.5;
    /// <summary>The points lost for ending in Difficult or Dangerous ground.</summary>
    public double BadGround { get; init; } = 8;
    /// <summary>Easy's share of activations picked among the next few plans, and how many those are.</summary>
    public double Slips { get; init; } = 0.5;
    public int SlipChoices { get; init; } = 6;
}
