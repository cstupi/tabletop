using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>Every event in words, with its actor. Presence never appears here because presence is never an event.</summary>
public static class LogText
{
    public static string Describe(GameEvent e, Names n)
    {
        var who = n.Participant(e.Actor);
        var text = e.Payload switch
        {
            ModelsMoved m => Moved(m, n),
            WoundsSet w => $"set {n.Model(w.ModelId)} to {w.Wounds} wound{(w.Wounds == 1 ? "" : "s")}",
            ConditionSet c => $"{(c.Present ? "marked" : "cleared")} {(c.Subject.Kind == SubjectKind.Unit ? n.Unit(c.Subject.Id) : n.Model(c.Subject.Id))} {c.Condition}",
            ActionRecorded a => $"recorded {a.Action} for {n.Unit(a.UnitId)}",
            ActionRecordCleared a => $"cleared {n.Unit(a.UnitId)}'s action record",
            GrantAdded g => $"granted {g.Grant.EntryName} to {n.Unit(g.UnitId)}",
            GrantRemoved g => $"removed a grant from {n.Unit(g.UnitId)}",
            SpellTokensSet s => $"set {n.Model(s.ModelId)} to {s.Tokens} spell token{(s.Tokens == 1 ? "" : "s")}",
            WoundsThisActivationSet w => $"set {n.Unit(w.UnitId)}'s wounds this activation to {w.Wounds}",
            ScoreSet s => $"set {n.Team(s.TeamId)}'s score to {s.Score}",
            MarkerMoved m => $"moved marker {n.Piece(m.MarkerId)}",
            RoundStarted r => $"started round {r.Round}",
            TurnStarted t => $"started {n.Team(t.TeamId)}'s turn",
            TurnEnded t => t.Passed ? $"passed for {n.Team(t.TeamId)}" : $"ended {n.Team(t.TeamId)}'s turn",
            PhaseStarted p => $"began {p.Phase}",
            SequenceStarted s => $"began {s.Sequence}{(s.Context.ActorUnitId is { } u ? $" with {n.Unit(u)}" : "")}",
            StepCompleted s => Step(s),
            SequenceFinished => "finished the sequence",
            SequenceAbandoned => "abandoned the sequence",
            AskOpened a => $"asked {string.Join(", ", a.Ask.Teams.Select(n.Team))}: {a.Ask.Prompt}",
            // "confirmed" is what a confirm gate and the round boundary's end_round Ask both are; the round_started line under it says which round began.
            AskAnswered a => a.Answer switch
            {
                Passed => $"passed for {n.Team(a.TeamId)}",
                Confirmed => $"confirmed for {n.Team(a.TeamId)}",
                // An unsealed answer is in hand, so it is in words: a takedown's pick has to name the model it picked (p.13).
                { } answer => $"answered for {n.Team(a.TeamId)}: {Answer(answer, n)}{Flag(a)}",
                null => $"answered for {n.Team(a.TeamId)}{Flag(a)}",   // withheld: a sealed Ask reveals at ask_closed
            },
            AskClosed a => a.Answers.Count == 0 ? "closed the question"
                : $"closed the question: {string.Join(", ", a.Answers.Select(x => $"{n.Team(x.TeamId)} {Answer(x.Answer, n)}"))}",   // a sealed Ask's reveal
            DiceRerolled d => $"rerolled {d.Replaced.Count} dice",
            DiceEdited d => $"set {d.Replaced.Count} dice by hand",
            Undone u => $"undid back to #{u.ToSeq}",
            RoundEnded r => $"ended round {r.Round}{(r.Changes.Count == 0 ? "" : $": {string.Join(", ", r.Changes.Select(c => RoundChange(c, n)))}")}",
            ObjectiveDestroyed r => $"destroyed {n.Marker(r.MarkerId)}",
            ObjectiveCarried o => PickedUp(o, n),
            ObjectiveDropped d => Dropped(d, n),
            ZonesSwapped => "the deployment zones changed sides",
            ObjectiveControlSet { TeamId: { } team } o => $"gave {n.Marker(o.MarkerId)} to {n.Team(team)}",   // a menu edit; inside round_ended the same change reads "took"
            ObjectiveControlSet o => $"made {n.Marker(o.MarkerId)} neutral",
            GameEnded g => $"Game ended: {Reason(g)}{Result(g.Winners, n)}",
            var other => other.GetType().Name,
        };
        var line = e.Payload is GameEnded ? text : $"{who} {text}";   // the end has no actor; the sim and viewer lines read "Game ended: …"
        return line + (e.Warning is null ? "" : $" — {e.Warning}");
    }

