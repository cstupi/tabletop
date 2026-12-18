using Tabletop.Client.Core; using Tabletop.Content; using Tabletop.Geometry; using Tabletop.Protocol;
namespace Tabletop.Client.Tests;

/// <summary>The placement preview (terrain standing spec): the server's StandingTerms applied to the ghosts. A 4"×4" wood (cover and difficult) centred on
/// (10, 10) and a 4"×4" marsh (dangerous) on (30, 10); bases are 1" across.</summary>
public class StandingPreviewTests
{
    static WorldVolume Area(TerrainDeclarations d, double x) => new(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(4, 4), new Point2(0, 0), new Yaw(0), 0, 3, d, null),
        new TerrainTransform(new Point3(x, 10, 0), new Yaw(0), 1));
    static readonly WorldVolume Wood = Area(TerrainDeclarations.Cover | TerrainDeclarations.Difficult, 10), Marsh = Area(TerrainDeclarations.Dangerous, 30);
    static readonly IReadOnlyList<WorldVolume> Volumes = [Wood, Marsh];
    static StandingTerms Terms(int needed, bool wholeBase = true) => new([Wood.Id], wholeBase, needed, [Wood.Id], [Marsh.Id]);
    static PlacedModel At(double x, double y = 10) => new(new ModelBody(Base.Circle(1), 1.5), new Placement(new Point3(x, y, 0), new Yaw(0)));

    static IReadOnlyList<string> Texts(StandingView? v) => v!.Chips.Select(c => c.Text).ToList();

    [Fact]
    public void Three_of_five_inside_a_wood_is_in_cover_and_in_difficult_ground()
    {
        IReadOnlyList<PlacedModel> models = [At(9), At(10), At(11), At(20), At(21)];
        var view = StandingPreview.Of(Terms(3), models, models, Volumes);
        Assert.Equal(["In cover · 3 of 5", "Difficult"], Texts(view));
        Assert.Equal(new Point3(14.2, 10, 1.5), view!.Anchor);
    }

    [Fact]
    public void Too_few_inside_says_how_many_are_needed()
    {
        IReadOnlyList<PlacedModel> models = [At(9), At(11), At(20), At(21), At(22)];
        Assert.Equal(["Difficult", "Not in cover · 2 of 5, needs 3"], Texts(StandingPreview.Of(Terms(3), models, models, Volumes)));
    }

    [Fact]
    public void Leaving_the_wood_for_the_marsh_names_what_it_leaves()
    {
        IReadOnlyList<PlacedModel> models = [At(29), At(31)];
        var view = StandingPreview.Of(Terms(2), models, models, Volumes, now: ["cover", "difficult"]);
        Assert.Equal(["Dangerous", "Leaves cover", "Leaves difficult ground"], Texts(view));
        Assert.Equal([StandingKind.Gains, StandingKind.Leaves, StandingKind.Leaves], view!.Chips.Select(c => c.Kind));
        Assert.Equal([TerrainEffects.Of(TerrainDeclarations.Dangerous).Colour, TerrainEffects.Open.Colour, TerrainEffects.Open.Colour], view.Chips.Select(c => c.Colour));   // what it gains on its badge colour
    }

    [Fact]
    public void Open_ground_is_said_when_nothing_applies()
    {
        IReadOnlyList<PlacedModel> models = [At(50), At(52)];
        var view = StandingPreview.Of(Terms(2), models, models, Volumes);
        Assert.Equal([StandingPreview.OpenWord], Texts(view));
        Assert.Equal(StandingKind.Open, view!.Chips.Single().Kind);
    }

    [Fact]
    public void A_whole_base_must_be_inside_for_several_models_and_the_centre_for_one()
    {
        IReadOnlyList<PlacedModel> rim = [At(11.8)];                      // centre inside, rim over the edge
        Assert.Equal(["In cover · 1 of 1", "Difficult"], Texts(StandingPreview.Of(Terms(1, wholeBase: false), rim, rim, Volumes)));
        Assert.Equal(["Difficult"], Texts(StandingPreview.Of(Terms(1, wholeBase: true), rim, rim, Volumes)));
    }

    [Fact]
    public void Terms_with_no_volumes_give_nothing_and_the_card_reads_the_server_sentence()
    {
        IReadOnlyList<PlacedModel> models = [At(10)];
        var strider = new StandingTerms([Wood.Id], false, 1, [], []);
        var view = StandingPreview.Of(strider, models, models, Volumes)!;
        Assert.Equal(["In cover · 1 of 1"], Texts(view));
        Assert.Equal(["In cover · 1 of 1: +1 to Defense rolls against shooting."], StandingPreview.Lines(view, new Dictionary<string, string> { ["cover"] = "+1 to Defense rolls against shooting." }));
    }

    [Fact]
    public void No_ghosts_no_preview() => Assert.Null(StandingPreview.Of(Terms(1), [At(10)], [], Volumes));
}
