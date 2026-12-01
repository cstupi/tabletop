using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Engine.Scheduler;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// Age of Fantasy 3.6.1 names the C# half reads (army-books spec → E, F). Unmovable, Vale Oath: "If a unit where most models have this rule is Shaken at
/// the beginning of the round, roll one die. On a 4+, it stops being Shaken." Enhanced Vale Oath: "they stops being Shaken on rolls of 3+ from Vale Oath
/// (instead of only on 4+)". Drakesworn: "After this model is deployed, it may be placed anywhere fully within 9” of its position, over 9” away from
/// non-Vanguard enemy units." Brace in Melee: "This model gets Brace(1) on its weapons in melee." Takedown when Shooting: "This model gets Takedown on
/// its weapons when shooting." The shipped AoF set holds the first three; the Brace and Takedown entries and a test spell are built here, played.
/// </summary>
public class GfAofNameReadsTests
{
    static readonly PropertySetDocument AofDocument = GameModules.Shipped.Documents.Single(d => d.GameRules == RuleSets.Aof36Id);

    static ConditionDocument When(ConditionKind kind, params string[] values) => new(kind, null, Comparison.Eq, null, values);
    static EffectDocument GrantRow(string entry, int? amount, EffectDuration duration, params ConditionDocument[] when) =>
        new(EffectSubject.Self, 5, EffectKind.GrantProperty, null, null, entry, null, null, null, null, amount, false, null, null, null, duration, when, []);
    static EntryDocument Model(string name, Aggregation aggregation, string text, params EffectDocument[] rows) =>
        new(name, CatalogKind.Model, false, aggregation, null, null, text, null, rows, Played: true);

    const string OathSpell = "Test Oath";   // a pick entry whose once row grants Enhanced Vale Oath, as a Buff's does

    static PropertySet Props(Aggregation grantAggregation = Aggregation.Any)
    {
        EntryDocument[] added =
        [
            new(OathSpell, CatalogKind.Model, false, Aggregation.None, null, null, "Test.", new SpellTargeting(TargetSide.Friendly, TargetGrain.Unit, 1, 12, LineOfSight: false),
                [GrantRow("Enhanced Vale Oath", null, EffectDuration.Once, When(ConditionKind.AtPoint, GfNames.BeforeAttacking))]),
            Model("Brace in Melee", grantAggregation, "This model gets Brace(1) on its weapons in melee.", GrantRow(GfNames.Brace, 1, EffectDuration.Interaction, When(ConditionKind.AttackKind, "melee"))),
            Model("Takedown when Shooting", Aggregation.Any, "This model gets Takedown on its weapons when shooting.", GrantRow(GfNames.Takedown, null, EffectDuration.Interaction, When(ConditionKind.AttackKind, "shooting"))),
        ];
        var names = added.Select(e => e.Name).ToHashSet();
        return PropertiesJson.ToSet(AofDocument with { Entries = [.. AofDocument.Entries.Where(e => !names.Contains(e.Name)), .. added] }, Guid.CreateVersion7);
    }

    static Sim Aof(GameState state, PropertySet props, params int[] dice) =>
        new(state.Under(RuleSets.Aof36Id), GrimdarkFutureRules.Aof36, props, new ScriptedDice(dice.Length == 0 ? [4] : dice));

    // ---- rally ----------------------------------------------------------------------------------------------------------------------------

    /// <summary>A Shaken unit of three, all holding `rule`, rolls its rally at the round start: true when the die ends its Shaken.</summary>
    static bool Rallies(string rule, int die, bool enhanced = false)
    {
        var props = Props();
        var a = Unit("A", "4+", "4+", [], 3, [P(rule)]); var b = Unit("B", "4+", "4+", [], 1, []);
        var sim = Aof(State([a], [b]), props, die);
        sim.Append([new ConditionSet(new Subject(SubjectKind.Unit, a.Id), GfNames.Shaken, true)]);
        if (enhanced)
        {
            var row = props.Entry(OathSpell)!.Effects.Single();
            sim.Append([new GrantAdded(a.Id, new Grant(Guid.CreateVersion7(), row.Id, OathSpell, a.Id, 1))]);
        }
        var start = Assert.IsType<HookStartSequences>(GrimdarkFutureRules.Aof36.RoundBoundaryStep(sim.State, props, 1, [Samples.Team1, Samples.Team2]));
        var rally = Assert.Single(start.Sequences);
        Assert.Equal((GfNames.RallySeq, rule), (rally.Sequence, rally.Context.Action));
        sim.Start(rally.Sequence, rally.Context);
        if (enhanced) Assert.Empty(sim.Unit(a.Id).Grants);                                               // "once": the rally spends the grant
        return !sim.Unit(a.Id).Conditions.Contains(GfNames.Shaken);
    }

