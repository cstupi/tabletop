using Tabletop.Ai.Answers;
using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>Moves over terrain with levels: each model is answered at the height of the level it means.</summary>
public class StoreyTests
{
    /// <summary>A 12" by 12" deck, 2.75" to 3", centred on (30, 20).</summary>
    static readonly TerrainPlacement Deck = new(Guid.CreateVersion7(), VisualRef.OfBuiltin("ork-platform"), new Point3(30, 20, 0), new Yaw(0), 1,
        [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(12, 12), new Point2(0, 0), new Yaw(0), 2.75, 3, TerrainDeclarations.None, null))]);

    static (TestGame Game, Unit Unit, MoveRegion Region) Stood(double x, double z)
    {
        var g = new TestGame(terrain: [Deck]);
        var unit = g.MyUnits.First(u => u.Models.Count == 5);
        g.Play(new ModelsMoved([.. unit.Models.Select((m, i) => new ModelRelocation(m.Id, new OnShelf(), new OnTable(new Placement(new Point3(x, 17 + i * 1.6, z), new Yaw(0)))))]));
        return (g, unit, TestGame.Region(unit, 12) with { Climb = 3 });
    }

    static IReadOnlyList<Point3> Landed(Destinations? to) => [.. Assert.IsType<Destinations>(to).Moves.Select(m => Assert.IsType<OnTable>(m.To).Placement.Position)];

    [Theory]
    [InlineData(20, 0)]     // from the ground beside the deck: beneath it
    [InlineData(26, 3)]     // from the deck: along it
    public void A_unit_keeps_to_its_level(double x, double z)
    {
        var (g, unit, region) = Stood(x, z);
        var lead = unit.Models[2].Id;
        var to = Landed(Moving.Towards(region, g.Table().Situation, lead, new Point2(30, 20.2)));
        Assert.All(to, p => Assert.Equal(z, p.Z, 9));
        Assert.Contains(to, p => p.Horizontal.DistanceTo(new Point2(30, 20.2)) < 1e-9);
    }

    [Fact]
    public void No_model_is_answered_partly_off_the_deck()
    {
        var (g, unit, region) = Stood(33, 3);
        Assert.Null(Moving.Towards(region with { Allowance = 2.8 }, g.Table().Situation, unit.Models[2].Id, new Point2(35.8, 20.2)));
    }

    [Fact]
    public void A_deployed_model_stands_wholly_on_a_level()
    {
        var on = new PlacedModel(new ModelBody(Base.Circle(1.26), 1.5), new Placement(new Point3(30, 20, 0), new Yaw(0)));
        var volumes = Deck.WorldVolumes().ToList();
        PlacedModel At(double x) => on with { Placement = on.Placement with { Position = new Point3(x, 20, 0) } };
        Assert.Equal([3d, 0d, 0d], new[] { 30, 36, 40 }.Select(x => Geometry.Levels.StandAt(At(x), volumes)));
        Assert.Equal(0, Geometry.Levels.StandAt(At(30), volumes, 0));
    }
}
