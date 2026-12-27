using Tabletop.Ai.Thinking;
using Tabletop.Protocol;

namespace Tabletop.Ai;

/// <summary>What the AI owes the game: an open question to its team, or the placing of a unit it picked at a deploy question.</summary>
abstract record Owed;
sealed record OwedAnswer(Ask Ask) : Owed;
sealed record OwedPlacement(Guid Unit, string Question, PieceSelection Pick) : Owed;

/// <summary>The game as the messages tell it: the board, the events applied to it, and the server's latest facts.</summary>
sealed class Following
{
    static readonly HashSet<string> Deploying = [AskQuestions.Deploy, AskQuestions.DeployScouts, AskQuestions.DeployAmbusher, AskQuestions.DeployReinforcement];

    Welcome? _welcome;
    GameInfo? _game;
    Board? _board;
    EventApplier? _applier;
    ModelFacts? _facts;
    Rulebook _rules = new();
    long _seen;
    (long Seq, OwedPlacement? Placement) _placement = (-1, null);

    public void Receive(SocketMessage message)
    {
        switch (message)
        {
            case Welcome w: _welcome = w; _game = w.Game; _applier = null; _board = null; _facts = null; break;
            case RulesOptionsMessage r when _welcome is { } w: _welcome = w with { Zones = r.Zones, MarkerRange = r.MarkerRange, Coherency = r.Coherency }; break;
            case GameInfoMessage g: _game = g.Game; break;
            case BoardMessage b when _game is { } game:
                (_board, _applier, _seen, _placement) = (b.Board, new EventApplier(b.Board, game), 0, (-1, null));
                _rules = new Rulebook(b.Board.Armies.SelectMany(a => a.Snapshot.Units));
                break;
            case EventsMessage e when _applier is { } applier:
                foreach (var x in e.Events) if (x.Seq > _seen) { _seen = x.Seq; applier.Apply(x); }
                break;
            case ModelFacts f: _facts = f; break;
        }
    }

    /// <summary>The name of the army it brought.</summary>
    public string? Army => _board?.Armies.FirstOrDefault(a => a.ParticipantId == _welcome?.ParticipantId)?.Snapshot.Name;

    Participant? Me => _game?.Participants.FirstOrDefault(p => p.Id == _welcome?.ParticipantId);

    /// <summary>A person still holds a seat on some team: what ends a round or a game is theirs to say.</summary>
    bool Person => _game!.Participants.Any(p => p.Id != _welcome!.ParticipantId && p.TeamId is not null && p.AccountId is not null && !p.Left);

    public Owed? Owed()
    {
        if (_applier is not { Projection: { Ended: null } p } || Me?.TeamId is not { } team) return null;
        var ask = p.OpenAsks.Values.Where(a => a.Ask.Teams.Contains(team) && !a.Answers.ContainsKey(team) && !(a.Ask.Question == AskQuestions.EndRound && Person))
            .MinBy(a => a.Ask.Id)?.Ask;
        return ask is not null ? new OwedAnswer(ask) : Placement(p, team);
    }

    /// <summary>The unit picked at the latest question, when that was my deploy question and models of it are still off the table. A later question or
    /// the turn's end takes it back.</summary>
    OwedPlacement? Placement(Projection p, Guid team)
    {
        if (_placement.Seq != p.LastSeq) _placement = (p.LastSeq, Find(p, team));
        return _placement.Placement;

        OwedPlacement? Find(Projection p, Guid team)
        {
            if (p.OpenAsks.Count > 0) return null;
            var live = EventApplier.EffectiveLog(_applier!.Log);
            for (var i = live.Count - 1; i >= 0; i--)
                switch (live[i].Payload)
                {
                    case TurnEnded or AskOpened: return null;
                    case AskClosed closed:
                        var ask = live.Take(i).Select(e => e.Payload).OfType<AskOpened>().LastOrDefault(o => o.Ask.Id == closed.AskId)?.Ask;
                        return ask is { Legal: PieceSelection pick } && Deploying.Contains(ask.Question)
                            && closed.Answers.FirstOrDefault(a => a.TeamId == team)?.Answer is SelectedPieces { PieceIds: [var unit] }
                            && p.Models.Values.Any(m => m.UnitId == unit && m.Location is OnShelf) ? new OwedPlacement(unit, ask.Question, pick) : null;
                }
            return null;
        }
    }

    public Situation Position(Owed owed) => Situation.Of(owed, _applier!.Projection, _game!, _welcome!, _facts, _rules, Person);
}
