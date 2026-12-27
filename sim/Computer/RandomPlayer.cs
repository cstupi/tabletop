using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Run;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Computer;

/// <summary>The simulator's random answers (AnswerPolicy, HandPlacement) as a player: any legal answer, each as likely as the next.</summary>
sealed class RandomPlayer(CompiledScenario game, Guid team, ulong seed)
{
    readonly AnswerPolicy _answers = new(new Chooser(seed));
    readonly Chooser _placing = HandPlacement.ChooserFor(seed);
    Guid? _picked;

    public Command? Decide(Projection p)
    {
        if (p.OpenAsks.Values.Where(a => a.Ask.Teams.Contains(team) && !a.Answers.ContainsKey(team)).MinBy(a => a.Ask.Id)?.Ask is { } ask)
        {
            var answer = _answers.Answer(ask, new PolicyView(p, game.Board, null, game.Info, game.Properties));
            _picked = answer is SelectedPieces { PieceIds: [var unit] } && p.Units.ContainsKey(unit) ? unit : null;
            return new AnswerAsk(ask.Id, answer, team);
        }
        return _picked is { } placing && HandPlacement.IntoZone(p, game, team, placing, _placing) is { Count: > 0 } moves ? new MoveModels(moves) : null;
    }
}
