using Tabletop.Ai.Armies;
using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>Setting units down by the markers they can get to (<see cref="Weights.Reaches"/>), beside the way without it.</summary>
public class SettingDownTests
{
    static readonly Army Empire = ComputerArmies.For(RuleSets.Aof36Id, "Human Empire");
    static readonly Weights With = Weights.Hard, Without = Weights.Hard with { Reaches = false };
    static Marker Objective(double x, double y) => new(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(x, y, 0), new Yaw(0), 1.5, null, VisualRef.OfBuiltin("objective"));

    /// <summary>The Human Empire on both sides, this one setting down along y 0 to 12.</summary>
    static TestGame Game(Weights weights, IReadOnlyList<Marker> markers, IReadOnlyList<TerrainPlacement>? terrain = null) => new(markers: markers, terrain: terrain, deploy: true, weights: weights,
        mine: _ => Empire, theirs: _ => Empire with { Units = [.. Empire.Units.Select(u => u with { Id = Guid.CreateVersion7(), Models = [.. u.Models.Select(m => m with { Id = Guid.CreateVersion7() })] })] });

    static Unit Named(TestGame g, string name) => g.MyUnits.First(u => u.Name.Contains(name));

    /// <summary>Asks for the next unit of these and sets it down.</summary>
    static (Guid Unit, Point2 At) SetDown(TestGame g, List<Guid> left)
    {
        var ask = g.Open(AskQuestions.Deploy, new PieceSelection(left, 1, 1));
        var picked = Assert.IsType<SelectedPieces>(Assert.IsType<AnswerAsk>(g.Player.Decide(TimeSpan.FromSeconds(5), default)!.Command).Answer);
        g.Close(ask, picked);
        g.Play(new ModelsMoved(Assert.IsType<MoveModels>(g.Player.Decide(TimeSpan.FromSeconds(5), default)!.Command).Moves));
        g.Play(new TurnEnded(g.MyTeam, false, []));
        var id = Assert.Single(picked.PieceIds);
        left.Remove(id);
        return (id, g.Table().Force(id).Centre);
    }

    static Point2 Down(TestGame g, string name) => SetDown(g, [Named(g, name).Id]).At;

    /// <summary>One marker is a move away at the left, the other in the enemy's half and nearer the table's middle.</summary>
    [Theory]
    [InlineData(false, 40, 72)]
    [InlineData(true, 0, 24)]
    public void A_unit_goes_down_by_the_marker_it_can_get_to(bool reaches, double from, double to) =>
        Assert.InRange(Down(Game(reaches ? With : Without, [Objective(10, 18), Objective(50, 34)]), "Infantrymen").X, from, to);

    /// <summary>The first marker is within reach of its side's edge, the second a move away.</summary>
    [Fact]
    public void Its_own_units_near_a_marker_send_the_next_to_another()
    {
        var g = Game(With, [Objective(12, 14), Objective(60, 22)]);
        Assert.InRange(Down(g, "Infantrymen").X, 0, 24);
        Assert.InRange(Down(g, "Marksmen").X, 48, 72);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_dearest_goes_down_first(bool reaches)
    {
        var g = Game(reaches ? With : Without, [Objective(36, 24)]);
        var picked = SetDown(g, [.. g.MyUnits.Select(u => u.Id)]).Unit;
        var points = g.MyUnits.Select(u => u.Points ?? 0);
        Assert.Equal(reaches ? points.Max() : points.Min(), g.MyUnits.Single(u => u.Id == picked).Points);
    }

    /// <summary>A wood before the only marker: the unit starts beside a small one, and in one it would have to go far around.</summary>
    [Theory]
    [InlineData(8, false)]
    [InlineData(36, true)]
    public void Difficult_ground_moves_a_unit_aside_but_not_far(double wide, bool inside)
    {
        var wood = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("woods"), new Point3(36, 6, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(wide, 12), new Point2(0, 0), new Yaw(0), 0, 4, TerrainDeclarations.Difficult, null))]);
        var g = Game(With, [Objective(36, 14)], [wood]);
        Assert.InRange(Down(g, "Infantrymen").X, 22, 50);
        var t = g.Table();
        Assert.Equal(inside, t.OnBadGround(t.Mine[0], t.Mine[0].Places));
    }

    [Fact]
    public void Without_markers_a_unit_goes_down_by_the_middle() => Assert.InRange(Down(Game(With, []), "Infantrymen").X, 30, 42);

    [Fact]
    public void The_steam_tank_lasts_and_the_infantry_does_not()
    {
        var g = Game(With, [Objective(36, 24)]);
        g.Facts();
        var s = g.Table().Situation;
        List<Force> enemies = [.. s.Units.Values.Where(u => u.Team != s.Team).Select(u => Force.Waiting(u, s.Rules))];
        Assert.Equal(g.TheirUnits.Count, enemies.Count);
        Assert.True(Lasting.Is(Force.Waiting(s.Units[Named(g, "Steam Tank").Id], s.Rules), enemies));
        Assert.False(Lasting.Is(Force.Waiting(s.Units[Named(g, "Infantrymen").Id], s.Rules), enemies));
    }
}
