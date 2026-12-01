namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch F (army-books spec → F, new rows in the existing grammar; sim/Suite/SuiteCatalog.ArmyAofF.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofF), by name with @aof-3.6.</summary>
    static readonly string[] GamesF =
    [
        "halflings-bane-in-melee@aof-3.6", "goblins-piercing-fighter@aof-3.6", "saurians-takedown-when-shooting@aof-3.6", "dark-elves-predator-fighter@aof-3.6",
        "eternal-wardens-brace-in-melee@aof-3.6", "ogres-great-sergeant@aof-3.6", "ogres-great-banner@aof-3.6", "ogres-great-musician@aof-3.6",
        "human-empire-defense-buff@aof-3.6", "goblins-piercing-fighting-mark@aof-3.6", "volcanic-dwarves-grounded-protection@aof-3.6",
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingF = [];
}
