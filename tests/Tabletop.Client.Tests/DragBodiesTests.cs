using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Content.Tests;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

public class DragBodiesTests
{
    static readonly Guid A = Guid.CreateVersion7();
    static PlacedModel M(double x, double y) => new(new ModelBody(Base.Circle(1.26), 1.5), new Placement(new Point3(x, y, 0), new Yaw(0)));
    static WorldVolume Wall(TerrainDeclarations d, double top = 6) => new(Guid.CreateVersion7(),
        new Volume(VolumeKind.Solid, Footprint.Rect(0.5, 20), new Point2(0, 0), new Yaw(0), 0, top, d, null), new TerrainTransform(new Point3(10, 10, 0), new Yaw(0), 1));
    static TerrainPlacement Piece(double x, VolumeKind kind, Footprint f, double top, TerrainDeclarations d) => new(Guid.CreateVersion7(), VisualRef.OfBuiltin("hill"),
        new Point3(x, 30, 0), new Yaw(0), 1, [new TerrainVolume(Guid.CreateVersion7(), new Volume(kind, f, new Point2(0, 0), new Yaw(0), 0, top, d, null))]);
    /// <summary>A drag at a level (table level by default): today's slide at that height.</summary>
    static Point3 Drag(PlacedModel from, Point2 to, IReadOnlyList<PlacedModel> others, IReadOnlyList<WorldVolume> volumes, MoveRegion? region = null, bool free = false, double? level = 0) =>
        DragBodies.Models([new HeldBody(A, from, to)], others, volumes, region, free, level)[A].Lands;
    static HeldEnd Lifted(PlacedModel from, Point2 to, IReadOnlyList<PlacedModel> others, IReadOnlyList<WorldVolume> volumes, MoveRegion? region = null, Func<Guid, Point2, bool>? within = null) =>
        DragBodies.Models([new HeldBody(A, from, to)], others, volumes, region, free: false, level: null, within)[A];
    static Point3 Held(IReadOnlyList<TerrainPlacement> terrain, Guid id, Placement at, Point2 to, bool free = false, double? level = 0) =>
        DragBodies.Piece(terrain, id, at, to, free, level).Lands;

    [Fact]
    public void A_drag_stops_at_an_impassable_wall_and_climbs_anything_else()
    {
        Assert.Equal(9.12, Drag(M(8, 10), new(12, 10), [], [Wall(TerrainDeclarations.Impassable)]).X, 2);
        Assert.Equal(new Point3(10, 10, 2), Drag(M(8, 10), new(10, 10), [], [Wall(TerrainDeclarations.None, 2)]));
    }

    [Fact] public void Alt_places_freely_and_still_rests() =>
        Assert.Equal(new Point3(10, 10, 2), Drag(M(8, 10), new(10, 10), [M(9, 10)], [Wall(TerrainDeclarations.Impassable, 2)], free: true));

    [Fact]
    public void A_move_ask_names_the_walls_and_a_flyer_passes_models()
    {
        var wall = Wall(TerrainDeclarations.None);
        var region = new MoveRegion([A], 6, [wall.Id], [], null);
        Assert.Equal(9.12, Drag(M(8, 10), new(12, 10), [], [wall], region).X, 2);
        Assert.True(Drag(M(8, 4), new(12, 4), [M(10, 4)], [], region).X < 10 - 1.25);
        Assert.Equal(12, Drag(M(8, 4), new(12, 4), [M(10, 4)], [], region with { PassesModels = true }).X, 6);
    }

