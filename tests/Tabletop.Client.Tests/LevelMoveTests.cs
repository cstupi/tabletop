using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

/// <summary>Moves on, under and onto a deck, as the client measures and shows them (terrain with levels spec → On screen).</summary>
public class LevelMoveTests
{
    static readonly Guid A = Guid.CreateVersion7(), B = Guid.CreateVersion7();
    static readonly TableSize Size = new(72, 48);
    static readonly WorldVolume Deck = Volume(20, 20, 7, 7, 2.75, 3), Hill = Volume(40, 20, 6, 6, 0, 2);

    static WorldVolume Volume(double x, double y, double a, double b, double bottom, double top) => new(Guid.CreateVersion7(),
        new Volume(VolumeKind.Solid, Footprint.Rect(a, b), new Point2(0, 0), new Yaw(0), bottom, top, TerrainDeclarations.None, null), new TerrainTransform(new Point3(x, y, 0), new Yaw(0), 1));
    static PlacedModel M(double x, double y, double z = 0, double height = 1.5) => new(new ModelBody(Base.Circle(1.26), height), new Placement(new Point3(x, y, z), new Yaw(0)));
    static readonly MoveRegion Move = new([A], 12, [], [], null, Climb: 3);
    static MoveRegions Regions(PlacedModel start, params WorldVolume[] terrain) => new(new Dictionary<Guid, PlacedModel> { [A] = start }, Move, terrain.Length > 0 ? terrain : [Deck], Size, []);

    static HeldEnd Drag(PlacedModel start, Point2 to, params WorldVolume[] terrain)
    {
        var volumes = terrain.Length > 0 ? terrain : [Deck];
        var regions = Regions(start, volumes);
        var home = HoldLevel.Start(start.Placement.Position.Z);
        var held = new HeldBody(A, start, regions.Clamp(A, to, level: home), home);
        return DragBodies.Models([held], [], volumes, Move, free: false, level: null, (id, at) => regions.Reaches(id, at.Horizontal, level: at.Z))[A];
    }

    [Fact]
    public void A_drag_from_the_ground_ends_beneath_the_deck_and_one_from_the_deck_on_it()
    {
        Assert.Equal(new Point3(20, 20, 0), Drag(M(14, 20), new(20, 20)).Lands);
        Assert.Equal(new Point3(22, 20, 3), Drag(M(18, 20, 3), new(22, 20)).Lands);
        Assert.Equal(new Point3(14, 20, 0), Drag(M(18, 20, 3), new(14, 20)).Lands);
        Assert.Equal(new Point3(40, 20, 2), Drag(M(34, 20), new(40, 20), Hill).Lands);
    }

    [Fact]
    public void Where_its_level_is_closed_it_takes_the_nearest_open_one() => Assert.Equal(new Point3(20, 20, 3), Drag(M(14, 20, height: 2.8), new(20, 20)).Lands);

    [Fact]
    public void It_is_drawn_beneath_the_deck_it_would_end_beneath() => Assert.Equal(0.5, Drag(M(14, 20), new(20, 20)).Drawn.Z);

    [Fact]
    public void Alt_keeps_the_height_it_was_picked_up_at()
    {
        Point3 Free(double z) => DragBodies.Models([new HeldBody(A, M(14, 20, z), new(20, 20), z)], [], [Deck], Move, free: true, level: null)[A].Lands;
        Assert.Equal((0, 3), (Free(0).Z, Free(3).Z));
    }

    [Fact]
    public void A_held_terrain_piece_still_lifts_to_the_highest_surface()
    {
        TerrainPlacement Of(WorldVolume v) => new(Guid.CreateVersion7(), VisualRef.OfBuiltin("hill"), v.Transform.Position, v.Transform.Yaw, 1, [new TerrainVolume(v.Id, v.Volume)]);
        var crate = Of(Volume(5, 5, 1, 1, 0, 1));
        Assert.Equal(3, DragBodies.Piece([Of(Deck), crate], crate.Id, new Placement(crate.Position, crate.Yaw), new(20, 20), free: false, level: null).Lands.Z);
    }

