using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>
/// 3.6 hand part, batch C (the *born/*bound rules and their Enhanced variants): one game per mechanism the batch adds, grouped army:3.6:&lt;book uid&gt;.
/// An Enhanced rule suppresses its base on the holder and plays the stronger value (Enhanced Plaguebound ignores on 5+, and Plaguebound does not
/// roll beside it); Knightborn's wound-ignore roll holds only when shot from over 9".
/// </summary>
public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {

        public static IReadOnlyList<TestGame> Army36C { get; } =
        [
            Also(Carried(Books36.PlagueDisciples, "plague-disciples-enhanced-plaguebound", "Enhanced Plaguebound", [R(1, "Plaguebound"), R(1, "Enhanced Plaguebound")],
                IgnoreWounds("Enhanced Plaguebound", 5, "\"they ignore wounds on rolls of 5-6 from Plaguebound (instead of only on 6+)\"")),
                BaseReplaced("Enhanced Plaguebound", "Plaguebound", "\"from Plaguebound (instead of only on 6+)\"")).In36(),
        ];

        static TestGame Also(TestGame game, GameCheck check) => game with { Checks = [.. game.Checks, check] };
    }
}
