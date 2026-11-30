using Tabletop.Content;
using Tabletop.GameServer.Dice;
using Tabletop.GameServer.Rules;
using Tabletop.GameServer.Rules.GrimdarkFuture;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// p.8: "the target for each weapon group must be declared before rolling, and all weapons are fired simultaneously"; p.9's melee pool is the same sum.
/// A model a Hazardous 1 kills (3.6: "this model takes one wound") while its group resolves still leaves every later group firing, with its own counts.
/// </summary>
public class GfSimultaneousGroupsTests
{
    /// <summary>One model per weapon, each weapon on its own model.</summary>
    static Unit OnePerModel(string name, PropertyInstance[] modelProps, params Weapon[] weapons)
    {
        var u = Unit(name, "4+", "4+", [], weapons.Length, modelProps);
        return u with { Models = [.. u.Models.Select((m, i) => m with { Weapons = [weapons[i] with { Id = Guid.CreateVersion7() }] })] };
    }

    static void Drain(Sim sim)
    {
        for (var i = 0; i < 80; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
            if (open is null) return;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            AskAnswer answer = open.Ask switch
            {
                { Question: "strike_back" } => new Chosen("strike"),
                { Question: "counter" } => new Chosen("pass"),
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                _ => new Passed(),
            };
            sim.Answer(team, answer);
        }
    }

    static List<(Guid Weapon, int Attacks)> Fired(Sim sim, Guid unit)
    {
        var frames = sim.Emitted.OfType<SequenceStarted>().Where(s => s.Sequence == GfNames.AttackSequence && s.Context.ActorUnitId == unit).ToList();
        return [.. frames.Select(f => (f.Context.WeaponIds.Single(), sim.Steps("determine-attacks").Single(s => s.FrameId == f.FrameId).Values!["attacks"]))];
    }

    [Fact]
    public void A_hazardous_self_kill_leaves_every_later_shooting_group_firing_with_its_own_count()
    {
        var a = OnePerModel("A", [], Gun("Arc Gun", "24\"", 1, P("Hazardous")), Gun("Carbine", "24\"", 2), Gun("Rifle", "24\"", 1));
        var t = Unit("T", "4+", "4+", [], 1, [P("Tough", 9)]);
        var sim = Sim.Gf36(State([a], [t], x1: -6, x2: 6), Enumerable.Repeat(1, 20).ToArray());
        sim.Start(GfNames.Shooting, new SequenceContext(a.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Arc Gun"] = t.Id, ["Carbine"] = t.Id, ["Rifle"] = t.Id }));
        Drain(sim);
        Assert.IsType<OnShelf>(sim.Model(a.Models[0].Id).Location);                                       // the Arc Gun's 1 killed its model
        Assert.Equal([(a.Models[0].Weapons[0].Id, 1), (a.Models[1].Weapons[0].Id, 2), (a.Models[2].Weapons[0].Id, 1)], Fired(sim, a.Id));
    }

    [Fact]
    public void A_hazardous_self_kill_leaves_every_later_strike_back_group_striking_with_its_own_count()
    {
        var c = Unit("C", "4+", "4+", [], 1, [P("Tough", 9)], Melee("Claw", 1));
        var d = OnePerModel("D", [], Melee("Arc Axe", 1, P("Hazardous")), Melee("Club", 2), Melee("Knife", 1));
        var sim = Sim.Gf36(State([c], [d], x1: -1.3, x2: 0), Enumerable.Repeat(1, 40).ToArray());
        sim.Start(GfNames.Melee, new SequenceContext(c.Id, [d.Id], GfMelee.MeleeWeapons(sim.State, c.Id), GfNames.Charge));
        Drain(sim);
        Assert.IsType<OnShelf>(sim.Model(d.Models[0].Id).Location);
        Assert.Equal([(d.Models[0].Weapons[0].Id, 1), (d.Models[1].Weapons[0].Id, 2), (d.Models[2].Weapons[0].Id, 1)], Fired(sim, d.Id));
    }

    /// <summary>A game paused inside a shooting frame whose fire-groups recorded no frozen group list (a log written before it) hydrates and fires on:
    /// the log is replayed into a fresh applier, as Hydrator does, with the frozen keys dropped, and the engine runs to rest.</summary>
    [Fact]
    public void A_shooting_frame_recorded_without_the_frozen_groups_hydrates_and_fires_every_group()
    {
        var a = OnePerModel("A", [], Gun("Long Rifle", "24\"", 1, P("Takedown")), Gun("Rifle", "24\"", 1));
        var t = Unit("T", "4+", "4+", [], 2, [P("Tough", 9)]);
        var first = Sim.Gf36(State([a], [t], x1: -6, x2: 6), Enumerable.Repeat(1, 20).ToArray());
        first.Start(GfNames.Shooting, new SequenceContext(a.Id, [], [], GfNames.Hold));
        first.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Long Rifle"] = t.Id, ["Rifle"] = t.Id }));
        Assert.Equal("takedown_target", first.AskFor(Samples.Team1).Question);                           // paused inside the first group

        var applier = new EventApplier(first.State.Board, first.State.Info);
        foreach (var e in first.State.Applier.Log)
            applier.Apply(e.Payload is StepCompleted { Step: "fire-groups", Values: { } v } s
                ? e with { Payload = s with { Values = v.Where(kv => !kv.Key.StartsWith("group_", StringComparison.Ordinal)).ToDictionary() } } : e);
        var hydrated = new Sim(new GameState(first.State.Info, first.State.Board, applier, GrimdarkFutureRules.V360), GrimdarkFutureRules.V360, TestProperties.Core36,
            new ScriptedDice(Enumerable.Repeat(1, 20).ToArray()));
        hydrated.Run();
        Assert.Equal("takedown_target", hydrated.AskFor(Samples.Team1).Question);
        Drain(hydrated);
        Assert.Equal([a.Models[1].Weapons[0].Id], Fired(hydrated, a.Id).Select(x => x.Weapon));            // the Rifle, pushed after the replayed Long Rifle
    }
}
