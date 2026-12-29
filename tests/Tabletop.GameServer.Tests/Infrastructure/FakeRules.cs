using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.Protocol;
using Tabletop.Rules.Opr;

namespace Tabletop.GameServer.Tests.Infrastructure;

/// <summary>
/// The scheduler tests' IGameRules: Grimdark Future's members unless a hook is set. By default no phases before round one, the same order
/// every round, no boundary hook, and every action sequence EMPTY — the interpreter finishes it in the Advance that started it, with no
/// step_completed — except the roll-off, which is Grimdark Future's real sequence. Gf() keeps Grimdark Future's deployment and roll-off.
/// </summary>
public sealed class FakeRules : IGameRules, IOprRules
{
    /// <summary>The Grimdark Future rules wrapped: their members and core version unless a hook is set.</summary>
    public GrimdarkFutureRules Inner { get; init; } = GrimdarkFutureRules.V351;
    public OprCore Core => Inner.Core;
    public OprGame Game => Inner.Game;
    public string Id => "fake";

    /// <summary>Grimdark Future's scheduling — phases, first team, Ambushers — with the empty action sequences: the harness's default.</summary>
    public static FakeRules Gf(GrimdarkFutureRules? inner = null)
    {
        var r = inner ?? GrimdarkFutureRules.V351;
        return new() { Inner = r, PhasesBeforeRounds = r.PhasesBeforeRounds, FirstTeamHook = r.FirstTeam, RoundBoundaryHook = r.RoundBoundaryStep };
    }

    // The scheduler plan's members.
    public IReadOnlyList<string> PhasesBeforeRounds { get; set; } = [];
    public IReadOnlyList<string> PhasesInTurn { get; set; } = [];
    public Func<GameState, int, IReadOnlyList<Guid>, FirstTeamDecision>? FirstTeamHook { get; set; }
    public Func<GameState, PropertySet, Guid, TurnAsk?>? LegalTurnHook { get; set; }
    public Func<GameState, PropertySet, int, IReadOnlyList<Guid>, HookResult>? RoundBoundaryHook { get; set; }
    public Func<GameState, Guid?, IReadOnlyList<Guid>, IReadOnlyList<Guid>?>? OrderReactionsHook { get; set; }
    public Func<GameState, PropertySet, IReadOnlyList<EventPayload>, GameEndingBreach?>? JudgeAdvanceHook { get; set; }
    public Func<GameState, PropertySet, int, IReadOnlyList<StateChange>>? RoundEndedHook { get; set; }
    /// <summary>Replaces Grimdark Future's MaxWounds: how a session test makes the facts change between batches.</summary>
    public Func<GameState, Guid, int>? MaxWoundsHook { get; set; }
    /// <summary>Replaces Grimdark Future's DeployInside, likewise.</summary>
    public Func<GameState, IReadOnlyDictionary<Guid, IReadOnlyList<Guid>>>? DeployInsideHook { get; set; }
    /// <summary>Replaces Grimdark Future's MaySetAside, likewise.</summary>
    public Func<GameState, IReadOnlyList<Guid>>? MaySetAsideHook { get; set; }
    /// <summary>Replaces Grimdark Future's SetAsideRules, likewise.</summary>
    public Func<GameState, IReadOnlyDictionary<Guid, SetAsideRule>>? SetAsideRulesHook { get; set; }
    /// <summary>Replaces Grimdark Future's Shooters: a session test's failing sight question.</summary>
    public Func<GameState, Guid, Guid, IReadOnlyList<Guid>>? ShootersHook { get; set; }
    /// <summary>Replaces Grimdark Future's InCover, likewise.</summary>
    public Func<GameState, IReadOnlyList<Guid>>? InCoverHook { get; set; }
    /// <summary>Replaces Grimdark Future's ObjectiveStandings, likewise.</summary>
    public Func<GameState, IReadOnlyList<ObjectiveStanding>>? ObjectiveStandingsHook { get; set; }

    /// <summary>The team tiles' scores; none unless set, so a test's set_score moves no fact but its own hook's.</summary>
    public Func<GameState, ScoreLine?>? ScoresHook { get; set; }

