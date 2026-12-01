using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Engine;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// A choice "until the end of the activation" (AoF Vinci Tech, Enhanced Vinci Tech, Versatile Expert; GF 3.6 Versatile Expert, Watchborn): its condition
/// clears at the end of the activation that made it (GfNames.ActivationEndChoices, GfHooks.OnTurnEnded), so a strike back in an enemy's later
/// activation gets no bonus. GF 3.5.1 Versatile Defense ("This effect lasts until the units' next activation") keeps its condition until then.
/// </summary>
public class GfActivationEndChoiceTests
{
    static readonly Dictionary<string, PropertySet> Shipped = GameModules.Shipped.Documents.ToDictionary(d => d.GameRules, d => PropertiesJson.ToSet(d, Guid.CreateVersion7));

    static IGameRules Rules(string id) => id switch
    {
        RuleSets.Aof36Id => GrimdarkFutureRules.Aof36,
        RuleSets.Gf360Id => GrimdarkFutureRules.V360,
        _ => GrimdarkFutureRules.V351,
    };

    static Sim Game(string rules, GameState state) => new(state.Under(rules), Rules(rules), Shipped[rules], new ScriptedDice([4]));

    static IReadOnlyList<Guid> Weapons(Unit u) => [.. u.Models.SelectMany(m => m.Weapons.Select(w => w.Id))];

    /// <summary>The holder in base contact with a Tough(20) enemy.</summary>
    static (Sim Sim, Unit Holder, Unit Enemy) Setup(string rules, string[] holds)
    {
        var a = Unit("A", "4+", "4+", [], 1, [.. holds.Select(h => P(h))], Melee("Axe", 3));
        var e = Unit("E", "4+", "4+", [], 1, [P(GfNames.Tough, 20)], Melee("Club", 1));
        return (Game(rules, State([a], [e], x1: -0.7, x2: 0.7)), a, e);
    }

    /// <summary>The holder Holds and picks `choice` at its activation's start.</summary>
    static void Activate(Sim sim, Unit a, string choice)
    {
        sim.Append([new ActionRecorded(a.Id, GfNames.Hold)]);
        sim.Start(GfNames.HoldSeq, new SequenceContext(a.Id, [], [], GfNames.Hold));
        Drain(sim, choice);
    }

    static IReadOnlyList<StateChange> TurnEnd(Sim sim, string rules, Unit a) =>
        Rules(rules).OnTurnEnded(sim.State, sim.Engine.Properties, new TurnContext(Samples.Team1, new Activation(a.Id, GfNames.Hold, true, []), 0, sim.State.Projection.LastSeq));

