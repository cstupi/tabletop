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
/// Piercing Feat, Precision Feat (AoF 3.6.1 army-books spec → G): "Once per game, when this unit attacks, you may use this rule so that …". At an
/// attack's start the attacking team is asked `use_rule` (Yes or No, a pass is No) while the entry is unused; Yes acts on every attack of that shooting
/// or melee and spends the rule for the game.
/// </summary>
public class GfAofFeatsTests
{
    static readonly PropertySetDocument AofDocument = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Aof36Id);

    static readonly ConditionDocument OncePerGame = new(ConditionKind.UsageCount, null, Comparison.Lt, 1, ["game"]);

    static EffectDocument Row(EffectKind kind, string? roll, string? entry) =>
        new(EffectSubject.Self, 10, kind, roll, null, entry, null, null, null, null, 1, false, null, null, null, EffectDuration.Interaction, [OncePerGame], []);

    static readonly EntryDocument PiercingFeat = new("Piercing Feat", CatalogKind.Model, false, Aggregation.Any, null, null,
        "Once per game, when this unit attacks, you may use this rule so that the weapons of all models with this rule in it get AP(+1).", null, [Row(EffectKind.GrantProperty, null, "AP")]);

    static readonly EntryDocument PrecisionFeat = new("Precision Feat", CatalogKind.Model, false, Aggregation.Any, null, null,
        "Once per game, when this unit attacks, you may use this rule so that all models with this rule in it get +1 to hit rolls.", null, [Row(EffectKind.ModifyRoll, GfNames.Hit, null)]);

    static readonly PropertySet Props = PropertiesJson.ToSet(AofDocument with
    {
        Entries = [.. AofDocument.Entries.Where(e => e.Name is not ("Piercing Feat" or "Precision Feat")), PiercingFeat, PrecisionFeat],
    }, Guid.CreateVersion7);

    static Sim Aof(GameState state, params int[] dice) =>
        new(state.Under(RuleSets.Aof36Id), GrimdarkFutureRules.Aof36, Props, new ScriptedDice(dice.Length == 0 ? [5] : dice));

    static void Shoot(Sim sim, Guid unit, Dictionary<string, Guid> targets)
    {
        sim.Start(GfNames.Shooting, new SequenceContext(unit, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(targets));
    }

    static bool UseAsked(Sim sim, Guid team, string entry) => sim.AskForOrNull(team) is { Question: GfAttack.UseRule } ask && ask.Prompt.Contains(entry, StringComparison.Ordinal);

    /// <summary>The block rolls made against the attacks of the given unit, by attack.</summary>
    static IReadOnlyList<IReadOnlyList<RollRecord>> BlocksAgainst(Sim sim, Guid attacker)
    {
        var frames = sim.Emitted.OfType<SequenceStarted>().Where(s => s.Sequence == GfNames.ResolveHits && s.Context.ActorUnitId == attacker).Select(s => s.FrameId).ToHashSet();
        return sim.Steps("roll-to-block").Where(s => frames.Contains(s.FrameId)).Select(s => (IReadOnlyList<RollRecord>)s.Rolls).ToList();
    }

    static bool Ap(IEnumerable<RollRecord> rolls) => rolls.SelectMany(r => r.Modifiers).Any(m => m.Source == "AP" && m.Amount == -1);

    [Fact]
    public void A_Feat_is_asked_once_per_attack_and_acts_on_every_group()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Piercing Feat")], Gun("Rifle", "24\"", 1), Gun("Pistol", "12\"", 1));
        var b = Unit("B", "4+", "4+", [], 5, []);
        var sim = Aof(State([a], [b], x1: -4, x2: 4));
        Shoot(sim, a.Id, new() { ["Rifle"] = b.Id, ["Pistol"] = b.Id });
        Assert.True(UseAsked(sim, Samples.Team1, "Piercing Feat"));
        sim.Answer(Samples.Team1, new Chosen("yes"));
        Assert.Null(sim.AskForOrNull(Samples.Team1));
        var blocks = BlocksAgainst(sim, a.Id);
        Assert.Equal(2, blocks.Count);                                    // one attack per weapon group
        Assert.All(blocks, b => Assert.True(Ap(b)));

        // The second shooting this game asks nothing, and the rule acts on none of it.
        var before = BlocksAgainst(sim, a.Id).Count;
        Shoot(sim, a.Id, new() { ["Rifle"] = b.Id, ["Pistol"] = b.Id });
        Assert.Null(sim.AskForOrNull(Samples.Team1));
        var second = BlocksAgainst(sim, a.Id).Skip(before).ToList();
        Assert.Equal(2, second.Count);
        Assert.All(second, b => Assert.False(Ap(b)));
    }

    [Fact]
    public void A_Feat_declined_stays_unused()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Piercing Feat")], Gun("Rifle", "24\"", 1));
        var b = Unit("B", "4+", "4+", [], 5, []);
        var sim = Aof(State([a], [b], x1: -4, x2: 4));
        Shoot(sim, a.Id, new() { ["Rifle"] = b.Id });
        sim.Answer(Samples.Team1, new Chosen("no"));
        Assert.False(Ap(BlocksAgainst(sim, a.Id).Single()));

        // Passed is No as well; the third attack is asked again and Yes acts.
        Shoot(sim, a.Id, new() { ["Rifle"] = b.Id });
        Assert.True(UseAsked(sim, Samples.Team1, "Piercing Feat"));
        sim.Answer(Samples.Team1, new Passed());
        Assert.False(Ap(BlocksAgainst(sim, a.Id)[1]));
        Shoot(sim, a.Id, new() { ["Rifle"] = b.Id });
        Assert.True(UseAsked(sim, Samples.Team1, "Piercing Feat"));
        sim.Answer(Samples.Team1, new Chosen("yes"));
        Assert.True(Ap(BlocksAgainst(sim, a.Id)[2]));
    }

    [Fact]
    public void A_Feat_acts_only_for_the_models_holding_it()
    {
        var a = Unit("A", "4+", "4+", [], 5, [], Gun("Rifle", "24\"", 1));
        a = a with { Models = a.Models.Select((m, i) => i < 3 ? m with { Properties = [P("Precision Feat")] } : m).ToList() };
        var b = Unit("B", "4+", "4+", [], 5, []);
        var sim = Aof(State([a], [b], x1: -4, x2: 4));
        Shoot(sim, a.Id, new() { ["Rifle"] = b.Id });
        Assert.True(UseAsked(sim, Samples.Team1, "Precision Feat"));
        sim.Answer(Samples.Team1, new Chosen("yes"));
        var hits = sim.Steps("roll-to-hit").SelectMany(s => s.Rolls).Where(r => r.Roll == GfNames.Hit).ToList();
        bool Plus(RollRecord r) => r.Modifiers.Any(m => m.Source == "Precision Feat" && m.Amount == 1);
        Assert.Equal(3, hits.Where(Plus).Sum(r => r.Dice.Count));
        Assert.Equal(2, hits.Where(r => !Plus(r)).Sum(r => r.Dice.Count));
    }

    /// <summary>Answers every open Ask, use_rule with `use` and strike_back and counter with `strike`; the questions in the order asked.</summary>
    static List<string> Fight(Sim sim, string use, string strike)
    {
        var asked = new List<string>();
        for (var i = 0; i < 40 && sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t))) is { } open; i++)
        {
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            asked.Add(open.Ask.Question);
            sim.Answer(team, open.Ask switch
            {
                { Question: GfAttack.UseRule } => new Chosen(use),
                { Question: "strike_back" or "counter" } => new Chosen(strike),
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                _ => new Passed(),
            });
        }
        return asked;
    }

    static Sim Charge(Tabletop.Content.Unit charger, Tabletop.Content.Unit defender)
    {
        var sim = Aof(State([charger], [defender], x1: 0, x2: 1.3));
        sim.Start(GfNames.Melee, new SequenceContext(charger.Id, [defender.Id], GfMelee.MeleeWeapons(sim.State, charger.Id), GfNames.Charge));
        return sim;
    }

    static readonly string[] Choices = ["counter", "strike_back", GfAttack.UseRule];

    [Fact]
    public void A_Feat_is_asked_for_a_strike_back()
    {
        var c = Unit("C", "4+", "4+", [], 1, [], Melee("Claws", 1));
        var d = Unit("D", "4+", "4+", [], 1, [P("Piercing Feat")], Melee("Spear", 1));
        var sim = Charge(c, d);
        var asked = Fight(sim, "yes", "strike");
        Assert.Equal(["strike_back", GfAttack.UseRule], asked.Where(Choices.Contains));   // after the charger's strikes and the choice
        Assert.False(Ap(BlocksAgainst(sim, c.Id).Single()));
        Assert.True(Ap(BlocksAgainst(sim, d.Id).Single()));
    }

    [Fact]
    public void A_defender_that_does_not_strike_back_is_not_asked_and_keeps_its_Feat()
    {
        var c = Unit("C", "4+", "4+", [], 1, [], Melee("Claws", 1));
        var d = Unit("D", "4+", "4+", [], 1, [P("Piercing Feat")], Melee("Spear", 1), Gun("Bow", "24\"", 1));
        var sim = Charge(c, d);
        Assert.DoesNotContain(GfAttack.UseRule, Fight(sim, "yes", "pass"));
        Assert.Empty(BlocksAgainst(sim, d.Id));
        sim.Start(GfNames.Shooting, new SequenceContext(d.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team2, new Assigned(new Dictionary<string, Guid> { ["Bow"] = c.Id }));
        Assert.True(UseAsked(sim, Samples.Team2, "Piercing Feat"));
    }

    [Fact]
    public void A_defender_with_nothing_to_strike_with_is_not_asked()
    {
        var c = Unit("C", "4+", "4+", [], 1, [], Melee("Claws", 1));
        var d = Unit("D", "4+", "4+", [], 1, [P("Piercing Feat")], Gun("Bow", "24\"", 1));
        Assert.DoesNotContain(GfAttack.UseRule, Fight(Charge(c, d), "yes", "strike"));
    }

    [Fact]
    public void A_Feat_is_asked_before_a_Counter_strike_and_acts_on_the_strike_back_too()
    {
        var c = Unit("C", "4+", "4+", [], 1, [], Melee("Claws", 1));
        var d = Unit("D", "4+", "4+", [], 1, [P("Piercing Feat")], Melee("Pike", 1, P("Counter")), Melee("Spear", 1));
        var sim = Charge(c, d);
        var asked = Fight(sim, "yes", "strike");
        Assert.Equal(["counter", GfAttack.UseRule, "strike_back"], asked.Where(Choices.Contains));   // asked once in the melee
        var blocks = BlocksAgainst(sim, d.Id);
        Assert.Equal(2, blocks.Count);
        Assert.All(blocks, b => Assert.True(Ap(b)));
    }

    [Fact]
    public void A_Feat_used_in_a_shooting_is_not_asked_and_does_not_act_in_a_later_melee()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Piercing Feat")], Gun("Rifle", "24\"", 1), Melee("Axe", 1));
        var b = Unit("B", "4+", "4+", [], 5, [], Melee("Spear", 1));
        var sim = Aof(State([a], [b], x1: 0, x2: 1.3));
        Shoot(sim, a.Id, new() { ["Rifle"] = b.Id });
        sim.Answer(Samples.Team1, new Chosen("yes"));
        Assert.True(Ap(BlocksAgainst(sim, a.Id).Single()));
        sim.Start(GfNames.Melee, new SequenceContext(a.Id, [b.Id], GfMelee.MeleeWeapons(sim.State, a.Id), GfNames.Charge));
        Assert.DoesNotContain(GfAttack.UseRule, Fight(sim, "yes", "strike"));
        var melee = BlocksAgainst(sim, a.Id).Skip(1).ToList();
        Assert.NotEmpty(melee);
        Assert.All(melee, x => Assert.False(Ap(x)));
    }
}
