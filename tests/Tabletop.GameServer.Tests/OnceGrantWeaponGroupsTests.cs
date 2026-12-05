using Tabletop.Content;
using Tabletop.Engine.Dispatch;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// A once grant ("which gets +1 to hit rolls when shooting once (next time the effect would apply)") is the unit's next shooting or melee, not the
/// first of its weapon groups. p.8 fires all of a unit's weapons simultaneously, but the engine resolves one attack-sequence per weapon group
/// (GfGroups.Split), so the grant is held across every group the shooting (or the melee's strike) pushes and released when the last group is done.
/// </summary>
public class OnceGrantWeaponGroupsTests
{
    /// <summary>Two riflemen and a launcher gunner: two weapon groups, whatever the targets.</summary>
    static Unit MixedSquad()
    {
        var riflemen = Unit("Squad", "4+", "4+", [], 2, [], Gun("Rifle", "24\"", 1));
        var gunner = Unit("G", "4+", "4+", [], 1, [], Gun("Launcher", "24\"", 1)).Models[0] with { Ordinal = 3 };
        return riflemen with { Models = [.. riflemen.Models, gunner] };
    }

    static void Grant(Sim sim, Unit unit, string entry)
    {
        var e = TestProperties.Core36.Entry(entry)!;
        sim.Append([new GrantAdded(unit.Id, new Grant(Guid.CreateVersion7(), e.Effects[0].Id, e.Name, unit.Id, 1))]);
    }

    static IReadOnlyList<RollRecord> HitRolls(Sim sim, Guid attacker) =>
        sim.Emitted.OfType<StepCompleted>().Where(s => s.Step == "roll-to-hit").SelectMany(s => s.Rolls).Where(r => r.Roll == GfNames.Hit).ToList();

    static int Bonus(RollRecord r, string source) => r.Modifiers.Where(m => m.Source == source).Sum(m => m.Amount);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Precision_shooter_buff_reaches_every_weapon_group_of_the_shooting(bool split)
    {
        // The game log that showed it: Autocannons at the Battle Tank got the +1, the same squad's Battle Rifles at the Field Artillery did not.
        var squad = MixedSquad();
        var (a, b) = (Unit("A", "4+", "6+", [], 3, []), Unit("B", "4+", "6+", [], 3, []));
        var sim = Sim.Gf36(State([squad], [a, b], x1: -6, x2: 6), Enumerable.Repeat(1, 40).ToArray());
        Grant(sim, squad, "Precision Shooter Buff");
        sim.Start(GfNames.Shooting, new SequenceContext(squad.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = a.Id, ["Launcher"] = split ? b.Id : a.Id }));

