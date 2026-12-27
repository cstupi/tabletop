using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>An undo past an activation takes its plan with it; what is asked next is answered in the light of the position alone.</summary>
public class UndonePlanTests
{
    [Theory]
    [InlineData(false), InlineData(true)]
    public void An_undone_plan_picks_no_charge_target(bool undone)
    {
        var g = new TestGame();
        var (unit, near, dearest) = (g.MyUnits[1], g.TheirUnits[1], g.TheirUnits.MaxBy(u => u.Points)!);
        g.Stand(unit, 30, 14); g.Stand(near, 30, 22); g.Stand(dearest, 5, 45);
        g.Facts();
        g.Play(new RoundStarted(2, [g.MyTeam, g.TheirTeam], []));
        var before = g.Seq;
        var activate = g.Open(AskQuestions.Activate, new Options([new AskOption($"{unit.Id:N}/Charge", "Charge", [unit.Id])]));
        g.Player.Decide(TimeSpan.FromSeconds(10), default);
        if (undone) g.Play(new Undone(before)); else g.Close(activate, new Chosen($"{unit.Id:N}/Charge"));
        g.Open("charge_target", new PieceSelection([near.Id, dearest.Id], 1, 1));
        var picked = Assert.IsType<SelectedPieces>(Assert.IsType<AnswerAsk>(g.Player.Decide(TimeSpan.FromSeconds(1), default)!.Command).Answer).PieceIds.Single();
        Assert.Equal(undone ? dearest.Id : near.Id, picked);
    }
}
