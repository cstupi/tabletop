using Tabletop.Client.Core;

namespace Tabletop.Client.Tests;

public class BookkeepingTests
{
    [Fact]
    public void Activated_and_moved_is_bookkeeping()
    {
        Assert.False(Bookkeeping.Shown("activated and moved this round"));
        Assert.Equal(new[] { "shaken" }, Bookkeeping.OnCard(["activated and moved this round", "shaken"]));
    }
}
