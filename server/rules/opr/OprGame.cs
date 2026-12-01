using Tabletop.Content;
using Tabletop.Engine.Rules;

namespace Tabletop.Rules.Opr;

/// <summary>An OPR game (Grimdark Future, Age of Fantasy). Its game system and what the game's army books need of the engine:
/// `MarksActivationMoves`, a move applied inside the unit's own activation sets GfNames.ActivatedAndMoved (Age of Fantasy's "haven't activated and moved");
/// `RetreatingStrike`, the melee sequence ends with GfRetreatingStrike's step.</summary>
public sealed record OprGame(GameSystem System, bool MarksActivationMoves, bool RetreatingStrike)
{
    public static OprGame GrimdarkFuture { get; } = new(RuleSets.GrimdarkFuture, MarksActivationMoves: false, RetreatingStrike: false);
    public static OprGame AgeOfFantasy { get; } = new(RuleSets.AgeOfFantasy, MarksActivationMoves: true, RetreatingStrike: true);

    /// <summary>The game of the game's rules.</summary>
    public static OprGame Of(GameState state) => ((IOprRules)state.Rules).Game;
}

/// <summary>OPR rules: the core version and the game they play. GrimdarkFutureRules, and any IGameRules wrapping it, which forwards both.</summary>
public interface IOprRules
{
    OprCore Core { get; }
    OprGame Game { get; }
}