    // A charge Ask for the Squad's first model (10, 10) at the Orc (40, 30), 1" bases; the server ends a charge 0.5" or less off in contact.
    static readonly Guid S0 = TableUx.ModelOf(TableUx.Squad), Orc = TableUx.ModelOf(TableUx.Orcs);
    static readonly Projection Deployed = TableUx.After(TableUx.Deploy);
    static readonly MoveRegion Charge = new([S0], 40, [], [], null, ContactWith: [Orc], ContactGrace: 0.5);
    static HeldEnd Charged(Point2 to, MoveRegion region) =>
        DragBodies.Models([new HeldBody(S0, new PlacedModel(new ModelBody(Base.Circle(1), 1.5), new Placement(new Point3(10, 10, 0), new Yaw(0))), to)],
            DragBodies.Stationary(Deployed, [S0]), [], region, free: false, level: null, abut: DragBodies.Abutment(Deployed, region))[S0];

    [Fact]
    public void A_charge_s_landing_pull_is_its_target_s_models_and_grace()
    {
        var abut = DragBodies.Abutment(Deployed, Charge)!;
        Assert.Equal(0.5, abut.Within);
        Assert.Equal(new Point3(40, 30, 0), Assert.Single(abut.Models).Placement.Position);
        Assert.Null(DragBodies.Abutment(Deployed, Charge with { ContactWith = null, ContactGrace = null }));
        Assert.Null(DragBodies.Abutment(Deployed, Charge with { Containment = new MoveContainment([], Orc, 6) }));
    }

    // An Advance beside the Orc (40, 30), 1" bases, the squad's first model starting at (10, 10).
    static readonly MoveRegion Advance = new([S0], 40, [], [], null, Separation: 1);

    [Fact]
    public void A_move_dropped_anywhere_near_another_unit_lands_where_no_contact_is_marked()
    {
        for (var x = 38.0; x <= 42; x += 0.5)
            for (var y = 28.0; y <= 32; y += 0.5)
            {
                var end = DragBodies.Models([new HeldBody(S0, new PlacedModel(new ModelBody(Base.Circle(1), 1.5), new Placement(new Point3(10, 10, 0), new Yaw(0))), new Point2(x, y))],
                    DragBodies.Stationary(Deployed, [S0]), [], Advance, free: false, level: null, gap: DragBodies.Gap(Deployed, Advance, [S0]))[S0].Lands;
                Assert.Empty(ContactCheck.Move(Deployed, Advance, new Dictionary<Guid, Placement> { [S0] = new(end, new Yaw(0)) }, [], new TableSize(72, 48)));
                if (new Point2(x, y).DistanceTo(new Point2(40, 30)) >= 2) Assert.Equal(new Point2(x, y), end.Horizontal);
            }
    }

    [Fact]
    public void Alt_still_drops_a_model_too_close()
    {
        var end = DragBodies.Models([new HeldBody(S0, M(10, 10), new Point2(38.5, 30))], DragBodies.Stationary(Deployed, [S0]), [], Advance, free: true, level: null,
            gap: DragBodies.Gap(Deployed, Advance, [S0]))[S0].Lands;
        Assert.Equal(new Point3(38.5, 30, 0), end);
    }

    [Fact]
    public void The_gap_is_the_ask_s_separation_from_the_other_units()
    {
        var gap = DragBodies.Gap(Deployed, Advance, [S0])!;
        Assert.Equal(1, gap.Within);
        Assert.Equal(new Point3(10, 10, 0), Assert.Single(gap.Starts)!.Value.Placement.Position);
        Assert.Equal(new Point3(40, 30, 0), Assert.Single(gap.Others).At.Placement.Position);   // its own unit's other two are not in it
        Assert.Null(DragBodies.Gap(Deployed, Charge, [S0]));                                    // a charge may touch
        Assert.Null(DragBodies.Gap(Deployed, null, [S0]));                                      // a hand move
        Assert.Null(DragBodies.Gap(Deployed, Advance, [Orc]));                                  // a model the Ask does not move
    }

