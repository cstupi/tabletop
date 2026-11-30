namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch E (army-books spec → E, AoF names for rules already played; sim/Suite/SuiteCatalog.ArmyAofE.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofE), by name with @aof-3.6.</summary>
    static readonly string[] GamesE =
    [
        "beastmen-bestial@aof-3.6", "beastmen-enhanced-bestial@aof-3.6", "vampiric-undead-cursed-undead@aof-3.6", "vampiric-undead-enhanced-cursed-undead@aof-3.6",
        "ossified-undead-ossified@aof-3.6", "eternal-wardens-warden@aof-3.6", "ossified-undead-enhanced-ossified@aof-3.6", "eternal-wardens-enhanced-warden@aof-3.6",
        "mummified-undead-royal-legion@aof-3.6", "mummified-undead-royal-legion-charge@aof-3.6", "mummified-undead-enhanced-royal-legion@aof-3.6",
        "mummified-undead-enhanced-royal-legion-charge@aof-3.6", "dragon-empire-royal-warrior@aof-3.6", "dragon-empire-enhanced-royal-warrior@aof-3.6",
        "deep-sea-elves-wave-step@aof-3.6", "deep-sea-elves-enhanced-wave-step@aof-3.6", "halflings-good-fighter@aof-3.6", "ratmen-ignores-cover@aof-3.6",
        "daemons-of-change-ignores-regeneration@aof-3.6", "chivalrous-kingdoms-surge-mark@aof-3.6", "giant-tribes-unmovable@aof-3.6",
        "chivalrous-kingdoms-vale-oath@aof-3.6", "chivalrous-kingdoms-enhanced-vale-oath@aof-3.6", "volcanic-dwarves-drakesworn@aof-3.6",
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingE =
    [
    ];
}
