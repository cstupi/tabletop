using System.Globalization;
using System.Text.RegularExpressions;
using Tabletop.Engine.Properties;

namespace Tabletop.ArmyBooks;

/// <summary>Army Forge's `generation` → a spell entry, row by row of the spell library spec's translation table.</summary>
public static partial class SpellTranslator
{
    /// <summary>Hand-written entries keyed by Army Forge spell id, used in place of a translation the printed text disagrees with. Empty.</summary>
    public static IReadOnlyDictionary<string, EntryDocument> Overrides { get; } = new Dictionary<string, EntryDocument>();

    [GeneratedRegex(@"(-?\+?\d+)")] private static partial Regex Number();
    [GeneratedRegex("^Pick [^\"]*? within (\\d+)\"")] private static partial Regex PrintedRangeRx();

    /// <summary>The effect id Army Forge uses for "loses N spell tokens": a `remove_spell_tokens` row.</summary>
    const string TokenLossEffect = "Urj6dU6Tua8B";

    /// <summary>The range the printed text states ("Pick one enemy unit within 18" …"), or null when it states none.</summary>
    public static int? PrintedRange(AfSpell spell) => PrintedRangeRx().Match(spell.Effect) is { Success: true } m ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : null;

    /// <summary>The range the generation names and the printed text states, when they differ: the printed text is the authority.</summary>
    public static (int Generation, int Printed)? RangeCorrection(AfSpell spell)
    {
        var generation = Int(spell.Generation.Assignment.Text("inRange"), spell.Name.Trim());
        return PrintedRange(spell) is { } printed && printed != generation ? (generation, printed) : null;
    }

    /// <summary>The effect id of a weapon-rule grant to the picked unit; its attack type may be empty (the grant then carries no attack condition).</summary>
    const string WeaponRuleGrantEffect = "54xO9EKTj-ix";

    /// <summary>True when the translation falls back to a text-only spell: an attack type the structured field leaves unknown, or empty on an effect that needs one.</summary>
    public static bool IsTextOnly(AfSpell spell)
    {
        var e = spell.Generation.Effect;
        return e.Parameters.Any(p => p.Name == "attackType") && e.Text("attackType") is not ("when shooting" or "in melee" or "when attacking")
            && !(e.Id == WeaponRuleGrantEffect && e.Text("attackType") is "");
    }

    /// <summary>The effects whose translation reads an attack type.</summary>
    static readonly HashSet<string> AttackTypeEffects = [WeaponRuleGrantEffect, "i1BVqztsr1V6", "gqflE2vy38aQ", "YbOvC9oIIli9"];