    [Fact]
    public void A_route_ends_on_the_level_asked_for_and_the_ruler_climbs_where_it_does()
    {
        var regions = Regions(M(14, 20));
        var (under, over) = (regions.Route(A, new Point3(20, 20, 0))!, regions.Route(A, new Point3(20, 20, 3))!);
        Assert.Equal((0, 3), (under.Level, over.Level));
        Assert.Equal(6, under.Distance, 6);
        var (line, jump) = RulerPath.Of(over, new Point3(14, 20, 0), new Point3(20, 20, 3));
        Assert.Null(jump);
        Assert.All(line, p => Assert.True(p.Z is 0 or 3));
        Assert.Contains(line.Zip(line.Skip(1)), s => s.First.Horizontal == s.Second.Horizontal && s.Second.Z - s.First.Z == 3);
    }

    [Fact]
    public void Going_up_where_it_stands_is_a_move()
    {
        var regions = Regions(M(20, 20));
        Assert.True(regions.Moves(A, new Point3(20, 20, 3)));
        Assert.False(regions.Moves(A, new Point3(20, 20, 0)));
        Assert.True(regions.Readout(A, new Point3(20, 20, 3), 12).Distance > 6);
        var path = Assert.Single(MovePaths.Proposed(regions, new Dictionary<Guid, PlacedModel> { [A] = M(20, 20) }, Move, [Deck], new Dictionary<Guid, Point3> { [A] = new(20, 20, 3) }));
        Assert.Equal((0, 3), (path.HeightAt(0), path.HeightAt(100)));
    }

    [Fact]
    public void The_area_is_drawn_on_each_level_reached()
    {
        static bool Has(LevelArea on, Point2 p) => Areas.Inside(on.Area.Clear, p);
        var levels = Regions(M(14, 20)).Levels([A]);
        Assert.Equal([0, 3], levels.Select(l => l.Height));
        Assert.True(Has(levels[0], new(20, 20)) && Has(levels[1], new(20, 20)));
        Assert.True(Has(levels[0], new(14, 16)) && !Has(levels[1], new(14, 16)));
        Assert.Equal(0, Assert.Single(Regions(M(14, 20), Hill).Levels([A])).Height);
    }

    [Fact]
    public void A_landing_partly_off_a_floor_is_named()
    {
        Assert.Equal("ends partly off a floor", ContactCheck.Words(new Contact(ContactKind.OffFloor, null), null, _ => ""));
    }

    [Fact]
    public void A_move_replayed_or_taken_back_is_at_its_own_height()
    {
        static OnTable At(double z) => new(new Placement(new Point3(20, 20, z), new Yaw(0)));
        var squad = TableUx.ModelOf(TableUx.Squad);
        ModelsMoved Moved(Location from, Location to) => new([new(squad, from, to)]);
        double Z(params EventPayload[] log) => ((OnTable)TableUx.After(log).Models[squad].Location).Placement.Position.Z;
        var up = Moved(TableUx.After(TableUx.Deploy).Models[squad].Location, At(3));
        Assert.Equal(3, Z(TableUx.Deploy, up));
        Assert.Equal(0, Z(TableUx.Deploy, up, Moved(At(3), At(0))));
        Assert.Equal(3, Z(TableUx.Deploy, up, Moved(At(3), At(0)), new Undone(2)));
    }

    [Theory] [InlineData(0.3)] [InlineData(0.45)]
    public void The_ramp_pushed_a_little_into_the_walkway_stays_on_the_ground_with_a_hut_on_the_deck(double over)
    {
        var walkway = BuiltinContent.Place("ork-walkway", new Point3(50, 28.15, 0), new Yaw(0));                  // its near edge at y 26.4
        var hut = BuiltinContent.Place("ork-hut", new Point3(50.4, 28.35, 3), new Yaw(0));
        var ramp = BuiltinContent.Place("ork-ramp", new Point3(50.4, 20, 0), new Yaw(0));
        var end = DragBodies.Piece([walkway, hut, ramp], ramp.Id, new Placement(ramp.Position, ramp.Yaw), new(50.4, 23.4 + over), free: false, level: null).Lands;
        Assert.Equal(new Point3(50.4, 23.4 + over, 0), end);
    }
}