    /// <summary>A player's own edit (the menus, a hand move) as what changed, subject first: "War Talon Harpies set aside". The player is named
    /// only when it is another player than the reader (<see cref="Names.Other"/>).</summary>
    public static string HandEdit(GameEvent e, Names n)
    {
        var text = e.Payload switch
        {
            ModelsMoved m => HandMoved(m, n),
            WoundsSet w => $"{n.Model(w.ModelId)} set to {w.Wounds} wound{(w.Wounds == 1 ? "" : "s")}",
            ConditionSet c => Condition(c, n),
            ActionRecorded a => $"{n.Unit(a.UnitId)} recorded as {a.Action}",
            ActionRecordCleared a => $"{n.Unit(a.UnitId)}'s action record cleared",
            GrantAdded g => $"{n.Unit(g.UnitId)} granted {g.Grant.EntryName}",
            GrantRemoved g => $"{n.Unit(g.UnitId)} lost a grant",
            SpellTokensSet s => $"{n.Model(s.ModelId)} set to {s.Tokens} spell token{(s.Tokens == 1 ? "" : "s")}",
            WoundsThisActivationSet w => $"{n.Unit(w.UnitId)}'s wounds this activation set to {w.Wounds}",
            ScoreSet s => $"{n.Team(s.TeamId)}'s score set to {s.Score}",
            MarkerMoved m => $"{n.Piece(m.MarkerId)} moved",
            ObjectiveControlSet { TeamId: { } team } o => $"{n.Marker(o.MarkerId)} given to {n.Team(team)}",
            ObjectiveControlSet o => $"{n.Marker(o.MarkerId)} made neutral",
            var other => EventKinds.Of((StateChange)other),
        };
        text = char.ToUpperInvariant(text[0]) + text[1..];
        if (n.Other(e.Actor) is { } who) text += $" · by {who}";
        return text + (e.Warning is null ? "" : $" — {e.Warning}");
    }

    static string Condition(ConditionSet c, Names n)
    {
        var subject = c.Subject.Kind == SubjectKind.Unit ? n.Unit(c.Subject.Id) : n.Model(c.Subject.Id);
        var word = c.Condition.Replace('-', ' ');
        return c.Present ? $"{subject} {word}" : c.Condition == "set-aside" ? $"{subject} returned to deployment" : $"{subject} no longer {word}";
    }

    static string HandMoved(ModelsMoved m, Names n)
    {
        var first = m.Moves[0];
        var unit = n.UnitOfModel(first.ModelId) is { } unitId ? n.Unit(unitId) : Names.Short(first.ModelId);
        return (first.From, first.To) switch
        {
            (OnTable a, OnTable b) => $"{unit} moved {a.Placement.Position.Horizontal.DistanceTo(b.Placement.Position.Horizontal):0.0}\"",
            (OnShelf, OnTable) => $"{unit} deployed",
            (Inside i, OnTable) => $"{unit} taken out of {n.Piece(i.ContainerId)}",
            (_, OnShelf) => $"{unit} moved to the shelf",
            (_, Inside i) => $"{unit} put inside {n.Piece(i.ContainerId)}",
            _ => $"{unit} moved",
        };
    }

    /// <summary>The reason, its closing full stop dropped when a result follows it ("… Markers held: Team 1: 0, Team 2: 0; tied between …").</summary>
    static string Reason(GameEnded g) => g.Winners.Count == 0 ? g.Reason : g.Reason.TrimEnd('.');

    /// <summary>One winner, a tie, or nothing when the ruleset recorded no result.</summary>
    static string Result(IReadOnlyList<Guid> winners, Names n) => winners.Count switch
    {
        0 => "",
        1 => $"; {n.Team(winners[0])} won",
        _ => $"; tied between {string.Join(", ", winners.Select(n.Team))}",
    };

    static string PickedUp(ObjectiveCarried c, Names n) => $"{n.Unit(c.UnitId)} picked up {n.Marker(c.MarkerId)}";
    static string Dropped(ObjectiveDropped d, Names n) => $"{n.Marker(d.MarkerId)} was dropped";

    /// <summary>A round end's change in words: objective control, a marker destroyed, the VP it paid; anything else reads by its kind.</summary>
    public static string RoundChange(StateChange c, Names n) => c switch
    {
        ObjectiveControlSet { TeamId: { } team } o => $"{n.Team(team)} took {n.Marker(o.MarkerId)}",
        ObjectiveControlSet o => $"{n.Marker(o.MarkerId)} became neutral",
        ObjectiveDestroyed r => $"{n.Marker(r.MarkerId)} was destroyed",
        ObjectiveCarried o => PickedUp(o, n),
        ObjectiveDropped d => Dropped(d, n),
        ScoreSet { Gained: { } gained } s => $"{n.Team(s.TeamId)} scored {gained} VP ({s.Score} in all)",
        _ => EventKinds.Of(c),
    };

