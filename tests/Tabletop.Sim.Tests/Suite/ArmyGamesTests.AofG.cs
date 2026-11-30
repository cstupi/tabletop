namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch G (army-books spec → G, engine reads; sim/Suite/SuiteCatalog.ArmyAofG.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofG), by name with @aof-3.6.</summary>
    static readonly string[] GamesG =
    [
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingG =
    [
        "Traversal", "Ethereal", "Grounded Speed", "Piercing Feat", "Precision Feat", "Reckless Piercing", "Retreating Strike",
        "Bloodthirsty Fighter",
    ];
}
