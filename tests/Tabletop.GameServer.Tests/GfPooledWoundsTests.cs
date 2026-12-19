using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// Owner ruling (2026-12-05, spec `2026-12-05-pooled-wound-allocation-design.md`): a shooting's wounds, and a melee strike step's, are assigned once,
/// after every weapon group has rolled: one `remove_casualties` card, Deadly picks first, then ordinary wounds that carry over.
/// </summary>
public class GfPooledWoundsTests
{
    /// <summary>One model per weapon, each weapon on its own model.</summary>
    static Unit OnePerModel(string name, params Weapon[] weapons)
    {
        var u = Unit(name, "2+", "4+", [], weapons.Length, []);
        return u with { Models = [.. u.Models.Select((m, i) => m with { Weapons = [weapons[i] with { Id = Guid.CreateVersion7() }] })] };
    }

    static Sim Shoot(Unit a, IReadOnlyList<Unit> targets, Dictionary<string, Guid> declared, int[] dice, bool core36 = true, bool waits = false)
    {
        var state = State([a], targets, x1: -6, x2: 6, waits: waits);
        var sim = core36 ? Sim.Gf36(state, dice) : new Sim(state, GrimdarkFutureRules.V351, TestProperties.Core, new ScriptedDice(dice));
        sim.Start(GfNames.Shooting, new SequenceContext(a.Id, [], [], GfNames.Hold));
        if (waits) PassGates(sim);
        sim.Answer(Samples.Team1, new Assigned(declared));
        return sim;
    }

