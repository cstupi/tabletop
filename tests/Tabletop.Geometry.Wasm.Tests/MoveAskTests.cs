using System.Text.Json;
using Tabletop.Geometry;

namespace Tabletop.Geometry.Wasm.Tests;

/// <summary>
/// A kept move Ask (MoveAskOpen, MoveAskArea, MoveAskJumpArea, MoveAskFrame, MoveAskClose) answers what Tabletop.Geometry answers: its areas are MoveReach's (each
/// share part of one, together all of it), each frame's routes measure what MoveRoutes measures, its allowance is the unit's (p.11's cap once a route goes
/// in difficult ground), and its contacts are Contacts' over the same terms.
/// </summary>
[Collection(KeptAsks.Name)]
public class MoveAskTests
{
    static readonly JsonSerializerOptions J = FacadeJson.Options;
    static string W<T>(T v) => JsonSerializer.Serialize(v, J);
    static T R<T>(string json) => JsonSerializer.Deserialize<T>(json, J)!;

    static readonly TableSize Size = new(48, 48);
    static readonly ModelBody Cavalry = new(Base.Oval(2.362204724409449, 1.3779527559055118), 4.43);
    static readonly ModelBody Infantry = new(Base.Circle(1.26), 1.5);
    static PieceVolume Vol(VolumeKind kind, Footprint f, double top, TerrainDeclarations d) =>
        new(Guid.CreateVersion7(), new Volume(kind, f, new Point2(0, 0), new Yaw(0), 0, top, d, null));
    static Piece PieceAt(double x, double y, params PieceVolume[] v) => new(Guid.CreateVersion7(), new Point3(x, y, 0), new Yaw(0), 1, v);
    static Placement Pl(double x, double y, double yaw = 0) => new(new Point3(x, y, 0), new Yaw(yaw));

    // A 16" move of three riders past a wood (difficult, cap 6"), a pit (dangerous), a ruin (unstable over 6") and a building, among a squad.
    static readonly Piece Wood = PieceAt(20, 14, Vol(VolumeKind.Area, Footprint.Circle(2.5), 4, TerrainDeclarations.Difficult));
    static readonly Piece Pit = PieceAt(10, 20, Vol(VolumeKind.Area, Footprint.Circle(1.5), 1, TerrainDeclarations.Dangerous));
    static readonly Piece Ruin = PieceAt(14, 26, Vol(VolumeKind.Area, Footprint.Rect(3, 3), 3, TerrainDeclarations.DangerousOnRushCharge));
    static readonly Piece Building = PieceAt(26, 22, Vol(VolumeKind.Solid, Footprint.Rect(4, 4), 4, TerrainDeclarations.Impassable));
    static readonly Piece[] Terrain = [Wood, Pit, Ruin, Building];
    static readonly AskModel[] Riders = [new(Guid.CreateVersion7(), new PlacedModel(Cavalry, Pl(12, 10))), new(Guid.CreateVersion7(), new PlacedModel(Cavalry, Pl(13.6, 10))),
        new(Guid.CreateVersion7(), new PlacedModel(Cavalry, Pl(15.2, 10)))];
    static readonly (Guid Id, PlacedModel At)[] Squad = Enumerable.Range(0, 5).Select(i => (Guid.CreateVersion7(), new PlacedModel(Infantry, Pl(16 + i * 1.5, 18)))).ToArray();
    static readonly Guid RiderUnit = Guid.CreateVersion7(), SquadUnit = Guid.CreateVersion7();

    static Guid Id(Piece p) => p.Volumes[0].Id;
    static ContactBody[] Bodies() => [.. Riders.Select(r => new ContactBody(r.Id, RiderUnit, r.Start.Body, r.Start.Placement)),
        .. Squad.Select(s => new ContactBody(s.Id, SquadUnit, s.At.Body, s.At.Placement))];

    static MoveAskRequest Ask(string key, double? minimum = null) => new(key, Riders, 16, [Id(Building)], [Id(Wood)], 6, Terrain, Size, Squad.Select(s => s.At).ToList(),
        Bodies(), Separation: 1, Dangerous: [Id(Pit)], Unstable: [Id(Ruin)], UnstableOver: 6, MinDistance: minimum);

    static double[] Flat(Point2[] points) => points.SelectMany(p => new[] { p.X, p.Y }).ToArray();

    static List<string> Triangles(double[] flat) =>
        Enumerable.Range(0, flat.Length / 6).Select(i => string.Join(",", flat.Skip(6 * i).Take(6).Select(v => v.ToString("R")))).Order().ToList();