    [Theory]
    [InlineData(0.05)] [InlineData(0.3)] [InlineData(0.48)]
    public void A_charger_dropped_just_short_of_its_target_lands_touching_it_and_no_contact_is_marked(double shortBy)
    {
        var end = Charged(new Point2(39 - shortBy, 30.1), Charge).Lands;
        Assert.InRange(new Point2(40, 30).DistanceTo(end.Horizontal), 1 - 1e-6, 1 + 1e-6);
        Assert.Empty(ContactCheck.Move(Deployed, Charge, new Dictionary<Guid, Placement> { [S0] = new(end, new Yaw(0)) }, [], new TableSize(72, 48)));
    }

    [Theory]
    [InlineData(0.0)] [InlineData(0.4)]
    public void A_charger_dropped_onto_its_target_lands_touching_it(double overlap)
    {
        var end = Charged(new Point2(39 + overlap, 30), Charge).Lands;
        Assert.InRange(new Point2(40, 30).DistanceTo(end.Horizontal), 1 - 1e-6, 1 + 1e-3);
    }

    [Fact]
    public void A_drop_farther_off_or_in_any_other_move_stays_where_it_was_dropped()
    {
        Assert.Equal(new Point3(38.3, 30, 0), Charged(new Point2(38.3, 30), Charge).Lands);
        Assert.Equal(new Point3(38.7, 30, 0), Charged(new Point2(38.7, 30), Charge with { ContactWith = null, ContactGrace = null }).Lands);
    }

