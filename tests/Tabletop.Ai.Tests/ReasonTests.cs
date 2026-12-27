using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

public class ReasonTests
{
    static readonly Marker M = new(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(36, 24, 0), new Yaw(0), 1.5, null, VisualRef.OfBuiltin("objective"));

    [Fact]
    public void Names_the_objective_and_who_holds_it()
    {
        var g = new TestGame(markers: [M]);
        g.Stand(g.MyUnits[1], 34, 11); g.Stand(g.TheirUnits[3], 4, 46);
        g.Facts();
        g.Play(new RoundStarted(2, [g.MyTeam, g.TheirTeam], []));
        g.Open(AskQuestions.Activate, new Options(TestGame.Offers([g.MyUnits[1]])));
        var move = g.Player.Decide(TimeSpan.FromSeconds(10), default)!;
        Assert.True(move.Activation);
        Assert.Equal("Battle Brothers rush to objective 1: nobody holds it", move.Reason);
        Assert.Equal($"{g.MyUnits[1].Id:N}/Rush", Assert.IsType<Chosen>(Assert.IsType<AnswerAsk>(move.Command).Answer).OptionId);
    }

    [Theory]
    [InlineData("Advance", Aim.Take, "Battle Brothers advance to objective 1 (nobody holds it) and shoot {0}")]
    [InlineData("Advance", Aim.Approach, "Battle Brothers advance toward objective 1 (nobody holds it) and shoot {0}")]
    [InlineData("Hold", Aim.Hold, "Battle Brothers stay at objective 1 to keep it and shoot {0}")]
    public void The_objectives_reason_stands_with_the_objective_not_the_target(string action, object aim, string expected)
    {
        var g = new TestGame(markers: [M]);
        g.Stand(g.MyUnits[1], 34, 11); g.Stand(g.TheirUnits[1], 20, 22);
        g.Facts();
        var battle = g.Table(); var (u, target) = (battle.Force(g.MyUnits[1].Id), battle.Force(g.TheirUnits[1].Id));
        var name = target.View.Definition.Name.Split(" (")[0];
        Assert.Equal(string.Format(expected, name), Reasons.Of(battle, new Plan(u, action, u.Lead.At, u.Places, target, 0, (Aim)aim, M.Id, null)));
    }

    [Fact]
    public void Every_reason_is_one_short_line_with_no_number_but_an_objectives()
    {
        var g = new TestGame(markers: [M]);
        g.Stand(g.MyUnits[1], 34, 11); g.Stand(g.MyUnits[2], 20, 11); g.Stand(g.MyUnits[3], 50, 11); g.Stand(g.TheirUnits[3], 34, 30); g.Stand(g.TheirUnits[1], 20, 22);
        g.Facts();
        g.Play(new RoundStarted(2, [g.MyTeam, g.TheirTeam], []));
        var battle = g.Table();
        foreach (var action in new[] { "Hold", "Advance", "Rush", "Charge", "Idle" })
            foreach (var aim in Enum.GetValues<Aim>())
                foreach (var target in new[] { null, battle.Force(g.TheirUnits[1].Id) })
                {
                    var u = battle.Force(g.MyUnits[1].Id);
                    var line = Reasons.Of(battle, new Plan(u, action, u.Lead.At, u.Places, target, 0, aim, M.Id, battle.Force(g.MyUnits[2].Id)));
                    Assert.InRange(line.Length, 10, 160);
                    Assert.DoesNotContain('\n', line);
                    Assert.DoesNotMatch("[0-9]", line.Replace("objective 1", ""));
                }
    }

    [Fact]
    public void Falling_back_and_closing_in_say_so()
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[1], 34, 20); g.Stand(g.TheirUnits[1], 34, 30);
        g.Facts();
        var battle = g.Table(); var (u, enemy) = (battle.Force(g.MyUnits[1].Id), battle.Force(g.TheirUnits[1].Id));
        var back = u.Lead.At + new Point2(0, -5);
        var name = enemy.View.Definition.Name.Split(" (")[0];
        Assert.Equal($"Battle Brothers fall back and shoot {name}", Reasons.Of(battle, new Plan(u, "Advance", back, u.Shifted(back), enemy, 0, Aim.Kill)));
        Assert.Equal($"Battle Brothers rush toward {name}: to attack them next round", Reasons.Of(battle, new Plan(u, "Rush", u.Lead.At, u.Places, null, 0, Aim.Close, For: enemy)));
    }
}
