using Refused = Tabletop.Engine.Dispatch.Refused;
using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Dispatch;
using Tabletop.Engine.Engine;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Rules.Opr;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Tests.Infrastructure;

/// <summary>A playing game driven the way the session drives it: dispatch a command, append, advance until the engine rests.</summary>
public sealed class Sim
{
    public GameState State { get; }
    public RulesEngine Engine { get; }
    public CommandDispatcher Dispatcher { get; }
    public List<EventPayload> Emitted { get; } = new();

    public Sim(GameState state, IGameRules rules, PropertySet properties, IDiceSource dice, IScheduler? scheduler = null, bool acceptsSetDice = true)
    {
        State = state;
        Engine = new RulesEngine(rules, properties, dice, scheduler ?? new NoScheduler(), acceptsSetDice);
        Dispatcher = new CommandDispatcher(Engine);
    }

    public static Sim Gf(GameState state, params int[] dice) => new(state, GrimdarkFutureRules.V351, TestProperties.Core, new ScriptedDice(dice.Length == 0 ? [4] : dice));
    /// <summary>The same game under Grimdark Future 3.6.0: the state is put Under the 3.6 id, with the 3.6 rules and property set.</summary>
    public static Sim Gf36(GameState state, params int[] dice) => new(state.Under(RuleSets.Gf360.Id), GrimdarkFutureRules.V360, TestProperties.Core36, new ScriptedDice(dice.Length == 0 ? [4] : dice));
    /// <summary>The same game under Age of Fantasy 3.6.1: the state is put Under the AoF id, with the AoF rules and property set.</summary>
    public static Sim Aof(GameState state, params int[] dice) => new(state.Under(RuleSets.Aof36.Id), GrimdarkFutureRules.Aof36, TestProperties.CoreAof, new ScriptedDice(dice.Length == 0 ? [4] : dice));
    /// <summary>Gf or Gf36 by rule-set id, for a paired [Theory] whose InlineData names the 3.5.1 or 3.6 id.</summary>
    public static Sim Gf(string rulesId, GameState state, params int[] dice) =>
        rulesId == RuleSets.Gf351.Id ? Gf(state, dice)
        : rulesId == RuleSets.Gf360.Id ? Gf36(state, dice)
        : throw new ArgumentException($"no Grimdark Future rule set '{rulesId}'", nameof(rulesId));

    public void Append(IEnumerable<EventPayload> events, Guid? actor = null, string? warning = null)
    {
        var first = true;
        foreach (var e in events)
        {
            State.Applier.Apply(new GameEvent(State.Projection.LastSeq + 1, actor, e, first ? warning : null));
            Emitted.Add(e); first = false;
        }
    }

    /// <summary>Advance until the engine returns nothing (the session's RunToRestAsync loop).</summary>
    public IReadOnlyList<EventPayload> Run()
    {
        var from = Emitted.Count;
        for (var i = 0; i < 1000; i++)
        {
            var emit = Engine.Advance(State);
            if (emit.Events.Count == 0) return Emitted.Skip(from).ToList();
            Append(emit.Events, warning: emit.Warning);
        }
        throw new InvalidOperationException("the engine did not rest in 1000 steps");
    }

    public IReadOnlyList<EventPayload> Start(string sequence, SequenceContext context) { Append(Engine.Interpreter.Start(State, sequence, context)); return Run(); }

    /// <summary>The open Ask addressed to the team (exactly one expected).</summary>
    public Ask AskFor(Guid team) => State.Projection.OpenAsks.Values.Single(a => a.Ask.Teams.Contains(team) && !a.Answers.ContainsKey(team)).Ask;
    public Ask? AskForOrNull(Guid team) => State.Projection.OpenAsks.Values.SingleOrDefault(a => a.Ask.Teams.Contains(team) && !a.Answers.ContainsKey(team))?.Ask;

    public DispatchOutcome Dispatch(Command command, Guid participant, Guid? team)
    {
        var outcome = Dispatcher.Dispatch(State, command, new Actor(participant, team));
        if (outcome is Applied a) Append(a.Events, participant, a.Warning);
        return outcome;
    }

