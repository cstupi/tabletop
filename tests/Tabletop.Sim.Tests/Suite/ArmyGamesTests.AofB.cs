namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch B (army-books spec → B, "haven't activated and moved"; sim/Suite/SuiteCatalog.ArmyAofB.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofB), by name with @aof-3.6.</summary>
    static readonly string[] GamesB =
    [
        "dwarves-guarded@aof-3.6", "dwarves-sturdy@aof-3.6", "dwarves-enhanced-sturdy@aof-3.6", "human-empire-hold-the-line@aof-3.6",
        "human-empire-enhanced-hold-the-line@aof-3.6", "change-disciples-screened@aof-3.6", "change-disciples-changebound@aof-3.6",
        "change-disciples-enhanced-changebound@aof-3.6", "ghostly-undead-empyrean-spirit@aof-3.6", "ghostly-undead-enhanced-empyrean-spirit@aof-3.6",
        "shadow-stalkers-shadowborn@aof-3.6", "shadow-stalkers-shadowborn-charge@aof-3.6", "shadow-stalkers-enhanced-shadowborn@aof-3.6",
        "shadow-stalkers-enhanced-shadowborn-charge@aof-3.6", "wood-elves-wild-veil@aof-3.6", "wood-elves-wild-veil-charge@aof-3.6",
        "wood-elves-enhanced-wild-veil@aof-3.6", "wood-elves-enhanced-wild-veil-charge@aof-3.6", "change-disciples-ranged-shrouding@aof-3.6",
        "havoc-dwarves-melee-shrouding@aof-3.6", "havoc-dwarves-versatile-defense@aof-3.6", "kingdom-of-angels-angelic-blessing@aof-3.6",
        "kingdom-of-angels-enhanced-angelic-blessing@aof-3.6",
        "kingdom-of-angels-angelic-blessing-spell@aof-3.6", "kingdom-of-angels-enhanced-blessing-spell@aof-3.6", "change-disciples-screened-charged@aof-3.6",
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingB = [];
}
