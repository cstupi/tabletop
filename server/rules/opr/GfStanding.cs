using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

/// <summary>
/// The terrain a unit stands in (terrain standing spec): what applies where it stands now (ModelFacts.Standing, the icons over a focused unit), and
/// the same test in geometry for a placement's ghosts (StandingTerms, on a move Ask and a deploy pick). Three effects, in TerrainEffects' order:
/// cover, p.11 / 3.6.0 p.12's terrain half (InCover); difficult, a model standing in it (3.5.1 p.11, 3.6.0 p.12: any move of it is in difficult
/// ground, capped at 6"); dangerous, a model "activated in it" (p.11) tests. A unit that ignores difficult or dangerous terrain (TerrainRules: Aircraft,
/// Flying, Strider for difficult, the Banner of Eternal Flame) has neither; cover is kept by all of them.
/// </summary>
public static class GfStanding
{
    static readonly string Cover = Name(TerrainDeclarations.Cover), Difficult = Name(TerrainDeclarations.Difficult), Dangerous = Name(TerrainDeclarations.Dangerous);

    static string Name(TerrainDeclarations flag) => ContentJson.Serialize(flag).Trim('"');

    /// <summary>Per unit with a living model on the table, the effects that apply where it stands now; a unit with none is left out.</summary>
    public static IReadOnlyDictionary<Guid, IReadOnlyList<string>> Of(GameState state, PropertySet props)
    {
        var standing = new Dictionary<Guid, IReadOnlyList<string>>();
        var terrain = Battlefield.Terrain(state);
        var difficult = Declared(terrain, TerrainDeclarations.Difficult);
        foreach (var unit in state.Projection.Units.Keys)
        {
            if (Lookup.LivingModels(state, unit).Count == 0) continue;
            var effects = new List<string>();
            if (GfRolls.Cover(state, unit, [], ignoresSightObstructions: true).Majority) effects.Add(Cover);
            var (rules, live) = RulesOf(state, props, unit);
            if (!rules.IgnoresDifficult && (CountsAs(live, TargetTerrain.Difficult) || GfMoves.StandsIn(state, unit, difficult))) effects.Add(Difficult);
            if (!rules.IgnoresDangerous && (CountsAs(live, TargetTerrain.Dangerous) || GfMoves.StandingInDangerous(state, unit).Count > 0)) effects.Add(Dangerous);
            if (effects.Count > 0) standing[unit] = effects;
        }
        return standing;
    }

    /// <summary>The unit's test in geometry for `models` models where they would stand: a move's (its models in play) or a deployment's (every model
    /// not lost). Cover: more than half of them in cover terrain, fully inside for a unit that started with several models, by base centre for one.</summary>
    public static StandingTerms Terms(GameState state, PropertySet props, Guid unit, int models)
    {
        var terrain = Battlefield.Terrain(state);
        var (rules, _) = RulesOf(state, props, unit);
        static List<Guid> Ids(IReadOnlyList<WorldVolume> volumes) => volumes.Select(v => v.Id).ToList();
        return new StandingTerms(Ids(Declared(terrain, TerrainDeclarations.Cover)), GfHooks.StartingSize(state, unit) > 1, models / 2 + 1,
            rules.IgnoresDifficult ? [] : Ids(Declared(terrain, TerrainDeclarations.Difficult)),
            rules.IgnoresDangerous ? [] : Ids(Declared(terrain, TerrainDeclarations.Dangerous)));
    }

    /// <summary>A move's terms: over the unit's models in play.</summary>
    public static StandingTerms ForMove(GameState state, PropertySet props, Guid unit) => Terms(state, props, unit, Lookup.AliveModels(state, unit).Count);

    /// <summary>A deploy pick's terms per eligible unit: over each unit's models on the shelf or the table, every one it will place.</summary>
    public static IReadOnlyDictionary<Guid, StandingTerms>? ForDeploy(GameState state, PropertySet props, IReadOnlyList<Guid> units) =>
        units.Count == 0 ? null : units.ToDictionary(u => u, u => Terms(state, props, u,
            state.Projection.Models.Values.Count(m => m.UnitId == u && m.Location is OnShelf or OnTable)));

    /// <summary>The unit's terrain rules read off its whole party where it stands, as GfMoves.ReachTerrain reads them; nothing recorded or spent.</summary>
    static (GfMoves.TerrainRules Rules, LiveSet Live) RulesOf(GameState state, PropertySet props, Guid unit)
    {
        var under = Lookup.LivingModels(state, unit).Count > 0 ? Battlefield.TerrainUnder(state, unit) : [];
        // Before it is placed (a deploy pick) the party is every model of the unit, so a model's own Flying or Strider still counts.
        var alive = Lookup.AliveModels(state, unit);
        var party = alive.Count > 0 ? Party.Whole(state, unit) : Party.Of(state, unit, state.Projection.Units[unit].Definition.Models.Select(m => m.Id), []);
        var live = LiveProperties.Settle(new Interaction(state, props, party, null, null, null, null, under));
        return (new GfMoves.TerrainRules(GfMoves.IsAircraft(state, props, unit), live.Has(Side.Attacker, GfNames.Flying), live.Has(Side.Attacker, GfNames.Strider),
            live.Has(Side.Attacker, GfNames.EternalFlame)), live);
    }

    static bool CountsAs(LiveSet live, TargetTerrain terrain) =>
        live.Effects(Side.Attacker, EffectKind.CountAsTerrain).Any(x => x.Effect.TargetTerrain == terrain);

    static IReadOnlyList<WorldVolume> Declared(IReadOnlyList<WorldVolume> terrain, TerrainDeclarations flag) =>
        terrain.Where(v => v.Volume.Declarations.HasFlag(flag)).ToList();
}