        Assert.Equal(2, sim.Emitted.OfType<SequenceStarted>().Count(s => s.Sequence == GfNames.AttackSequence));
        var rolls = HitRolls(sim, squad.Id);
        Assert.Equal(2, rolls.Count);
        Assert.All(rolls, r => Assert.Equal(1, Bonus(r, "Precision Shooter Buff")));
        Assert.Empty(sim.Unit(squad.Id).Grants);                                          // used by this shooting, once
    }

    /// <summary>A once grant on the target (owner ruling: "if a buff is on a unit and the enemy splits fire into it, it consumes the 1 time buff but all
    /// shots from the enemy will have to roll against that buff"): every weapon group of the shooting rolls with it, and the shooting spends it.</summary>
    [Theory]
    [InlineData("Precision Shooting Mark", "roll-to-hit", 1)]
    [InlineData("Defense Debuff", "roll-to-block", -1)]
    public void A_once_grant_on_the_target_reaches_every_weapon_group_shooting_it(string entry, string step, int amount)
    {
        var squad = MixedSquad();
        var target = Unit("A", "4+", "4+", [], 6, []);
        var sim = Sim.Gf36(State([squad], [target], x1: -6, x2: 6), Enumerable.Repeat(6, 60).ToArray());   // every die hits, so every group rolls to block
        var e = TestProperties.Core36.Entry(entry)!;
        sim.Append([new GrantAdded(target.Id, new Grant(Guid.CreateVersion7(), e.Effects[0].Id, e.Name, squad.Id, 1))]);
        sim.Start(GfNames.Shooting, new SequenceContext(squad.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = target.Id, ["Launcher"] = target.Id }));

        var rolls = sim.Steps(step).SelectMany(s => s.Rolls).ToList();
        Assert.Equal(2, rolls.Count);                                                     // one per weapon group
        Assert.All(rolls, r => Assert.Equal(amount, Bonus(r, entry)));
        Assert.Empty(sim.Unit(target.Id).Grants);
    }

    [Fact]
    public void A_single_group_shooting_still_spends_the_buff_once()
    {
        var squad = Unit("Squad", "4+", "4+", [], 3, [], Gun("Rifle", "24\"", 1));
        var a = Unit("A", "4+", "6+", [], 3, []);
        var sim = Sim.Gf36(State([squad], [a], x1: -6, x2: 6), Enumerable.Repeat(1, 40).ToArray());
        Grant(sim, squad, "Precision Shooter Buff");
        sim.Start(GfNames.Shooting, new SequenceContext(squad.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = a.Id }));

        Assert.Equal(1, Bonus(Assert.Single(HitRolls(sim, squad.Id)), "Precision Shooter Buff"));
        Assert.Empty(sim.Unit(squad.Id).Grants);
    }

    [Fact]
    public void The_buff_does_not_carry_into_the_units_next_shooting()
    {
        var squad = MixedSquad();
        var a = Unit("A", "4+", "6+", [], 6, []);
        var sim = Sim.Gf36(State([squad], [a], x1: -6, x2: 6), Enumerable.Repeat(1, 60).ToArray());
        Grant(sim, squad, "Precision Shooter Buff");
        sim.Start(GfNames.Shooting, new SequenceContext(squad.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = a.Id, ["Launcher"] = a.Id }));
        var first = HitRolls(sim, squad.Id).Count;

        sim.Start(GfNames.Shooting, new SequenceContext(squad.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = a.Id, ["Launcher"] = a.Id }));
        var second = HitRolls(sim, squad.Id).Skip(first).ToList();
        Assert.Equal(2, second.Count);
        Assert.All(second, r => Assert.Equal(0, Bonus(r, "Precision Shooter Buff")));
    }

    [Fact]
    public void Precision_fighter_buff_reaches_every_weapon_group_of_the_chargers_strike()
    {
        var swords = Unit("Charger", "4+", "4+", [], 2, [], Melee("Sword", 1));
        var axeman = Unit("X", "4+", "4+", [], 1, [], Melee("Axe", 1)).Models[0] with { Ordinal = 3 };
        var charger = swords with { Models = [.. swords.Models, axeman] };
        var defender = Unit("Defender", "4+", "6+", [], 5, [], Melee("Claw", 1));
        var sim = Sim.Gf36(State([charger], [defender], x1: -3, x2: 0), Enumerable.Repeat(1, 60).ToArray());
        Grant(sim, charger, "Precision Fighter Buff");
        sim.Start(GfNames.Melee, new SequenceContext(charger.Id, [defender.Id], charger.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Charge));
        for (var i = 0; i < 20; i++)
        {
            var (team, ask) = sim.AskForOrNull(Samples.Team1) is { } a1 ? (Samples.Team1, a1) : sim.AskForOrNull(Samples.Team2) is { } a2 ? (Samples.Team2, a2) : (Guid.Empty, null);
            if (ask is null) break;
            if (ask.Legal is not Options o) { sim.Answer(team, new Destinations([])); continue; }       // a close-in or a consolidation: stay put
            var options = o.Choices.Select(c => c.Id).ToList();
            sim.Answer(team, new Chosen(options.Contains("strike") ? "strike" : options[0]));
        }

        var chargerAttacks = sim.Emitted.OfType<SequenceStarted>().Where(s => s.Sequence == GfNames.AttackSequence && s.Context.ActorUnitId == charger.Id).ToList();
        Assert.Equal(2, chargerAttacks.Count);
        var chargerRolls = sim.Emitted.OfType<StepCompleted>().Where(s => s.Step == "roll-to-hit" && chargerAttacks.Any(a => a.FrameId == s.FrameId)).SelectMany(s => s.Rolls).ToList();
        Assert.Equal(2, chargerRolls.Count);
        Assert.All(chargerRolls, r => Assert.Equal(1, Bonus(r, "Precision Fighter Buff")));
        Assert.Empty(sim.Unit(charger.Id).Grants);
    }
}
