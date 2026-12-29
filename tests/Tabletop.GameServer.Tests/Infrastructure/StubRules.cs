using Tabletop.Engine.Dice;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests.Infrastructure;

/// <summary>A ruleset made of the sequences a test hands it. Rolls: D6, threshold 4, no cap. Never scheduled (Sim runs it under NoScheduler), so the scheduler's hooks are inert.</summary>
public sealed class StubRules(params Sequence[] sequences) : IGameRules
{
    public string Id => "stub";
    public string HitRoll => "hit";
    public string DefenseRoll => "defense";
    public Sequence Sequence(string name) => sequences.FirstOrDefault(s => s.Name == name) ?? throw new UnknownSequenceException(name);
    public string? ActionSequence(string actionName) => actionName.ToLowerInvariant();
    public RollSpec RollSpec(string roll) => new(roll, new RollConvention(6, null), (_, _) => new TargetRead(4, null));
    public IReadOnlyList<Reaction> ReactionsAt(GameState state, PropertySet properties, string point, FrameView frame) => Reactions?.Invoke(state, point, frame) ?? [];
    public Func<GameState, string, FrameView, IReadOnlyList<Reaction>>? Reactions { get; init; }
    public IReadOnlyList<SequenceStart> EndOfTurnSequences(GameState state, PropertySet properties, Tabletop.Engine.Scheduler.TurnContext turn) => [];
    public IReadOnlyList<StateChange> OnRoundStarted(GameState state, PropertySet properties, int round) => [];
    public IReadOnlyList<StateChange> OnTurnEnded(GameState state, PropertySet properties, Tabletop.Engine.Scheduler.TurnContext turn) => [];
    public IReadOnlyList<Guid>? OrderReactions(GameState state, Guid? actorTeam, IReadOnlyList<Guid> reactingTeams) => null;

    // The scheduler plan's members (its Task 2), inert here.
    public IReadOnlyList<string> PhasesBeforeRounds => [];
    public IReadOnlyList<string> PhasesInTurn => [];
    public Tabletop.Engine.Scheduler.FirstTeamDecision FirstTeam(GameState state, int round, IReadOnlyList<Guid> teams) => new Tabletop.Engine.Scheduler.OrderedTeams(teams);
    public Tabletop.Engine.Scheduler.TurnAsk? LegalTurn(GameState state, PropertySet properties, Guid teamId) => null;
    public Tabletop.Engine.Scheduler.Activation? ReadAnswer(GameState state, Guid teamId, AskAnswer answer) => null;
    public bool ActivationComplete(GameState state, Tabletop.Engine.Scheduler.Activation activation) => true;
    public Tabletop.Engine.Scheduler.HookResult RoundBoundaryStep(GameState state, PropertySet properties, int round, IReadOnlyList<Guid> order) => new Tabletop.Engine.Scheduler.HookDone();
    public Func<IReadOnlyList<EventPayload>, GameEndingBreach?>? Judge { get; init; }
    public GameEndingBreach? JudgeAdvance(GameState state, PropertySet properties, IReadOnlyList<EventPayload> proposed) => Judge?.Invoke(proposed);
}

public sealed class LambdaStep(string name, Func<StepContext, StepOutcome> run) : IStep
{
    public string Name => name;
    public StepOutcome Run(StepContext ctx) => run(ctx);
}