    /// <summary>The translation table: the rows each Army Forge effect id writes, from the spell, its effect and where; any other id fails the run.</summary>
    static readonly Dictionary<string, Func<AfSpell, AfGenPart, string, IReadOnlyList<EffectDocument>>> Table = new()
    {
        ["QFjxWsOHTCSi"] = (spell, e, where) => [Damage(spell, e, where)],
        ["RWnJrrMKAUbg"] = (_, e, where) => [Grant(e.Rule("unitRule"), EffectSubject.Self, [], where)],
        ["1yTPcanTyckX"] = (_, e, where) => [Grant(e.Rule("unitRule"), EffectSubject.Opponent, [], where)],
        [WeaponRuleGrantEffect] = (_, e, where) => [Grant(e.Rule("weaponRule"), EffectSubject.Opponent, e.Text("attackType") is null or "" ? [] : Attack(e.Text("attackType"), where), where)],
        [TokenLossEffect] = (_, e, where) => [Row(EffectKind.RemoveSpellTokens, EffectSubject.Self, EffectDuration.Interaction) with { Amount = Int(e.Text("numberDigit"), where) }],
        ["i1BVqztsr1V6"] = (_, e, where) => [e.Text("gets/loses/ignores") switch
            {
                "loses" => Loses(e.Rule("weaponRule"), Attack(e.Text("attackType"), where), where),
                "gets" => Grant(e.Rule("weaponRule"), EffectSubject.Self, Attack(e.Text("attackType"), where), where),
                var x => throw Bad(where, $"gets/loses/ignores '{x}'"),
            }],
        ["4xqVFHJrq78d"] = (_, e, where) => [RollMod("casting", Int(e.Text("rollModifier"), where), EffectSubject.Self, [])],
        ["txtrnRX2fPJJ"] = (_, e, where) => [RollMod("defense", Int(e.Text("rollModifier"), where), EffectSubject.Self, [])],
        ["nxIQS1UnUBL_"] = (_, e, where) => [RollMod("morale", Int(e.Text("rollModifier"), where), EffectSubject.Self, [])],
        ["gqflE2vy38aQ"] = (_, e, where) => [RollMod("hit", Int(e.Text("rollModifier"), where), EffectSubject.Self, Attack(e.Text("attackType"), where))],
        ["YbOvC9oIIli9"] = (_, e, where) => [RollMod("hit", Int(e.Text("rollModifier"), where), EffectSubject.Opponent, Attack(e.Text("attackType"), where))],
        ["rz0b1dShgnvg"] = (_, e, where) => [Speed("Advance", Int(e.Text("advanceSpeed"), where), 10), Speed("Rush", Int(e.Text("rushSpeed"), where), 20), Speed("Charge", Int(e.Text("rushSpeed"), where), 30)],
        ["7w-FrWUjKqqG"] = (_, e, where) => [Range(Int(e.Text("rangeModifier"), where), EffectSubject.Self)],
        ["LixCCuyRq4-_"] = (_, e, where) => [Range(Int(e.Text("rangeModifier"), where), EffectSubject.Opponent)],
        ["_m0wja4blbg8"] = (_, e, where) => [Row(EffectKind.CountAsTerrain, EffectSubject.Self, EffectDuration.Once) with { TargetTerrain = e.Text("terrainType") switch
            { "Difficult Terrain" => TargetTerrain.Difficult, "Dangerous Terrain" => TargetTerrain.Dangerous, var x => throw Bad(where, $"terrain '{x}'") } }],
        ["ZcZbsyKjR5yN"] = (_, _, _) => [Row(EffectKind.TakeTest, EffectSubject.Self, EffectDuration.Interaction) with { TargetRoll = "morale",
            Children = [Row(EffectKind.SetCondition, EffectSubject.Self, EffectDuration.Interaction, 20) with { TargetCondition = "fatigued" }] }],
        ["q9OJ_WVwJw5w"] = (_, e, where) => [Row(EffectKind.TakeTest, EffectSubject.Self, EffectDuration.Interaction) with { TargetRoll = "morale",
            Children = [Row(EffectKind.Move, EffectSubject.Self, EffectDuration.Interaction, 20) with { Amount = Int(e.Text("moraleMove"), where) }] }],
    };

    /// <summary>Why the spell is written text-only though its effect is in the translation table, or null: the generation gives no attack type
    /// where the effect reads one, or names a rule the printed text does not (the printed text is the authority). Null for an effect id
    /// outside the table, which Translate refuses.</summary>
    public static string? Untranslated(AfSpell spell)
    {
        var e = spell.Generation.Effect;
        if (!Table.ContainsKey(e.Id)) return null;
        if (AttackTypeEffects.Contains(e.Id) && e.Id != WeaponRuleGrantEffect && e.Text("attackType") is null) return "no attack type";
        return TextCheck.UnprintedRules(spell) is { Count: > 0 } named ? $"generation names {string.Join(", ", named)}; the text does not" : null;
    }

    public static EntryDocument Translate(AfBook book, AfSpell spell)
    {
        if (Overrides.TryGetValue(spell.Id, out var given)) return given;
        var a = spell.Generation.Assignment; var e = spell.Generation.Effect;
        var where = $"{book.Name}: {spell.Name.Trim()}";
        var targeting = new SpellTargeting(
            a.Text("friendly-enemy") switch { "friendly" => TargetSide.Friendly, "enemy" => TargetSide.Enemy, var x => throw Bad(where, $"side '{x}'") },
            a.Text("target") switch { "unit" => TargetGrain.Unit, "model" => TargetGrain.Model, var x => throw Bad(where, $"target '{x}'") },
            a.Text("numberText") switch { "one" => 1, "up to two" => 2, "up to three" => 3, var x => throw Bad(where, $"count '{x}'") },
            PrintedRange(spell) ?? Int(a.Text("inRange"), where),
            a.Text("inLoS") is { Length: > 0 } ? true : null);   // 3.6: the spell's own "in line of sight"; 3.5 dumps carry none, so 3.5.1 stays null
        if (IsTextOnly(spell) || Untranslated(spell) is not null) return new EntryDocument(spell.Name.Trim(), CatalogKind.Spell, false, null, spell.Threshold, null, spell.Effect, targeting, [], false);
        var rows = Table.TryGetValue(e.Id, out var row) ? row(spell, e, where) : throw Bad(where, $"effect id '{e.Id}' is not in the translation table");
        return new EntryDocument(spell.Name.Trim(), CatalogKind.Spell, false, null, spell.Threshold, null, spell.Effect, targeting, rows.ToList());
    }

