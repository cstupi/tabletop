using Tabletop.Ai.Armies;

namespace Tabletop.Ai.Thinking;

/// <summary>What the AI cares about, as data: another level or play style is another set of these. Everything is in points, as units are priced.</summary>
public sealed record Weights
{
    /// <summary>The AI as it was first released, which Easy still plays with and the simulator measures the others against.</summary>
    public static Weights First { get; } = new();
    /// <summary>What Medium and Hard share: a marker counts for two thirds of the first's, the way to one for more, and bad ground for half.</summary>
    static readonly Weights Tuned = new() { Crowds = true, Marker = [60, 87, 127, 213], Approach = 0.9, BadGround = 4 };
    public static Weights Medium { get; } = Tuned with { Foresees = 12, Plays = 6 };
    public static Weights Hard { get; } = Tuned with { Foresees = 60, Plays = 40, Reaches = true };

    public static Weights Of(ComputerLevel level) => level switch { ComputerLevel.Easy => First, ComputerLevel.Medium => Medium, _ => Hard };

    /// <summary>These changed to a style's.</summary>
    public Weights For(ComputerStyle style) => style switch
    {
        ComputerStyle.Aggressive => this with { Taken = Taken * 0.6, Next = Next * 1.5 },
        ComputerStyle.Fast => this with { Taken = Taken * 1.2, Approach = Math.Min(0.9, Approach * 1.25), Crowded = Crowded * 0.7 },
        ComputerStyle.Ambush => this with { HoldBack = 0.8 },
        ComputerStyle.Slow => this with { Taken = Taken * 1.1, Together = 3 },
        _ => this,
    };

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
    /// <summary>A unit is set down where it is soonest at the markers, the dearest unit first: a marker counts for less with others of its side near, and a unit that
    /// lasts (<see cref="Lasting"/>) goes where the most of them are. Else the cheapest first, each for one marker however far that is.</summary>
    public bool Reaches { get; init; }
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
    /// <summary>The most of the army held in Ambush, as a share of its points.</summary>
    public double HoldBack { get; init; } = 0.5;
    /// <summary>The points lost for each inch a unit ends farther than 6" from the nearest other of its side.</summary>
    public double Together { get; init; } = 0;
    /// <summary>How many plans it looks ahead from, how often it first plays out each (none: it takes the best as weighed), and what a plan 200 points short
    /// of the best loses of its chance to win.</summary>
    public int Foresees { get; init; } = 24;
    public int Plays { get; init; } = 0;
    public double Instinct { get; init; } = 0.4;
    /// <summary>The first round it looks ahead in: before that too much is still to come for the rough play to tell.</summary>
    public int LooksFrom { get; init; } = 2;
    /// <summary>A charge brings every model it can into the fight; else one model in contact and the rest behind it as they stood.</summary>
    public bool Crowds { get; init; }
    /// <summary>How both sides play in what it looks ahead to.</summary>
    public Habits Habits { get; init; } = new();
    /// <summary>Easy's share of activations picked among the next few plans, and how many those are.</summary>
    public double Slips { get; init; } = 0.5;
    public int SlipChoices { get; init; } = 6;
}

/// <summary>How a side picks its activations in the rough play of <see cref="Skirmish"/>, found by playing sets of these against each other there.</summary>
public sealed record Habits
{
    /// <summary>A marker by round, as in <see cref="Weights.Marker"/>; the last is what one pays that scores every round.</summary>
    public IReadOnlyList<double> Marker { get; init; } = [45, 45, 140, 1500];
    /// <summary>What a point of enemy shot counts for, and one struck down in a charge; and one lost to the blows back.</summary>
    public double Shot { get; init; } = 2.7;
    public double Fight { get; init; } = 2.6;
    public double Back { get; init; } = 0.86;
    /// <summary>The share of the danger where a unit goes that it minds.</summary>
    public double Wary { get; init; } = 0.8;
    /// <summary>The share left of a marker a move away, and of that again for each move more.</summary>
    public double Near { get; init; } = 0.95;
    public double Farther { get; init; } = 0.95;
    /// <summary>What an enemy still to act this round is worth more to shoot, as a share.</summary>
    public double Fresh { get; init; } = 0.57;
    /// <summary>The share of a marker that charging the enemy off it is worth, and that a second unit of its own there is.</summary>
    public double Deny { get; init; } = 1.6;
    public double Second { get; init; } = 0.07;
    /// <summary>The share that shooting counts for when the move is for nothing else.</summary>
    public double Up { get; init; } = 0.25;
    /// <summary>How far each choice is off by chance: neither side sees everything.</summary>
    public double Noise { get; init; } = 0.5;
}