    [Theory]
    [InlineData(null)]
    [InlineData(5.0)]
    public void The_kept_area_is_the_geometrys_and_its_shares_are_all_of_it(double? minimum)
    {
        Facade.MoveAskOpen(W(Ask("area", minimum)));
        foreach (var m in Riders)
        {
            var whole = ReachOf(m.Start).Bands(minimum is { } least ? _ => least : null);
            var kept = R<FlatBands>(Facade.MoveAskArea(W(new MoveAreaRequest("area", m.Id))));
            Assert.Equal(Flat([.. whole.Clear]), kept.Clear);
            Assert.Equal(Flat([.. whole.Difficult]), kept.Difficult);
            Assert.Equal(Flat([.. whole.Dangerous]), kept.Dangerous);
            var shares = Enumerable.Range(0, 3).Select(part => R<FlatBands>(Facade.MoveAskArea(W(new MoveAreaRequest("area", m.Id, part, 3))))).ToList();
            Assert.Equal(Triangles(kept.Clear), Triangles(shares.SelectMany(s => s.Clear).ToArray()));
            Assert.Equal(Triangles(kept.Difficult), Triangles(shares.SelectMany(s => s.Difficult).ToArray()));
            Assert.Equal(Triangles(kept.Dangerous), Triangles(shares.SelectMany(s => s.Dangerous).ToArray()));
        }
    }

    [Theory]
    [InlineData(4, 0, false)]     // short moves on open ground
    [InlineData(8, 3, true)]      // the lead through the wood: the unit is held to the cap
    [InlineData(-6, 12, false)]   // round the pit and the ruin
    public void A_frame_measures_what_the_one_off_routes_measure(double dx, double dy, bool capped)
    {
        Facade.MoveAskOpen(W(Ask("frame")));
        var targets = Riders.ToDictionary(r => r.Id, r => Pl(r.Start.Placement.Position.X + dx, r.Start.Placement.Position.Y + dy));
        var frame = R<MoveFrame>(Facade.MoveAskFrame(W(new MoveFrameRequest("frame", targets))));
        var routes = Riders.Select(r => new RouteModel(r.Id, r.Start, targets[r.Id].Position.Horizontal)).ToList();
        var request = new RoutesRequest(routes, 16, [Id(Building)], [Id(Wood)], 6, Terrain, Size, Squad.Select(s => s.At).ToList(), Dangerous: [Id(Pit)],
            Unstable: [Id(Ruin)], UnstableOver: 6);
        var plain = R<RouteFound[]>(Facade.MoveRoutes(W(request)));
        var entered = plain.Any(r => r.EntersDifficult);
        Assert.Equal(capped, entered);
        Assert.Equal(entered ? 6 : 16, frame.Allowance);
        if (entered) plain = R<RouteFound[]>(Facade.MoveRoutes(W(request with { Capped = true })));
        Assert.Equal(plain.Select(r => r.Id), frame.Routes.Select(r => r.Id));
        foreach (var (a, b) in plain.Zip(frame.Routes))
        {
            Assert.Equal(a.Distance, b.Distance, 6);
            Assert.Equal(a.Dangerous, b.Dangerous);
        }
        var contacts = R<ContactFound[]>(Facade.Contacts(W(new ContactsRequest(Bodies(), targets, Terrain,
            new ContactTerms(1, false, true, new ContactMove(16, [Id(Building)], [Id(Wood)], 6), Size, entered ? 6 : null)))));
        Assert.Equal(contacts.OrderBy(c => c.ModelId), frame.Contacts.OrderBy(c => c.ModelId));
    }

    [Fact]
    public void A_frame_names_a_landing_on_a_base_and_one_through_the_squad()
    {
        Facade.MoveAskOpen(W(Ask("contacts")));
        var targets = new Dictionary<Guid, Placement>
        {
            [Riders[0].Id] = Pl(16, 18),                                    // on a squad model's base
            [Riders[1].Id] = Riders[1].Start.Placement,                     // where it stands
            [Riders[2].Id] = Pl(15.2, 21),                                  // past the squad: round it
        };
        var frame = R<MoveFrame>(Facade.MoveAskFrame(W(new MoveFrameRequest("contacts", targets))));
        Assert.Contains(frame.Contacts, c => c.ModelId == Riders[0].Id && c.Kind == ContactKind.OnBase);
        Assert.Equal([Riders[0].Id, Riders[2].Id], frame.Routes.Select(r => r.Id));
        var routesOnly = R<MoveFrame>(Facade.MoveAskFrame(W(new MoveFrameRequest("contacts", targets, Contacts: false))));
        Assert.Empty(routesOnly.Contacts);
    }

    /// <summary>The riders' Ask with a jump: the lead may take 6", the second one 3" from a walk already 6" shorter, the third none.</summary>
    static MoveAskRequest Jumping(string key) => Ask(key) with
    {
        Models = [Riders[0] with { Jump = new JumpTake(6) }, Riders[1] with { Slowed = 6, Jump = new JumpTake(3, 2) }, Riders[2]],
    };

