using Tabletop.Engine.Rules;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>The optional-rules partial (optional-rules spec): the catalog the lobby shows and the check a set_configuration passes.</summary>
public sealed partial class GrimdarkFutureRules
{
    public RulesOptionCatalog OptionCatalog => GfOptions.CatalogOf(Core);
    /// <summary>Side Battle's legs: 3.5.1 p.22 54" and 30", 3.6.0 p.21 48" and 36" on 72×48.</summary>
    public Tabletop.Geometry.ZoneLegs Zones => Core.Zones;

    /// <summary>The edition's terrain words (OprCore.TerrainWords) by the declaration's snake_case name.</summary>
    public IReadOnlyDictionary<string, string> TerrainWords => _terrainWords ??= Tabletop.Content.BuiltinTerrain.DeclarationNames
        .Where(n => Core.TerrainWords.ContainsKey(n.Value)).ToDictionary(n => n.Key, n => Core.TerrainWords[n.Value]);
    IReadOnlyDictionary<string, string>? _terrainWords;
    /// <summary>The edition's terrain rules (OprCore.TerrainRules) by the declaration's snake_case name.</summary>
    public IReadOnlyDictionary<string, string> TerrainRules => _terrainRules ??= Tabletop.Content.BuiltinTerrain.DeclarationNames
        .Where(n => Core.TerrainRules.ContainsKey(n.Value)).ToDictionary(n => n.Key, n => Core.TerrainRules[n.Value]);
    IReadOnlyDictionary<string, string>? _terrainRules;
    /// <summary>p.6 (3.6.0 p.6): "within 3” of a marker", from the marker's centre (GfObjectives.Seize).</summary>
    public double? MarkerRange => GfObjectives.SeizeRange;
    /// <summary>p.7 UNIT COHERENCY (3.6.0 p.7) and p.11's 3" at different elevation, as GfMoves.CoherencyBreach judges a move.</summary>
    public UnitCoherency? Coherency { get; } = new(GfNames.CoherencyChain, GfNames.CoherencyElevated, GfNames.CoherencySpread);
    /// <summary>GfNames.ActivatedAndMoved where OprCore.MarksActivationMoves (3.6: GF 3.6 and AoF 3.6), else none.</summary>
    public string? ActivationMoveCondition => Core.MarksActivationMoves ? GfNames.ActivatedAndMoved : null;
    public IReadOnlyList<string> OptionProblems(IReadOnlyDictionary<string, string> optionalRules) => GfOptions.Problems(optionalRules, OptionCatalog);
    public Tabletop.Engine.Interpreter.ISightPolicy SightPolicy(GameState state) => GfSight.For(state);
}
