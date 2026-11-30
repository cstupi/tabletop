namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    /// <summary>Age of Fantasy 3.6 spell table 4 of four (ten books each), keyed by the AoF book uid; SpellTablesAof merges the four.</summary>
    static class SpellTablesAof4
    {
        public static readonly Dictionary<string, SpellSetup> Setups = new(StringComparer.Ordinal)
        {
        };

        public static readonly Dictionary<string, IReadOnlyList<DiceFix>> Dice = new(StringComparer.Ordinal)
        {
        };

        public static readonly Dictionary<string, IReadOnlyList<GameCheck>> Checks = new(StringComparer.Ordinal)
        {
        };
    }
}
