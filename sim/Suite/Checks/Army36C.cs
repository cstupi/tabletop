namespace Tabletop.Sim.Suite;

public static partial class SuiteCatalog
{
    private static partial class ArmyGames
    {
        /// <summary>
        /// An Enhanced rule replaces its base: every deal-wounds frame where the Enhanced rule rolled to ignore wounds has no roll of the base rule.
        /// </summary>
        static GameCheck BaseReplaced(string enhanced, string baseRule, string quote) =>
            Exact(enhanced, quote, (_, log) =>
                from frame in log.Steps.Where(s => s.Step.Step == "assign").GroupBy(s => s.Frame.FrameId)
                where frame.Any(s => s.Rolls(enhanced).Any())
                select frame.Any(s => s.Rolls(baseRule).Any()) ? $"{baseRule} rolled beside {enhanced}" : null);
    }
}
