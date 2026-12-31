using Tabletop.Content;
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
/// The built-in bunkers as the repo catalog declares them, centred at (26, 24) and unturned: the front, with its slits, faces y 0; the walls are 0.5" thick
/// under a roof at 3", and a doorway is at the back. Played under strict.
/// </summary>
public class BunkerPlayTests
{
    const double X = 26, Y = 24, AtSlit = Y - 1.75 + 0.65;

    public static TheoryData<string, string> Cases
    {
        get
        {
            var cases = new TheoryData<string, string>();
            foreach (var edition in new[] { RuleSets.Gf360Id, RuleSets.Gf351Id, RuleSets.Aof36Id }) foreach (var id in new[] { "bunker", "bunker-long" }) cases.Add(edition, id);
            return cases;
        }
    }

    static readonly IReadOnlyDictionary<string, BuiltinTerrain> Catalog = Read();

    static IReadOnlyDictionary<string, BuiltinTerrain> Read()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "Tabletop.sln"))) d = d.Parent;
        return BuiltinTerrain.FromCatalog(File.ReadAllText(Path.Combine(d!.FullName, "client/content/builtin/catalog.json")));
    }

    static TerrainPlacement Piece(string id) => new(Guid.CreateVersion7(), VisualRef.OfBuiltin(id), new Point3(X, Y, 0), new Yaw(0), 1,
        [.. Catalog[id].Volumes.Select(v => new TerrainVolume(Guid.CreateVersion7(), v))]);

    /// <summary>The middle of the slit furthest along x, and of the first doorway.</summary>
    static (double Slit, double Door) Openings(string id) => id == "bunker" ? (X + 1.525, X - 1.1) : (X + 4.2, X - 3.1);

    static (Sim Sim, Unit A, Unit B) Table(string edition, string id, double height = 1.5, double wide = 1.26)
    {
        Unit Sized(Unit u) => u with { Models = [.. u.Models.Select(m => m with { Height = height, Base = Base.Circle(wide) })] };
        var (a, b) = (Sized(Unit("A", "4+", "4+", [], 1, [])), Sized(Unit("B", "4+", "4+", [], 1, [])));
        var state = State([a], [b], enforcement: Enforcement.Strict, terrain: [Piece(id)]);
        return (edition == RuleSets.Aof36Id ? Sim.Aof(state, 4, 4, 4, 4) : Sim.Gf(edition, state, 4, 4, 4, 4), a, b);
    }

    static ModelRelocation At(Sim sim, Unit unit, double x, double y, double z = 0) =>
        new(unit.Models[0].Id, sim.Model(unit.Models[0].Id).Location, new OnTable(new Placement(new Point3(x, y, z), new Yaw(0))));

    static bool Sees(Sim sim, Unit from, Unit to) => Sight.From(sim.State, from.Id).CanSee(from.Models[0].Id, to.Models[0].Id);

    [Theory, MemberData(nameof(Cases))]
    public void A_model_at_a_slit_sees_out_and_is_seen_from_there(string edition, string id)
    {
        foreach (var height in new[] { 1.25, 1.5, 1.89 })
            foreach (var away in new[] { 3.0, 12, 20 })
            {
                var (sim, inside, outside) = Table(edition, id, height);
                var x = Openings(id).Slit;
                sim.Append([new ModelsMoved([At(sim, inside, x, AtSlit), At(sim, outside, x, Y - 2.25 - away)])]);
                Assert.True(Sees(sim, inside, outside), $"out: {height}\" tall, {away}\" away");
                Assert.True(Sees(sim, outside, inside), $"in: {height}\" tall, {away}\" away");
                Assert.False(GfRolls.InCover(sim.State, outside.Id, [inside.Models[0].Id], ignoresSightObstructions: false));
                Assert.True(GfRolls.InCover(sim.State, inside.Id, [outside.Models[0].Id], ignoresSightObstructions: false));
            }
    }

    [Theory, MemberData(nameof(Cases))]
    public void A_model_behind_a_solid_part_of_the_wall_is_not_seen(string edition, string id)
    {
        var (sim, inside, outside) = Table(edition, id);
        var solid = id == "bunker" ? X + 1.75 : X;                 // the back wall beside or between the doorways
        sim.Append([new ModelsMoved([At(sim, inside, solid, Y + 1), At(sim, outside, solid, Y + 10)])]);
        Assert.False(Sees(sim, outside, inside));
        Assert.False(Sees(sim, inside, outside));
        sim.Append([new ModelsMoved([At(sim, inside, Openings(id).Door, Y + 1), At(sim, outside, Openings(id).Door, Y + 10)])]);
        Assert.True(Sees(sim, outside, inside));                                                                   // and through the doorway it is
    }

    static void Goes(string edition, string id, double wide, (double X, double Y, double Z) from, (double X, double Y, double Z) to, bool may = true)
    {
        var (sim, unit, _) = Table(edition, id, wide: wide);
        sim.Append([new ModelsMoved([At(sim, unit, from.X, from.Y, from.Z)])]);
        sim.Start(GfNames.RushSeq, new SequenceContext(unit.Id, [], [], GfNames.Rush));
        var answer = new Destinations([At(sim, unit, to.X, to.Y, to.Z)]);
        var breach = ((GrimdarkFutureRules)sim.State.Rules).AnswerBreach(sim.State, sim.AskFor(Samples.Team1), answer);
        if (!may) { Assert.NotNull(breach); return; }
        Assert.Null(breach?.Detail);
        sim.Answer(Samples.Team1, answer);
        Assert.Equal(new Point3(to.X, to.Y, to.Z), ((OnTable)sim.Model(unit.Models[0].Id).Location).Placement.Position);
    }

    [Theory, MemberData(nameof(Cases))]
    public void A_32_mm_and_a_40_mm_base_walk_in_through_the_doorway(string edition, string id)
    {
        var door = Openings(id).Door;
        foreach (var wide in new[] { 1.26, 1.575 }) Goes(edition, id, wide, (door, Y + 5, 0), (door, Y - 0.5, 0));
    }

    [Theory, MemberData(nameof(Cases))]
    public void Nobody_walks_through_the_wall_or_out_of_a_slit(string edition, string id) =>
        Goes(edition, id, 1.26, (Openings(id).Slit, AtSlit, 0), (Openings(id).Slit, Y - 3.5, 0), may: false);

    [Theory, MemberData(nameof(Cases))]
    public void A_model_stands_on_the_roof_moves_there_and_climbs_up_by_the_doorway(string edition, string id)
    {
        var (sim, unit, _) = Table(edition, id);
        Assert.Null(((GrimdarkFutureRules)sim.State.Rules).PlacementBreach(sim.State, [At(sim, unit, X, Y, 3)])?.Detail);
        Goes(edition, id, 1.26, (X - 2, Y, 3), (X + 2, Y + 1, 3));
        var door = Openings(id).Door;
        Goes(edition, id, 1.26, (door, Y + 4, 0), (door, Y + 1, 3));
        if (id == "bunker-long") Goes(edition, id, 1.26, (X, Y - 3.5, 0), (X, Y - 1, 3), may: false);              // the impassable wall is no way up
    }
}
