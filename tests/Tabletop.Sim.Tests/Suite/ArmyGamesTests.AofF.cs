namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch F (army-books spec → F, new rows in the existing grammar; sim/Suite/SuiteCatalog.ArmyAofF.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofF), by name with @aof-3.6.</summary>
    static readonly string[] GamesF =
    [
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingF =
    [
        "Bane in Melee", "Brace in Melee", "Takedown when Shooting", "Piercing Fighter", "Great Sergeant", "Great Banner", "Great Musician",
        "Defense Buff", "Piercing Fighting Mark", "Predator Fighter", "Grounded Protection",
    ];
}
