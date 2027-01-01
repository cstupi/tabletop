namespace Tabletop.Client.Core;

/// <summary>What a built-in terrain surface is to its board: bare ground, grass, leaves and natural rock take the board's tones; the rest (what is built, and
/// plants with colours of their own) only what settles on it.</summary>
public enum BoardPart { Ground, Grass, Leaves, Rock, Other }

/// <summary>An sRGB colour and how far a surface's paint goes toward it, 0 to 1.</summary>
public readonly record struct BoardTone(float R, float G, float B, float Strength);

/// <summary>How terrain looks on one board: a tone per part, whether flat ground takes the board's own print, and what settles on the faces that look up.</summary>
public sealed record BoardTones(BoardTone Ground, BoardTone Grass, BoardTone Leaves, BoardTone Rock, BoardTone Cover, bool Printed)
{
    /// <summary>The paint as it is: a board that is not a built-in, or one this build does not know.</summary>
    public static readonly BoardTones Plain = new(default, default, default, default, default, false);

    static readonly Dictionary<string, BoardTones> Boards = new()
    {
        ["grass"] = new(new(0.36f, 0.27f, 0.18f, 0.95f), new(0.33f, 0.43f, 0.16f, 0.8f), default, new(0.39f, 0.38f, 0.32f, 0.5f), new(0.27f, 0.36f, 0.14f, 0.35f), true),
        ["desert"] = new(new(0.62f, 0.45f, 0.27f, 0.95f), new(0.62f, 0.5f, 0.27f, 0.8f), new(0.44f, 0.43f, 0.2f, 0.5f), new(0.6f, 0.42f, 0.27f, 0.75f), new(0.72f, 0.54f, 0.32f, 0.3f), true),
        ["snow"] = new(new(0.34f, 0.3f, 0.27f, 0.95f), new(0.45f, 0.43f, 0.35f, 0.7f), new(0.17f, 0.27f, 0.21f, 0.4f), new(0.35f, 0.37f, 0.41f, 0.7f), new(0.76f, 0.81f, 0.9f, 0.85f), true),
        ["ash"] = new(new(0.2f, 0.18f, 0.17f, 0.95f), new(0.3f, 0.27f, 0.23f, 0.85f), new(0.23f, 0.21f, 0.17f, 0.75f), new(0.21f, 0.2f, 0.2f, 0.8f), new(0.3f, 0.28f, 0.27f, 0.4f), true),
        ["wasteland"] = new(new(0.44f, 0.27f, 0.18f, 0.95f), new(0.52f, 0.4f, 0.2f, 0.8f), new(0.4f, 0.35f, 0.15f, 0.5f), new(0.48f, 0.3f, 0.21f, 0.75f), new(0.54f, 0.34f, 0.22f, 0.25f), true),
        ["alien"] = new(new(0.32f, 0.25f, 0.36f, 0.95f), new(0.17f, 0.45f, 0.43f, 0.85f), new(0.11f, 0.37f, 0.38f, 0.8f), new(0.33f, 0.27f, 0.39f, 0.75f), new(0.38f, 0.31f, 0.43f, 0.2f), true),
        ["urban"] = Paved(0.28f, 0.265f, 0.24f), ["city-block"] = Paved(0.27f, 0.26f, 0.24f), ["industrial"] = Paved(0.26f, 0.235f, 0.21f), ["ruined-city"] = Paved(0.3f, 0.25f, 0.2f),
        ["medieval-city"] = new(new(0.31f, 0.23f, 0.15f, 0.85f), new(0.33f, 0.4f, 0.16f, 0.6f), default, new(0.38f, 0.36f, 0.31f, 0.5f), default, false),
    };

    /// <summary>A street or a plant floor: dusty ground and grey stone, never its slabs on a mound.</summary>
    static BoardTones Paved(float r, float g, float b) =>
        new(new(r, g, b, 0.85f), new(0.45f, 0.46f, 0.27f, 0.5f), default, new(0.34f, 0.33f, 0.31f, 0.65f), default, false);

    /// <summary>The boards that have tones of their own.</summary>
    public static IReadOnlyCollection<string> Names => Boards.Keys;

    public static BoardTones Of(string? board) => board is not null && Boards.TryGetValue(board, out var t) ? t : Plain;

    public BoardTone For(BoardPart part) => part switch
    {
        BoardPart.Ground => Ground, BoardPart.Grass => Grass, BoardPart.Leaves => Leaves, BoardPart.Rock => Rock, _ => default,
    };

    /// <summary>Which part a surface is, by its mesh and its glTF material's name.</summary>
    public static BoardPart PartOf(string mesh, string material) => material switch
    {
        "earth" or "dirt" or "ground" or "forest-floor" or "soil" or "mat" or "bank" or "yard" or "churned-dirt" or "dug-earth" or "trodden-earth" or "spilt-earth" => BoardPart.Ground,
        "grass" or "grass-tuft" or "dry-grass" or "dead-grass" => BoardPart.Grass,
        "leaves" when mesh == "woods-autumn" => BoardPart.Other,
        "leaves" or "needles" or "fern" or "leaf" or "canopy" or "plant" or "crown" or "reeds" or "ivy" when !mesh.StartsWith("deadly-", StringComparison.Ordinal) && mesh != "woods-cactus" => BoardPart.Leaves,
        "stone" when mesh is "building" or "tower" or "wall" => BoardPart.Other,
        "rock" or "stone" or "scree" or "sandstone" or "field-stone" or "pebbles" => BoardPart.Rock,
        _ => BoardPart.Other,
    };
}