/// <summary>Another ruleset plus a few sequences resolved first: how a test parks a parent frame the child reads from.</summary>
public sealed class WithSequences(IGameRules inner, params Sequence[] extra) : IGameRules, IOprRules
{
    public static Sequence Parent(string name, params string[] steps) =>
        new(name, steps.Select(s => (IStep)new LambdaStep(s, _ => throw new InvalidOperationException($"{name}: a parked parent never runs"))).ToList());
    public string Id => inner.Id;
    public OprCore Core => ((IOprRules)inner).Core;
    public OprGame Game => ((IOprRules)inner).Game;
    public string HitRoll => inner.HitRoll;
    public string DefenseRoll => inner.DefenseRoll;
    public Sequence Sequence(string name) => extra.FirstOrDefault(s => s.Name == name) ?? inner.Sequence(name);
    public Sequence SequenceOf(GameState state, Frame frame) => extra.FirstOrDefault(s => s.Name == frame.Sequence) ?? inner.SequenceOf(state, frame);
    public string? ActionSequence(string actionName) => inner.ActionSequence(actionName);
    public RollSpec RollSpec(string roll) => inner.RollSpec(roll);
    public IReadOnlyList<Reaction> ReactionsAt(GameState state, PropertySet properties, string point, FrameView frame) => inner.ReactionsAt(state, properties, point, frame);
    public IReadOnlyList<SequenceStart> EndOfTurnSequences(GameState state, PropertySet properties, Tabletop.Engine.Scheduler.TurnContext turn) => inner.EndOfTurnSequences(state, properties, turn);
    public IReadOnlyList<StateChange> OnRoundStarted(GameState state, PropertySet properties, int round) => inner.OnRoundStarted(state, properties, round);
    public IReadOnlyList<StateChange> OnTurnEnded(GameState state, PropertySet properties, Tabletop.Engine.Scheduler.TurnContext turn) => inner.OnTurnEnded(state, properties, turn);
    public IReadOnlyList<Guid>? OrderReactions(GameState state, Guid? actorTeam, IReadOnlyList<Guid> reactingTeams) => inner.OrderReactions(state, actorTeam, reactingTeams);
    public IReadOnlyList<string> PhasesBeforeRounds => inner.PhasesBeforeRounds;
    public IReadOnlyList<string> PhasesInTurn => inner.PhasesInTurn;
    public Tabletop.Engine.Scheduler.FirstTeamDecision FirstTeam(GameState state, int round, IReadOnlyList<Guid> teams) => inner.FirstTeam(state, round, teams);
    public Tabletop.Engine.Scheduler.TurnAsk? LegalTurn(GameState state, PropertySet properties, Guid teamId) => inner.LegalTurn(state, properties, teamId);
    public bool HasLegalTurn(GameState state, PropertySet properties, Guid teamId) => inner.HasLegalTurn(state, properties, teamId);
    public Tabletop.Engine.Scheduler.Activation? ReadAnswer(GameState state, Guid teamId, AskAnswer answer) => inner.ReadAnswer(state, teamId, answer);
    public bool ActivationComplete(GameState state, Tabletop.Engine.Scheduler.Activation activation) => inner.ActivationComplete(state, activation);
    public StateChange? DeploymentSideChange(GameState state) => inner.DeploymentSideChange(state);
    public bool ActivationWithdrawn(GameState state, Tabletop.Engine.Scheduler.Activation activation, long answeredAt) => inner.ActivationWithdrawn(state, activation, answeredAt);
    public Tabletop.Engine.Scheduler.HookResult RoundBoundaryStep(GameState state, PropertySet properties, int round, IReadOnlyList<Guid> order) => inner.RoundBoundaryStep(state, properties, round, order);
    public GameEndingBreach? JudgeAdvance(GameState state, PropertySet properties, IReadOnlyList<EventPayload> proposed) => inner.JudgeAdvance(state, properties, proposed);
    public IReadOnlyList<StateChange> OnRoundEnded(GameState state, PropertySet properties, int round) => inner.OnRoundEnded(state, properties, round);
    public SequenceStart? BeforeRoundEnd(GameState state, PropertySet properties, int round) => inner.BeforeRoundEnd(state, properties, round);
    public SequenceStart? Interruption(GameState state, PropertySet properties) => inner.Interruption(state, properties);
    public bool IsInterruption(string sequence) => inner.IsInterruption(sequence);
    public int MaxWounds(GameState state, Guid modelId) => inner.MaxWounds(state, modelId);
    public bool HoldsOnceGrants(string sequence) => inner.HoldsOnceGrants(sequence);
    public IReadOnlyList<Guid> Shooters(GameState state, PropertySet properties, Guid unitId, Guid targetUnitId) => inner.Shooters(state, properties, unitId, targetUnitId);
    public IReadOnlyList<ShotRange> ShotRanges(GameState state, PropertySet properties, Guid unitId, Guid targetUnitId) => inner.ShotRanges(state, properties, unitId, targetUnitId);
    public bool MayDeployInside(GameState state, Guid unitId, Guid containerModelId, IReadOnlySet<Guid> deploying) => inner.MayDeployInside(state, unitId, containerModelId, deploying);
    public IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> DeployInside(GameState state) => inner.DeployInside(state);
    public IReadOnlyList<Guid> MaySetAside(GameState state, PropertySet properties) => inner.MaySetAside(state, properties);
    public IReadOnlyDictionary<Guid, SetAsideRule> SetAsideRules(GameState state, PropertySet properties) => inner.SetAsideRules(state, properties);
    public IReadOnlyDictionary<Guid, UnitThreat> Threats(GameState state, PropertySet properties) => inner.Threats(state, properties);
    public IReadOnlyList<Guid> InCover(GameState state) => inner.InCover(state);
    public ScoreLine? Scores(GameState state) => inner.Scores(state);
    public string? SetupProblem(GameInfo info, Tabletop.Content.TableState table) => inner.SetupProblem(info, table);
    public IReadOnlyList<ObjectiveStanding> ObjectiveStandings(GameState state, PropertySet properties) => inner.ObjectiveStandings(state, properties);
    public IReadOnlyDictionary<Guid, IReadOnlyList<string>> TerrainStanding(GameState state, PropertySet properties) => inner.TerrainStanding(state, properties);
    public AnswerBreachFound? AnswerBreach(GameState state, Ask ask, AskAnswer answer) => inner.AnswerBreach(state, ask, answer);
    public AnswerBreachFound? PlacementBreach(GameState state, IReadOnlyList<ModelRelocation> moves) => inner.PlacementBreach(state, moves);
    public RulesOptionCatalog OptionCatalog => inner.OptionCatalog;
    public Tabletop.Geometry.ZoneLegs Zones => inner.Zones;
    public IReadOnlyDictionary<string, string> TerrainWords => inner.TerrainWords;
    public IReadOnlyDictionary<string, string> TerrainRules => inner.TerrainRules;
    public double? MarkerRange => inner.MarkerRange;
    public UnitCoherency? Coherency => inner.Coherency;
    public string? ActivationMoveCondition => inner.ActivationMoveCondition;
    public IReadOnlyList<string> OptionProblems(IReadOnlyDictionary<string, string> optionalRules) => inner.OptionProblems(optionalRules);
    public Tabletop.Engine.Interpreter.ISightPolicy SightPolicy(GameState state) => inner.SightPolicy(state);
}
