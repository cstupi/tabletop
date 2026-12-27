using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Scenarios;

namespace Tabletop.Sim.Tests;

public class ClosingGoalTests
{
    [Fact]
    public void The_goal_is_the_nearest_enemy_model_on_the_table()
    {
        var c = ScenarioCompiler.Compile(new ScenarioBuilder("closing", 1).Army("Red", 2, 1).Army("Blue", 3, 1).Build());
        var models = c.Board.Armies.Select(a => a.Snapshot.Units.Select(u => u.Models[0].Id).ToList()).ToList();
        var (red, blue) = (models[0], models[1]);
        static ModelRelocation At(Guid model, double x) => new(model, new OnShelf(), new OnTable(new Placement(new Point3(x, 24, 0), new Yaw(0))));

        var applier = new EventApplier(c.Board, c.Info);
        applier.Apply(new GameEvent(1, null, new ModelsMoved([At(red[0], 10), At(red[1], 12)]), null));
        PolicyView View() => new(applier.Projection, c.Board, info: c.Info);
        Assert.Null(ClosingGoal.NearestEnemy(red[0], View()));                           // no enemy is on the table

        applier.Apply(new GameEvent(2, null, new ModelsMoved([At(blue[0], 40), At(blue[1], 30)]), null));
        Assert.Equal(new Point2(30, 24), ClosingGoal.NearestEnemy(red[0], View()));       // past the friend at 12, and before the enemy at 40
        Assert.Null(ClosingGoal.NearestEnemy(blue[2], View()));                          // a model on the shelf goes nowhere
    }
}