    public FirstTeamDecision FirstTeam(GameState state, int round, IReadOnlyList<Guid> teams) => FirstTeamHook?.Invoke(state, round, teams) ?? new OrderedTeams(teams);
    public TurnAsk? LegalTurn(GameState state, PropertySet properties, Guid teamId) => LegalTurnHook is { } h ? h(state, properties, teamId) : Inner.LegalTurn(state, properties, teamId);
    public Activation? ReadAnswer(GameState state, Guid teamId, AskAnswer answer) => Inner.ReadAnswer(state, teamId, answer);
    public bool ActivationComplete(GameState state, Activation activation) => Inner.ActivationComplete(state, activation);
    public StateChange? DeploymentSideChange(GameState state) => Inner.DeploymentSideChange(state);
    public bool ActivationWithdrawn(GameState state, Activation activation, long answeredAt) => Inner.ActivationWithdrawn(state, activation, answeredAt);
    public HookResult RoundBoundaryStep(GameState state, PropertySet properties, int round, IReadOnlyList<Guid> order) => RoundBoundaryHook?.Invoke(state, properties, round, order) ?? new HookDone();
    public IReadOnlyList<Guid>? OrderReactions(GameState state, Guid? actorTeamId, IReadOnlyList<Guid> reactingTeams) => OrderReactionsHook?.Invoke(state, actorTeamId, reactingTeams);
    public GameEndingBreach? JudgeAdvance(GameState state, PropertySet properties, IReadOnlyList<EventPayload> proposed) => JudgeAdvanceHook?.Invoke(state, properties, proposed);
    public IReadOnlyList<StateChange> OnRoundEnded(GameState state, PropertySet properties, int round) => RoundEndedHook?.Invoke(state, properties, round) ?? [];
    public int MaxWounds(GameState state, Guid modelId) => MaxWoundsHook?.Invoke(state, modelId) ?? Inner.MaxWounds(state, modelId);
    public IReadOnlyList<Guid> Shooters(GameState state, PropertySet properties, Guid unitId, Guid targetUnitId) =>
        ShootersHook?.Invoke(state, unitId, targetUnitId) ?? Inner.Shooters(state, properties, unitId, targetUnitId);
    public IReadOnlyList<ShotRange> ShotRanges(GameState state, PropertySet properties, Guid unitId, Guid targetUnitId) => Inner.ShotRanges(state, properties, unitId, targetUnitId);
    public bool MayDeployInside(GameState state, Guid unitId, Guid containerModelId, IReadOnlySet<Guid> deploying) => Inner.MayDeployInside(state, unitId, containerModelId, deploying);
    public IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> DeployInside(GameState state) => DeployInsideHook?.Invoke(state) ?? Inner.DeployInside(state);
    public IReadOnlyList<Guid> MaySetAside(GameState state, PropertySet properties) => MaySetAsideHook?.Invoke(state) ?? Inner.MaySetAside(state, properties);
    public IReadOnlyDictionary<Guid, SetAsideRule> SetAsideRules(GameState state, PropertySet properties) => SetAsideRulesHook?.Invoke(state) ?? Inner.SetAsideRules(state, properties);
    public IReadOnlyDictionary<Guid, UnitThreat> Threats(GameState state, PropertySet properties) => Inner.Threats(state, properties);
    public IReadOnlyList<Guid> InCover(GameState state) => InCoverHook?.Invoke(state) ?? Inner.InCover(state);
    public IReadOnlyList<ObjectiveStanding> ObjectiveStandings(GameState state, PropertySet properties) => ObjectiveStandingsHook?.Invoke(state) ?? Inner.ObjectiveStandings(state, properties);
    public ScoreLine? Scores(GameState state) => ScoresHook?.Invoke(state);
    public string? SetupProblem(GameInfo info, Tabletop.Content.TableState table) => Inner.SetupProblem(info, table);
    public IReadOnlyDictionary<Guid, IReadOnlyList<string>> TerrainStanding(GameState state, PropertySet properties) => Inner.TerrainStanding(state, properties);

    // The interpreter plan's members.
    public Func<string, Sequence>? SequenceHook { get; set; }
    public Func<GameState, PropertySet, TurnContext, IReadOnlyList<SequenceStart>>? EndOfTurnHook { get; set; }

    public Sequence Sequence(string name) => name == GfNames.RollOffSeq ? Inner.Sequence(name) : SequenceHook?.Invoke(name) ?? new Sequence(name, []);
    public string? ActionSequence(string actionName) => Inner.ActionSequence(actionName);
    public RollSpec RollSpec(string roll) => Inner.RollSpec(roll);
    public string HitRoll => Inner.HitRoll;
    public string DefenseRoll => Inner.DefenseRoll;
    public IReadOnlyList<Reaction> ReactionsAt(GameState state, PropertySet properties, string point, FrameView frame) => [];
    public IReadOnlyList<SequenceStart> EndOfTurnSequences(GameState state, PropertySet properties, TurnContext turn) => EndOfTurnHook?.Invoke(state, properties, turn) ?? Inner.EndOfTurnSequences(state, properties, turn);
    public IReadOnlyList<StateChange> OnRoundStarted(GameState state, PropertySet properties, int round) => Inner.OnRoundStarted(state, properties, round);
    public IReadOnlyList<StateChange> OnTurnEnded(GameState state, PropertySet properties, TurnContext turn) => Inner.OnTurnEnded(state, properties, turn);
}
