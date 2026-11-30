using Tabletop.Client.Core;
namespace Tabletop.Client.Tests;

public class HighlightLayersTests
{
    const int Glow = 1, Accent = 2, Red = 3, Blue = 4;
    static readonly Guid P1 = Guid.CreateVersion7(), P2 = Guid.CreateVersion7();
    static readonly object Log = new();

    [Fact]
    public void An_opponents_cursor_passing_over_a_glowing_model_leaves_the_glow()
    {
        var h = new HighlightLayers<int> { Play = Glow };
        h.Set(P1, HighlightLayer.Presence, Red);
        Assert.Equal(Red, h.Shown);
        h.Set(P1, HighlightLayer.Presence, null);
        Assert.Equal(Glow, h.Shown);
    }

    [Fact]
    public void A_picked_log_entry_lights_over_the_glow_and_unpicking_restores_it()
    {
        var h = new HighlightLayers<int> { Play = Glow };
        h.Set(Log, HighlightLayer.Log, Accent);
        Assert.Equal(Accent, h.Shown);
        h.Play = null;                                   // the Ask ends under the overlay
        Assert.Equal(Accent, h.Shown);
        h.Set(Log, HighlightLayer.Log, null);
        Assert.Null(h.Shown);
    }

    [Fact]
    public void Presence_shows_over_the_log_and_the_latest_participant_within_presence()
    {
        var h = new HighlightLayers<int>();
        h.Set(P1, HighlightLayer.Presence, Red);
        h.Set(Log, HighlightLayer.Log, Accent);
        Assert.Equal(Red, h.Shown);
        h.Set(P2, HighlightLayer.Presence, Blue);
        Assert.Equal(Blue, h.Shown);
        h.Set(P2, HighlightLayer.Presence, null);
        Assert.Equal(Red, h.Shown);
        h.Set(P1, HighlightLayer.Presence, null);
        Assert.Equal(Accent, h.Shown);
    }

    [Fact]
    public void Two_participants_updating_one_model_in_turn_keep_the_first_on_top()
    {
        var h = new HighlightLayers<int>();
        h.Set(P1, HighlightLayer.Presence, Red);
        h.Set(P2, HighlightLayer.Presence, Blue);
        h.Set(P1, HighlightLayer.Presence, Red);         // P1's next update: one entry, its place kept
        Assert.Equal(Blue, h.Shown);
        h.Set(P2, HighlightLayer.Presence, null);
        Assert.Equal(Red, h.Shown);
        h.Set(P1, HighlightLayer.Presence, null);
        Assert.Null(h.Shown);
    }
}
