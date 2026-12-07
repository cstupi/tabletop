using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

public sealed partial class GrimdarkFutureRules
{
    /// <summary>p.6: objectives are seized at the end of each round. Round 0, the phases before round one, has no end.</summary>
    public IReadOnlyList<StateChange> OnRoundEnded(GameState state, PropertySet properties, int round) => round < 1 ? [] : GfObjectives.Seize(state, properties);

    /// <summary>The objective standing spec: what this round's end would decide now, by the same reading as the seize (GfObjectives.Standings).</summary>
    public IReadOnlyList<ObjectiveStanding> ObjectiveStandings(GameState state, PropertySet properties) => GfObjectives.Standings(state, properties);
}
