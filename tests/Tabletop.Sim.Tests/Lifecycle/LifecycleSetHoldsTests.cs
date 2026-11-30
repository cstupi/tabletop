using Tabletop.Sim.Lifecycle;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Tests.Lifecycle;

public class LifecycleSetHoldsTests
{
    /// <summary>The lobby step asserts the game's set holds these by name and kind, played; each rule set's shipped set must.</summary>
    [Fact]
    public void The_entries_a_shapes_set_must_hold_are_played_entries_of_its_shipped_set()
    {
        foreach (var ruleSet in LifecycleShapes.All.Select(s => s.Rules).Distinct())
        {
            var entries = ScenarioCompiler.CorePropertiesOf(ruleSet).Entries;
            foreach (var (name, kind) in LifecycleGame.SetHolds(ruleSet))
                Assert.True(entries.Any(e => e.Name == name && e.Played && e.Kind.ToString().Equals(kind, StringComparison.OrdinalIgnoreCase)),
                    $"{ruleSet} holds no played {kind} entry {name}");
        }
    }
}
