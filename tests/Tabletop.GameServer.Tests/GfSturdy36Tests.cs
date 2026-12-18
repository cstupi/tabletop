using Tabletop.Content;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>Grimdark Future 3.6's Sturdy and Guarded, as Army Forge's books word them: "+1 to Defense rolls, as long as during this round this unit
/// hasn't activated yet or activated but didn't move during its activation" (OprCore.MarksActivationMoves writes the mark under 3.6); Enhanced Sturdy
/// keeps the +1 after the move.</summary>
public class GfSturdy36Tests
{
    static (Sim Sim, Unit Holder, Unit Enemy) Pair(params PropertyInstance[] rules)
    {
        var holder = Unit("H", "4+", "4+", [], 3, [P("Tough", 9), .. rules]);
        var enemy = Unit("E", "4+", "4+", [], 1, [], Gun("Rifle", "24\"", 1), Melee("Blade", 1));
        return (Sim.Gf36(State([holder], [enemy]), 6), holder, enemy);
    }

    /// <summary>The defense rows the rule gave the next shot at `holder`, as the roll to block carried them.</summary>
    static int BlockBonus(Sim sim, Unit shooter, Unit holder, string rule)
    {
        sim.Start(GfNames.AttackSequence, new SequenceContext(shooter.Id, [holder.Id], shooter.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).Take(1).ToList(), GfNames.Hold));
        return sim.Steps("roll-to-block").Last().Rolls.SelectMany(r => r.Modifiers).Where(m => m.Source == rule).Sum(m => m.Amount);
    }

    static void Drain(Sim sim)
    {
        for (var i = 0; i < 80; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
            if (open is null) return;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            sim.Answer(team, open.Ask switch
            {
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                _ => new Passed(),
            });
        }
    }

    static void Advance(Sim sim, Unit unit)
    {
        sim.Append([new ActionRecorded(unit.Id, GfNames.Advance)]);
        sim.Start(GfNames.AdvanceSeq, new SequenceContext(unit.Id, [], [], GfNames.Advance));
        var at = ((OnTable)sim.Model(unit.Models[0].Id).Location).Placement;
        sim.Answer(Samples.Team1, new Destinations([.. unit.Models.Select(m => new ModelRelocation(m.Id, sim.Model(m.Id).Location,
            new OnTable(new Placement(((OnTable)sim.Model(m.Id).Location).Placement.Position with { X = at.Position.X + 4 }, new Yaw(0)))))]));
        Drain(sim);
    }

    [Theory]
    [InlineData("Sturdy")]
    [InlineData("Guarded")]
    public void Blocks_at_plus_1_unactivated_and_after_a_Hold_not_after_its_Advance_and_again_next_round(string rule)
    {
        var (sim, h, e) = Pair(P(rule));
        Assert.Equal(1, BlockBonus(sim, e, h, rule));                                    // hasn't activated yet: at 12", inside the old 9"
        sim.Append([new ActionRecorded(h.Id, GfNames.Hold)]);
        sim.Start(GfNames.HoldSeq, new SequenceContext(h.Id, [], [], GfNames.Hold));
        Drain(sim);
        Assert.Equal(1, BlockBonus(sim, e, h, rule));                                    // activated but didn't move

        Advance(sim, h);
        Assert.Contains(GfNames.ActivatedAndMoved, sim.Unit(h.Id).Conditions);
        Assert.Equal(0, BlockBonus(sim, e, h, rule));                                    // moved during its activation

        sim.Append([.. GrimdarkFutureRules.V360.OnRoundStarted(sim.State, TestProperties.Core36, 2), new RoundStarted(2, [Samples.Team1, Samples.Team2], [])]);
        Assert.Equal(1, BlockBonus(sim, e, h, rule));                                    // a new round
    }

    [Fact]
    public void Enhanced_Sturdy_keeps_the_plus_1_after_the_move()
    {
        var (sim, h, e) = Pair(P("Sturdy"), P("Enhanced Sturdy"));
        Advance(sim, h);
        Assert.Contains(GfNames.ActivatedAndMoved, sim.Unit(h.Id).Conditions);
        Assert.Equal(1, BlockBonus(sim, e, h, "Enhanced Sturdy"));
    }
}