    static void PassGates(Sim sim)
    {
        while (sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Question == AskQuestions.Confirm) is { } gate) sim.Answer(gate.Ask.Teams[0], new Confirmed());
    }

    static Ask Casualties(Sim sim) => sim.State.Projection.OpenAsks.Values.Single(a => a.Ask.Question == "remove_casualties").Ask;
    static int Asked(Sim sim, string question) => sim.Emitted.OfType<AskOpened>().Count(o => o.Ask.Question == question);

    [Fact]
    public void Deadly_and_ordinary_wounds_of_one_shooting_are_one_card_deadly_first()
    {
        var a = OnePerModel("A", Gun("Lance", "24\"", 1, P("Deadly", 3)), Gun("Rifle", "24\"", 2));
        var t = Unit("T", "4+", "4+", [], 3, [P("Tough", 3)]);
        var (x, y, z) = (t.Models[0].Id, t.Models[1].Id, t.Models[2].Id);
        var sim = Shoot(a, [t], new() { ["Lance"] = t.Id, ["Rifle"] = t.Id }, [6, 1, 6, 6, 1, 1, .. Enumerable.Repeat(1, 10)]);
        var ask = Casualties(sim);
        var legal = Assert.IsType<Allocation>(ask.Legal);
        Assert.Equal(1, Asked(sim, "remove_casualties"));
        Assert.Equal(3, legal.Amount);
        Assert.Equal([new WoundBatch("Deadly(3)", 1, 3, false), new WoundBatch("Wounds", 2, 1, true)], legal.Batches);
        Assert.Equal([x, y, z], legal.Targets);
        sim.Answer(Samples.Team2, new Allocated(new Dictionary<Guid, int> { [x] = 1, [y] = 2 }));
        Assert.IsType<OnShelf>(sim.Model(x).Location);                                                  // the Deadly pick: three wounds
        Assert.Equal((2, 0), (sim.Model(y).Wounds, sim.Model(z).Wounds));                               // the ordinary two on y
        Assert.Single(sim.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.DealWounds);
        Assert.Empty(sim.State.Projection.Stack);
    }

    [Fact]
    public void A_deadly_pick_past_a_models_wounds_left_is_lost_and_ordinary_wounds_carry_over()
    {
        var a = OnePerModel("A", Gun("Lance", "24\"", 1, P("Deadly", 3)), Gun("Rifle", "24\"", 2));
        var t = Unit("T", "4+", "4+", [], 4, []);
        var sim = Shoot(a, [t], new() { ["Lance"] = t.Id, ["Rifle"] = t.Id }, [6, 1, 6, 6, 1, 1, .. Enumerable.Repeat(1, 10)]);
        var m = t.Models.Select(x => x.Id).ToList();
        sim.Answer(Samples.Team2, new Allocated(new Dictionary<Guid, int> { [m[3]] = 1, [m[0]] = 2 }));  // the Deadly pick kills m3 alone; the second ordinary wound carries to m1
        Assert.Equal(1, sim.Alive(t.Id));
        Assert.Equal(3, sim.Unit(t.Id).WoundsThisActivation);
        Assert.True(PlacedOn(sim, m[2]));
    }

    static bool PlacedOn(Sim sim, Guid model) => sim.Model(model).Location is OnTable;

    [Fact]
    public void Only_the_plain_groups_wounds_roll_regeneration_beside_a_rending_group()
    {
        var a = OnePerModel("A", Gun("Rending Gun", "24\"", 1, P("Rending")), Gun("Rifle", "24\"", 1));
        var t = Unit("T", "4+", "4+", [P("Regeneration")], 5, []);
        var (m0, m1) = (t.Models[0].Id, t.Models[1].Id);
        var sim = Shoot(a, [t], new() { ["Rending Gun"] = t.Id, ["Rifle"] = t.Id }, [6, 1, 6, 1, 6, .. Enumerable.Repeat(1, 10)]);
        var legal = Assert.IsType<Allocation>(Casualties(sim).Legal);
        Assert.Equal([new WoundBatch("Wounds", 2, 1, true)], legal.Batches);
        sim.Answer(Samples.Team2, new Allocated(new Dictionary<Guid, int> { [m0] = 1, [m1] = 1 }));
        var roll = Assert.Single(sim.Steps("assign").SelectMany(s => s.Rolls));
        Assert.Equal(("Regeneration", 1), (roll.Roll, roll.Dice.Count));                                // the Rifle's wound alone
        Assert.IsType<OnShelf>(sim.Model(m0).Location);                                                 // the Rending wound is not ignored
        Assert.True(PlacedOn(sim, m1));                                                                 // the Rifle's is, on a 6
    }

    /// <summary>#138: a lone Tough(3) model with Regeneration takes 8 wounds; every wound rolls to ignore, not only the 3 it has room for.</summary>
    [Fact]
    public void Every_wound_past_a_lone_models_room_rolls_to_ignore()
    {
        var a = Unit("A", "2+", "4+", [], 1, [], Gun("Rifle", "24\"", 8));
        var t = Unit("T", "4+", "4+", [P("Regeneration")], 1, [P("Tough", 3)]);
        var sim = Shoot(a, [t], new() { ["Rifle"] = t.Id }, [.. Enumerable.Repeat(2, 8), .. Enumerable.Repeat(1, 8), 5, 5, 5, 5, 5, 1, 1, 1]);
        var roll = Assert.Single(sim.Steps("assign").SelectMany(s => s.Rolls));
        Assert.Equal(("Regeneration", 8), (roll.Roll, roll.Dice.Count));
        Assert.IsType<OnShelf>(sim.Model(t.Models[0].Id).Location);                                     // three failures kill it
    }

    /// <summary>#138: in a unit, wounds past every model's room roll too, and a wound ignored on one model lets a failed excess wound land there.</summary>
    [Fact]
    public void Excess_failures_fill_the_room_an_ignored_wound_left()
    {
        var a = Unit("A", "2+", "4+", [], 1, [], Gun("Rifle", "24\"", 5));
        var t = Unit("T", "4+", "4+", [P("Regeneration")], 2, [P("Tough", 2)]);
        var (m0, m1) = (t.Models[0].Id, t.Models[1].Id);
        var sim = Shoot(a, [t], new() { ["Rifle"] = t.Id }, [.. Enumerable.Repeat(2, 5), .. Enumerable.Repeat(1, 5), 6, 1, 1, 1, 1, .. Enumerable.Repeat(1, 10)]);
        if (sim.State.Projection.OpenAsks.Values.Any(x => x.Ask.Question == "remove_casualties"))
            sim.Answer(Samples.Team2, new Allocated(new Dictionary<Guid, int> { [m0] = 2, [m1] = 3 }));
        Assert.Equal(5, sim.Steps("assign").SelectMany(s => s.Rolls).Sum(r => r.Dice.Count));             // all five wounds roll
        Assert.Equal(0, sim.Alive(t.Id));                                                               // m0 ignores one; m1's third failure carries to m0
    }

    [Fact]
    public void A_takedown_wound_lands_on_its_model_before_the_card_offers_the_rest()
    {
        var a = OnePerModel("A", Gun("Long Rifle", "24\"", 1, P("Takedown")), Gun("Rifle", "24\"", 2));
        var t = Unit("T", "4+", "4+", [], 4, []);
        var m = t.Models.Select(x => x.Id).ToList();
        var sim = Shoot(a, [t], new() { ["Long Rifle"] = t.Id, ["Rifle"] = t.Id }, [6, 1, 6, 6, 1, 1, .. Enumerable.Repeat(1, 10)]);
        Assert.Equal("takedown_target", sim.AskFor(Samples.Team1).Question);
        sim.Answer(Samples.Team1, new SelectedPieces([m[2]]));
        var legal = Assert.IsType<Allocation>(Casualties(sim).Legal);
        Assert.Equal(2, legal.Amount);
        Assert.Equal([m[0], m[1], m[3]], legal.Targets);                                                // the Takedown model is already laid
        sim.Answer(Samples.Team2, new Allocated(new Dictionary<Guid, int> { [m[0]] = 1, [m[3]] = 1 }));
        Assert.Equal([m[1]], Lookup(sim, t.Id));
    }

    static List<Guid> Lookup(Sim sim, Guid unit) => [.. Tabletop.Engine.Effects.Lookup.AliveModels(sim.State, unit)];

    [Fact]
    public void Two_targets_get_one_card_each_in_the_order_declared()
    {
        var a = OnePerModel("A", Gun("Pistol", "24\"", 1), Gun("Rifle", "24\"", 1));
        var t1 = Unit("T1", "4+", "4+", [], 3, []);
        var t2 = Unit("T2", "4+", "4+", [], 3, []);
        var sim = Shoot(a, [t1, t2], new() { ["Rifle"] = t1.Id, ["Pistol"] = t2.Id }, [6, 1, 6, 1, .. Enumerable.Repeat(1, 10)]);
        var first = Casualties(sim);
        Assert.Equal(t1.Models.Select(x => x.Id).ToList(), ((Allocation)first.Legal).Targets);
        sim.Answer(Samples.Team2, new Allocated(new Dictionary<Guid, int> { [t1.Models[1].Id] = 1 }));
        var second = Casualties(sim);
        Assert.Equal(t2.Models.Select(x => x.Id).ToList(), ((Allocation)second.Legal).Targets);
        sim.Answer(Samples.Team2, new Allocated(new Dictionary<Guid, int> { [t2.Models[2].Id] = 1 }));
        Assert.Equal((2, 2), (sim.Alive(t1.Id), sim.Alive(t2.Id)));
        Assert.Empty(sim.State.Projection.Stack);
    }

    [Fact]
    public void Protection_feat_is_asked_once_for_the_whole_shooting()
    {
        var a = OnePerModel("A", Gun("Pistol", "24\"", 1), Gun("Rifle", "24\"", 1));
        var b = Unit("B", "4+", "4+", [], 1, [P("Protection Feat"), P("Tough", 9)]);
        var sim = Shoot(a, [b], new() { ["Pistol"] = b.Id, ["Rifle"] = b.Id }, [6, 1, 6, 1, .. Enumerable.Repeat(1, 10)], core36: false);
        var ask = sim.AskFor(Samples.Team2);
        Assert.Equal((GfAttack.UseRule, "Use Protection Feat on 2 wounds?"), (ask.Question, ask.Prompt));
        sim.Answer(Samples.Team2, new Chosen("yes"));
        Assert.Equal(1, Asked(sim, GfAttack.UseRule));
        Assert.Equal(2, sim.Steps("assign").SelectMany(s => s.Rolls).Where(r => r.Roll == "Protection Feat").Sum(r => r.Dice.Count));
        Assert.Equal(2, sim.Model(b.Models[0].Id).Wounds);
    }

    [Fact]
    public void A_block_die_edited_before_the_pooled_deal_counts()
    {
        var a = OnePerModel("A", Gun("Pistol", "24\"", 1), Gun("Rifle", "24\"", 1));
        var t = Unit("T", "4+", "4+", [], 5, []);
        var sim = Shoot(a, [t], new() { ["Pistol"] = t.Id, ["Rifle"] = t.Id }, [6, 1, 6, 1, .. Enumerable.Repeat(1, 10)], waits: true);
        // Walk the gates until the Rifle's block has rolled and its frame waits at the gate after it.
        for (var i = 0; i < 60 && sim.Steps("roll-to-block").Count() < 2; i++)
        {
            if (sim.State.Projection.OpenAsks.Values.FirstOrDefault(o => o.Ask.Question == AskQuestions.Confirm) is not { } gate) break;
            sim.Answer(gate.Ask.Teams[0], new Confirmed());
        }
        var record = sim.Steps("roll-to-block").Last().Rolls[^1];
        var frame = sim.State.Projection.Stack.Single(f => f.Steps.Any(s => s.Rolls.Any(r => r.Id == record.Id))).Id;
        Assert.IsType<Tabletop.Engine.Dispatch.Applied>(sim.Dispatch(new SetDice(frame, record.Id, [new DieValue(0, 6)]), Samples.P1, Samples.Team1));
        PassGates(sim);
        Assert.Equal(1, Assert.IsType<Allocation>(Casualties(sim).Legal).Amount);                       // the Rifle's failed block now blocks
    }

    [Fact]
    public void A_melee_strike_assigns_every_groups_wounds_once()
    {
        var c = OnePerModel("C", Melee("Axe", 1), Melee("Club", 2));
        var d = Unit("D", "4+", "4+", [], 5, [], Melee("Knife", 1));
        var sim = Sim.Gf36(State([c], [d], x1: -1.3, x2: 0), [6, 1, 6, 6, 1, 1, .. Enumerable.Repeat(1, 30)]);
        sim.Start(GfNames.Melee, new SequenceContext(c.Id, [d.Id], GfMelee.MeleeWeapons(sim.State, c.Id), GfNames.Charge));
        var legal = Assert.IsType<Allocation>(Casualties(sim).Legal);
        Assert.Equal(3, legal.Amount);
        Assert.Equal(2, sim.Emitted.OfType<SequenceStarted>().Count(s => s.Sequence == GfNames.AttackSequence));
        var deal = Assert.Single(sim.Emitted.OfType<SequenceStarted>(), s => s.Sequence == GfNames.DealWounds);
        Assert.Equal(d.Id, deal.Context.TargetUnitIds[0]);
    }
}
