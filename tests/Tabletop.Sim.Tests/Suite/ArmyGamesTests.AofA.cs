namespace Tabletop.Sim.Tests.Suite;

/// <summary>AoF army batch A (army-books spec → A, "the closest valid target"; sim/Suite/SuiteCatalog.ArmyAofA.cs).</summary>
public partial class ArmyGamesTests
{
    /// <summary>The batch's games (ArmyGames.ArmyAofA), by name with @aof-3.6.</summary>
    static readonly string[] GamesA =
    [
        "orcs-ferocious-closest@aof-3.6", "orcs-enhanced-ferocious-closest@aof-3.6", "halflings-lucky-closest@aof-3.6",
        "halflings-enhanced-lucky-closest@aof-3.6", "sky-city-dwarves-buccaneer-closest@aof-3.6", "sky-city-dwarves-enhanced-buccaneer-closest@aof-3.6",
        "havoc-warriors-havocbound-closest@aof-3.6", "havoc-warriors-enhanced-havocbound-closest@aof-3.6", "war-disciples-warbound-closest@aof-3.6",
        "war-disciples-enhanced-warbound-closest@aof-3.6", "ogres-destroyer-closest@aof-3.6", "ogres-enhanced-destroyer-closest@aof-3.6",
        "chivalrous-kingdoms-versatile-warrior-closest@aof-3.6", "duchies-of-vinci-vinci-tech-closest@aof-3.6",
        "duchies-of-vinci-enhanced-vinci-tech-closest@aof-3.6",
    ];

    /// <summary>The batch's entries no AoF game covers yet: a game covering one removes it here.</summary>
    static readonly string[] PendingA = [];
}
