using System.Globalization; using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>One option of an expanding card as it lists it: its option, name (the spell or rule; the label for an option with no rule text), casting
/// value (a spell's, from its label), range from the model using it (the option's Range), catalog text, the user's name when the options come from more
/// than one model, its key (0: none), and whether it expands: a spell always (its range and ring), another option only with rule text; one that does not is
/// chosen at once.</summary>
public sealed record ExpandRow(string OptionId, string Name, int? Cost, TargetRange? Range, string? Text, string? User, int Key, IReadOnlyList<Guid> Pieces, bool Expands)
{
    /// <summary>"cast 2": the casting value, as the card's pill reads it.</summary>
    public string? CostText => Cost is { } c ? $"cast {c}" : null;
    /// <summary>"18\"": the printed range; null for an option with none.</summary>
    public string? RangeText => Range is { Inches: > 0 } r ? $"{r.Inches.ToString("0.#", CultureInfo.InvariantCulture)}\"" : null;
}

/// <summary>
/// The pick-spell Ask (`cast`) and a window's Ask (`react`: Before attacking's Buffs, Marks and Debuffs) as a list that expands (spec
/// 2026-12-07-expanding-choice-design.md): every option a row with its range and, for a spell, its casting value; a click expands one with rule text in
/// place, its text beside the other options down the card's side and its ring on the table; the primary (Cast, Use) sends it, the way back (All spells,
/// All options; Esc) returns to the list. Nothing is sent until the primary. An option with no rule text ("Cast a spell") is chosen at once.
/// </summary>
public static class ExpandingChoice
{
    /// <summary>The pick-spell Ask always; a react Ask when one of its options has rule text to expand.</summary>
    public static bool Expands(Ask ask, RuleTexts rules) => ask.Legal is Options o
        && (ask.Question == "cast" || ask.Question == AskQuestions.React && o.Choices.Any(c => rules.TextOf(SpellText.NameOfOption(c.Id)) is { Length: > 0 }));

    /// <summary>The words of the expanded card: its primary, its way back, and the side list's heading.</summary>
    public static (string Primary, string Back, string Heading) Words(Ask ask) => ask.Question == "cast" ? ("Cast", "All spells", "Spells") : ("Use", "All options", "Options");

    public static IReadOnlyList<ExpandRow> Rows(Ask ask, RuleTexts rules, IReadOnlyList<(int Key, string Label, string OptionId)> numbered, Func<Guid, string> name)
    {
        var choices = ((Options)ask.Legal).Choices;
        var spell = ask.Question == "cast";
        static Guid? UserOf(AskOption c) => c.Range?.From ?? (c.Pieces.Count > 0 ? c.Pieces[0] : null);
        var several = choices.Select(UserOf).Where(u => u is not null).Distinct().Count() > 1;
        return choices.Select(c =>
        {
            var rule = SpellText.NameOfOption(c.Id);
            var text = rules.TextOf(rule) is { Length: > 0 } t ? t : null;
            var key = numbered.FirstOrDefault(n => n.OptionId == c.Id).Key;
            var user = several && UserOf(c) is { } u ? name(u) : null;
            return new ExpandRow(c.Id, spell || text is not null ? rule : c.Label, spell ? SpellText.Split(c.Label).Cost : null, c.Range, text, user, key, c.Pieces, spell || text is not null);
        }).ToList();
    }
}