    static EffectDocument Row(EffectKind kind, EffectSubject subject, EffectDuration duration, int ordinal = 10) =>
        new(subject, ordinal, kind, null, null, null, null, null, null, null, null, false, null, null, null, duration, [], []);

    const string RollSentence = "Roll as many dice as hits";

    /// <summary>Row 1 and 2: hits are numberDigit × the spell's value (all 141 damage spells); weapon rules are grant children; the roll sentence (the generation's or the printed text's) sets target_roll.</summary>
    static EffectDocument Damage(AfSpell spell, AfGenPart e, string where)
    {
        if (e.Text("hits-wounds") != "hits") throw Bad(where, $"hits-wounds '{e.Text("hits-wounds")}'");
        var children = new[] { e.Rule("weaponRule1"), e.Rule("weaponRule2") }.OfType<(string Name, int? Rating)>()
            .Select((r, i) => Row(EffectKind.GrantProperty, EffectSubject.Self, EffectDuration.Interaction, 20 + 10 * i) with { TargetEntry = r.Name, Amount = r.Rating }).ToList();
        return Row(EffectKind.AddHit, EffectSubject.Self, EffectDuration.Interaction) with
        {
            Amount = Int(e.Text("numberDigit"), where) * spell.Threshold,
            // The 3.6 dump's generation can leave spellHitRoll out where the printed text has the sentence: the printed text is the authority.
            TargetRoll = !string.IsNullOrEmpty(e.Text("spellHitRoll")) || spell.Effect.Contains(RollSentence, StringComparison.Ordinal) ? "hit" : null,
            Children = children,
        };
    }

    static EffectDocument Grant((string Name, int? Rating)? rule, EffectSubject subject, IReadOnlyList<ConditionDocument> when, string where) =>
        rule is { } r ? Row(EffectKind.GrantProperty, subject, EffectDuration.Once) with { TargetEntry = r.Name, Amount = r.Rating, Conditions = when } : throw Bad(where, "no rule named");

    static EffectDocument Loses((string Name, int? Rating)? rule, IReadOnlyList<ConditionDocument> when, string where) =>
        rule is { } r ? Row(EffectKind.ModifyParameter, EffectSubject.Self, EffectDuration.Once) with { TargetEntry = r.Name, Amount = -(r.Rating ?? 1), Conditions = when } : throw Bad(where, "no rule named");

    static EffectDocument RollMod(string roll, int amount, EffectSubject subject, IReadOnlyList<ConditionDocument> when) =>
        Row(EffectKind.ModifyRoll, subject, EffectDuration.Once) with { TargetRoll = roll, Amount = amount, Conditions = when };

    static EffectDocument Speed(string action, int amount, int ordinal) => Row(EffectKind.ModifyStat, EffectSubject.Self, EffectDuration.Once, ordinal) with { TargetAction = action, Amount = amount };

    static EffectDocument Range(int amount, EffectSubject subject) => Row(EffectKind.ModifyStat, subject, EffectDuration.Once) with
        { TargetStat = new StatRef(StatLevel.Weapon, "Range"), Amount = amount, Conditions = [new ConditionDocument(ConditionKind.AttackKind, null, Comparison.Eq, null, ["shooting"])] };

    static IReadOnlyList<ConditionDocument> Attack(string? phrase, string where) => phrase switch
    {
        "when shooting" => [new ConditionDocument(ConditionKind.AttackKind, null, Comparison.Eq, null, ["shooting"])],
        "in melee" => [new ConditionDocument(ConditionKind.AttackKind, null, Comparison.Eq, null, ["melee"])],
        "when attacking" => [new ConditionDocument(ConditionKind.AttackKind, null, Comparison.Eq, null, Sorted("shooting", "melee"))],
        _ => throw Bad(where, $"attack type '{phrase}'"),
    };

    /// <summary>The store reads a condition's values `order by value`, so a multi-value list is written in ordinal order.</summary>
    static IReadOnlyList<string> Sorted(params string[] values) => values.Order(StringComparer.Ordinal).ToList();

    static int Int(string? text, string where) =>
        text is not null && Number().Match(text) is { Success: true } m ? int.Parse(m.Value.Replace("+", ""), CultureInfo.InvariantCulture) : throw Bad(where, $"no number in '{text}'");

    static GenerationException Bad(string where, string what) => new([$"{where}: {what}"]);
}