    [Fact]
    public void A_drag_and_its_region_pass_above_a_lower_model()
    {
        var roof = new WorldVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(4, 20), new Point2(0, 0), new Yaw(0), 0, 4, TerrainDeclarations.None, null),
            new TerrainTransform(new Point3(10, 10, 0), new Yaw(0), 1));                                    // x 8..12, y 0..20, top 4
        var big = new PlacedModel(new ModelBody(Base.Circle(3), 4.5), new Placement(new Point3(11, 3, 4), new Yaw(0)));   // on the roof, edge out to x 12.5
        PlacedModel[] below = [M(12.8, 10)];                                                                   // on the ground at the roof's foot
        Assert.Equal(new Point3(11, 13, 4), Drag(big, new(11, 13), below, [roof], level: 4));
        var regions = new MoveRegions(new Dictionary<Guid, PlacedModel> { [A] = big }, new MoveRegion([A], 10, [], [], null), [roof], new TableSize(72, 48), below);
        Assert.True(Areas.Inside(regions.Bands(A), new Point2(11, 12.9)));
    }

    [Fact]
    public void A_terrain_piece_rests_on_a_hill_and_stops_at_a_building()
    {
        var hill = Piece(20, VolumeKind.Solid, Footprint.Rect(6, 6), 2, TerrainDeclarations.None);
        var building = Piece(40, VolumeKind.Solid, Footprint.Rect(6, 6), 8, TerrainDeclarations.Impassable);
        var wood = Piece(2, VolumeKind.Area, Footprint.Circle(3), 6, TerrainDeclarations.None);
        Assert.Equal(new Point3(20, 30, 2), Held([hill, building, wood], wood.Id, At(wood), new(20, 30)));
        Assert.True(Held([hill, building, wood], wood.Id, At(wood), new(40, 30)).X <= 34 + 1e-3);
    }

    [Fact]
    public void A_lifted_model_goes_straight_over_a_wall_and_lands_beyond_it()
    {
        var end = Lifted(M(8, 10), new(12, 10), [], [Wall(TerrainDeclarations.Impassable)]);
        Assert.Equal(new Point3(12, 10, 0), end.Lands);
        Assert.Equal(new Point3(12, 10, 0.5), end.Drawn);
        Assert.Equal(new Point3(10, 10, 6.5), Lifted(M(8, 10), new(10, 10), [], [Wall(TerrainDeclarations.Impassable)]).Drawn);   // over the wall's top
    }

    [Fact]
    public void A_flyer_dropped_on_an_impassable_wall_lands_clear_of_it_and_one_dropped_beyond_lands_there()
    {
        // p.13 Flying "may move through units and terrain", so its Ask lists no impassable volume; p.11 and p.7 still keep any landing out of one
        // (the server's LandsInImpassable).
        var wall = Wall(TerrainDeclarations.Impassable);                                                        // x 9.75..10.25, top 6
        var flying = new MoveRegion([A], 12, [], [], null, PassesModels: true);
        var onIt = Lifted(M(8, 10), new(10, 10), [], [wall], flying);
        Assert.Equal(0, onIt.Lands.Z, 6);
        Assert.True(Math.Abs(onIt.Lands.X - 10) >= 0.25 + 0.63 - 1e-3);                                          // the base clear of the wall
        Assert.Equal(new Point3(12, 10, 0), Lifted(M(8, 10), new(12, 10), [], [wall], flying).Lands);         // over it
    }

    [Fact]
    public void An_aircraft_may_land_on_impassable_terrain()
    {
        var wall = Wall(TerrainDeclarations.Impassable);
        var aircraft = new MoveRegion([A], 30, [], [], null, PassesModels: true, IgnoresTerrain: true);
        Assert.Equal(new Point3(10, 10, 6), Lifted(M(8, 10), new(10, 10), [], [wall], aircraft).Lands);         // p.13 "ignore all units and terrain when moving and stopping"
    }

    [Fact]
    public void A_lifted_model_over_another_hovers_over_it_and_lands_clear_of_it()
    {
        var other = M(12, 10);
        var end = Lifted(M(4, 10), new(12, 10), [other], []);
        Assert.Equal(1.5 + 0.5, end.Drawn.Z, 6);
        Assert.False(Overlap.Bases(M(end.Lands.X, end.Lands.Y), other));
    }

    [Fact]
    public void A_lifted_landing_keeps_to_the_reach() =>
        Assert.True(Lifted(M(4, 10), new(12, 10), [M(12, 10)], [], within: (id, p) => id == A && p.X <= 11.5).Lands.X <= 11.5);

    [Fact]
    public void A_lifted_landing_never_lands_on_a_base_even_when_the_ask_passes_models()
    {
        var region = new MoveRegion([A], 12, [], [], null) with { PassesModels = true };
        var end = Lifted(M(4, 10), new(12, 10), [M(12, 10)], [], region);
        Assert.False(Overlap.Bases(M(end.Lands.X, end.Lands.Y), M(12, 10)));
    }

    [Fact]
    public void Alt_rests_near_the_level()
    {
        var deck = new WorldVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(8, 4), new Point2(0, 0), new Yaw(0), 3, 4, TerrainDeclarations.None, null),
            new TerrainTransform(new Point3(30, 10, 0), new Yaw(0), 1));                                    // x 26..34, Z 3..4
        Assert.Equal(new Point3(30, 10, 0), Drag(M(20, 10), new(30, 10), [], [deck], free: true, level: 0));
        Assert.Equal(new Point3(30, 10, 4), Drag(M(20, 10), new(30, 10), [], [deck], free: true, level: null));
    }

    [Fact]
    public void A_lifted_terrain_piece_crosses_a_building_and_lands_clear()
    {
        var building = Piece(40, VolumeKind.Solid, Footprint.Rect(6, 6), 8, TerrainDeclarations.Impassable);    // x 37..43
        var crate = Piece(30, VolumeKind.Solid, Footprint.Rect(2, 2), 2, TerrainDeclarations.None);
        var past = DragBodies.Piece([building, crate], crate.Id, At(crate), new(50, 30), free: false, level: null);
        Assert.Equal(new Point3(50, 30, 0), past.Lands);
        Assert.Equal(new Point3(50, 30, 0.5), past.Drawn);
        var over = DragBodies.Piece([building, crate], crate.Id, At(crate), new(40, 30), free: false, level: null);
        Assert.Equal(8.5, over.Drawn.Z, 6);
        Assert.True(Math.Abs(over.Lands.X - 40) >= 4 - 1e-3 || Math.Abs(over.Lands.Y - 30) >= 4 - 1e-3, $"at {over.Lands}");
    }

    [Fact]
    public void A_piece_at_table_level_goes_under_a_bridge()
    {
        var bridge = Piece(40, VolumeKind.Solid, Footprint.Rect(8, 4), 4, TerrainDeclarations.Impassable);
        bridge = bridge with { Volumes = [bridge.Volumes[0] with { Volume = bridge.Volumes[0].Volume with { Bottom = 3 } }] };   // x 36..44, Z 3..4
        var crate = Piece(30, VolumeKind.Solid, Footprint.Rect(2, 2), 2, TerrainDeclarations.None);
        Assert.Equal(new Point3(40, 30, 0), Held([bridge, crate], crate.Id, At(crate), new(40, 30), level: 0));
        Assert.Equal([0.0], DragBodies.Surfaces([bridge, crate], crate.Id, At(crate)));
        Assert.Equal([0.0, 4.0], DragBodies.Surfaces([bridge, crate], crate.Id, new Placement(new Point3(40, 30, 0), new Yaw(0))));
    }

    static Placement At(TerrainPlacement t, double yaw = 0) => new(t.Position, new Yaw(yaw));

    [Fact]
    public void A_held_piece_slides_from_where_it_is_held_and_jumps_to_a_free_cursor()
    {
        var building = Piece(40, VolumeKind.Solid, Footprint.Rect(6, 6), 8, TerrainDeclarations.Impassable);    // x 37..43, y 27..33
        var wall = Piece(30, VolumeKind.Solid, Footprint.Rect(1, 4), 2, TerrainDeclarations.None);             // x 29.5..30.5, y 28..32
        // Held against the building's left side, the cursor moves up along it: the wall follows, never stuck at the contact.
        var held = new Placement(new Point3(36.4, 30, 0), new Yaw(0));
        var up = Held([building, wall], wall.Id, held, new(38, 32));
        Assert.Equal(32, up.Y, 3);
        Assert.True(up.X <= 36.5 + 1e-3, $"at {up}");
        // The cursor past the building: the spot is free, the piece goes there.
        Assert.Equal(new Point3(50, 30, 0), Held([building, wall], wall.Id, held, new(50, 30)));
    }

    [Fact]
    public void A_turn_into_another_piece_moves_the_turned_piece_clear()
    {
        var building = Piece(40, VolumeKind.Solid, Footprint.Rect(6, 6), 8, TerrainDeclarations.Impassable);    // x 37..43
        var wall = Piece(35.5, VolumeKind.Solid, Footprint.Rect(1, 6), 2, TerrainDeclarations.None);           // x 35..36: turned 90° it spans x 32.5..38.5
        var at = DragBodies.Turn([building, wall], wall.Id, new Yaw(90));
        Assert.True(at.X <= 34 + 1e-3, $"at {at}");
        Assert.Equal(new Point3(35.5, 30, 0), DragBodies.Turn([building, wall], wall.Id, new Yaw(0)));
        var held = Held([building, wall], wall.Id, At(wall, 90), new(35.5, 30));
        Assert.True(held.X <= 34 + 1e-3, $"held at {held}");                                                       // a turn in hand clears the same way
    }

    [Fact]
    public void The_drawn_region_goes_around_models_unless_the_unit_passes_them()
    {
        var region = new MoveRegion([A], 6, [], [], null);
        MoveRegions Of(MoveRegion legal) => new(new Dictionary<Guid, PlacedModel> { [A] = M(10, 10) }, legal, [], new TableSize(72, 48), [M(13, 10)]);
        Assert.False(Areas.Inside(Of(region).Bands(A), new Point2(13, 10)));
        Assert.True(Areas.Inside(Of(region).Bands(A), new Point2(15, 10)));                                       // behind it, round it
        Assert.True(Areas.Inside(Of(region with { PassesModels = true }).Bands(A), new Point2(13, 10)));
    }

    static readonly Unit Squad = new(Guid.CreateVersion7(), 1, "Squad", new Dictionary<string, string>(), [],
        Enumerable.Range(1, 3).Select(i => new ModelSlot(Guid.CreateVersion7(), i, "Trooper", new Dictionary<string, string>(), [], Base.Circle(1.26), 1.5, null, [])).ToList());
    static Guid S(int i) => Squad.Models[i].Id;
    /// <summary>The squad's first two models on the table at (10, 10) and (20, 10); the third on the shelf.</summary>
    static Projection Squads()
    {
        var pa = Guid.CreateVersion7(); var team = Guid.CreateVersion7();
        var game = new GameInfo(Guid.CreateVersion7(), "Friday", GameStatus.Playing, pa, "grimdark-future", "sha256:abc", SchedulerShape.AlternatingActivation,
            Enforcement.Strict, false, 1, [new Team(team, 1)], [new Participant(pa, Guid.CreateVersion7(), "Clay", team, null)]);
        var a = new EventApplier(new Board(TableStateTests.Sample(), [new ArmyInPlay(pa, ArmySnapshot.Of(new Army(Guid.CreateVersion7(), "Squad", "grimdark-future", "test", [Squad]), Guid.CreateVersion7()))]), game);
        ModelRelocation Put(int i, double x) => new(S(i), new OnShelf(), new OnTable(new Placement(new Point3(x, 10, 0), new Yaw(0))));
        a.ApplyAll([new GameEvent(1, pa, new ModelsMoved([Put(0, 10), Put(1, 20)]), null)]);
        return a.Projection;
    }

    [Fact]
    public void The_stationary_bodies_leave_out_the_held_and_the_off_table_models()
    {
        var p = Squads();
        Assert.Equal([new Point3(20, 10, 0)], DragBodies.Stationary(p, [S(0)]).Select(b => b.Placement.Position));
    }

    [Fact]
    public void A_proposed_model_collides_where_its_ghost_stands()
    {
        var p = Squads();
        var ghosts = new Dictionary<Guid, Placement> { [S(1)] = new(new Point3(30, 12, 0), new Yaw(0)), [S(2)] = new(new Point3(40, 12, 0), new Yaw(0)) };
        Assert.Equal([new Point3(30, 12, 0), new Point3(40, 12, 0)],
            DragBodies.Stationary(p, [S(0)], ghosts).Select(b => b.Placement.Position).OrderBy(q => q.X));      // a disembark ghost, off the table, is still a body
    }

    [Fact]
    public void Each_held_model_gets_its_own_end()
    {
        Guid x = Guid.CreateVersion7(), y = Guid.CreateVersion7();
        var ends = DragBodies.Models([new HeldBody(x, M(0, 0), new(5, 0)), new HeldBody(y, M(0, 10), new(5, 10))], [M(4, 10)], [], null, free: false, level: 0);
        Assert.Equal(new Point3(5, 0, 0), ends[x].Lands);
        Assert.True(ends[y].Lands.X < 4 - 1.25);                                               // y alone meets the model at (4, 10)
    }

    [Fact]
    public void A_re_grabbed_proposed_model_starts_where_its_ghost_is_drawn_not_where_the_projection_has_it()
    {
        Guid proposed = Guid.CreateVersion7(), undrawn = Guid.CreateVersion7(), other = Guid.CreateVersion7();
        var projected = new Placement(new Point3(0, 0, 0), new Yaw(0));
        var ghost = new Placement(new Point3(5, 3, 0), new Yaw(45));
        var grabs = DragBodies.Grabs([proposed, undrawn, other], new HashSet<Guid> { proposed, undrawn },
            id => id == undrawn ? null : ghost, _ => projected);
        Assert.Equal(ghost, grabs[proposed]);
        Assert.Equal(projected, grabs[undrawn]);
        Assert.Equal(projected, grabs[other]);                                          // a hand move starts from the projection
    }
}
