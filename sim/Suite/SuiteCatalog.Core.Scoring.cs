using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Suite;

/// <summary>
/// Core games: one per scoring that is not the default (scoring spec). Each check counts every round end's VP again from the control and the
/// markers the log itself records, so it holds whatever the seed plays. The rule text is 3.5.1 p.26 and 3.6.0 p.25.
/// </summary>
internal static partial class CoreGames
{
    public static TestGame ScoringProgressive() => Contested("core-scoring-progressive", "progressive");
    public static TestGame ScoringDomination() => Contested("core-scoring-domination", "domination");

    static TestGame Contested(string name, string scoring) => Scored(name, scoring, Fought(name, scoring)
        .Marker(MarkerKind.Objective, new Point3(12, 18, 0), label: "West")
        .Marker(MarkerKind.Objective, new Point3(24, 18, 0), label: "Centre")
        .Marker(MarkerKind.Objective, new Point3(36, 18, 0), label: "East"));

    public static TestGame ScoringMoshPit() => Scored("core-scoring-mosh-pit", "mosh_pit", RedAlone("core-scoring-mosh-pit", "mosh_pit")
        .Marker(MarkerKind.Objective, new Point3(24, 18, 0), label: "Centre"));

    public static TestGame ScoringSabotage() => Owned("core-scoring-sabotage", "sabotage");
    public static TestGame ScoringDemolition() => Owned("core-scoring-demolition", "demolition");

    /// <summary>A marker in front of each side's zone: Red walks onto its own and then, holding it, onto Blue's (ObjectiveGoal.Nearest).</summary>
    static TestGame Owned(string name, string scoring) => Scored(name, scoring, RedAlone(name, scoring)
        .Marker(MarkerKind.Objective, new Point3(24, 23, 0), label: "Red's")
        .Marker(MarkerKind.Objective, new Point3(24, 13, 0), label: "Blue's"));

    /// <summary>Red always Rushes and Blue is one model that Holds in its corner, so nobody shoots, charges or contests on any seed.</summary>
    static ScenarioBuilder RedAlone(string name, string scoring) => Sides(name, scoring)
        .Army("Red", 4, 3, weapons: [HandWeapon()])
        .Army("Blue", 1, 1, weapons: [HandWeapon()], anchors: new Dictionary<int, Point2> { [1] = new(2, 2) })
        .Scripted(AnswerScript.Build().Match(AskQuestions.Activate, (ask, _) =>
            AskPicks.Option(ask, c => c.Label.EndsWith(c.Label.StartsWith("Blue") ? ": Hold" : ": Rush"))).Build());

    static ScenarioBuilder Fought(string name, string scoring) => Sides(name, scoring)
        .Army("Red", 4, 3, weapons: [Rifle(), HandWeapon()])
        .Army("Blue", 2, 3, weapons: [Rifle(), HandWeapon()]);

    static ScenarioBuilder Sides(string name, string scoring) => new ScenarioBuilder(name, seed: 1)
        .RoundCap(5).Table(48, 36)
        .Options(new Dictionary<string, string> { ["scoring"] = scoring })
        .Seeking(ObjectiveGoal.Nearest);

    static TestGame Scored(string name, string scoring, ScenarioBuilder scenario) => Game(name, scenario.Build(),
    [
        Check("3.5.1 p.26, 3.6.0 p.25: each round end pays the VP its markers earn, and the game goes to the side the scoring names", log => Recount(log, scoring)),
        FinalRound(Enforcement.Strict),
    ]);

