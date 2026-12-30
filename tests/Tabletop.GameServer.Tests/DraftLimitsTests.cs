using Tabletop.Content;
using Tabletop.Content.Tests;
using Tabletop.Engine.Setup;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.GameServer.Tests;

/// <summary>Security review M4, M6 and the content-path review: what one draft may hold.</summary>
public class DraftLimitsTests
{
    static readonly TableState Empty = new(Guid.CreateVersion7(), null, new TableSize(72, 48), VisualRef.OfBuiltin("grass"), [], [], []);
    static TerrainPlacement Hill(double x = 10, double y = 10) => TableStateTests.Sample().Terrain[0] with { Id = Guid.CreateVersion7(), Position = new Point3(x, y, 0) };
    static Marker Objective(string? label = null, double diameter = 3) => new(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(5, 5, 0), new Yaw(0), diameter, label, VisualRef.OfBuiltin("objective-ring"));
    static TerrainVolume Volume(double bottom = 0, double top = 2, string? notes = null) =>
        new(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(2, 2), new Point2(0, 0), new Yaw(0), bottom, top, TerrainDeclarations.None, notes));
    static string? Refusal(TableState d, SetupEdit e) { var next = DraftEditor.Apply(d, e, out var missing); Assert.True(next is null == missing is not null); return missing; }

    /// <summary>Every declaration the catalog may give a volume is accepted (the built-in ruins and quicksand are dangerous on Rush and
    /// Charge); a bit no declaration names is refused.</summary>
    [Fact]
    public void Every_named_declaration_is_accepted_and_an_unnamed_bit_refused()
    {
        var all = Enum.GetValues<TerrainDeclarations>().Aggregate(TerrainDeclarations.None, (a, d) => a | d);
        TerrainPlacement With(TerrainDeclarations d) => Hill() with { Volumes = [new TerrainVolume(Guid.CreateVersion7(), Volume().Volume with { Declarations = d })] };
        Assert.Null(Refusal(Empty, new AddTerrain(With(all))));
        Assert.Null(Refusal(Empty, new AddTerrain(With(TerrainDeclarations.DangerousOnRushCharge | TerrainDeclarations.Cover))));
        Assert.Null(Refusal(Empty, new AddTerrain(With(TerrainDeclarations.Steep | TerrainDeclarations.Cover))));
        Assert.NotNull(Refusal(Empty, new AddTerrain(With((TerrainDeclarations)((int)all + 1)))));
    }

    [Fact]
    public void A_draft_holds_128_pieces_and_a_piece_32_volumes()
    {
        TerrainPlacement Of(int volumes) => Hill() with { Volumes = Enumerable.Range(0, volumes).Select(_ => Volume()).ToList() };
        TableState Holding(int pieces) => Empty with { Terrain = Enumerable.Range(0, pieces).Select(_ => Of(1)).ToList() };
        Assert.Null(Refusal(Holding(127), new AddTerrain(Of(32))));
        Assert.Equal("more than 128 terrain pieces", Refusal(Holding(128), new AddTerrain(Of(1))));
        var over = Of(33);
        Assert.Equal($"terrain {over.Id} has more than 32 volumes", Refusal(Empty, new AddTerrain(over)));
    }

    [Fact]
    public void A_draft_holds_1024_volumes_and_16000_characters_of_notes_in_all()
    {
        TerrainPlacement Of(int volumes, string? notes = null) => Hill() with { Id = Guid.NewGuid(), Volumes = Enumerable.Range(0, volumes).Select(_ => Volume(notes: notes)).ToList() };
        var volumes = Empty with { Terrain = Enumerable.Range(0, 32).Select(_ => Of(32)).ToList() };
        Assert.Null(DraftLimits.Default.Breach(volumes));
        Assert.Equal("more than 1024 terrain volumes on the table", Refusal(volumes, new AddTerrain(Of(1))));
        var notes = Empty with { Terrain = [Of(32, new string('n', 500))] };
        Assert.Null(DraftLimits.Default.Breach(notes));
        Assert.Equal("more than 16000 characters of terrain notes on the table", Refusal(notes, new AddTerrain(Of(1, "n"))));
    }

    [Fact]
    public void Terrain_volumes_and_markers_are_capped()
    {
        var full = Empty with { Terrain = Enumerable.Range(0, DraftLimits.Default.Terrain).Select(i => Hill(i % 60 + 1, 1)).ToList(), Markers = Enumerable.Range(0, DraftLimits.Default.Markers).Select(_ => Objective()).ToList() };
        Assert.NotNull(Refusal(full, new AddTerrain(Hill())));
        Assert.NotNull(Refusal(full, new AddSetupMarker(Objective())));
        Assert.Null(Refusal(full, new RemoveTerrain(full.Terrain[0].Id)));                       // removing from a full draft still works
        Assert.NotNull(Refusal(Empty, new AddTerrain(Hill() with { Volumes = Enumerable.Range(0, DraftLimits.Default.VolumesPerPiece + 1).Select(_ => Volume()).ToList() })));
        Assert.NotNull(Refusal(Empty, new ReplaceDraft(full with { Terrain = [.. full.Terrain, Hill()] })));
        Assert.Null(Refusal(Empty, new ReplaceDraft(full)));
    }

    [Theory]
    [InlineData(-1, 2)] [InlineData(2, 2)] [InlineData(0, 25)] [InlineData(0, double.NaN)]
    public void A_volume_spans_upward_within_24_inches(double bottom, double top) =>
        Assert.NotNull(Refusal(Empty, new AddTerrain(Hill() with { Volumes = [Volume(bottom, top)] })));

    [Fact]
    public void Text_is_bounded()
    {
        Assert.NotNull(Refusal(Empty, new AddSetupMarker(Objective(new string('a', 65)))));
        Assert.Null(Refusal(Empty, new AddSetupMarker(Objective(new string('a', 64)))));
        Assert.NotNull(Refusal(Empty, new AddTerrain(Hill() with { Volumes = [Volume(notes: new string('n', 501))] })));
        Assert.NotNull(Refusal(Empty, new SetTexture(VisualRef.OfBuiltin(new string('g', 65)))));
        Assert.NotNull(Refusal(Empty, new SetTexture(VisualRef.OfBuiltin("../../etc/passwd"))));
        Assert.NotNull(Refusal(Empty, new SetTexture(VisualRef.OfAsset(Guid.Empty))));
    }

    [Theory]
    [InlineData(0.4)] [InlineData(6.1)] [InlineData(double.PositiveInfinity)]
    public void A_marker_is_half_an_inch_to_six_across(double diameter) => Assert.NotNull(Refusal(Empty, new AddSetupMarker(Objective(diameter: diameter))));

    [Fact]
    public void Positions_and_yaws_are_finite_and_near_the_table()
    {
        Assert.NotNull(Refusal(Empty, new AddTerrain(Hill(double.NaN, 1))));
        Assert.NotNull(Refusal(Empty, new AddTerrain(Hill(1e9, 1))));
        Assert.Null(Refusal(Empty, new AddTerrain(Hill(72 + 30, 4))));                             // beside the table, as the generators leave pieces
        var hill = Hill();
        var d = DraftEditor.Apply(Empty, new AddTerrain(hill), out _)!;
        Assert.NotNull(Refusal(d, new MoveTerrain(hill.Id, new Point3(1, 1, 0), new Yaw(double.NaN))));
        Assert.NotNull(Refusal(d, new ScaleTerrain(hill.Id, 1000)));
    }

    [Fact]
    public void A_zone_style_names_its_own_shapes()
    {
        Assert.Null(Refusal(Empty, new SetZoneStyle(ZoneStyles.Spearhead, ZoneStyles.ShapesOf(ZoneStyles.Spearhead))));
        Assert.NotNull(Refusal(Empty, new SetZoneStyle(ZoneStyles.Spearhead, ["no-such/1", "spearhead/2"])));
        Assert.NotNull(Refusal(Empty, new SetZoneStyle("nonsense", ["frontline/1"])));
        Assert.NotNull(Refusal(Empty, new SetZoneStyle(ZoneStyles.Frontline, ["frontline/1", "frontline/1"])));
        Assert.NotNull(Refusal(Empty, new ReplaceDraft(Empty with { Zones = [new DeploymentZone(Guid.NewGuid(), "bogus/1", 1)] })));
    }

    /// <summary>The largest draft the limits allow, its text all characters JSON escapes to six bytes, still loads as one ReplaceDraft frame, and a
    /// burst of edits that each send it out again stays under what a socket queues.</summary>
    [Theory]
    [InlineData('n')] [InlineData('<')] [InlineData('é')]
    public void A_full_draft_fits_the_draft_frame_cap_and_a_burst_the_outbound_queue(char text)
    {
        var l = DraftLimits.Default;
        var piece = Hill() with { Mesh = VisualRef.OfAsset(Guid.NewGuid()), Volumes = Enumerable.Range(0, l.Volumes / l.Terrain).Select(_ => Volume(notes: new string(text, l.AllNotes / l.Volumes))).ToList() };
        var full = Empty with
        {
            Name = new string(text, 200),
            Terrain = Enumerable.Range(0, l.Terrain).Select(_ => piece with { Id = Guid.NewGuid() }).ToList(),
            Markers = Enumerable.Range(0, l.Markers).Select(_ => Objective(new string(text, l.Label))).ToList(),
            Zones = ZoneStyles.ShapesOf(ZoneStyles.FreeForAll).Select((s, i) => new DeploymentZone(Guid.NewGuid(), s, i + 1)).ToList(),
        };
        Assert.Null(l.Breach(full));
        var bytes = System.Text.Encoding.UTF8.GetByteCount(WireJson.Serialize(new EditMessage(Guid.NewGuid(), new ReplaceDraft(full))));
        var options = new Configuration.GameServerOptions { DbConnection = "", StytchProjectId = "", StytchJwksUrl = "" };
        Assert.True(bytes < options.DraftFrameBytes, $"{bytes} bytes against a {options.DraftFrameBytes} byte cap");
        Assert.True((long)bytes * options.ActionRate.Burst < options.Outbound.OutboundBytes, $"{bytes} bytes, {options.ActionRate.Burst} times");
    }

    [Fact]
    public void A_table_edge_over_144_inches_is_refused() => Assert.NotNull(Refusal(Empty, new SetTableSize(new TableSize(145, 48))));
}