    [Theory]
    [InlineData("Unmovable")]
    [InlineData("Vale Oath")]
    public void A_Shaken_unit_rallies_on_4_at_the_round_start(string rule)
    {
        Assert.True(Rallies(rule, 4));
        Assert.False(Rallies(rule, 3));
    }

    [Fact]
    public void Enhanced_Vale_Oath_rallies_on_3()
    {
        Assert.True(Rallies("Vale Oath", 3, enhanced: true));
        Assert.False(Rallies("Vale Oath", 3));
    }

    // ---- Drakesworn -----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Drakesworn_is_offered_its_placement_after_deploying()
    {
        var d = Unit("D", "4+", "4+", [], 1, [P("Drakesworn")]); var e = Unit("E", "4+", "4+", [], 1, []);
        var sim = Aof(State([d], [e], x1: -12, x2: 6), Props(), 1);
        sim.Start(GfNames.AfterDeploySeq, new SequenceContext(d.Id, [], [], null));
        var offer = Assert.IsType<Options>(sim.AskFor(Samples.Team1).Legal).Choices.Single();
        Assert.StartsWith("Drakesworn|", offer.Id);
        sim.Answer(Samples.Team1, new Chosen(offer.Id));
        var ask = sim.AskFor(Samples.Team1);
        var region = Assert.IsType<MoveRegion>(ask.Legal);
        Assert.Equal(9, region.Allowance);
        var m = d.Models[0].Id; var at = ((OnTable)sim.Model(m).Location).Placement;
        Destinations By(double dx) => new([new ModelRelocation(m, sim.Model(m).Location, new OnTable(at with { Position = at.Position with { X = at.Position.X + dx } }))]);
        Assert.Equal(GfNames.VanguardDistanceRule, sim.State.Rules.AnswerBreach(sim.State, ask, By(8))?.Rule);   // 8.74" edge to edge
        Assert.Null(sim.State.Rules.AnswerBreach(sim.State, ask, By(4)));                                       // 12.74"
    }

    // ---- Brace in Melee -------------------------------------------------------------------------------------------------------------------

    static readonly int[] Ones = [.. Enumerable.Repeat(1, 40)];

    static int ImpactDice(Tabletop.Content.Unit defender, Aggregation grantAggregation)
    {
        var rider = Unit("Rider", "4+", "4+", [], 1, [P("Impact", 3)], Melee("Lance", 1));
        var sim = Aof(State([rider], [defender], x1: -3, x2: 0), Props(grantAggregation), Ones);
        sim.Start(GfNames.Melee, new SequenceContext(rider.Id, [defender.Id], rider.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Charge));
        return sim.Steps("impact").First().Rolls.Sum(r => r.Dice.Count);
    }

    [Theory]
    [InlineData(Aggregation.None)]
    [InlineData(Aggregation.Any)]
    [InlineData(Aggregation.All)]
    public void A_granted_Brace_takes_an_Impact_die(Aggregation aggregation) =>
        Assert.Equal(2, ImpactDice(Unit("Guard", "4+", "4+", [], 5, [P("Brace in Melee")], Melee("Sword", 1)), aggregation));

    [Theory]
    [InlineData(Aggregation.None)]
    [InlineData(Aggregation.Any)]
    public void A_granted_Brace_and_a_Spear_Brace_add(Aggregation aggregation) =>
        Assert.Equal(1, ImpactDice(Unit("Spears", "4+", "4+", [], 5, [P("Brace in Melee")], Melee("Spear", 1, P(GfNames.Brace, 1))), aggregation));

