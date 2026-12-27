namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {
        /// <summary>A rule bounded by range, in a game that stands inside the bound: every block of the occasion's attacks rolls under no AP.</summary>
        static GameCheck NoAp(string entry, Occasion occasion, string quote) =>
            Exact(entry, $"{quote}: no AP", (run, log) =>
                from a in Of(run, log, occasion)
                from s in a.Blocks
                where s.Rolls("defense").Any()
                let aps = s.Rolls("defense").SelectMany(r => r.Modifiers).Where(m => m.Source == "AP" && m.Amount != 0).Select(m => m.Amount).ToList()
                select aps.Count == 0 ? null : $"defense under AP [{string.Join(",", aps)}]");
    }
}
