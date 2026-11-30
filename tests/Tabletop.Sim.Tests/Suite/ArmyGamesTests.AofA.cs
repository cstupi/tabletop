namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch A (army-books spec → A, "the closest valid target"; sim/Suite/SuiteCatalog.ArmyAofA.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofA), by name with @aof-3.6.</summary>
    static readonly string[] GamesA =
    [
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingA =
    [
        "Ferocious", "Havocbound", "Warbound", "Versatile Warrior", "Lucky", "Buccaneer", "Destroyer", "Vinci Tech", "Enhanced Ferocious",
        "Enhanced Havocbound", "Enhanced Warbound", "Enhanced Lucky", "Enhanced Buccaneer", "Enhanced Destroyer", "Enhanced Vinci Tech",
    ];
}
