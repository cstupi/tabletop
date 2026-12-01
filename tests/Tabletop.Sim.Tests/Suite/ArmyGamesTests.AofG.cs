namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch G (army-books spec → G, engine reads; sim/Suite/SuiteCatalog.ArmyAofG.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofG), by name with @aof-3.6.</summary>
    static readonly string[] GamesG =
    [
        "goblins-traversal@aof-3.6", "ghostly-undead-ethereal@aof-3.6", "volcanic-dwarves-grounded-speed@aof-3.6", "ogres-piercing-feat@aof-3.6",
        "ossified-undead-precision-feat@aof-3.6", "daemons-of-war-reckless-piercing@aof-3.6", "daemons-of-war-reckless-piercing-failed@aof-3.6",
        "dark-elves-retreating-strike@aof-3.6", "war-disciples-bloodthirsty-fighter@aof-3.6",
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingG =
    [
    ];
}