    static string? Recount(CoreLog log, string scoring)
    {
        var byRound = log.Run.Game.Edition != RuleSets.Gf351.Id;
        Guid TeamOf(string army) => log.TeamOf(UnitNamed(log, $"{army} unit 1"))!.Value;
        var (red, blue) = (TeamOf("Red"), TeamOf("Blue"));
        Guid Other(Guid team) => team == red ? blue : red;
        var markers = log.Run.Final.Board.Table.Markers.ToDictionary(m => m.Label!, m => m.Id);
        var control = new Dictionary<Guid, Guid>(); var first = new Dictionary<Guid, Guid>(); var gone = new HashSet<Guid>();
        var vp = new Dictionary<Guid, int> { [red] = 0, [blue] = 0 };
        Guid Mine(Guid team) => markers[team == red ? "Red's" : "Blue's"];
        foreach (var r in log.Events.Select(e => e.Payload).OfType<RoundStarted>().Select(e => e.Round).Where(n => n > 0))
        {
            // A marker several units seize goes to one of them just before the round end's own event (pick-up).
            var picked = log.Events.Select(e => e.Payload).SkipWhile(e => e is not RoundStarted s || s.Round != r).Skip(1).TakeWhile(e => e is not RoundStarted)
                .OfType<StepCompleted>().Where(s => s.Step == "pick-up").SelectMany(s => s.Changes);
            List<StateChange> changes = [.. picked, .. log.Events.Select(e => e.Payload).OfType<RoundEnded>().SingleOrDefault(e => e.Round == r)?.Changes ?? []];
            var before = gone.ToHashSet();
            foreach (var c in changes)
            {
                if (c is ObjectiveControlSet set)
                    if (set.TeamId is { } to) { control[set.MarkerId] = to; first.TryAdd(set.MarkerId, to); } else control.Remove(set.MarkerId);
                if (c is ObjectiveDestroyed m) { gone.Add(m.MarkerId); control.Remove(m.MarkerId); }
            }
            var x = byRound ? r : 1;
            foreach (var team in new[] { red, blue })
            {
                var (held, theirs) = (control.Values.Count(t => t == team), control.Values.Count(t => t == Other(team)));
                var gain = scoring switch
                {
                    "progressive" or "capture_and_hold" => held * x + (!byRound && r == 4 && held > theirs ? 1 : 0),
                    "domination" => held + (held > theirs ? 1 : 0),
                    "mosh_pit" => (held + first.Values.Count(t => t == team)) * x,
                    "demolition" => (gone.Contains(Mine(team)) ? 0 : x)
                        + (gone.Contains(Mine(Other(team))) && !before.Contains(Mine(Other(team))) && (byRound || before.Contains(Mine(team))) ? x : 0),
                    _ => 0,
                };
                vp[team] += gain;
                var paid = changes.OfType<ScoreSet>().SingleOrDefault(s => s.TeamId == team);
                if ((paid?.Gained ?? 0) != gain || paid is not null && paid.Score != vp[team])
                    return $"round {r}: team {(team == red ? 1 : 2)} was paid {paid?.Gained ?? 0} VP to {paid?.Score}, not {gain} to {vp[team]}";
            }
        }
        static List<Guid> Most(Dictionary<Guid, int> n) => [.. n.Where(v => v.Value == n.Values.Max()).Select(v => v.Key)];
        if (first.Count == 0) return "no marker was seized in the game";
        if (scoring is "sabotage" or "demolition" && gone.Count == 0) return "no marker was destroyed in the game";
        List<Guid> winners = scoring == "sabotage"
            ? gone.Contains(Mine(blue)) != gone.Contains(Mine(red)) ? [gone.Contains(Mine(blue)) ? red : blue] : [red, blue]
            : Most(scoring == "relic_hunt" ? new[] { red, blue }.ToDictionary(t => t, t => control.Values.Count(v => v == t)) : vp);
        var over = log.Events.Select(e => e.Payload).OfType<GameEnded>().LastOrDefault();
        return over is not null && over.Winners.Order().SequenceEqual(winners.Order()) ? null
            : $"the game went to {over?.Winners.Count ?? 0} team(s) ({over?.Reason}), not to {winners.Count} (VP {vp[red]} to {vp[blue]})";
    }
}
