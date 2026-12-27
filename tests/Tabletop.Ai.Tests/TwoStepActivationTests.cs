using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>A unit with a choice to make as it activates is offered `Activate` alone; the choice, then its action, are asked after.</summary>
public class TwoStepActivationTests
{
    static TestGame Game()
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[1], 34, 11); g.Stand(g.TheirUnits[1], 34, 30);
        g.Facts();
        g.Play(new RoundStarted(2, [g.MyTeam, g.TheirTeam], []));
        return g;
    }

    [Fact]
    public void Opens_the_activation_with_the_option_offered_and_gives_no_reason_yet()
    {
        var g = Game(); var unit = g.MyUnits[1].Id;
        g.Open(AskQuestions.Activate, new Options([new AskOption($"{unit:N}/Activate", "Activate", [unit])]));
        var move = g.Player.Decide(TimeSpan.FromSeconds(10), default)!;
        Assert.Equal($"{unit:N}/Activate", Assert.IsType<Chosen>(Assert.IsType<AnswerAsk>(move.Command).Answer).OptionId);
        Assert.Null(move.Reason);
    }

    [Fact]
    public void Takes_an_effect_it_is_offered()
    {
        var g = Game();
        g.Open("choose_effect", new Options([new AskOption("one", "AP(+1)", []), new AskOption("two", "+1 to hit", [])]), pass: true);
        Assert.Equal("one", Assert.IsType<Chosen>(Assert.IsType<AnswerAsk>(g.Player.Decide(TimeSpan.FromSeconds(1), default)!.Command).Answer).OptionId);
    }
}
