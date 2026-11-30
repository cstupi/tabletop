namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch C (army-books spec → C, Defense re-rolls on 4-6; sim/Suite/SuiteCatalog.ArmyAofC.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofC), by name with @aof-3.6.</summary>
    static readonly string[] GamesC =
    [
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingC =
    [
        "Fragment", "Obliterate", "Reap",
    ];
}
