using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// Issue #152: a question with one sensible answer is not asked. Extra attacks roll (asked for a Hazardous weapon), Reanimation restores, shooting opens
/// on its targets with a pass, and a single legal target is taken. An unfinished game's log holding the old questions' answers still reads them.
/// </summary>
public class GfFewerClicksTests
{
    static bool Asked(Sim sim, string question) => sim.Emitted.OfType<AskOpened>().Any(a => a.Ask.Question == question);
    static List<Guid> Weapons(Tabletop.Content.Unit u) => [.. u.Models.SelectMany(m => m.Weapons.Select(w => w.Id))];

    // ---- Shooting ----------------------------------------------------------------------------------------------------------------------

    static (Sim Sim, Tabletop.Content.Unit Shooter, Tabletop.Content.Unit Target) Holding(params PropertyInstance[] rules)
    {
        var shooter = Unit("Shooter", "4+", "4+", [.. rules], 1, [], Gun("Rifle", "24\"", 1)); var target = Unit("T", "4+", "4+", [], 1, [P(GfNames.Tough, 20)]);
        var sim = Sim.Gf36(State([shooter], [target], x1: -4, x2: 4), [1, .. Enumerable.Repeat(6, 20)]);
        sim.Start(GfNames.HoldSeq, new SequenceContext(shooter.Id, [], [], GfNames.Hold));
        return (sim, shooter, target);
    }

    [Fact]
    public void Shooting_opens_on_the_targets_and_may_be_declined()
    {
        var (sim, _, _) = Holding();
        Assert.False(Asked(sim, "shoot_or_not"));
        var ask = sim.AskFor(Samples.Team1);
        Assert.Equal(("declare_targets", true), (ask.Question, ask.AllowPass));
        sim.Answer(Samples.Team1, new Passed());
        Assert.Empty(sim.State.Projection.Stack);
        Assert.Empty(sim.Steps("fire-groups"));
    }

    /// <summary>A unit that declined did not shoot, so nothing that follows a shooting is offered.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void After_declining_there_is_no_after_shooting(bool pass)
    {
        var (sim, _, _) = Holding();
        sim.Answer(Samples.Team1, pass ? new Passed() : new Assigned(new Dictionary<string, Guid>()));
        Assert.Empty(sim.Steps("after-shooting"));
        Assert.Empty(sim.Steps("attack-start"));
        Assert.Empty(sim.State.Projection.Stack);
    }

    [Fact]
    public void An_instinctive_unit_may_not_decline()
    {
        var shooter = Unit("Shooter", "4+", "4+", [], 1, [], Gun("Rifle", "24\"", 1));
        var sim = Sim.Gf36(State([shooter], [Unit("T", "4+", "4+", [], 1, [])], x1: -4, x2: 4));
        sim.Append([new ConditionSet(new Subject(SubjectKind.Unit, shooter.Id), GfNames.InstinctiveCondition, true)]);
        sim.Start(GfNames.Shooting, new SequenceContext(shooter.Id, [], [], GfNames.Hold));
        Assert.False(sim.AskFor(Samples.Team1).AllowPass);
    }

    /// <summary>A log that stopped on the old "Shoot?" question: its answer still decides.</summary>
    [Theory]
    [InlineData("shoot", true)]
    [InlineData("pass", false)]
    public void An_old_shoot_question_still_reads(string answer, bool shoots)
    {
        var shooter = Unit("Shooter", "4+", "4+", [], 1, [], Gun("Rifle", "24\"", 1));
        var sim = Sim.Gf36(State([shooter], [Unit("T", "4+", "4+", [], 1, [])], x1: -4, x2: 4));
        OldAsk(sim, GfNames.HoldSeq, "shoot-or-not", new SequenceContext(shooter.Id, [], [], GfNames.Hold), "shoot_or_not", "shoot", "pass");
        sim.Answer(Samples.Team1, new Chosen(answer));
        Assert.Equal(shoots, sim.AskForOrNull(Samples.Team1)?.Question == "declare_targets");
        Assert.Equal(!shoots, sim.State.Projection.Stack.Count == 0);
    }

