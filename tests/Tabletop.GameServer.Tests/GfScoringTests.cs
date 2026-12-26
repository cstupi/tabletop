using Tabletop.Content;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>GfScoring: what each scoring pays at a round's end, who wins, and what the team tiles count (3.5.1 pp.25-26, 3.6.0 pp.24-25).</summary>
public class GfScoringTests
{
    static readonly Guid T1 = Samples.Team1, T2 = Samples.Team2;
    const string Gf36 = RuleSets.Gf360Id, Gf35 = RuleSets.Gf351Id;

    /// <summary>A 72×48 table on Frontline zones: team 1 deploys along y 36-48, team 2 along y 0-12.</summary>
    internal sealed class Game
    {
        public readonly Tabletop.Content.Unit Red = Unit("Red", "4+", "4+", [], 1, []), Blue = Unit("Blue", "4+", "4+", [], 1, []);
        public readonly GameState S;
        public readonly IReadOnlyList<Guid> Markers;

        public Game(string scoring, string rules, params (double X, double Y)[] at)
        {
            var s = State([Red], [Blue]).Under(rules);
            var markers = at.Select(p => new Marker(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(p.X, p.Y, 0), new Yaw(0), 3, null, VisualRef.OfBuiltin("objective-ring"))).ToList();
            var info = s.Info with { OptionalRules = new Dictionary<string, string> { ["scoring"] = scoring } };
            var board = s.Board with { Table = s.Board.Table with { Size = new TableSize(72, 48), Markers = markers,
                Zones = [new DeploymentZone(Guid.CreateVersion7(), "frontline/1", 1), new DeploymentZone(Guid.CreateVersion7(), "frontline/2", 2)] } };
            S = new GameState(info, board, new EventApplier(board, info), s.Rules);
            Markers = markers.Select(m => m.Id).ToList();
        }

        public void Apply(EventPayload e) => S.Applier.Apply(new GameEvent(S.Projection.LastSeq + 1, null, e, null));
        public void Put(Tabletop.Content.Unit unit, double x, double y) => Apply(new ModelsMoved(unit.Models.Select(m =>
            new ModelRelocation(m.Id, S.Projection.Models[m.Id].Location, new OnTable(new Placement(new Point3(x, y, 0), new Yaw(0))))).ToList()));
        /// <summary>The round played to its end: started, then what its end writes, as the scheduler writes it.</summary>
        public IReadOnlyList<StateChange> End(int round)
        {
            Apply(new RoundStarted(round, [T1, T2], []));
            var changes = S.Rules.OnRoundEnded(S, TestProperties.Core, round);
            if (changes.Count > 0) Apply(new RoundEnded(round, changes));
            return changes;
        }
        public (int, int) Vp => (S.Projection.Scores[T1], S.Projection.Scores[T2]);
        public IReadOnlyList<Guid> Winners => GfScoring.Winners(S);
    }

    static readonly (double, double) Left = (12, 24), Middle = (36, 24), Right = (60, 24);

    [Fact]
    public void Most_markers_pays_no_VP_and_the_tiles_count_the_markers_held()
    {
        var g = new Game("most_markers", Gf36, Left, Right);
        g.Put(g.Red, 12, 24);
        Assert.Equal([new ObjectiveControlSet(g.Markers[0], T1)], g.End(1));
        var line = g.S.Rules.Scores(g.S)!;
        Assert.Equal(("held", 1, 0), (line.Word, line.Teams[T1], line.Teams[T2]));
        Assert.Equal([T1], g.Winners);
        g.Apply(new ScoreSet(T2, 3));                                              // a score kept by hand still shows
        line = g.S.Rules.Scores(g.S)!;
        Assert.Equal(("VP", 0, 3), (line.Word, line.Teams[T1], line.Teams[T2]));
    }

    [Fact]
    public void Progressive_36_pays_the_round_number_per_marker_after_the_seize()
    {
        var g = new Game("progressive", Gf36, Left, Right);
        g.Put(g.Red, 12, 24);
        Assert.Equal([new ObjectiveControlSet(g.Markers[0], T1), new ScoreSet(T1, 1, 1)], g.End(1));
        g.Put(g.Red, 60, 24);                                                      // the first marker stays held
        g.End(2); Assert.Equal((5, 0), g.Vp);
        g.Put(g.Blue, 60, 21);                                                     // contested: neutral, so one marker
        g.End(3); Assert.Equal((8, 0), g.Vp);
        g.Put(g.Red, 30, 40); g.Put(g.Blue, 12, 24);
        g.End(4); Assert.Equal((8, 4), g.Vp);                                      // no bonus at the end in 3.6
        Assert.Equal([T1], g.Winners);
        Assert.Equal("Victory points: Team 1: 8, Team 2: 4.", GfScoring.Standing(g.S));
    }

    [Fact]
    public void Progressive_351_pays_one_per_marker_and_one_for_more_markers_at_the_games_end_only()
    {
        var g = new Game("progressive", Gf35, Left, Right);
        g.Put(g.Red, 12, 24);
        for (var r = 1; r <= 3; r++) g.End(r);
        Assert.Equal((3, 0), g.Vp);
        g.End(4); Assert.Equal((5, 0), g.Vp);
        g.End(5); Assert.Equal((6, 0), g.Vp);                                      // played on: the bonus is not paid twice
    }

    [Fact]
    public void Domination_351_pays_the_bonus_every_round_and_none_on_equal_markers()
    {
        var g = new Game("domination", Gf35, Left, Right);
        g.Put(g.Red, 12, 24);
        g.End(1); Assert.Equal((2, 0), g.Vp);
        g.Put(g.Blue, 60, 24);
        g.End(2); Assert.Equal((3, 1), g.Vp);
    }

