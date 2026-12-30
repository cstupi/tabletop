using Tabletop.Geometry;

namespace Tabletop.Client.Core;

/// <summary>How a model's hitbox (the translucent base volume) draws.</summary>
public enum PieceProxy
{
    /// <summary>The coloured volume at full strength: the model has no mesh.</summary>
    Solid,
    /// <summary>A faint volume beneath the mesh.</summary>
    Faint,
    /// <summary>A placement ghost's: a volume that barely shows, so the model reads through it (issue #37).</summary>
    Slight,
    /// <summary>No volume: the mesh alone, with a thin ring on the base's outline in the team colour (the highlight colour when highlighted).</summary>
    RingOnly,
}

/// <summary>How a terrain piece's volume boxes draw.</summary>
public enum TerrainProxy { Solid, Faint, Hidden }

/// <summary>
/// What draws for a hitbox under the Show hitboxes settings: models read <see cref="ClientSettings.ShowHitboxes"/>, terrain <see cref="ClientSettings.ShowTerrainHitboxes"/>. A piece without a mesh always
/// draws its volume, or it would vanish; a placement ghost keeps its own look (a barely visible volume under its mesh) whatever the setting; a model
/// on the move (in hand, moved by the open Ask, or gliding) draws none (issue #112).
/// </summary>
public static class HitboxLook
{
    public static PieceProxy Piece(bool showHitboxes, bool hasMesh, bool ghost, bool moving) =>
        !hasMesh ? PieceProxy.Solid : ghost ? PieceProxy.Slight : showHitboxes && !moving ? PieceProxy.Faint : PieceProxy.RingOnly;

    /// <summary>The volume's alpha: a solid one's is its colour's own; in breach (Violations) the warning colour shows stronger.</summary>
    public static float Alpha(PieceProxy look, float own, bool warned) => look switch
    {
        PieceProxy.Solid => warned ? 0.55f : own,
        PieceProxy.Faint => warned ? 0.55f : 0.12f,
        PieceProxy.Slight => warned ? 0.15f : 0.04f,
        _ => 0,
    };

    /// <summary>Terrain with a mesh shows its volumes faintly, or not at all with terrain hitboxes off; the selected piece (in setup its card
    /// edits the volumes, in play its card names the effects each volume's tint shows) or one in hand shows them at full strength either way.</summary>
    public static TerrainProxy Terrain(bool showTerrainHitboxes, bool hasMesh, bool editing) =>
        !hasMesh || editing ? TerrainProxy.Solid : showTerrainHitboxes ? TerrainProxy.Faint : TerrainProxy.Hidden;

    /// <summary>Whether a volume shows its faint tint: not a floor models stand on (a deck, an upper storey), nor a part of several that declares nothing (a ramp's
    /// slices), which the mesh shows by itself.</summary>
    public static bool Faint(Volume v, int volumes) =>
        v.Kind == VolumeKind.Area || v.Declarations.HasFlag(TerrainDeclarations.Impassable) || (v.Bottom <= 0 && (volumes == 1 || v.Declarations != TerrainDeclarations.None));

    /// <summary>A faint terrain volume's alpha (<see cref="TerrainProxy.Faint"/>): enough to show the area, little enough not to wash out the models in it (issue #129).</summary>
    public const float TerrainFaintAlpha = 0.15f;

    /// <summary>The selected terrain piece, in setup or in play.</summary>
    public static bool Selected(Guid pieceId, Guid? selected) => selected == pieceId;
}
