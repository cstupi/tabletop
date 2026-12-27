using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Engine;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// Retreating Strike(X) (AoF army books): "Once per round, when this unit ends its move within 3” of enemy units after being in melee, pick one of them
/// and roll X dice for each model with this rule in this unit. For each 6+ the target takes one wound." Judged once per unit as the melee's after-melee
/// window closes (army-books spec → ruling 6), the charger and then the defender. Grimdark Future's melee has no such step.
/// </summary>
public class GfAofRetreatingStrikeTests
{
    static readonly PropertySetDocument AofDocument = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Aof36Id);
    /// <summary>The AoF set with Retreating Strike played (its hand part lands with the army books' content).</summary>
    static readonly PropertySet Played = PropertiesJson.ToSet(AofDocument with
    {
        Entries = [.. AofDocument.Entries.Select(e => e.Name == GfNames.RetreatingStrike ? e with { TakesParameter = true, Played = null } : e)],
    }, Guid.CreateVersion7);

    static Sim Aof(GameState state, params int[] dice) =>
        new(state.Under(RuleSets.Aof36Id), GrimdarkFutureRules.Aof36, Played, new ScriptedDice(dice.Length == 0 ? [1] : dice));

    static Sim Game(string rules, GameState state, params int[] dice) => rules == RuleSets.Aof36Id ? Aof(state, dice) : Sim.Gf(rules, state, dice);

    static SequenceContext MeleeOf(Tabletop.Content.Unit charger, Tabletop.Content.Unit target) =>
        new(charger.Id, [target.Id], charger.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Charge);

    /// <summary>Starts the melee and answers its Asks: every Retreating Strike target Ask is recorded and answered with its first unit; the rest pass.</summary>
    static List<Ask> Fight(Sim sim, Tabletop.Content.Unit charger, Tabletop.Content.Unit defender)
    {
        var asked = new List<Ask>();
        sim.Start(GfNames.Melee, MeleeOf(charger, defender));
        for (var i = 0; i < 20; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
            if (open is null) break;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            if (open.Ask.Question == GfNames.RuleTarget) asked.Add(open.Ask);
            sim.Answer(team, open.Ask switch
            {
                { Question: "strike_back" } => new Chosen("strike"),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                { AllowPass: true } => new Passed(),
                { Legal: Options o } => new Chosen(o.Choices.Any(c => c.Id == "pass") ? "pass" : o.Choices[0].Id),
                _ => new Passed(),
            });
        }
        return asked;
    }

    static IReadOnlyList<SequenceStarted> Strikes(Sim sim) =>
        [.. sim.Emitted.OfType<SequenceStarted>().Where(s => s.Sequence == GfNames.RuleWoundsSeq && GfRuleHits.Parse(s.Context.Action)?.Rule == GfNames.RetreatingStrike)];

    static IReadOnlyList<RollRecord> Rolls(Sim sim) => [.. sim.Emitted.OfType<StepCompleted>().SelectMany(s => s.Rolls).Where(r => r.Roll == GfNames.RetreatingStrike)];

    [Fact]
    public void After_a_melee_the_unit_within_3_rolls_X_per_model()
    {
        var charger = Unit("C", "4+", "4+", [], 3, [P(GfNames.RetreatingStrike, 2), P("Tough", 3)]);
        var defender = Unit("D", "4+", "4+", [], 1, [P("Tough", 12)]);
        var far = Unit("F", "4+", "4+", [], 1, []);                                                     // 12" along y from the defender: out of reach
        var sim = Aof(State([charger], [defender, far], x1: -3, x2: 0), 6, 6, 5, 1, 6, 4);
        Assert.Empty(Fight(sim, charger, defender));                                                     // the one unit it can strike: nothing to pick
        var strike = Assert.Single(Strikes(sim));
        Assert.Equal((charger.Id, defender.Id, 6), (strike.Context.ActorUnitId, strike.Context.TargetUnitIds[0], GfRuleHits.Parse(strike.Context.Action)!.Value.N));
        var roll = Assert.Single(Rolls(sim));
        Assert.Equal((6, 6), (roll.Dice.Count, roll.Threshold));
        Assert.Equal([6, 6, 5, 1, 6, 4], roll.Dice.Select(d => d.Raw));
        Assert.Equal(3, sim.Model(defender.Models[0].Id).Wounds);                                          // each 6 one wound, no block
    }

    [Fact]
    public void With_two_enemy_units_within_3_its_team_picks_one()
    {
        var charger = Unit("C", "4+", "4+", [], 1, [P(GfNames.RetreatingStrike, 2), P("Tough", 3)]);
        var defender = Unit("D", "4+", "4+", [], 1, [P("Tough", 12)]);
        var second = Unit("S", "4+", "4+", [], 1, []);
        var sim = Aof(State([charger], [defender, second], x1: -2, x2: 0), 1);
        sim.Beside(defender.Id, second.Id);
        var ask = Assert.Single(Fight(sim, charger, defender));
        Assert.False(ask.AllowPass);
        Assert.Equal(Samples.Team1, Assert.Single(ask.Teams));
        Assert.Equal(2, ((PieceSelection)ask.Legal).Eligible.Count);
        Assert.Single(Strikes(sim));
    }

    [Fact]
    public void It_acts_once_per_round()
    {
        var charger = Unit("C", "4+", "4+", [], 1, [P(GfNames.RetreatingStrike, 2), P("Tough", 12)]);
        var defender = Unit("D", "4+", "4+", [], 1, [P("Tough", 12)]);
        var sim = Aof(State([charger], [defender], x1: -3, x2: 0));
        Fight(sim, charger, defender);
        Fight(sim, defender, charger);                                                                     // charged this round: the second melee strikes nothing
        Assert.Single(Strikes(sim));
        sim.Append([new RoundStarted(2, [], [])]);
        Fight(sim, defender, charger);                                                                     // the next round
        Assert.Equal(2, Strikes(sim).Count);
    }

    [Fact]
    public void No_enemy_within_3_asks_nothing()
    {
        var charger = Unit("C", "4+", "4+", [], 1, [P(GfNames.RetreatingStrike, 2)], Melee("Axe", 3));
        var defender = Unit("D", "4+", "6+", [], 1, []);
        var sim = Aof(State([charger], [defender], x1: -3, x2: 0), 6, 6, 6, 1, 1, 1);                      // three hits, three failed blocks: the defender is removed
        Assert.Empty(Fight(sim, charger, defender));
        Assert.Equal(0, sim.Alive(defender.Id));
        Assert.NotEmpty(sim.Steps("retreating-strike"));
        Assert.Empty(Strikes(sim));
    }

    [Fact]
    public void Both_units_holding_it_strike_charger_first()
    {
        var charger = Unit("C", "4+", "4+", [], 1, [P(GfNames.RetreatingStrike, 1), P("Tough", 12)]);
        var defender = Unit("D", "4+", "4+", [], 2, [P(GfNames.RetreatingStrike, 2), P("Tough", 12)]);
        var sim = Aof(State([charger], [defender], x1: -3, x2: 0));
        Fight(sim, charger, defender);
        Assert.Equal([(charger.Id, defender.Id, 1), (defender.Id, charger.Id, 4)],
            Strikes(sim).Select(s => (s.Context.ActorUnitId!.Value, s.Context.TargetUnitIds[0], GfRuleHits.Parse(s.Context.Action)!.Value.N)));
    }

    /// <summary>The text names no exception for a Shaken (or Fatigued) unit.</summary>
    [Fact]
    public void A_Shaken_holder_strikes()
    {
        var charger = Unit("C", "4+", "4+", [], 1, [P("Tough", 12)]);
        var defender = Unit("D", "4+", "4+", [], 1, [P(GfNames.RetreatingStrike, 2), P("Tough", 12)]);
        var sim = Aof(State([charger], [defender], x1: -3, x2: 0));
        sim.Append([new ConditionSet(new Subject(SubjectKind.Unit, defender.Id), GfNames.Shaken, true), new ConditionSet(new Subject(SubjectKind.Unit, defender.Id), GfNames.Fatigued, true)]);
        Fight(sim, charger, defender);
        Assert.Equal(defender.Id, Assert.Single(Strikes(sim)).Context.ActorUnitId);
    }

    /// <summary>Grimdark Future's melee sequence holds no Retreating Strike step: a unit carrying the name writes nothing more to the log.</summary>
    [Theory]
    [InlineData(RuleSets.Gf360Id, false)]
    [InlineData(RuleSets.Aof36Id, true)]
    public void Only_Age_of_Fantasy_melee_has_the_step(string rules, bool step)
    {
        var charger = Unit("C", "4+", "4+", [], 1, [P(GfNames.RetreatingStrike, 2), P("Tough", 12)]);
        var defender = Unit("D", "4+", "4+", [], 1, [P("Tough", 12)]);
        var sim = Game(rules, State([charger], [defender], x1: -3, x2: 0), 1);
        Fight(sim, charger, defender);
        Assert.Equal(step, sim.Steps("retreating-strike").Count > 0);
        Assert.Equal(step, Strikes(sim).Count > 0);
    }
}
