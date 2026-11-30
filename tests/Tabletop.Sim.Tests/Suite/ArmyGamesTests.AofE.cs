namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch E (army-books spec → E, AoF names for rules already played; sim/Suite/SuiteCatalog.ArmyAofE.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofE), by name with @aof-3.6.</summary>
    static readonly string[] GamesE =
    [
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingE =
    [
        "Bestial", "Enhanced Bestial", "Cursed Undead", "Enhanced Cursed Undead", "Ossified", "Warden", "Enhanced Ossified", "Enhanced Warden",
        "Royal Legion", "Enhanced Royal Legion", "Royal Warrior", "Enhanced Royal Warrior", "Wave-Step", "Enhanced Wave-Step", "Good Fighter",
        "Ignores Cover", "Ignores Regeneration", "Surge Mark", "Unmovable", "Vale Oath", "Enhanced Vale Oath", "Drakesworn",
    ];
}
