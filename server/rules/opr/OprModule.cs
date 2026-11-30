using Tabletop.Content;
using Tabletop.Engine.Modules;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;

namespace Tabletop.Rules.Opr;

/// <summary>One Page Rules: a GrimdarkFutureRules per OPR rule set (GrimdarkFutureRules.All), and each rule set's documents, embedded in this
/// assembly as `Tabletop.Rules.Opr.Content.&lt;folder&gt;.&lt;file&gt;` and `….&lt;folder&gt;.army-books.&lt;uid&gt;.book.json`.</summary>
public sealed class OprModule : IGameModule
{
    public IReadOnlyList<RuleSet> RuleSets { get; } = GrimdarkFutureRules.All.Select(r => r.RuleSet.RuleSet).ToList();

    public IGameRules Rules(string ruleSetId) => GrimdarkFutureRules.Of(ruleSetId);

    /// <summary>Per rule set, its folder's core.properties.json composed with the folder's parts and books (PropertiesSeeder.Compose).</summary>
    public IReadOnlyList<PropertySetDocument> Documents() => GrimdarkFutureRules.All.Select(r =>
    {
        var prefix = Prefix(r.RuleSet);
        var names = typeof(OprModule).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();
        return PropertiesSeeder.Compose(PropertiesJson.Parse(Read(prefix + "core.properties.json")!),
            names.Where(n => n.EndsWith(".part.json")).Select(n => PropertiesJson.Parse(Read(n)!)),
            names.Where(n => n.EndsWith(".book.json")).Select(n => PropertiesJson.ParseBook(Read(n)!)));
    }).ToList();

    /// <summary>One file of the rule set's folder (a part, or core.properties.json), parsed alone; null when the folder holds none of that name.</summary>
    public static PropertySetDocument? Part(string ruleSetId, string fileName) =>
        Read(Prefix(GrimdarkFutureRules.Of(ruleSetId).RuleSet) + fileName) is { } json ? PropertiesJson.Parse(json) : null;

    static string Prefix(OprRuleSet ruleSet) => $"Tabletop.Rules.Opr.Content.{ruleSet.ContentFolder}.";

    static string? Read(string name)
    {
        using var s = typeof(OprModule).Assembly.GetManifestResourceStream(name);
        if (s is null) return null;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}
