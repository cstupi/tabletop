using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// opr-sequences.md → Dice edits, for the AoF army-book rules that decide from a face (army-books spec → G): Bloodthirsty Fighter's offer counts the
/// raw 1s to block as they stand, and Reckless Piercing's roll sets its condition from the die as it stands. Every game here runs with the wait
/// setting on, so an edit lands at the gate after the rolling step and turns the decision.
/// </summary>
public class GfAofFaceEditTests
{
    static Sim Game(Unit mine, Unit theirs, double x1, double x2, params int[] dice) =>
        new(State([mine], [theirs], x1: x1, x2: x2, waits: true).Under(RuleSets.Aof36.Id), GrimdarkFutureRules.Aof36, TestProperties.CoreAof, new ScriptedDice(dice));

    static Ask? Gate(Sim sim) => sim.State.Projection.OpenAsks.Values.Select(a => a.Ask).FirstOrDefault(a => a.Question == AskQuestions.Confirm);

    static void Pass(Sim sim) => sim.Answer(Gate(sim)!.Teams[0], new Confirmed());

    static void PassAll(Sim sim) { for (var i = 0; i < 40 && Gate(sim) is not null; i++) Pass(sim); }

    static void Edit(Sim sim, string step, string roll, params int[] faces)
    {
        var record = sim.Steps(step).SelectMany(s => s.Rolls).Last(r => r.Roll == roll);
        var frame = sim.State.Projection.Stack.Single(f => f.Steps.Any(s => s.Rolls.Any(r => r.Id == record.Id))).Id;
        Assert.IsType<Tabletop.Engine.Dispatch.Applied>(sim.Dispatch(new SetDice(frame, record.Id, faces.Select((f, i) => new DieValue(i, f)).ToList()), Samples.P1, Samples.Team1));
    }

    /// <summary>A lone Bloodthirsty Fighter strikes a Tough(20) target with three attacks, every hit landing, up to the gate after roll-to-block.</summary>
    static Sim Blocked(params int[] blocks)
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Bloodthirsty Fighter")], Melee("Axe", 3, P(GfNames.Hazardous)));
        var t = Unit("T", "4+", "4+", [], 1, [P(GfNames.Tough, 20)]);
        var sim = Game(a, t, -1, 1, [6, 6, 6, .. blocks, 5, 5, 5, 5, 5, 5]);
        sim.Start(GfNames.AttackSequence, new SequenceContext(a.Id, [t.Id], [.. a.Models.SelectMany(m => m.Weapons.Select(w => w.Id))], GfNames.Charge));
        for (var i = 0; i < 20 && sim.Steps("roll-to-block").Count == 0; i++) Pass(sim);
        Assert.Single(sim.Steps("roll-to-block"));
        Assert.NotNull(Gate(sim));
        return sim;
    }

    [Fact]
    public void Blocks_edited_to_ones_offer_Bloodthirsty_attacks()
    {
        var sim = Blocked(5, 5, 5);
        Edit(sim, "roll-to-block", GfNames.DefenseRoll, 1, 1, 5);
        PassAll(sim);
        Assert.Equal("Bloodthirsty Fighter: roll 2 extra attacks?", sim.State.Projection.OpenAsks.Values.Single(a => a.Ask.Question == GfNames.ExtraAttacks).Ask.Prompt);
    }

    [Fact]
    public void Ones_edited_away_offer_nothing()
    {
        var sim = Blocked(1, 1, 5);
        Edit(sim, "roll-to-block", GfNames.DefenseRoll, 5, 5, 5);
        PassAll(sim);
        Assert.DoesNotContain(sim.Emitted.OfType<AskOpened>(), o => o.Ask.Question == GfNames.ExtraAttacks);
    }

    /// <summary>A Reckless Piercing unit Holds; its team answers Yes and the die is edited at the gate after the roll.</summary>
    static (Sim Sim, Unit R) Reckless(int rolled, int edited)
    {
        var r = Unit("R", "4+", "4+", [], 1, [P("Reckless Piercing")], Gun("Rifle", "24\"", 1));
        var e = Unit("E", "4+", "4+", [], 1, []);
        var sim = Game(r, e, -6, 6, [rolled, .. Enumerable.Repeat(5, 20)]);
        sim.Append([new ActionRecorded(r.Id, GfNames.Hold)]);
        sim.Start(GfNames.HoldSeq, new SequenceContext(r.Id, [], [], GfNames.Hold));
        for (var i = 0; i < 10 && sim.AskForOrNull(Samples.Team1) is not { Question: GfAttack.UseRule }; i++) Pass(sim);
        sim.Answer(Samples.Team1, new Chosen("yes"));
        Assert.Single(sim.Steps("activation-start").SelectMany(s => s.Rolls), x => x.Roll == "Reckless Piercing");
        Edit(sim, "activation-start", "Reckless Piercing", edited);
        PassAll(sim);
        return (sim, r);
    }

    [Theory]
    [InlineData(5, 1, "reckless piercing failed", "reckless piercing")]
    [InlineData(1, 2, "reckless piercing", "reckless piercing failed")]
    public void Reckless_Piercing_reads_its_die_as_it_stands(int rolled, int edited, string set, string unset)
    {
        var (sim, r) = Reckless(rolled, edited);
        Assert.Contains(set, sim.Unit(r.Id).Conditions);
        Assert.DoesNotContain(unset, sim.Unit(r.Id).Conditions);
    }

    /// <summary>A Retreating Strike(2) unit of three charges a Tough(20) model on dice of one face; every Ask answered (strike back, the strike's target)
    /// and the gate after the strike's roll used to edit its six dice.</summary>
    static (Sim Sim, Unit D) Struck(int face, int[] edited)
    {
        var c = Unit("C", "4+", "4+", [], 3, [P(GfNames.RetreatingStrike, 2), P(GfNames.Tough, 12)], Melee("Claws", 1));
        var d = Unit("D", "4+", "4+", [], 1, [P(GfNames.Tough, 20)], Melee("Spear", 1));
        var sim = Game(c, d, -3, 0, [.. Enumerable.Repeat(face, 200)]);
        sim.Start(GfNames.Melee, new SequenceContext(c.Id, [d.Id], [.. c.Models.SelectMany(m => m.Weapons.Select(w => w.Id))], GfNames.Charge));
        var done = false;
        for (var i = 0; i < 200; i++)
        {
            if (!done && Gate(sim) is not null && sim.Steps("roll").SelectMany(s => s.Rolls).Any(r => r.Roll == GfNames.RetreatingStrike))
            {
                Edit(sim, "roll", GfNames.RetreatingStrike, edited);
                done = true;
            }
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
            if (open is null) break;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            sim.Answer(team, open.Ask switch
            {
                { Question: AskQuestions.Confirm } => new Confirmed(),
                { Question: "strike_back" } => new Chosen("strike"),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { AllowPass: true } => new Passed(),
                { Legal: Options o } => new Chosen(o.Choices.Any(x => x.Id == "pass") ? "pass" : o.Choices[0].Id),
                _ => new Passed(),
            });
        }
        Assert.True(done);
        return (sim, d);
    }

    [Theory]
    [InlineData(5, new[] { 6, 6, 1, 1, 1, 1 }, 2)]
    [InlineData(6, new[] { 6, 1, 1, 1, 1, 1 }, 1)]
    public void Retreating_Strike_wounds_on_its_dice_as_they_stand(int face, int[] edited, int wounds)
    {
        var (sim, d) = Struck(face, edited);
        Assert.Equal(wounds, sim.Model(d.Models[0].Id).Wounds);
    }
}
