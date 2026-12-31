using Tabletop.Content;
using Tabletop.Geometry;

namespace Tabletop.Client.Core;

/// <summary>A terrain group (TerrainGroups' six): its icon key, its legend word and its colour, both the icon and the colour its lead
/// declaration's in TerrainEffects.</summary>
public sealed record TerrainKind(string Key, string Legend, Rgba Colour);

/// <summary>One tile of the setup terrain box: the piece, its group and what it does in words (the tile's tooltip).</summary>
public sealed record TerrainTile(BuiltinTerrain Entry, TerrainKind Kind, string Summary);

/// <summary>A run of the terrain box's tiles under one heading; none for the pieces grouped by what they do.</summary>
public sealed record TerrainTileSection(string? Heading, IReadOnlyList<TerrainTile> Tiles);

/// <summary>
/// Spec 2026-11-07-ux-redesign-1-client-shell.md → Setup: the catalog as tiles by group (TerrainGroups' order and rule: a piece's first
/// declaration of the group list decides), then the groups the entries name, each under its heading, a legend of the six groups whose dots filter, and the name search.
/// </summary>
public static class TerrainTiles
{
    public static readonly TerrainKind BlocksSight = Of(TerrainDeclarations.BlocksLineOfSight, "Blocks sight");
    public static readonly TerrainKind Impassable = Of(TerrainDeclarations.Impassable, "Impassable");
    public static readonly TerrainKind Dangerous = Of(TerrainDeclarations.Dangerous, "Dangerous");
    public static readonly TerrainKind Cover = Of(TerrainDeclarations.Cover, "Cover");
    public static readonly TerrainKind Difficult = Of(TerrainDeclarations.Difficult, "Difficult");
    public static readonly TerrainKind Open = new(TerrainEffects.Open.Icon, "Open", TerrainEffects.Open.Colour);

    static TerrainKind Of(TerrainDeclarations lead, string legend) { var e = TerrainEffects.Of(lead); return new(e.Icon, legend, e.Colour); }

    /// <summary>The legend, in the order a table is balanced.</summary>
    public static IReadOnlyList<TerrainKind> Legend { get; } = [BlocksSight, Impassable, Dangerous, Cover, Difficult, Open];

    static readonly (TerrainKind Kind, TerrainDeclarations Any)[] Rule =
    [
        (BlocksSight, TerrainDeclarations.BlocksLineOfSight),
        (Impassable, TerrainDeclarations.Impassable),
        (Dangerous, TerrainDeclarations.Dangerous | TerrainDeclarations.DangerousOnRushCharge),
        (Cover, TerrainDeclarations.Cover),
        (Difficult, TerrainDeclarations.Difficult | TerrainDeclarations.Steep),
    ];

    /// <summary>The group of a piece with these declarations.</summary>
    public static TerrainKind KindOf(TerrainDeclarations declarations) => Rule.FirstOrDefault(r => (declarations & r.Any) != 0).Kind ?? Open;

    /// <summary>The tiles matching the query, one for all a piece's looks, the hidden groups left out, by group then name; the pieces of a named group last, by its title then name.</summary>
    public static IReadOnlyList<TerrainTile> Of(IEnumerable<BuiltinTerrain> catalog, string query = "", IReadOnlySet<string>? hidden = null,
        IReadOnlyDictionary<string, string>? given = null) =>
        catalog.Where(e => e.LookOf is null && TerrainGroups.Matches(e, query, given))
            .Select(e => new TerrainTile(e, KindOf(e.Declarations), TerrainGroups.Summary(e, given)))
            .Where(t => hidden is null || !hidden.Contains(t.Kind.Key))
            .OrderBy(t => t.Entry.Group is not null).ThenBy(t => t.Entry.Group, StringComparer.CurrentCulture)
            .ThenBy(t => t.Entry.Group is null ? Legend.ToList().IndexOf(t.Kind) : 0).ThenBy(t => t.Entry.Label, StringComparer.CurrentCulture).ToList();

    /// <summary><see cref="Of"/>'s tiles as the box lays them: first those of no named group, without a heading, then each named group under its own.</summary>
    public static IReadOnlyList<TerrainTileSection> Sections(IEnumerable<TerrainTile> tiles) =>
        tiles.GroupBy(t => t.Entry.Group).Select(g => new TerrainTileSection(g.Key, g.ToList())).ToList();

    /// <summary>The legend's toggle: a dot hides its group, again shows it.</summary>
    public static IReadOnlySet<string> Toggle(IReadOnlySet<string> hidden, string key)
    {
        var next = new HashSet<string>(hidden);
        if (!next.Remove(key)) next.Add(key);
        return next;
    }
}