    static MoveReach ReachOf(int i) => i switch
    {
        0 => ReachOf(Riders[0].Start, 16, new JumpTerms(6)),
        1 => ReachOf(Riders[1].Start, 10, new JumpTerms(3, 2)),
        _ => ReachOf(Riders[2].Start),
    };

    static MoveReach ReachOf(PlacedModel start, double allowance = 16, JumpTerms? jump = null) => MoveReach.Build(start, allowance, Volumes(Building), Volumes(Wood), 6, Size,
        Squad.Select(s => s.At).ToList(), Volumes(Terrain), Volumes(Pit), Volumes(Ruin), 6, jump: jump);

    static List<WorldVolume> Volumes(params Piece[] pieces) => pieces.SelectMany(p => p.WorldVolumes()).ToList();

    [Fact]
    public void The_area_with_the_jumps_is_the_geometrys_and_its_shares_are_all_of_it()
    {
        Facade.MoveAskOpen(W(Jumping("jumps")));
        Guid[] ids = [.. Riders.Select(r => r.Id)];
        var expected = MoveReach.JumpUnion([ReachOf(0), ReachOf(1), ReachOf(2)]);
        var whole = R<FlatBands>(Facade.MoveAskJumpArea(W(new MoveJumpAreaRequest("jumps", ids))));
        Assert.NotEmpty(whole.Jump!);
        Assert.Equal(Flat([.. expected.Clear]), whole.Clear);
        Assert.Equal(Flat([.. expected.Jump!]), whole.Jump);
        var shares = Enumerable.Range(0, 3).Select(part => R<FlatBands>(Facade.MoveAskJumpArea(W(new MoveJumpAreaRequest("jumps", ids, part, 3))))).ToList();
        foreach (var band in new Func<FlatBands, double[]>[] { b => b.Clear, b => b.Difficult, b => b.Dangerous, b => b.Jump! })
            Assert.Equal(Triangles(band(whole)), Triangles(shares.SelectMany(band).ToArray()));
        Assert.Null(R<FlatBands>(Facade.MoveAskArea(W(new MoveAreaRequest("jumps", ids[0])))).Jump);
    }

    [Theory]
    [InlineData(0, -4, 19, true)]      // further than its 16" walk: the jump makes up the rest
    [InlineData(1, -4, 5, false)]      // a walk its 10" still takes
    [InlineData(1, 0.4, 10.5, true)]   // past that, with the 2" the jump takes off
    public void A_frames_route_says_where_the_jump_lies(int rider, double dx, double dy, bool jumps)
    {
        Facade.MoveAskOpen(W(Jumping("leap")));
        var from = Riders[rider].Start.Placement.Position;
        var to = new Point2(from.X + dx, from.Y + dy);
        var frame = R<MoveFrame>(Facade.MoveAskFrame(W(new MoveFrameRequest("leap", new Dictionary<Guid, Placement> { [Riders[rider].Id] = Pl(to.X, to.Y) }))));
        var expected = ReachOf(rider).Route(to);
        var found = Assert.Single(frame.Routes);
        Assert.Equal(jumps, expected.Jump is not null);
        Assert.Equal(expected.Jump, found.Jump);
        Assert.Equal(expected.Points, found.Points);
        Assert.Equal(expected.Distance, found.Distance);
        Assert.DoesNotContain(frame.Contacts, c => c.Kind == ContactKind.Crosses);
        if (expected.Jump is not { } at) return;
        // The path a recorded jump is drawn on again (MoveRoutes with the jump stated) is the one it was made on.
        var made = new MoveJump(expected.Points[at], expected.Points[at + 1]);
        var again = Assert.Single(R<RouteFound[]>(Facade.MoveRoutes(W(new RoutesRequest([new RouteModel(Riders[rider].Id, Riders[rider].Start, to, rider == 1 ? 8 : null, made)], 16,
            [Id(Building)], [Id(Wood)], 6, Terrain, Size, Squad.Select(s => s.At).ToList(), Dangerous: [Id(Pit)], Unstable: [Id(Ruin)], UnstableOver: 6)))));
        Assert.NotNull(again.Jump);
        Assert.Equal(found.Distance, again.Distance, 6);
        Assert.Equal(made.To, again.Points[again.Jump!.Value + 1]);
    }

    [Fact]
    public void A_closed_ask_is_gone()
    {
        Facade.MoveAskOpen(W(Ask("closed")));
        Assert.True(R<bool>(Facade.MoveAskClose(W(new MoveKeyRequest("closed")))));
        Assert.False(R<bool>(Facade.MoveAskClose(W(new MoveKeyRequest("closed")))));
        Assert.Throws<KeyNotFoundException>(() => Facade.MoveAskArea(W(new MoveAreaRequest("closed", Riders[0].Id))));
    }
}

/// <summary>The tests that open move Asks: four at most are kept at a time (MoveAsks), so they run one after another.</summary>
[CollectionDefinition(Name)]
public class KeptAsks { public const string Name = "kept move Asks"; }