    static void Drain(Sim sim, string? choice = null)
    {
        for (var i = 0; i < 80; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
            if (open is null) break;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            sim.Answer(team, open.Ask switch
            {
                { Question: "choose_effect" } when choice is not null => new Chosen(choice),
                { Legal: Options o } when choice is not null && o.Choices.FirstOrDefault(c => c.Id.StartsWith(choice.Split(':')[0] + "|", StringComparison.Ordinal)
                    || c.Id.StartsWith("Enhanced " + choice.Split(':')[0] + "|", StringComparison.Ordinal)) is { } use => new Chosen(use.Id),
                { Question: "strike_back" } => new Chosen("strike"),
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                { AllowPass: true } => new Passed(),
                { Legal: Options o } => new Chosen(o.Choices[0].Id),
                _ => new Passed(),
            });
        }
        Assert.DoesNotContain(sim.State.Projection.OpenAsks.Values, a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
    }

    /// <summary>The enemy charges the holder and the holder strikes back: the hit modifiers of the holder's strike from `source`.</summary>
    static IReadOnlyList<RollModifier> StrikeBackMods(Sim sim, Unit a, Unit e, string source)
    {
        sim.Start(GfNames.Melee, new SequenceContext(e.Id, [a.Id], Weapons(e), GfNames.Charge));
        Drain(sim);
        Assert.Empty(sim.State.Projection.Stack);
        var strikes = sim.Emitted.OfType<SequenceStarted>().Where(s => s.Sequence == GfNames.AttackSequence && s.Context.ActorUnitId == a.Id).Select(s => s.FrameId).ToHashSet();
        Assert.NotEmpty(strikes);
        return [.. sim.Steps("roll-to-hit").Where(s => strikes.Contains(s.FrameId)).SelectMany(s => s.Rolls).SelectMany(r => r.Modifiers).Where(m => m.Source == source)];
    }

    [Theory]
    [InlineData(RuleSets.Aof36Id, new[] { "Vinci Tech", "Enhanced Vinci Tech" }, "Enhanced Vinci Tech", "Vinci Tech: +1 to hit")]
    [InlineData(RuleSets.Aof36Id, new[] { "Versatile Expert" }, "Versatile Expert", "Versatile Expert: +1 to hit")]
    [InlineData(RuleSets.Gf360Id, new[] { "Versatile Expert" }, "Versatile Expert", "Versatile Expert: +1 to hit")]
    public void A_strike_back_after_the_activation_ended_gets_no_bonus(string rules, string[] holds, string source, string choice)
    {
        var (sim, a, e) = Setup(rules, holds);
        Activate(sim, a, choice);
        Assert.Contains(choice, sim.Unit(a.Id).Conditions);
        var ended = TurnEnd(sim, rules, a);
        Assert.Contains(ended, c => c is ConditionSet { Present: false } s && s.Condition == choice && s.Subject.Id == a.Id);
        sim.Append(ended);
        Assert.DoesNotContain(choice, sim.Unit(a.Id).Conditions);
        Assert.Empty(StrikeBackMods(sim, a, e, source));
    }

    /// <summary>The same strike back while the choice holds gets the bonus: the reading the clear takes away.</summary>
    [Theory]
    [InlineData(RuleSets.Aof36Id, new[] { "Vinci Tech", "Enhanced Vinci Tech" }, "Enhanced Vinci Tech", "Vinci Tech: +1 to hit")]
    [InlineData(RuleSets.Gf360Id, new[] { "Versatile Expert" }, "Versatile Expert", "Versatile Expert: +1 to hit")]
    public void A_strike_back_while_the_choice_holds_gets_the_bonus(string rules, string[] holds, string source, string choice)
    {
        var (sim, a, e) = Setup(rules, holds);
        Activate(sim, a, choice);
        Assert.NotEmpty(StrikeBackMods(sim, a, e, source));
    }

    [Fact]
    public void Versatile_Defense_351_lasts_until_the_next_activation()
    {
        const string defense = "Versatile Defense: +1 to defense";
        var (sim, a, _) = Setup(RuleSets.Gf351Id, ["Versatile Defense"]);
        Activate(sim, a, defense);
        Assert.Contains(defense, sim.Unit(a.Id).Conditions);
        Assert.DoesNotContain(TurnEnd(sim, RuleSets.Gf351Id, a), c => c is ConditionSet { Condition: defense });
    }

    /// <summary>A log written before the clear: the choice still set after its turn ended, no clear event. It hydrates, and the unit's next activation clears
    /// the old choice at its start and asks again.</summary>
    [Fact]
    public void A_log_with_the_choice_still_set_after_its_turn_plays_on()
    {
        const string choice = "Vinci Tech: +1 to hit";
        var (first, a, e) = Setup(RuleSets.Aof36Id, ["Vinci Tech", "Enhanced Vinci Tech"]);
        Activate(first, a, choice);
        first.Append(TurnEnd(first, RuleSets.Aof36Id, a).Where(c => c is not ConditionSet { Condition: choice }));
        Assert.Contains(choice, first.Unit(a.Id).Conditions);

        var applier = new EventApplier(first.State.Board, first.State.Info);
        foreach (var x in first.State.Applier.Log) applier.Apply(x);
        var hydrated = new Sim(new GameState(first.State.Info, first.State.Board, applier, GrimdarkFutureRules.Aof36), GrimdarkFutureRules.Aof36, Shipped[RuleSets.Aof36Id], new ScriptedDice([4]));
        Assert.Contains(choice, hydrated.Unit(a.Id).Conditions);
        Assert.Empty(hydrated.Run());

        hydrated.Append([.. GrimdarkFutureRules.Aof36.OnRoundStarted(hydrated.State, Shipped[RuleSets.Aof36Id], 2), new RoundStarted(2, [Samples.Team1, Samples.Team2], [])]);
        var asked = hydrated.Emitted.OfType<AskOpened>().Count(o => o.Ask.Question == "choose_effect");
        Activate(hydrated, a, "Vinci Tech: AP(+1)");
        Assert.Equal(asked + 1, hydrated.Emitted.OfType<AskOpened>().Count(o => o.Ask.Question == "choose_effect"));
        Assert.Empty(hydrated.State.Projection.Stack);
        Assert.Equal(["Vinci Tech: AP(+1)"], hydrated.Unit(a.Id).Conditions.Where(c => c.StartsWith("Vinci Tech", StringComparison.Ordinal)));
        hydrated.Append(TurnEnd(hydrated, RuleSets.Aof36Id, a));
        Assert.DoesNotContain(hydrated.Unit(a.Id).Conditions, c => c.StartsWith("Vinci Tech", StringComparison.Ordinal));
    }
}
