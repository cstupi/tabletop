using Tabletop.Ai.Thinking;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Tests;

public class DangerMapTests
{
    static double At(TestGame g, double y, bool cover = false)
    {
        var t = g.Table();
        return new DangerMap(t, Weights.Medium).At(t.Force(g.MyUnits[1].Id), new Point2(36, y), cover);
    }

    static TestGame Facing(bool acted = false)
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[1], 36, 4); g.Stand(g.TheirUnits[1], 36, 44);
        if (acted) g.Play(new ActionRecorded(g.TheirUnits[1].Id, "Hold"));
        g.Facts();
        return g;
    }

    [Fact] public void Nothing_reaches_a_spot_outside_every_enemys_move_and_range() => Assert.Equal(0, At(Facing(), 10));     // 34" away: 6" and 18"
    [Fact] public void A_spot_an_enemy_can_shoot_is_dangerous() => Assert.True(At(Facing(), 24) > 0);
    [Fact] public void Closer_is_no_safer() => Assert.True(At(Facing(), 38) >= At(Facing(), 24));
    [Fact] public void Cover_helps() => Assert.True(At(Facing(), 24, cover: true) < At(Facing(), 24));
    [Fact] public void An_enemy_that_has_acted_counts_half() => Assert.Equal(At(Facing(), 24) / 2, At(Facing(acted: true), 24), 6);
    [Fact] public void A_shaken_enemy_is_no_threat()
    {
        var g = Facing();
        g.Play(new ConditionSet(new Subject(SubjectKind.Unit, g.TheirUnits[1].Id), "shaken", true));
        Assert.Equal(0, At(g, 24));
    }

    static double Joining(int? friend)
    {
        var g = new TestGame();
        g.Stand(g.MyUnits[1], 36, 4); g.Stand(g.TheirUnits[1], 36, 44);
        if (friend is { } f) g.Stand(g.MyUnits[f], 26, 24);
        g.Facts();
        return At(g, 24);
    }

    [Fact] public void Units_that_go_in_together_share_the_danger() => Assert.True(Joining(2) < Joining(null) * 0.7);
}
