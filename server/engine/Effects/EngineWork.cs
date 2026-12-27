using System.Diagnostics.Metrics;

namespace Tabletop.Engine.Effects;

/// <summary>How often the engine does the work that dominates a command's time, as metrics: free with nobody listening, and the same count on any
/// machine, which a time is not. CommandCostTests limits them over a whole game (issue #156).</summary>
public static class EngineWork
{
    public const string MeterName = "Tabletop.Engine";
    /// <summary>One side's rules collected for one interaction (LiveProperties.Gather).</summary>
    public const string RuleGathers = "tabletop.engine.rule_gathers";
    /// <summary>Models walked to find the weapons an interaction names (Lookup.WeaponProperties).</summary>
    public const string WeaponSearchModels = "tabletop.engine.weapon_search_models";
    /// <summary>One model's search for a way into contact with a unit, which a game module runs and counts.</summary>
    public const string ContactSearches = "tabletop.engine.contact_searches";

    static readonly Meter Meter = new(MeterName);
    static readonly Counter<long> Gathers = Meter.CreateCounter<long>(RuleGathers);
    static readonly Counter<long> Searched = Meter.CreateCounter<long>(WeaponSearchModels);
    static readonly Counter<long> Contacts = Meter.CreateCounter<long>(ContactSearches);

    internal static void Gathered() => Gathers.Add(1);
    internal static void SearchedForWeapons(int models) => Searched.Add(models);
    public static void SearchedForContact() => Contacts.Add(1);
}