    /// <summary>Runs a sequence one step at a time up to the named step, then opens the question the older code asked there.</summary>
    static void OldAsk(Sim sim, string sequence, string step, SequenceContext context, string question, params string[] options)
    {
        sim.Append(sim.Engine.Interpreter.Start(sim.State, sequence, context));
        var at = GrimdarkFutureRules.V360.Sequence(sequence).Steps.Select(s => s.Name).ToList().IndexOf(step);
        for (var i = 0; i < 50 && !(sim.State.Projection.Stack is [var only] && only.Steps.Count == at); i++) sim.Append(sim.Engine.Advance(sim.State).Events);
        var frame = Assert.Single(sim.State.Projection.Stack);
        sim.Append([new AskOpened(new Ask(Guid.CreateVersion7(), question, "?", [Samples.Team1], new Options([.. options.Select(o => new AskOption(o, o, []))]), false, false, null, frame.Id))]);
    }

    // ---- Extra attacks -----------------------------------------------------------------------------------------------------------------

    const string Predator = "Test Predator";
    static readonly EntryDocument Optional = new(Predator, CatalogKind.Weapon, false, null, null, null, $"{Predator}.", null,
        [new(EffectSubject.Self, 10, EffectKind.AddHit, null, null, null, null, TargetQuantity.Attacks, null, null, 1, false, null, null, null, EffectDuration.Interaction,
            [new(ConditionKind.RollResult, null, Comparison.Eq, 6, [GfNames.Hit, "raw"])], [], Optional: true)]);
    static readonly PropertySet Props = PropertiesJson.ToSet(TestProperties.CoreDocument36 with { Entries = [.. TestProperties.CoreDocument36.Entries, Optional] }, Guid.CreateVersion7);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Extra_attacks_roll_unasked_unless_the_weapon_is_hazardous(bool hazardous)
    {
        var shooter = Unit("Shooter", "4+", "4+", [], 1, [P(GfNames.Tough, 6)], Gun("Rifle", "24\"", 2, hazardous ? [P(Predator), P(GfNames.Hazardous)] : [P(Predator)]));
        var target = Unit("T", "4+", "4+", [], 1, [P(GfNames.Tough, 20)]);
        var sim = new Sim(State([shooter], [target], x1: -4, x2: 4).Under(RuleSets.Gf360.Id), GrimdarkFutureRules.V360, Props, new ScriptedDice(Enumerable.Repeat(6, 20).ToArray()));
        sim.Start(GfNames.AttackSequence, new SequenceContext(shooter.Id, [target.Id], Weapons(shooter), GfNames.Hold));
        Assert.Equal(hazardous, Asked(sim, GfNames.ExtraAttacks));
        if (hazardous) sim.Answer(Samples.Team1, new Chosen("yes"));
        Assert.Equal([2, 2], sim.Steps("roll-to-hit").SelectMany(s => s.Rolls).Select(r => r.Dice.Count));
        Assert.Contains(Predator, sim.Steps("roll-to-hit").Last().Applied ?? []);
    }

