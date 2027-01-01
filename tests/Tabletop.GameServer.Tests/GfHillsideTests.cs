using Tabletop.Content;
using Tabletop.Engine.Dispatch;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// The catalog's hillside pieces, joined and stacked, under strict. 3.6.1 p.12 Steep: "Units moving onto steep terrain count it as being in Difficult terrain, but units moving
/// off it count it as open terrain"; Climbable: "any terrain piece that is up to 3” tall may be climbed as part of a unit’s move". A Rush is 12", 6" in difficult terrain.
/// </summary>
public class GfHillsideTests
{
    public static TheoryData<string> Editions => [RuleSets.Gf360Id, RuleSets.Gf351Id, RuleSets.Aof36Id];

    static readonly IReadOnlyDictionary<string, BuiltinTerrain> Pieces = Read();

    static IReadOnlyDictionary<string, BuiltinTerrain> Read()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(d!.FullName, "Tabletop.sln"))) d = d.Parent;
        return BuiltinTerrain.FromCatalog(File.ReadAllText(Path.Combine(d.FullName, "client/content/builtin/catalog.json")));
    }

    static TerrainPlacement Put(string id, double x, double y, double z = 0, double yaw = 0) =>
        new(Guid.CreateVersion7(), VisualRef.OfBuiltin(id), new Point3(x, y, z), new Yaw(yaw), 1, [.. Pieces[id].Volumes.Select(v => new TerrainVolume(Guid.CreateVersion7(), v))]);

    /// <summary>x 12..36 and 36..60 at 2", y 24..36; on them x 24..48 at 4", y 27..39; a path up to the first tier at x 20, y 18..24.</summary>
    static TerrainPlacement[] Hill() => [Put("hillside", 24, 30), Put("hillside", 48, 30), Put("hillside", 36, 33, 2), Put("hillside-path", 20, 21)];

    static Sim Rushing(string edition, TerrainPlacement[] terrain, (double X, double Y, double Z) at, out Guid model)
    {
        var unit = Unit("A", "4+", "4+", [], 1, []);
        var state = State([unit], [Unit("B", "4+", "4+", [], 1, [])], enforcement: Enforcement.Strict, terrain: terrain);
        var sim = edition == RuleSets.Aof36Id ? Sim.Aof(state, 4, 4, 4, 4) : Sim.Gf(edition, state, 4, 4, 4, 4);
        model = unit.Models[0].Id;
        sim.Append([new ModelsMoved([To(sim, model, at)])]);
        sim.Start(GfNames.RushSeq, new SequenceContext(unit.Id, [], [], GfNames.Rush));
        return sim;
    }

    static ModelRelocation To(Sim sim, Guid model, (double X, double Y, double Z) at) =>
        new(model, sim.Model(model).Location, new OnTable(new Placement(new Point3(at.X, at.Y, at.Z), new Yaw(0))));

    static string? Refusal(string edition, TerrainPlacement[] terrain, (double, double, double) from, (double, double, double) to)
    {
        var sim = Rushing(edition, terrain, from, out var model);
        return ((GrimdarkFutureRules)sim.State.Rules).AnswerBreach(sim.State, sim.AskFor(Samples.Team1), new Destinations([To(sim, model, to)]))?.Detail;
    }

    [Theory, MemberData(nameof(Editions))]
    public void Climbing_a_tier_is_held_to_six_inches(string edition)
    {
        Assert.Null(Refusal(edition, Hill(), (40, 20, 0), (40, 25.5, 2)));
        Assert.NotNull(Refusal(edition, Hill(), (50, 20, 0), (50, 29, 2)));
        Assert.Null(Refusal(edition, Hill(), (30, 25.5, 2), (30, 30, 4)));
        Assert.NotNull(Refusal(edition, Hill(), (30, 25.5, 2), (30, 34, 4)));
        Assert.Null(Refusal(edition, Hill(), (30, 21, 0), (30, 26.7, 2)));
    }

    [Theory, MemberData(nameof(Editions))]
    public void The_path_up_is_open_ground(string edition) => Assert.Null(Refusal(edition, Hill(), (20, 17, 0), (20, 28, 2)));

    [Theory, MemberData(nameof(Editions))]
    public void Joined_pieces_are_one_hill_to_walk_along_and_off(string edition)
    {
        Assert.Null(Refusal(edition, Hill(), (31, 25.5, 2), (42, 25.5, 2)));     // across the join
        Assert.Null(Refusal(edition, Hill(), (35, 25.5, 2), (41, 17, 0)));       // along, over the join and off
        Assert.Null(Refusal(edition, Hill(), (38, 30, 4), (38, 19, 0)));         // down both tiers
        Assert.Null(Refusal(edition, Hill(), (45, 31, 4), (55, 31, 2)));         // off the upper tier's end
    }

    [Theory, MemberData(nameof(Editions))]
    public void A_cliff_is_gone_round(string edition)
    {
        TerrainPlacement[] faced = [.. Hill(), Put("hillside-cliff", 42, 23.25)];
        Assert.NotNull(Refusal(edition, faced, (42, 20, 0), (42, 25.5, 2)));
        Assert.Null(Refusal(edition, Hill(), (42, 20, 0), (42, 25.5, 2)));
        Assert.NotNull(Refusal(edition, [Put("hillside-cliff", 42, 23.25)], (42, 20, 0), (42, 23.25, 4)));
    }

    [Fact]
    public void A_flush_face_of_two_tiers_is_climbed_only_over_a_ledge()
    {
        TerrainPlacement[] flush = [Put("hillside", 24, 30), Put("hillside", 24, 30, 2)];
        Assert.NotNull(Refusal(RuleSets.Gf360Id, flush, (24, 20, 0), (24, 25.5, 4)));
    }

    [Theory]
    [InlineData(20, 26, 2, 52, 26, 2, true)]     // along the lower tier, over the join
    [InlineData(30, 31, 4, 46, 35, 4, true)]     // on the upper tier
    [InlineData(36, 27.7, 4, 36, 25.5, 2, true)]   // from the edge down to the ledge
    [InlineData(36, 20, 0, 36, 45, 0, false)]    // through the hill
    public void Sight_runs_over_the_tops_and_not_through(double ax, double ay, double az, double bx, double by, double bz, bool clear)
    {
        static PlacedModel Model(double x, double y, double z) => new(new ModelBody(Base.Circle(1.26), 1.25), new Placement(new Point3(x, y, z), new Yaw(0)));
        var volumes = Hill().SelectMany(p => p.WorldVolumes()).ToList();
        Assert.Equal(clear, LineOfSight.Check(Model(ax, ay, az), Model(bx, by, bz), volumes).Clear);
    }
}
