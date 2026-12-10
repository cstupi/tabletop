using Tabletop.Client.Core; using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

/// <summary>The pick-spell and before-attacking cards as lists that expand (spec 2026-12-07-expanding-choice-design.md): one row per option, with its
/// casting value, range and text, and an option looked over before it is chosen.</summary>
public class ExpandingChoiceTests
{
    static readonly Guid Seer = Guid.NewGuid(), Acolyte = Guid.NewGuid(), Squad = Guid.NewGuid();
    static readonly RuleTexts Catalog = RuleTexts.From([
        new RuleTextDto("Hex", "spell", false, "Pick one enemy unit within 18\", which takes 2 hits."),
        new RuleTextDto("Defense Debuff", "model", false, "Once per activation, before attacking, pick one enemy unit within 18\", which gets -1 to defense rolls once.")]);

    static Ask Of(string question, params AskOption[] options) => new(Guid.NewGuid(), question, "?", [Guid.NewGuid()], new Options(options), true, false, null, null);
    static Ask Cast(params AskOption[] options) => Of("cast", options);
    static AskOption Spell(string name, int cost, Guid caster, double? inches) =>
        new($"{name}|{caster}", $"{name} ({cost})", [caster], Range: inches is { } i ? new TargetRange(name, i, caster) : null);
    static AskOption Pick(string rule, Guid model) => new($"{rule}|{model:N}", $"{rule} (Seer): pick a target", [Squad], Range: new TargetRange(rule, 18, model));
    static readonly AskOption CastASpell = new("cast", "Cast a spell", [Squad]);
    static IReadOnlyList<(int, string, string)> Keys(Ask ask) => ((Options)ask.Legal).Choices.Select((c, i) => (i + 1, c.Label, c.Id)).ToList();
    static string Name(Guid id) => id == Seer ? "Seer" : id == Acolyte ? "Acolyte" : "Squad";

    [Fact]
    public void The_pick_spell_question_expands_and_a_window_only_with_rule_text_to_show()
    {
        Assert.True(ExpandingChoice.Expands(Cast(Spell("Hex", 1, Seer, 18)), Catalog));
        Assert.True(ExpandingChoice.Expands(Of(AskQuestions.React, CastASpell, Pick("Defense Debuff", Seer)), Catalog));
        Assert.False(ExpandingChoice.Expands(Of(AskQuestions.React, CastASpell), Catalog));
        Assert.False(ExpandingChoice.Expands(Of("activate", Spell("Hex", 1, Seer, 18)), Catalog));
    }

    [Fact]
    public void A_spell_row_is_its_name_value_range_text_and_key()
    {
        var ask = Cast(Spell("Hex", 2, Seer, 18), Spell("Shield", 1, Seer, null));
        var rows = ExpandingChoice.Rows(ask, Catalog, Keys(ask), Name);
        var hex = rows[0];
        Assert.Equal(($"Hex|{Seer}", "Hex", (int?)2, new TargetRange("Hex", 18, Seer), 1, (string?)null), (hex.OptionId, hex.Name, hex.Cost, hex.Range, hex.Key, hex.User));
        Assert.Equal("Pick one enemy unit within 18\", which takes 2 hits.", hex.Text);
        Assert.Equal([Seer], hex.Pieces);
        Assert.Equal(("cast 2", "18\"", true), (hex.CostText, hex.RangeText, hex.Expands));
        Assert.Equal(("cast 1", (string?)null, (string?)null), (rows[1].CostText, rows[1].RangeText, rows[1].Text));
    }

    [Fact]
    public void A_window_row_names_its_rule_and_an_option_with_no_text_keeps_its_label_and_does_not_expand()
    {
        var ask = Of(AskQuestions.React, CastASpell, Pick("Defense Debuff", Seer));
        var rows = ExpandingChoice.Rows(ask, Catalog, Keys(ask), Name);
        Assert.Equal(("Cast a spell", (int?)null, false), (rows[0].Name, rows[0].Cost, rows[0].Expands));
        Assert.Equal(("Defense Debuff", (int?)null, "18\"", true), (rows[1].Name, rows[1].Cost, rows[1].RangeText, rows[1].Expands));
    }

    [Fact]
    public void A_spell_expands_before_its_rule_text_has_loaded()
    {
        var ask = Cast(Spell("Hex", 2, Seer, 18));
        var hex = ExpandingChoice.Rows(ask, RuleTexts.Empty, Keys(ask), Name)[0];
        Assert.Equal(((string?)null, true, "18\""), (hex.Text, hex.Expands, hex.RangeText));
    }

    [Fact]
    public void The_user_is_named_only_when_the_options_come_from_more_than_one_model()
    {
        var one = Cast(Spell("Hex", 2, Seer, 18), Spell("Bolt", 1, Seer, 12));
        Assert.All(ExpandingChoice.Rows(one, Catalog, Keys(one), Name), r => Assert.Null(r.User));
        var two = Cast(Spell("Hex", 2, Seer, 18), Spell("Hex", 2, Acolyte, 18));
        Assert.Equal(["Seer", "Acolyte"], ExpandingChoice.Rows(two, Catalog, Keys(two), Name).Select(r => r.User));
    }

    [Fact]
    public void A_row_takes_the_key_it_is_numbered_with()
    {
        var ask = Cast(Spell("Hex", 2, Seer, 18), Spell("Bolt", 1, Seer, 12));
        Assert.Equal([0, 4], ExpandingChoice.Rows(ask, Catalog, [(4, "Bolt (1)", $"Bolt|{Seer}")], Name).Select(r => r.Key));
    }

    [Fact]
    public void The_words_follow_the_question()
    {
        Assert.Equal(("Cast", "All spells", "Spells"), ExpandingChoice.Words(Cast()));
        Assert.Equal(("Use", "All options", "Options"), ExpandingChoice.Words(Of(AskQuestions.React)));
    }
}
