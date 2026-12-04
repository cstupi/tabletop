using Tabletop.Client.Core; using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

public class SpellTextTests
{
    static readonly RuleTexts Catalog = RuleTexts.From([
        new RuleTextDto("Hex", "spell", false, "Pick one enemy unit within 18\", which takes 2 hits."),
        new RuleTextDto("Blast | Ruin (Wizards)", "spell", false, "Pick up to 3 units."),
        new RuleTextDto("Precision Shooter Buff", "model", false, "Once per activation, before attacking, pick one friendly unit within 12\", which gets +1 to hit rolls when shooting once.")]);

    [Fact]
    public void An_option_id_names_its_spell_before_the_last_bar()
    {
        Assert.Equal("Hex", SpellText.NameOfOption("Hex|0198d1a0-0000-7000-8000-000000000001"));
        Assert.Equal("Blast | Ruin (Wizards)", SpellText.NameOfOption("Blast | Ruin (Wizards)|m"));
        Assert.Equal("Hex", SpellText.NameOfOption("Hex"));
    }

    [Fact]
    public void A_label_splits_into_name_and_casting_value()
    {
        Assert.Equal(("Hex", (int?)3), SpellText.Split("Hex (3)"));
        Assert.Equal(("Blast | Ruin (Wizards)", (int?)2), SpellText.Split("Blast | Ruin (Wizards) (2)"));
        Assert.Equal(("Blast | Ruin (Wizards)", (int?)null), SpellText.Split("Blast | Ruin (Wizards)"));
    }

    [Fact]
    public void The_tooltip_is_name_value_then_catalog_text()
    {
        Assert.Equal("Hex\nCasting value 3\nPick one enemy unit within 18\", which takes 2 hits.", SpellText.OfOption(Catalog, "Hex|m", "Hex (3)"));
    }

    [Fact]
    public void A_spell_with_no_entry_or_no_catalog_still_names_itself_and_its_value()
    {
        Assert.Equal("Bolt\nCasting value 1", SpellText.Tooltip(Catalog, "Bolt", 1));
        Assert.Equal("Hex", SpellText.Tooltip(RuleTexts.Empty, "Hex"));
        Assert.Null(SpellText.Tooltip(Catalog, ""));
    }

    [Fact]
    public void A_before_attacking_option_naming_a_rule_tips_its_text_and_the_cast_option_none()
    {
        const string text = "Once per activation, before attacking, pick one friendly unit within 12\", which gets +1 to hit rolls when shooting once.";
        Assert.Equal($"Precision Shooter Buff\n{text}", SpellText.OfTile(Catalog, AskQuestions.React, "Precision Shooter Buff|0198d1a0000070008000000000000001", "Sgt: pick a target"));
        Assert.Null(SpellText.OfTile(Catalog, AskQuestions.React, "cast", "Cast a spell"));
        Assert.Null(SpellText.OfTile(Catalog, AskQuestions.React, "Unknown Rule|m", "Unknown Rule"));
        Assert.Equal("Hex\nCasting value 3\nPick one enemy unit within 18\", which takes 2 hits.", SpellText.OfTile(Catalog, "cast", "Hex|m", "Hex (3)"));
        Assert.Null(SpellText.OfTile(Catalog, "activate", "Precision Shooter Buff|m", "x"));
    }

    [Fact]
    public void A_target_pick_with_a_range_shows_what_its_spell_or_rule_does()
    {
        var pick = new PieceSelection([Guid.NewGuid()], 1, 1, Range: new TargetRange("Hex", 18, Guid.NewGuid()));
        Assert.Equal("Pick one enemy unit within 18\", which takes 2 hits.", SpellText.OfTarget(Catalog, pick));
        Assert.Null(SpellText.OfTarget(Catalog, pick with { Range = null }));
        Assert.Null(SpellText.OfTarget(RuleTexts.Empty, pick));
    }
}
