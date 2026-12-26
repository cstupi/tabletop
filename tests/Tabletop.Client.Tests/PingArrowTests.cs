using Tabletop.Client.Core;

namespace Tabletop.Client.Tests;

/// <summary>#159: "Tab can just ping with a vertical arrow showing the location".</summary>
public class PingArrowTests
{
    [Fact]
    public void It_holds_then_fades_to_nothing() =>
        Assert.Equal([1, 1, 0.5, 0, 0], new[] { 0, 2.5, 2.9, 3.3, 9 }.Select(t => Math.Round(PingArrow.Alpha(t), 6)));

    [Fact]
    public void It_stands_straight_up_from_its_tip()
    {
        Assert.Equal((0f, 0f), PingArrow.Outline[0]);
        Assert.All(PingArrow.Outline.Skip(1), p => Assert.True(p.Y < 0));
        Assert.All(PingArrow.Outline, p => Assert.Contains((-p.X, p.Y), PingArrow.Outline));
    }
}