    [Theory]
    [InlineData(Gf36, 4, 2)]   // round 1: Red holds and seized first, 1 + 1; round 2: Red's first seize 2, Blue's control 2
    [InlineData(Gf35, 3, 1)]
    public void Mosh_Pit_pays_the_first_seizer_every_round_even_after_the_marker_is_lost(string rules, int red, int blue)
    {
        var g = new Game("mosh_pit", rules, Middle);
        g.Apply(new ObjectiveControlSet(g.Markers[0], T2));                        // a hand edit is not a seize
        g.Put(g.Red, 36, 24);
        g.End(1); Assert.Equal((2, 0), g.Vp);
        g.Put(g.Red, 5, 40); g.Put(g.Blue, 36, 24);
        g.End(2); Assert.Equal((red, blue), g.Vp);
    }

    static readonly (double, double) Ones = (36, 35), Twos = (36, 13);

    [Fact]
    public void Sabotage_destroys_a_marker_its_enemy_seizes_and_keeps_one_its_owner_stands_on()
    {
        var g = new Game("sabotage", Gf36, Ones, Twos);
        g.Put(g.Red, 36, 35);
        Assert.Equal([new ObjectiveControlSet(g.Markers[0], T1)], g.End(1));       // its own
        Assert.Equal([T1, T2], g.Winners);                                         // nobody destroyed anything: a draw
        g.Put(g.Red, 36, 13);
        Assert.Equal(ObjectiveOutcome.Destroyed, g.S.Rules.ObjectiveStandings(g.S, TestProperties.Core).Single(o => o.MarkerId == g.Markers[1]).Outcome);
        Assert.Equal([new ObjectiveDestroyed(g.Markers[1])], g.End(2));
        Assert.Equal([g.Markers[0]], g.S.Projection.MarkersOnTable.Select(m => m.Id));
        Assert.Equal([T1], g.Winners);
        Assert.Equal(("destroyed", 1), (g.S.Rules.Scores(g.S)!.Word, g.S.Rules.Scores(g.S)!.Teams[T1]));
        g.Put(g.Blue, 36, 35); g.Put(g.Red, 5, 24);
        g.End(3);
        Assert.Equal([T1, T2], g.Winners);                                         // each lost its own
        Assert.Equal("Markers destroyed: Team 1: 1, Team 2: 1.", GfScoring.Standing(g.S));
    }

    [Fact]
    public void Demolition_36_pays_for_a_standing_marker_and_for_the_round_of_destruction()
    {
        var g = new Game("demolition", Gf36, Ones, Twos);
        g.End(1); Assert.Equal((1, 1), g.Vp);
        g.Put(g.Red, 36, 13);
        g.End(2); Assert.Equal((5, 1), g.Vp);                                      // stands 2, destroys 2; Blue's is gone
        g.End(3); Assert.Equal((8, 1), g.Vp);
        g.Put(g.Red, 5, 24); g.Put(g.Blue, 36, 35);
        g.End(4); Assert.Equal((8, 5), g.Vp);
    }

    [Fact]
    public void Demolition_351_pays_for_destroying_only_after_losing_your_own()
    {
        var g = new Game("demolition", Gf35, Ones, Twos);
        g.Put(g.Red, 36, 13);
        g.End(1); Assert.Equal((1, 0), g.Vp);                                      // Red's stands; destroying pays nothing
        g.Put(g.Red, 5, 24); g.Put(g.Blue, 36, 35);
        g.End(2); Assert.Equal((1, 1), g.Vp);
    }

    [Fact]
    public void A_hand_set_score_stands_and_the_next_round_adds_to_it()
    {
        var g = new Game("progressive", Gf36, Middle);
        g.Put(g.Red, 36, 24);
        g.Apply(new ScoreSet(T1, 10));
        Assert.Contains(new ScoreSet(T1, 12, 2), g.End(2));
    }

    [Fact]
    public void Undo_across_a_round_end_takes_back_the_VP_and_the_destroyed_marker()
    {
        var g = new Game("demolition", Gf36, Ones, Twos);
        g.Put(g.Red, 36, 13);
        var before = g.S.Projection.LastSeq;
        g.End(1);
        Assert.Single(g.S.Projection.MarkersOnTable);
        g.Apply(new Undone(before));
        Assert.Equal((0, 0), g.Vp);
        Assert.Equal(2, g.S.Projection.MarkersOnTable.Count);
        g.End(1); Assert.Equal((2, 0), g.Vp);
    }

    [Fact]
    public void Sabotage_and_Demolition_start_only_with_two_teams_and_a_marker_near_each_zone()
    {
        string? Problem(string scoring, params (double, double)[] at) { var g = new Game(scoring, Gf36, at); return g.S.Rules.SetupProblem(g.S.Info, g.S.Board.Table); }
        Assert.Null(Problem("sabotage", Ones, Twos));
        Assert.Null(Problem("progressive", Middle));
        Assert.Equal("Sabotage needs two objective markers, one for each team; the table has 1", Problem("sabotage", Ones));
        Assert.Equal("Demolition needs one objective marker nearer to each team's deployment zone", Problem("demolition", Ones, (20, 35)));
        Assert.Equal("Demolition needs one objective marker nearer to each team's deployment zone", Problem("demolition", Ones, Middle));   // as near to both
        var g = new Game("sabotage", Gf36, Ones, Twos);
        var three = g.S.Info with { Teams = [.. g.S.Info.Teams, new Team(Guid.CreateVersion7(), 3)] };
        Assert.Equal("Sabotage is for two teams; this game has 3", g.S.Rules.SetupProblem(three, g.S.Board.Table));
    }
}