    /// <summary>Answer the team's one open Ask, then run. Fails the test when the dispatcher refuses. Picking a target a step took as the only one is nothing to do (Taken).</summary>
    public IReadOnlyList<EventPayload> Answer(Guid team, AskAnswer answer, Guid? participant = null)
    {
        if (answer is SelectedPieces { PieceIds: [var only] } && Taken(team, only)) return [];
        var ask = AskFor(team);
        var outcome = Dispatch(new AnswerAsk(ask.Id, answer), participant ?? State.Info.Participants.First(p => p.TeamId == team).Id, team);
        if (outcome is Refused r) throw new Xunit.Sdk.XunitException($"refused: {r.Reason} {r.Detail}");
        return Run();
    }

    /// <summary>Whether the piece is the one target a step took without asking, nothing being asked of the team since: picking it is done.</summary>
    bool Taken(Guid team, Guid piece)
    {
        if (AskForOrNull(team)?.Legal is PieceSelection p && p.Eligible.Contains(piece)) return false;
        for (var i = Emitted.Count - 1; i >= 0; i--)
            switch (Emitted[i])
            {
                case AskClosed: return false;
                case StepCompleted { Answer: SelectedPieces { PieceIds: [var took] } } when took == piece: return true;
            }
        return false;
    }

    /// <summary>The option a window opened without asking, being the team's only offer (Windows.Run): that of the frame asking the team its first question.</summary>
    AskOption? Opened(Guid team)
    {
        if (AskForOrNull(team) is not { FrameId: { } id } ask || State.Projection.Stack.FirstOrDefault(f => f.Id == id) is not { } frame || frame.Steps.Any(s => s.Answer is not null)) return null;
        var option = frame.Sequence switch
        {
            GfNames.CastingSeq => GfCasting.CastOption,
            GfNames.PickRuleSeq => frame.Context.Action,
            GfNames.RepositionSeq or GfNames.ChooseEffectSeq => $"{frame.Context.Action}|{frame.Context.ActorUnitId:N}",
            _ => null,
        };
        return option is null ? null : new AskOption(option, ask.Prompt, []);
    }

    /// <summary>What the open window offers the team: its list, or the one offer it opened (labelled with that offer's own question).</summary>
    public IReadOnlyList<AskOption> Offered(Guid team) =>
        AskForOrNull(team) is { Question: AskQuestions.React, Legal: Options o } ? o.Choices : Opened(team) is { } only ? [only] : [];

    /// <summary>Uses a window's offer: picked from its list, or the one it opened.</summary>
    public void Use(Guid team, string optionId)
    {
        Xunit.Assert.Contains(optionId, Offered(team).Select(o => o.Id));
        if (AskFor(team).Question == AskQuestions.React) Answer(team, new Chosen(optionId));
    }

    /// <summary>Stands a one-model unit 2.5" along the table's Y from another, so a question about targets has two to offer.</summary>
    public void Beside(Guid still, Guid moved)
    {
        ModelInPlay Of(Guid unit) => State.Projection.Models.Values.First(m => m.UnitId == unit);
        var at = ((OnTable)Of(still).Location).Placement;
        Append([new ModelsMoved([new ModelRelocation(Of(moved).Slot.Id, Of(moved).Location, new OnTable(at with { Position = at.Position with { Y = at.Position.Y - 2.5 } }))])]);
    }

    /// <summary>The one target a step took without asking; null when it asked, or took none.</summary>
    public Guid? Took(string step) => Steps(step) is [.., { Answer: SelectedPieces { PieceIds: [var only] } }] ? only : null;

    /// <summary>Answer every open step-boundary Confirm, whoever it is addressed to, until none is open; then the open Asks are the steps' own.</summary>
    public void Confirm()
    {
        for (var i = 0; i < 100; i++)
        {
            if (State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Question == AskQuestions.Confirm) is not { } open) return;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            Answer(team, new Confirmed());
        }
        throw new InvalidOperationException("the step-boundary Confirms did not stop");
    }

    public IReadOnlyList<StepCompleted> Steps(string name) => Emitted.OfType<StepCompleted>().Where(s => s.Step == name).ToList();
    public UnitInPlay Unit(Guid id) => State.Projection.Units[id];
    public ModelInPlay Model(Guid id) => State.Projection.Models[id];
    public int Alive(Guid unitId) => State.Projection.Models.Values.Count(m => m.UnitId == unitId && m.Location is OnTable);
}
