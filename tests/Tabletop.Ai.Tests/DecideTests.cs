using Tabletop.Ai.Thinking;
using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

/// <summary>What the AI answers through its one door, Decide.</summary>
public class DecideTests
{
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
    static AskAnswer Answer(TestGame g, TimeSpan? limit = null) => Assert.IsType<AnswerAsk>(g.Player.Decide(limit ?? Limit, default)!.Command).Answer;

    static TestGame Facing(double apart = 14, IReadOnlyList<Marker>? markers = null, IReadOnlyList<TerrainPlacement>? terrain = null)
    {
        var g = new TestGame(markers: markers, terrain: terrain);
        g.Stand(g.MyUnits[1], 30, 14); g.Stand(g.TheirUnits[1], 30, 14 + apart); g.Stand(g.TheirUnits[4], 50, 14 + apart, step: 2.5);
        g.Facts();
        g.Play(new RoundStarted(1, [g.MyTeam, g.TheirTeam], []));
        return g;
    }

    [Fact]
    public void With_no_time_at_all_it_still_answers()
    {
        var g = Facing();
        g.Open(AskQuestions.Activate, new Options(TestGame.Offers([g.MyUnits[1]])));
        Assert.EndsWith("/Hold", Assert.IsType<Chosen>(Answer(g, TimeSpan.Zero)).OptionId);
    }

    [Fact]
    public void A_unit_walled_in_still_answers_every_question()
    {
        static TerrainPlacement Wall(double x, double y, double w, double l) => new(Guid.CreateVersion7(), VisualRef.OfBuiltin("wall"), new Point3(x, y, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(w, l), new Point2(0, 0), new Yaw(0), 0, 6, TerrainDeclarations.Impassable | TerrainDeclarations.BlocksLineOfSight, null))]);
        var g = Facing(terrain: [Wall(33.2, 12.8, 9, 0.8), Wall(33.2, 15.2, 9, 0.8), Wall(28.8, 14, 0.8, 1.6), Wall(37.6, 14, 0.8, 1.6)]);
        g.Open(AskQuestions.Activate, new Options(TestGame.Offers([g.MyUnits[1]])));
        Assert.NotNull(Answer(g));
        var move = g.Open("move", TestGame.Region(g.MyUnits[1], 6) with { ImpassableVolumeIds = [.. g.Board.Table.Terrain.SelectMany(t => t.WorldVolumes()).Select(v => v.Id)] }, pass: true);
        Assert.NotNull(Answer(g));
    }

    [Fact]
    public void The_move_goes_where_the_activation_was_picked_to_go()
    {
        var m = new Marker(Guid.CreateVersion7(), MarkerKind.Objective, new Point3(33, 26, 0), new Yaw(0), 1.5, null, VisualRef.OfBuiltin("objective"));
        var g = new TestGame(markers: [m]);
        g.Stand(g.MyUnits[1], 30, 13); g.Stand(g.TheirUnits[3], 4, 46);
        g.Facts();
        g.Play(new RoundStarted(2, [g.MyTeam, g.TheirTeam], []));
        var ask = g.Open(AskQuestions.Activate, new Options(TestGame.Offers([g.MyUnits[1]])));
        g.Close(ask, Answer(g));
        g.Open("move", TestGame.Region(g.MyUnits[1], 12), pass: true);
        var moves = Assert.IsType<Destinations>(Answer(g)).Moves;
        Assert.Contains(moves, x => ((OnTable)x.To).Placement.Position.Horizontal.DistanceTo(m.Position.Horizontal) <= 3.63);
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(21.6, false)]      // its lead model within 1" of the other unit
    public void A_unit_never_lands_within_an_inch_of_another(double y, bool lands)
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[1], 30, 13); g.Stand(g.MyUnits[2], 33.2, 23.5, step: 3);
        var s = g.Table().Situation;
        Assert.Equal(lands, Answers.Moving.Towards(TestGame.Region(g.MyUnits[1], 12), s, g.MyUnits[1].Models[2].Id, new Point2(33.2, y)) is not null);
    }

    [Fact]
    public void Shooting_goes_where_it_is_worth_most()
    {
        var g = Facing(apart: 10);
        var rifles = g.MyUnits[1].Models.SelectMany(x => x.Weapons).Where(w => w.Name == "Heavy Rifle").Select(w => w.Id).ToList();
        g.Open("declare_targets", new Assignment([new AskOption("Heavy Rifle", "Heavy Rifle", rifles)], [g.TheirUnits[4].Id, g.TheirUnits[1].Id], 2), pass: true);
        var aimed = Assert.IsType<Assigned>(Answer(g));
        Assert.Equal("Heavy Rifle", Assert.Single(aimed.Targets).Key);
    }

    [Fact]
    public void The_least_useful_model_is_taken_first_and_the_hero_last()
    {
        var g = new TestGame();
        var unit = g.MyUnits[0];
        g.Stand(unit, 30, 10);
        g.Facts();
        g.Open("remove_casualties", new Allocation([.. unit.Models.Select(m => m.Id)], 4));
        var counts = Assert.IsType<Allocated>(Answer(g)).Counts;
        Assert.Equal(unit.Models.Take(4).Select(m => m.Id).ToHashSet(), counts.Keys.ToHashSet());      // the four Heavy Rifles, not the Fusion Rifle or the Master Brother
    }

    [Fact]
    public void It_strikes_back()
    {
        var g = Facing(apart: 2);
        g.Open("strike_back", new Options([new AskOption("strike", "Strike back", [g.MyUnits[1].Id]), new AskOption("pass", "Don't", [])]));
        Assert.Equal("strike", Assert.IsType<Chosen>(Answer(g)).OptionId);
    }

    [Fact]
    public void A_level_and_a_seed_play_the_same_way_twice()
    {
        static string Once()
        {
            var g = Facing();
            g.Open(AskQuestions.Activate, new Options(TestGame.Offers([g.MyUnits[1]])));
            return Assert.IsType<Chosen>(Answer(g)).OptionId[33..];
        }
        Assert.Equal(Once(), Once());
    }
}