    static string Moved(ModelsMoved m, Names n)
    {
        var first = m.Moves[0];
        var unit = n.UnitOfModel(first.ModelId) is { } unitId ? n.Unit(unitId) : Names.Short(first.ModelId);
        return (first.From, first.To) switch
        {
            (OnTable a, OnTable b) => $"moved {unit} {a.Placement.Position.Horizontal.DistanceTo(b.Placement.Position.Horizontal):0.0}\"{(m.Rule is { } rule ? $" by {rule}" : "")}",
            (OnShelf, OnTable) => $"deployed {unit}",
            (Inside i, OnTable) => $"took {unit} out of {n.Piece(i.ContainerId)}",
            (_, OnShelf) => $"moved {unit} to the shelf",
            (_, Inside i) => $"put {unit} inside {n.Piece(i.ContainerId)}",
            _ => $"moved {unit}",
        };
    }
    /// <summary>
    /// An answer in words. A sealed Ask's answers reach the client only inside <c>ask_closed</c>, which is the reveal.
    /// Names is taken because two answers have to name pieces (p.13 and p.14): a one-piece selection is
    /// a Takedown's chosen model, and a token spend is a count per model rather than one number.
    /// </summary>
    static string Flag(AskAnswered a) => a.Breach is not null ? $" (breaks {a.Breach})" : a.OutsideLegalSet ? " (outside the legal set)" : "";

    public static string Answer(AskAnswer a, Names n) => a switch
    {
        Chosen c => $"chose {c.OptionId}",
        SelectedPieces { PieceIds.Count: 1 } s => $"picked {n.Piece(s.PieceIds[0])}",
        SelectedPieces s => $"picked {s.PieceIds.Count} piece{(s.PieceIds.Count == 1 ? "" : "s")}",
        Allocated al => $"allocated {al.Counts.Values.Sum()}",
        Assigned => "assigned targets",
        Destinations d => $"moved {d.Moves.Count} model{(d.Moves.Count == 1 ? "" : "s")}",
        TokensSpent t => $"spent {t.Counts.Values.Sum()} token{(t.Counts.Values.Sum() == 1 ? "" : "s")} ({Parts(t.Counts, n)})",
        MarkerPlaced => "placed the marker",
        Confirmed => "confirmed",
        Passed => "passed",
        _ => "answered",
    };

    /// <summary>Which model gave what, ordered by the name so the words do not depend on a dictionary's order.</summary>
    static string Parts(IReadOnlyDictionary<Guid, int> counts, Names n) =>
        string.Join(", ", counts.Where(kv => kv.Value > 0).Select(kv => $"{n.Piece(kv.Key)} {kv.Value}").Order(StringComparer.Ordinal));

    static string Step(StepCompleted s)
    {
        if (s.Rolls.Count == 0) return $"completed {s.Step}";
        var dice = s.Rolls.SelectMany(r => r.Dice).ToList();
        return $"completed {s.Step}: {dice.Count(d => d.Success)} of {dice.Count} succeeded";
    }

    /// <summary>What clicking the entry highlights on the table.</summary>
    public static IReadOnlyList<Guid> Touched(GameEvent e) => e.Payload switch
    {
        ModelsMoved m => m.Moves.Select(x => x.ModelId).ToList(),
        WoundsSet w => [w.ModelId], SpellTokensSet s => [s.ModelId],
        ConditionSet c => [c.Subject.Id], ActionRecorded a => [a.UnitId], ActionRecordCleared a => [a.UnitId],
        GrantAdded g => [g.UnitId], GrantRemoved g => [g.UnitId], WoundsThisActivationSet w => [w.UnitId],
        MarkerMoved m => [m.MarkerId], ObjectiveCarried o => [o.UnitId], ObjectiveDropped d => [d.MarkerId],
        SequenceStarted s => new[] { s.Context.ActorUnitId }.Where(x => x is not null).Select(x => x!.Value).Concat(s.Context.TargetUnitIds).ToList(),
        StepCompleted s => s.Changes.SelectMany(c => Touched(new GameEvent(0, null, c, null))).ToList(),
        AskOpened a => a.Ask.Legal is Options o ? o.Choices.SelectMany(c => c.Pieces).Distinct().ToList() : a.Ask.Legal is PieceSelection p ? p.Eligible : [],
        // An answer names pieces too: the model a Takedown picked, and the models a team spent its tokens from (p.14).
        AskAnswered a => a.Answer is null ? [] : AnswerPieces(a.Answer),
        AskClosed a => a.Answers.SelectMany(x => AnswerPieces(x.Answer)).Distinct().ToList(),
        _ => [],
    };

    static IReadOnlyList<Guid> AnswerPieces(AskAnswer a) => a switch
    {
        SelectedPieces s => s.PieceIds,
        Allocated al => al.Counts.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList(),
        TokensSpent t => t.Counts.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList(),
        Assigned a2 => a2.Targets.Values.Distinct().ToList(),
        Destinations d => d.Moves.Select(m => m.ModelId).ToList(),
        _ => [],
    };
}