    // ---- Takedown when Shooting -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_granted_Takedown_offers_the_model_pick_when_shooting_only()
    {
        var props = Props();
        var a = Unit("A", "4+", "4+", [], 2, [P("Takedown when Shooting")], Gun("Bow", "24\"", 1), Melee("Sword", 1));
        var t = Unit("T", "4+", "4+", [], 3, []);
        var state = State([a], [t], x1: -6, x2: 6).Under(RuleSets.Aof36Id);

        // One group per model, as a Takedown weapon type splits ("This model may pick").
        var groups = GfShooting.Groups(state, props, a.Id, null);
        Assert.Equal(2, groups.Count);
        Assert.All(groups, g => Assert.True(g.Takedown));

        var bows = a.Models.SelectMany(m => m.Weapons).Where(w => w.Name == "Bow").Select(w => w.Id).ToList();
        var shoot = Aof(state, props, 6, 6, 6);
        shoot.Start(GfNames.AttackSequence, new SequenceContext(a.Id, [t.Id], [bows[0]], GfNames.Hold));
        Assert.Equal("takedown_target", shoot.AskFor(Samples.Team1).Question);

        var swords = a.Models.SelectMany(m => m.Weapons).Where(w => w.Name == "Sword").Select(w => w.Id).ToList();
        Assert.False(GfAttack.IsTakedownGroup(state, swords, props, AttackKind.Melee));
        var strike = Aof(State([a], [t], x1: -1, x2: 0), props, Ones);
        strike.Start(GfNames.Melee, new SequenceContext(a.Id, [t.Id], swords, GfNames.Charge));
        Assert.DoesNotContain(strike.State.Projection.OpenAsks.Values, o => o.Ask.Question == "takedown_target");
        Assert.DoesNotContain(strike.Emitted.OfType<AskOpened>(), o => o.Ask.Question == "takedown_target");
    }

    /// <summary>One model of a squad holds the rule: only its weapon becomes a Takedown group; the squad's other weapons of that name stay one group.</summary>
    [Fact]
    public void A_granted_Takedown_splits_only_the_grantors_weapon()
    {
        var props = Props();
        var a = Unit("A", "4+", "4+", [], 3, [], Gun("Bow", "24\"", 1));
        a = a with { Models = [a.Models[0] with { Properties = [P("Takedown when Shooting")] }, .. a.Models.Skip(1)] };
        var state = State([a], [Unit("T", "4+", "4+", [], 3, [])], x1: -6, x2: 6).Under(RuleSets.Aof36Id);
        var groups = GfShooting.Groups(state, props, a.Id, null);
        Assert.Equal([("Bow (1)", true, 1), ("Bow", false, 2)], groups.Select(g => (g.Name, g.Takedown, g.WeaponIds.Count)));
        Assert.Equal([a.Models[0].Weapons[0].Id], groups[0].WeaponIds);
    }

    /// <summary>A pick the granted Takedown offered and the player took lists the rule that granted it beside Takedown.</summary>
    [Fact]
    public void A_pick_a_granted_Takedown_made_lists_its_granting_rule()
    {
        var props = Props();
        var a = Unit("A", "4+", "4+", [], 1, [P("Takedown when Shooting")], Gun("Bow", "24\"", 1));
        var t = Unit("T", "4+", "4+", [], 3, []);
        var shoot = Aof(State([a], [t], x1: -6, x2: 6).Under(RuleSets.Aof36Id), props, 6, 1);
        shoot.Start(GfNames.AttackSequence, new SequenceContext(a.Id, [t.Id], [.. a.Models.SelectMany(m => m.Weapons).Select(w => w.Id)], GfNames.Hold));
        shoot.Answer(Samples.Team1, new SelectedPieces([t.Models[1].Id]));
        Assert.Contains("Takedown when Shooting", shoot.Steps("pick-target-model").Single().Applied ?? []);
    }
}
