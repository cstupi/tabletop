using Tabletop.Client.Core;
namespace Tabletop.Client.Tests;

public class HitboxLookTests
{
    [Theory]
    [InlineData(true, false, false, false, PieceProxy.Solid)]
    [InlineData(false, false, false, false, PieceProxy.Solid)]      // no mesh: the hitbox is all there is
    [InlineData(true, false, false, true, PieceProxy.Solid)]
    [InlineData(false, false, true, false, PieceProxy.Solid)]
    [InlineData(true, true, false, false, PieceProxy.Faint)]
    [InlineData(false, true, false, false, PieceProxy.RingOnly)]
    [InlineData(true, true, false, true, PieceProxy.RingOnly)]      // a model on the move shows none (issue #112)
    [InlineData(true, true, true, false, PieceProxy.Slight)]        // a placement ghost's barely shows (issue #37)
    [InlineData(false, true, true, false, PieceProxy.Slight)]       // whatever the setting
    [InlineData(true, true, true, true, PieceProxy.Slight)]         // a ghost in hand is still a ghost
    public void Piece(bool show, bool mesh, bool ghost, bool moving, PieceProxy want) => Assert.Equal(want, HitboxLook.Piece(show, mesh, ghost, moving));

    [Fact]
    public void A_ghosts_hitbox_is_fainter_than_a_standing_models_and_shows_more_in_breach()
    {
        Assert.True(HitboxLook.Alpha(PieceProxy.Slight, 0.6f, false) < HitboxLook.Alpha(PieceProxy.Faint, 0.6f, false));
        Assert.True(HitboxLook.Alpha(PieceProxy.Slight, 0.6f, true) > HitboxLook.Alpha(PieceProxy.Slight, 0.6f, false));
        Assert.True(HitboxLook.Alpha(PieceProxy.Slight, 0.6f, true) < HitboxLook.Alpha(PieceProxy.Solid, 0.6f, true));
        Assert.Equal(0.6f, HitboxLook.Alpha(PieceProxy.Solid, 0.6f, false));   // no mesh: its colour's own
        Assert.Equal(0, HitboxLook.Alpha(PieceProxy.RingOnly, 0.6f, true));
    }

    [Theory]
    [InlineData(true, false, false, TerrainProxy.Solid)]
    [InlineData(false, false, false, TerrainProxy.Solid)]
    [InlineData(true, true, false, TerrainProxy.Faint)]
    [InlineData(false, true, false, TerrainProxy.Hidden)]
    [InlineData(false, true, true, TerrainProxy.Solid)]      // editing shows the volumes
    public void Terrain(bool show, bool mesh, bool editing, TerrainProxy want) => Assert.Equal(want, HitboxLook.Terrain(show, mesh, editing));

    [Fact]
    public void The_selected_piece_shows_its_volumes_in_setup_and_in_play()
    {
        var id = Guid.NewGuid();
        Assert.True(HitboxLook.Selected(id, id));
        Assert.False(HitboxLook.Selected(id, Guid.NewGuid())); Assert.False(HitboxLook.Selected(id, null));
    }

    [Fact]
    public void Show_hitboxes_defaults_on_persists_and_reads_missing_as_on()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            Assert.True(ClientSettings.Default.ShowHitboxes);
            (ClientSettings.Default with { ShowHitboxes = false }).Save(path);
            Assert.False(ClientSettings.Load(path).ShowHitboxes);
            File.WriteAllText(path, """{ "animate": false }""");
            Assert.True(ClientSettings.Load(path).ShowHitboxes);
            Assert.NotEqual(ClientSettings.Default, ClientSettings.Default with { ShowHitboxes = false });
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Show_terrain_hitboxes_defaults_on_persists_independently_and_reads_missing_as_on()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            Assert.True(ClientSettings.Default.ShowTerrainHitboxes);
            (ClientSettings.Default with { ShowTerrainHitboxes = false }).Save(path);
            var loaded = ClientSettings.Load(path);
            Assert.False(loaded.ShowTerrainHitboxes); Assert.True(loaded.ShowHitboxes);
            File.WriteAllText(path, """{ "animate": false }""");
            Assert.True(ClientSettings.Load(path).ShowTerrainHitboxes);
            Assert.NotEqual(ClientSettings.Default, ClientSettings.Default with { ShowTerrainHitboxes = false });
        }
        finally { File.Delete(path); }
    }

    [Fact] public void B_toggles_hitboxes() => Assert.Equal(Intent.ToggleHitboxes, Hotkeys.Of(HotKey.B, false, false));
    [Fact] public void Shift_B_toggles_terrain_hitboxes() => Assert.Equal(Intent.ToggleTerrainHitboxes, Hotkeys.Of(HotKey.B, true, false));

    [Theory]
    [InlineData("ork-platform", 0)] [InlineData("ork-ramp", 0)]                 // the planks as they are
    [InlineData("two-storey-ruin", 27)]                                          // the walls and the ruin's area, not its upper floor
    [InlineData("ork-watchtower", 3)] [InlineData("hill", 1)] [InlineData("large-building", 1)]
    public void Floors_and_ramps_show_no_faint_tint(string piece, int tinted)
    {
        var volumes = BuiltinContent.Terrain[piece].Volumes;
        Assert.Equal(tinted, volumes.Count(v => HitboxLook.Faint(v, volumes.Count)));
    }
}