    // ---- One legal target --------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_charge_with_one_target_takes_it(int targets)
    {
        var charger = Unit("C", "4+", "4+", [], 1, [], Melee("Axe", 1));
        var enemies = Enumerable.Range(0, targets).Select(i => Unit($"E{i}", "4+", "4+", [], 1, [])).ToList();
        var sim = Sim.Gf36(State([charger], enemies, x1: -6, x2: 0));
        if (targets == 2) sim.Beside(enemies[0].Id, enemies[1].Id);
        sim.Start(GfNames.ChargeSeq, new SequenceContext(charger.Id, [], [], GfNames.Charge));
        Assert.Equal(targets == 2, Asked(sim, "charge_target"));
        if (targets == 2) { Assert.Equal(2, ((PieceSelection)sim.AskFor(Samples.Team1).Legal).Eligible.Count); return; }
        var step = Assert.Single(sim.Steps("charge-target"));
        Assert.Equal([enemies[0].Id], Assert.IsType<SelectedPieces>(step.Answer).PieceIds);                     // recorded as a picked target is, for the log and the clients
        Assert.True(step.Values!.ContainsKey(GfNames.ChargeRangeKey));
        var move = Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal);
        Assert.Equal([enemies[0].Models[0].Id], move.ContactWith);
    }

    static readonly EntryDocument Bolt = new("Fewer Bolt", CatalogKind.Spell, false, null, 1, "Test Book", "Target enemy unit within 12\" takes 3 hits.",
        new SpellTargeting(TargetSide.Enemy, TargetGrain.Unit, 1, 12),
        [new EffectDocument(EffectSubject.Self, 10, EffectKind.AddHit, null, null, null, null, null, null, null, 3, false, null, null, null, EffectDuration.Interaction, [], [])]);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_spell_with_one_target_takes_it(int targets)
    {
        var wizard = Unit("Wizard", "4+", "4+", [], 1, [P("Caster", 3)]);
        var enemies = Enumerable.Range(0, targets).Select(i => Unit($"E{i}", "4+", "4+", [], 1, [P(GfNames.Tough, 20)])).ToList();
        var sim = new Sim(State([wizard], enemies, x1: -3, x2: 3).Under(RuleSets.Gf360.Id), GrimdarkFutureRules.V360, TestProperties.WithSpells(Bolt), new ScriptedDice(Enumerable.Repeat(5, 20).ToArray()));
        if (targets == 2) sim.Beside(enemies[0].Id, enemies[1].Id);
        sim.Append([new SpellTokensSet(wizard.Models[0].Id, 3)]);
        sim.Start(GfNames.CastingSeq, new SequenceContext(wizard.Id, [], [], null));
        for (var i = 0; i < 6 && sim.AskForOrNull(Samples.Team1) is { } ask && ask.Question != "spell_targets"; i++)
            sim.Answer(Samples.Team1, ask.Legal is Options o ? new Chosen(o.Choices[0].Id) : new TokensSpent(new Dictionary<Guid, int>()));
        Assert.Equal(targets == 2, Asked(sim, "spell_targets"));
        if (targets == 2) return;
        Assert.Equal([enemies[0].Id], Assert.IsType<SelectedPieces>(Assert.Single(sim.Steps("targets")).Answer).PieceIds);
        Assert.Equal([enemies[0].Id], Assert.Single(sim.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.SpellHitsSeq).Context.TargetUnitIds);
    }

    // ---- Reanimation -------------------------------------------------------------------------------------------------------------------

    static ModelRelocation Shelve(Sim sim, Guid model) => new(model, sim.Model(model).Location, new OnShelf());

    static Sim Activate(Tabletop.Content.Unit u, int[] dice, Guid[] killed, params (Guid Model, int Wounds)[] wounds)
    {
        var sim = Sim.Gf36(State([u], [Unit("E", "4+", "4+", [], 1, [])], x1: -20, x2: 20), [.. dice, .. Enumerable.Repeat(4, 10)]);
        sim.Append([new ModelsMoved([.. killed.Select(k => Shelve(sim, k))]), .. wounds.Select(w => (EventPayload)new WoundsSet(w.Model, w.Wounds)), new ActionRecorded(u.Id, GfNames.Hold)]);
        sim.Start(GfNames.HoldSeq, new SequenceContext(u.Id, [], [], GfNames.Hold));
        return sim;
    }

    /// <summary>Four models: two with rifles, one with a cannon, one Tough(3) with a rifle.</summary>
    static Tabletop.Content.Unit Squad()
    {
        var u = Unit("R", "4+", "4+", [], 4, [P("Reanimation")], Melee("Claw", 1));
        return u with { Models = [u.Models[0], u.Models[1], u.Models[2] with { Weapons = [Melee("Hammer", 1)] }, u.Models[3] with { Properties = [P("Reanimation"), P(GfNames.Tough, 3)] }] };
    }

    [Fact]
    public void Reanimation_restores_everything_its_dice_allow_unasked()
    {
        var u = Squad();
        var sim = Activate(u, [5, 5, 4, 5], [u.Models[0].Id, u.Models[2].Id], (u.Models[3].Id, 2));
        Assert.False(Asked(sim, GfReanimation.Question));
        Assert.All(u.Models, m => Assert.IsType<OnTable>(sim.Model(m.Id).Location));
        Assert.Equal(1, sim.Model(u.Models[3].Id).Wounds);                                        // the third success, after both models
    }

    [Fact]
    public void Reanimation_asks_which_model_when_the_killed_differ_and_the_dice_do_not_cover_them()
    {
        var u = Squad();
        var sim = Activate(u, [5, 4, 4], [u.Models[0].Id, u.Models[1].Id, u.Models[2].Id]);
        var ask = sim.AskFor(Samples.Team1);
        Assert.Equal((GfReanimation.Question, false, "Reanimation"), (ask.Question, ask.AllowPass, ask.Rule));
        Assert.Equal(["R (Claw)", "R (Hammer)"], ((Options)ask.Legal).Choices.Select(c => c.Label));          // the two Claw models are one choice
        sim.Answer(Samples.Team1, new Chosen(((Options)ask.Legal).Choices[1].Id));
        Assert.IsType<OnTable>(sim.Model(u.Models[2].Id).Location);
        Assert.IsType<OnShelf>(sim.Model(u.Models[0].Id).Location);
        Assert.Single(sim.Emitted.OfType<AskOpened>(), a => a.Ask.Question == GfReanimation.Question);
    }

    [Fact]
    public void Reanimation_asks_nothing_when_the_killed_are_alike()
    {
        var u = Squad();
        var sim = Activate(u, [5, 4], [u.Models[0].Id, u.Models[1].Id]);
        Assert.False(Asked(sim, GfReanimation.Question));
        Assert.Equal(3, sim.Alive(u.Id));
    }

    [Fact]
    public void Reanimation_asks_once_for_each_success_while_a_choice_is_left()
    {
        var u = Squad();
        var sim = Activate(u, [5, 5, 4], [u.Models[0].Id, u.Models[1].Id, u.Models[2].Id]);
        sim.Answer(Samples.Team1, new Chosen(((Options)sim.AskFor(Samples.Team1).Legal).Choices[0].Id));          // a Claw: one Claw and the Hammer are left for one die
        var second = sim.AskFor(Samples.Team1);
        Assert.Equal(GfReanimation.Question, second.Question);
        sim.Answer(Samples.Team1, new Chosen(((Options)second.Legal).Choices[^1].Id));
        Assert.Equal(3, sim.Alive(u.Id));
        Assert.IsType<OnTable>(sim.Model(u.Models[2].Id).Location);
    }

    [Fact]
    public void Reanimation_asks_whose_wound_when_the_wounded_differ()
    {
        var u = Unit("R", "4+", "4+", [], 2, [P("Reanimation"), P(GfNames.Tough, 3)], Melee("Claw", 1));
        var sim = Activate(u, [5, 4, 4], [], (u.Models[0].Id, 1), (u.Models[1].Id, 2));
        var choices = ((Options)sim.AskFor(Samples.Team1).Legal).Choices;
        Assert.Equal(["R (Claw), 1 wound", "R (Claw), 2 wounds"], choices.Select(c => c.Label));
        Assert.Equal([u.Models[1].Id], choices[1].Pieces);
        sim.Answer(Samples.Team1, new Chosen(choices[1].Id));
        Assert.Equal((1, 1), (sim.Model(u.Models[0].Id).Wounds, sim.Model(u.Models[1].Id).Wounds));
    }

    /// <summary>An unfinished game stopped on the old Restore or No question: No restores nothing, Restore all the dice allow.</summary>
    [Theory]
    [InlineData("restore", 3)]
    [InlineData("no", 2)]
    public void An_old_restore_question_still_reads(string answer, int alive)
    {
        var u = Unit("R", "4+", "4+", [], 3, [P("Reanimation")]);
        var sim = Sim.Gf36(State([u], [Unit("E", "4+", "4+", [], 1, [])], x1: -20, x2: 20), 5, 4);
        sim.Append([new ModelsMoved([Shelve(sim, u.Models[0].Id)]), new ActionRecorded(u.Id, GfNames.Hold)]);
        sim.Append(sim.Engine.Interpreter.Start(sim.State, GfNames.HoldSeq, new SequenceContext(u.Id, [], [], GfNames.Hold)));
        while (sim.Steps("activation-terrain").Count == 0) sim.Append(sim.Engine.Advance(sim.State).Events);
        sim.Append([new AskOpened(new Ask(Guid.CreateVersion7(), GfReanimation.Question, "Reanimation: restore 1 model?", [Samples.Team1],
            new Options([new AskOption("restore", "Restore", [u.Id]), new AskOption("no", "No", [])]), true, false, null, sim.State.Projection.Stack[^1].Id))]);
        sim.Answer(Samples.Team1, new Chosen(answer));
        Assert.Equal(alive, sim.Alive(u.Id));
        Assert.Empty(sim.State.Projection.Stack);
    }
}
