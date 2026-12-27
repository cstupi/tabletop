using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

public sealed partial class GrimdarkFutureRules
{
    /// <summary>p.6: objectives are seized at the end of each round, then the game's scoring pays the round (GfScoring). Round 0, the phases before round one, has no end.</summary>
    public IReadOnlyList<StateChange> OnRoundEnded(GameState state, PropertySet properties, int round) => round < 1 ? [] : GfScoring.RoundEnd(state, properties, round);

    /// <summary>The objective standing spec: what this round's end would decide now, by the same reading as the seize (GfObjectives.Standings).</summary>
    public IReadOnlyList<ObjectiveStanding> ObjectiveStandings(GameState state, PropertySet properties) => GfObjectives.Standings(state, properties);

    public SequenceStart? BeforeRoundEnd(GameState state, PropertySet properties, int round) => round < 1 ? null : GfCarrying.RoundEnd(state, properties);
    public SequenceStart? Interruption(GameState state, PropertySet properties) => GfCarrying.Interruption(state);
    public bool IsInterruption(string sequence) => sequence == GfCarrying.DropSeq;

    public ScoreLine? Scores(GameState state) => GfScoring.Line(state);
    public string? SetupProblem(GameInfo info, Tabletop.Content.TableState table) => GfScoring.SetupProblem(info, table, Core.Zones);
}
