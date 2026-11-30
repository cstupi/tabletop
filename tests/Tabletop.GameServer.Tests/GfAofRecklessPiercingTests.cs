using Tabletop.Content;
using Tabletop.Engine.Dice;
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
/// Reckless Piercing (AoF 3.6.1 army-books spec → G): "When a unit where most models have this rule is activated, you may roll one die. On a 2+ their
/// weapons get AP(+1) when attacking until the end of the round, but on a 1 enemy units get AP(+1) on their weapons when attacking them instead." An
/// optional roll row at activation-start (`use_rule` first) whose set_condition children set `reckless piercing` on a success and, flagged onFail,
/// `reckless piercing failed` on a failure; both clear as the round starts.
/// </summary>
public class GfAofRecklessPiercingTests
{
    static readonly PropertySetDocument AofDocument = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Aof36Id);
    const string Won = "reckless piercing", Lost = "reckless piercing failed";

    static EffectDocument Row(EffectSubject subject, EffectKind kind, IReadOnlyList<ConditionDocument> conditions, IReadOnlyList<EffectDocument> children) =>
        new(subject, 10, kind, null, null, null, null, null, null, null, 1, false, null, null, null, EffectDuration.Interaction, conditions, children);

    static EffectDocument ApUnder(EffectSubject subject, string condition) =>
        Row(subject, EffectKind.GrantProperty, [new ConditionDocument(ConditionKind.ActorState, EffectSubject.Self, Comparison.Eq, null, [condition])], []) with { TargetEntry = "AP" };

    static readonly EntryDocument Reckless = new("Reckless Piercing", CatalogKind.Model, false, Aggregation.Majority, null, null,
        "When a unit where most models have this rule is activated, you may roll one die. On a 2+ their weapons get AP(+1) when attacking until the end of the round, but on a 1 enemy units get AP(+1) on their weapons when attacking them instead.", null,
        [
            Row(EffectSubject.Self, EffectKind.Roll, [new ConditionDocument(ConditionKind.AtPoint, null, Comparison.Eq, null, [GfNames.ActivationStart])],
                [Row(EffectSubject.Self, EffectKind.SetCondition, [], []) with { TargetCondition = Won },
                 Row(EffectSubject.Self, EffectKind.SetCondition, [], []) with { TargetCondition = Lost, OnFail = true }]) with { Threshold = 2 },
            ApUnder(EffectSubject.Self, Won),
            ApUnder(EffectSubject.Opponent, Lost),
        ]);

    static readonly PropertySet Props = PropertiesJson.ToSet(AofDocument with { Entries = [.. AofDocument.Entries.Where(e => e.Name != Reckless.Name), Reckless] }, Guid.CreateVersion7);

    static Sim Aof(GameState state, int first) => new(state.Under(RuleSets.Aof36Id), GrimdarkFutureRules.Aof36, Props, new ScriptedDice([first, .. Enumerable.Repeat(5, 400)]));

    /// <summary>R holds the rule; it is activated with a Hold, answers use_rule, and its activation-start is done.</summary>
    static (Sim Sim, Tabletop.Content.Unit R, Tabletop.Content.Unit E) Activated(int die, string answer)
    {
        var r = Unit("R", "4+", "4+", [], 1, [P("Reckless Piercing")], Gun("Rifle", "24\"", 1), Melee("Axe", 1));
        var e = Unit("E", "4+", "4+", [], 5, [], Gun("Bow", "24\"", 1), Melee("Spear", 1));
        var sim = Aof(State([r], [e], x1: 0, x2: 1.3), die);
        sim.Append([new ActionRecorded(r.Id, GfNames.Hold)]);
        sim.Start(GfNames.HoldSeq, new SequenceContext(r.Id, [], [], GfNames.Hold));
        var ask = sim.AskFor(Samples.Team1);
        Assert.Equal(GfAttack.UseRule, ask.Question);
        Assert.Contains("Reckless Piercing", ask.Prompt, StringComparison.Ordinal);
        sim.Answer(Samples.Team1, answer == "pass" ? new Passed() : new Chosen(answer));
        return (sim, r, e);
    }

    static IReadOnlyList<RollRecord> BlocksAgainst(Sim sim, Guid attacker)
    {
        var frames = sim.Emitted.OfType<SequenceStarted>().Where(s => s.Sequence == GfNames.ResolveHits && s.Context.ActorUnitId == attacker).Select(s => s.FrameId).ToHashSet();
        return sim.Steps("roll-to-block").Where(s => frames.Contains(s.FrameId)).SelectMany(s => s.Rolls).ToList();
    }

    static bool Ap(IEnumerable<RollRecord> rolls) => rolls.SelectMany(r => r.Modifiers).Any(m => m.Source == "AP" && m.Amount == -1);

    static void ShootFromHold(Sim sim, Guid target)
    {
        Assert.Equal("shoot_or_not", sim.AskFor(Samples.Team1).Question);
        sim.Answer(Samples.Team1, new Chosen("shoot"));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = target }));
    }

    static void Drain(Sim sim)
    {
        for (var i = 0; i < 40 && sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t))) is { } open; i++)
        {
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            sim.Answer(team, open.Ask switch
            {
                { Question: "strike_back" } => new Chosen("strike"),
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                _ => new Passed(),
            });
        }
    }

    [Fact]
    public void Reckless_Piercing_on_2_gives_its_weapons_AP_until_the_round_ends()
    {
        var (sim, r, e) = Activated(2, "yes");
        Assert.Equal(2, sim.Steps("activation-start").SelectMany(s => s.Rolls).Single(x => x.Roll == "Reckless Piercing").Dice.Single().Raw);
        Assert.Contains(Won, sim.Unit(r.Id).Conditions);
        Assert.DoesNotContain(Lost, sim.Unit(r.Id).Conditions);
        ShootFromHold(sim, e.Id);
        Drain(sim);
        Assert.True(Ap(BlocksAgainst(sim, r.Id)));

        // Later this round E charges R: R's strike back carries the AP.
        var before = BlocksAgainst(sim, r.Id).Count;
        sim.Start(GfNames.Melee, new SequenceContext(e.Id, [r.Id], GfMelee.MeleeWeapons(sim.State, e.Id), GfNames.Charge));
        Drain(sim);
        Assert.False(Ap(BlocksAgainst(sim, e.Id)));
        var strikeBack = BlocksAgainst(sim, r.Id).Skip(before).ToList();
        Assert.NotEmpty(strikeBack);
        Assert.True(Ap(strikeBack));

        // The next round: none.
        sim.Append([.. GrimdarkFutureRules.Aof36.OnRoundStarted(sim.State, Props, 2), new RoundStarted(2, [Samples.Team1, Samples.Team2], [])]);
        Assert.DoesNotContain(Won, sim.Unit(r.Id).Conditions);
        before = BlocksAgainst(sim, r.Id).Count;
        sim.Start(GfNames.Shooting, new SequenceContext(r.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = e.Id }));
        Drain(sim);
        var next = BlocksAgainst(sim, r.Id).Skip(before).ToList();
        Assert.NotEmpty(next);
        Assert.False(Ap(next));
    }

    [Fact]
    public void Reckless_Piercing_on_1_gives_attackers_AP_against_it()
    {
        var (sim, r, e) = Activated(1, "yes");
        Assert.Contains(Lost, sim.Unit(r.Id).Conditions);
        Assert.DoesNotContain(Won, sim.Unit(r.Id).Conditions);
        ShootFromHold(sim, e.Id);
        Drain(sim);
        Assert.False(Ap(BlocksAgainst(sim, r.Id)));

        sim.Start(GfNames.Shooting, new SequenceContext(e.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team2, new Assigned(new Dictionary<string, Guid> { ["Bow"] = r.Id }));
        Drain(sim);
        Assert.True(Ap(BlocksAgainst(sim, e.Id)));

        sim.Append([.. GrimdarkFutureRules.Aof36.OnRoundStarted(sim.State, Props, 2)]);
        Assert.DoesNotContain(Lost, sim.Unit(r.Id).Conditions);
    }

    [Theory]
    [InlineData("no")]
    [InlineData("pass")]
    public void Reckless_Piercing_declined_rolls_nothing(string answer)
    {
        var (sim, r, _) = Activated(2, answer);
        Assert.Empty(sim.Steps("activation-start").SelectMany(s => s.Rolls));
        Assert.DoesNotContain(Won, sim.Unit(r.Id).Conditions);
        Assert.DoesNotContain(Lost, sim.Unit(r.Id).Conditions);
        Assert.NotEqual(GfAttack.UseRule, sim.AskFor(Samples.Team1).Question);   // asked once; the Hold goes on
    }
}
