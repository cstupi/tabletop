namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch B (army-books spec → B, "haven't activated and moved"; sim/Suite/SuiteCatalog.ArmyAofB.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofB), by name with @aof-3.6.</summary>
    static readonly string[] GamesB =
    [
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingB =
    [
        "Guarded", "Sturdy", "Hold the Line", "Screened", "Changebound", "Empyrean Spirit", "Shadowborn", "Wild Veil", "Ranged Shrouding",
        "Melee Shrouding", "Versatile Defense", "Angelic Blessing", "Enhanced Sturdy", "Enhanced Hold the Line", "Enhanced Changebound",
        "Enhanced Empyrean Spirit", "Enhanced Angelic Blessing", "Enhanced Shadowborn", "Enhanced Wild Veil",
    ];
}
