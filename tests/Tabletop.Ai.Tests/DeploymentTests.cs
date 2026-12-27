using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

public class DeploymentTests
{
    static Marker Objective(double x, double y) => new(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(x, y, 0), new Yaw(0), 1.5, null, VisualRef.OfBuiltin("objective"));

    /// <summary>Deploys the whole army, question by question.</summary>
    static TestGame Deployed(IReadOnlyList<Marker> markers, IReadOnlyList<TerrainPlacement>? terrain = null)
    {
        var g = new TestGame(markers: markers, terrain: terrain, deploy: true);
        var left = g.MyUnits.Select(u => u.Id).ToList();
        while (left.Count > 0)
        {
            var ask = g.Open(AskQuestions.Deploy, new PieceSelection(left, 1, 1));
            var picked = Assert.IsType<SelectedPieces>(Assert.IsType<AnswerAsk>(g.Player.Decide(TimeSpan.FromSeconds(5), default)!.Command).Answer);
            g.Close(ask, picked);
            var placed = Assert.IsType<MoveModels>(g.Player.Decide(TimeSpan.FromSeconds(5), default)!.Command);
            g.Play(new ModelsMoved(placed.Moves));
            g.Play(new TurnEnded(g.MyTeam, false, []));
            left.Remove(Assert.Single(picked.PieceIds));
        }
        return g;
    }

    [Fact]
    public void Every_marker_has_a_unit_set_down_across_from_it()
    {
        Marker[] markers = [Objective(12, 24), Objective(36, 24), Objective(60, 24)];
        var g = Deployed(markers);
        var mine = g.Table().Mine;
        Assert.Equal(5, mine.Count);
        Assert.All(markers, m => Assert.Contains(mine, u => u.Places.Min(p => p.DistanceTo(m.Position.Horizontal)) <= 16));
    }

    [Fact]
    public void A_unit_of_forty_goes_down_whole_and_at_once()
    {
        var g = new TestGame(markers: [Objective(36, 24)], deploy: true, mine: a => a with
        {
            Units = [a.Units[1] with { Models = [.. Enumerable.Range(0, 40).Select(i => a.Units[1].Models[0] with { Id = Guid.CreateVersion7(), Ordinal = i, Name = $"{i}" })] }],
        });
        var ask = g.Open(AskQuestions.Deploy, new PieceSelection([g.MyUnits[0].Id], 1, 1));
        g.Close(ask, new SelectedPieces([g.MyUnits[0].Id]));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var placed = Assert.IsType<MoveModels>(g.Player.Decide(TimeSpan.FromSeconds(5), default)!.Command);
        Assert.Equal(40, placed.Moves.Count);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 0.5);
    }

    [Fact]
    public void No_unit_starts_in_difficult_ground()
    {
        var wood = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("woods"), new Point3(36, 9, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(12, 6), new Point2(0, 0), new Yaw(0), 0, 4, TerrainDeclarations.Difficult, null))]);
        var t = Deployed([Objective(36, 24)], [wood]).Table();
        Assert.All(t.Mine, u => Assert.False(t.OnBadGround(u, u.Places)));
    }

    [Fact]
    public void A_unit_held_to_a_table_edge_comes_in_beside_one()
    {
        var g = new TestGame(markers: [Objective(36, 24)]);
        g.Play(new RoundStarted(2, [g.MyTeam], []));
        var unit = g.MyUnits[1];
        var ask = g.Open(AskQuestions.DeployReinforcement, new PieceSelection([unit.Id], 1, 1, EdgeReach: new Dictionary<Guid, double> { [unit.Id] = 9 }), pass: true);
        g.Close(ask, new SelectedPieces([unit.Id]));
        var moves = Assert.IsType<MoveModels>(g.Player.Decide(TimeSpan.FromSeconds(5), default)!.Command).Moves;
        Assert.Equal(unit.Models.Count, moves.Count);
        Assert.All(moves, m => Assert.True(Table.EdgeHoldsBase(new TableSize(72, 48),
            new PlacedModel(new ModelBody(unit.Models[0].Base, unit.Models[0].Height), ((OnTable)m.To).Placement), 9)));
    }
}
