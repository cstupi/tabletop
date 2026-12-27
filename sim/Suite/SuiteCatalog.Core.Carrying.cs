using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Sim.Suite;

/// <summary>Relic Hunt and Capture &amp; Hold: the scorings whose markers are carried (scoring spec → Carried markers).</summary>
internal static partial class CoreGames
{
    public static TestGame ScoringRelicHunt() => Carrying("core-scoring-relic-hunt", "relic_hunt");
    public static TestGame ScoringCaptureAndHold() => Carrying("core-scoring-capture-and-hold", "capture_and_hold");

    static TestGame Carrying(string name, string scoring) => Game(name, Sides(name, scoring)
        .Army("Red", 4, 3, weapons: [Rifle(2), HandWeapon()])
        .Army("Blue", 4, 3, weapons: [Rifle(2), HandWeapon()])
        .Marker(MarkerKind.Objective, new Point3(12, 18, 0), label: "West")
        .Marker(MarkerKind.Objective, new Point3(24, 18, 0), label: "Centre")
        .Marker(MarkerKind.Objective, new Point3(36, 18, 0), label: "East").Build(),
    [
        Check("3.5.1 p.26, 3.6.0 p.25: each round end pays the VP its markers earn, and the game goes to the side the scoring names", log => Recount(log, scoring)),
        Check("3.5.1 p.25, 3.6.0 p.24: a seized marker is carried, and a carrier that is Shaken or destroyed drops it at once, placed by the opponent", Carriers),
        FinalRound(Enforcement.Strict),
    ]);

    /// <summary>Walks the log: who carries what, and that nothing but the drop itself comes between a carrier's fall and its drop.</summary>
    static string? Carriers(CoreLog log)
    {
        var carried = new Dictionary<Guid, Guid>(); var shaken = new HashSet<Guid>(); var gone = new HashSet<Guid>();
        var modelsOf = log.Run.Final.Models.Values.GroupBy(m => m.UnitId).ToDictionary(g => g.Key, g => g.Select(m => m.Id).ToList());
        var pickedUp = 0; Guid? owed = null;
        foreach (var e in log.Events.Select(e => e.Payload))
        {
            if (owed is { } late && e is not (SequenceFinished or AskAnswered or AskClosed or AskOpened { Ask.Legal: MarkerPlacement } or StepCompleted { Step: "drop" } or SequenceStarted { Sequence: "drop-marker" }))
                return $"{EventKinds.Of(e)} came before {log.Run.Final.Units[late].Definition.Name} dropped its marker";
            if (owed is { } unit && e is AskOpened { Ask.Legal: MarkerPlacement } open && open.Ask.Teams.Contains(log.TeamOf(unit)!.Value)) return "a team placed the marker its own unit dropped";
            IReadOnlyList<StateChange> changes = e switch { StepCompleted s => s.Changes, RoundEnded r => r.Changes, RoundStarted r => r.Changes, TurnEnded t => t.Changes, StateChange one => [one], _ => [] };
            foreach (var c in changes)
                switch (c)
                {
                    case ObjectiveCarried up:
                        if (!carried.TryAdd(up.MarkerId, up.UnitId)) return "a carried marker was picked up again";
                        if (shaken.Contains(up.UnitId)) return "a Shaken unit picked a marker up";
                        pickedUp++; break;
                    case ObjectiveDropped down: if (!carried.Remove(down.MarkerId)) return "a marker nobody carried was dropped"; break;
                    case ConditionSet { Condition: "shaken" } set: if (set.Present) shaken.Add(set.Subject.Id); else shaken.Remove(set.Subject.Id); break;
                    case ModelsMoved moved: foreach (var m in moved.Moves) if (m.To is OnShelf) gone.Add(m.ModelId); else gone.Remove(m.ModelId); break;
                }
            owed = carried.Values.Where(u => shaken.Contains(u) || modelsOf[u].All(gone.Contains)).Select(u => (Guid?)u).FirstOrDefault();
        }
        return owed is not null ? "the game ended with a drop owed" : pickedUp == 0 ? "no marker was carried in the game" : null;
    }
}
