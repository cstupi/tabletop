using System.Text.RegularExpressions;
using Tabletop.Engine.Properties;

namespace Tabletop.ArmyBooks;

/// <summary>The printed text wins (spell library → Text and generation): every fact the translation took from `generation` must be in `effect`.</summary>
public static partial class TextCheck
{
    [GeneratedRegex(@"takes? (\d+) hits?")] private static partial Regex Hits();

    public static IReadOnlyList<string> Problems(AfSpell spell, EntryDocument entry)
    {
        var problems = new List<string>(); var text = spell.Effect; var where = spell.Name.Trim();
        var a = spell.Generation.Assignment; var e = spell.Generation.Effect;
        var plural = a.Text("numberText") == "one" ? "" : "s";
        var clause = $"Pick {a.Text("numberText")} {a.Text("friendly-enemy")} {a.Text("target")}{plural} {(SpellTranslator.RangeCorrection(spell) is { } c ? a.Text("inRange")!.Replace(c.Generation.ToString(), c.Printed.ToString()) : a.Text("inRange"))}";
        if (!text.StartsWith(clause, StringComparison.Ordinal)) problems.Add($"{where}: generation says '{clause}'; the text does not");
        if (a.Text("inLoS") is { Length: > 0 } sight && !text.Contains(sight, StringComparison.Ordinal)) problems.Add($"{where}: generation says '{sight}'; the text does not");
        if (entry.Effects.FirstOrDefault(f => f.Kind == EffectKind.AddHit) is { } hits && !(Hits().Match(text) is { Success: true } m && m.Groups[1].Value == hits.Amount.ToString()))
            problems.Add($"{where}: generation says {hits.Amount} hits; the text does not");
        if (entry.Effects.FirstOrDefault(f => f.Kind == EffectKind.RemoveSpellTokens) is { } loss && !text.Contains($"loses {loss.Amount} spell tokens", StringComparison.Ordinal))
            problems.Add($"{where}: generation says {loss.Amount} spell tokens; the text does not");
        foreach (var key in new[] { "attackType", "rollModifier", "terrainType" })
            if (e.Text(key) is { Length: > 0 } phrase && !text.Contains(phrase, StringComparison.Ordinal))
                problems.Add($"{where}: generation says '{phrase}'; the text does not");
        return problems;
    }

    /// <summary>Each rule the generation names ("AP(1)") that the printed text does not, reading "AP(+1)" in the text as the generation's AP(1): the spell is then written text-only (SpellTranslator.Untranslated).</summary>
    public static IReadOnlyList<string> UnprintedRules(AfSpell spell)
    {
        var e = spell.Generation.Effect;
        return new[] { "weaponRule1", "weaponRule2", "weaponRule", "unitRule" }.Select(e.Rule).OfType<(string Name, int? Rating)>()
            .Select(r => r.Rating is { } n ? (Named: $"{r.Name}({n})", Plus: $"{r.Name}(+{n})") : (Named: r.Name, Plus: r.Name))
            .Where(r => !spell.Effect.Contains(r.Named, StringComparison.Ordinal) && !spell.Effect.Contains(r.Plus, StringComparison.Ordinal)).Select(r => r.Named).ToList();
    }
}
