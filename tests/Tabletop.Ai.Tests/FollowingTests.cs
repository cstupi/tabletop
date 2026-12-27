using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>When the AI owes the game something, read off the messages a client gets.</summary>
public class FollowingTests
{
    [Fact]
    public void It_owes_nothing_before_the_game_starts()
    {
        var player = new ComputerPlayer(ComputerLevel.Normal, 1);
        Assert.False(player.Owes);
        Assert.Null(player.Fallback());
        Assert.Null(player.Decide(TimeSpan.FromSeconds(1), default));
    }

    [Fact]
    public void It_owes_an_answer_to_its_own_question_until_it_is_answered()
    {
        var g = new TestGame();
        var ask = g.Open("confirm", new Confirmation());
        Assert.True(g.Player.Owes);
        Assert.Equal(ask.Id, Assert.IsType<AnswerAsk>(g.Player.Fallback()!.Command).AskId);
        g.Close(ask, new Confirmed());
        Assert.False(g.Player.Owes);
    }

    [Fact]
    public void It_owes_nothing_for_the_other_teams_question()
    {
        var g = new TestGame();
        g.Open("confirm", new Confirmation(), team: g.TheirTeam);
        Assert.False(g.Player.Owes);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void It_leaves_the_end_of_a_round_to_a_person(bool person, bool owes)
    {
        var g = new TestGame(person);
        g.Open(AskQuestions.EndRound, new Confirmation());
        Assert.Equal(owes, g.Player.Owes);
    }

    [Fact]
    public void It_answers_once_the_person_has_left()
    {
        var g = new TestGame();
        g.Open(AskQuestions.EndRound, new Confirmation());
        g.Player.Receive(new GameInfoMessage(g.Game with { Participants = [g.Game.Participants[0] with { Left = true }, g.Game.Participants[1]] }));
        Assert.True(g.Player.Owes);
    }

    [Fact]
    public void It_owes_the_placement_of_the_unit_it_picked()
    {
        var g = new TestGame(deploy: true);
        var unit = g.MyUnits[0];
        g.Close(g.Open(AskQuestions.Deploy, new PieceSelection([unit.Id], 1, 1)), new SelectedPieces([unit.Id]));
        Assert.True(g.Player.Owes);
        var moves = Assert.IsType<MoveModels>(g.Player.Fallback()!.Command).Moves;
        Assert.Equal(unit.Models.Select(m => m.Id).Order(), moves.Select(m => m.ModelId).Order());
        g.Play(new ModelsMoved(moves));
        Assert.False(g.Player.Owes);
    }

    [Fact]
    public void It_does_not_owe_the_other_teams_placement()
    {
        var g = new TestGame(deploy: true);
        var unit = g.TheirUnits[0];
        g.Close(g.Open(AskQuestions.Deploy, new PieceSelection([unit.Id], 1, 1), team: g.TheirTeam), new SelectedPieces([unit.Id]));
        Assert.False(g.Player.Owes);
    }

    [Fact]
    public void An_undo_takes_it_back_to_the_question()
    {
        var g = new TestGame(deploy: true);
        var unit = g.MyUnits[0];
        var ask = g.Open(AskQuestions.Deploy, new PieceSelection([unit.Id], 1, 1));
        var before = g.Seq;
        g.Close(ask, new SelectedPieces([unit.Id]));
        g.Stand(unit, 10, 40);
        Assert.False(g.Player.Owes);
        g.Play(new Undone(before));
        Assert.Equal(ask.Id, Assert.IsType<AnswerAsk>(g.Player.Fallback()!.Command).AskId);
    }

    [Fact]
    public void Events_it_has_already_had_change_nothing()
    {
        var g = new TestGame();
        var ask = g.Open("confirm", new Confirmation());
        g.Close(ask, new Confirmed());
        g.Player.Receive(new EventsMessage([new GameEvent(1, null, new AskOpened(ask), null)]));
        Assert.False(g.Player.Owes);
    }

    [Fact]
    public void It_owes_nothing_once_the_game_is_over()
    {
        var g = new TestGame();
        g.Open("confirm", new Confirmation());
        g.Play(new GameEnded("Over", [g.MyTeam]));
        Assert.False(g.Player.Owes);
    }
}
