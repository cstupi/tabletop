using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Protocol;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;
using Tabletop.GameServer.Tests.Infrastructure;

namespace Tabletop.GameServer.Tests;

/// <summary>The AoF army books' grammar: the closest_target predicate ("the closest valid target") and onFail on a roll's set_condition child
/// (Reckless Piercing's "but on a 1 …").</summary>
public class GrammarAofTests
{
    static readonly ConditionDocument Closest = new(ConditionKind.ClosestTarget, null, Comparison.Eq, null, []);
    static EffectDocument HitMod(int amount, params ConditionDocument[] when) =>
        new(EffectSubject.Self, 10, EffectKind.ModifyRoll, "hit", null, null, null, null, null, null, amount, false, null, null, null, EffectDuration.Interaction, when, []);
    static EffectDocument Row(EffectKind kind, params EffectDocument[] children) =>
        new(EffectSubject.Self, 10, kind, null, null, null, null, null, null, null, null, false, kind == EffectKind.Roll ? 2 : null, null, null, EffectDuration.Interaction, [], children);
    static EffectDocument SetCondition(string condition, bool onFail = false) =>
        Row(EffectKind.SetCondition) with { TargetCondition = condition, OnFail = onFail };
    static EffectDocument Grant(string entry) => Row(EffectKind.GrantProperty) with { TargetEntry = entry };

    static PropertySetDocument Document(params EntryDocument[] entries) =>
        TestProperties.RulebookDocument with { Name = "Grammar AoF", Entries = [.. TestProperties.RulebookDocument.Entries, .. entries] };
    static EntryDocument Entry(string name, params EffectDocument[] effects) => new(name, CatalogKind.Unit, false, null, null, null, $"{name}.", null, effects);

    static readonly PropertySet Props = TestProperties.WithSpells(
        new EntryDocument("Closest Shot", CatalogKind.Model, false, Aggregation.All, null, null, "Closest Shot.", null, [HitMod(1, Closest)]));

    static int HitBonus(GameState s, Unit a, Unit? b, bool closest) =>
        LiveProperties.Settle(new Interaction(s, Props, Party.Whole(s, a.Id), b is null ? null : Party.Whole(s, b.Id), AttackKind.Shooting, null, 12, []) { ClosestTarget = closest })
            .Effects(Side.Attacker, EffectKind.ModifyRoll).Where(x => x.Effect.TargetRoll == "hit").Sum(x => x.Effect.EffectiveAmount(x.Source.Parameter));

    [Fact]
    public void Closest_target_holds_only_on_an_interaction_flagged_closest()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Closest Shot")]); var b = Unit("B", "4+", "4+", [], 1, []);
        var s = State([a], [b]);
        Assert.Equal(1, HitBonus(s, a, b, closest: true));
        Assert.Equal(0, HitBonus(s, a, b, closest: false));
        Assert.Equal(0, HitBonus(s, a, null, closest: true));   // a lone roll has no target
        Assert.False(new Interaction(s, Props, Party.Whole(s, a.Id), Party.Whole(s, b.Id), AttackKind.Shooting, null, 12, []).ClosestTarget);
    }

    [Fact]
    public void Validate_refuses_a_subject_number_or_values_on_closest_target()
    {
        var problems = PropertiesJson.Validate(Document(
            Entry("Plain", HitMod(1, Closest)),
            Entry("With Subject", HitMod(1, Closest with { Subject = EffectSubject.Opponent })),
            Entry("With Number", HitMod(1, Closest with { Number = 3 })),
            Entry("With Values", HitMod(1, Closest with { Values = ["x"] }))));
        Assert.DoesNotContain(problems, p => p.StartsWith("Plain:"));
        Assert.Contains(problems, p => p.StartsWith("With Subject:") && p.Contains("closest_target"));
        Assert.Contains(problems, p => p.StartsWith("With Number:") && p.Contains("closest_target"));
        Assert.Contains(problems, p => p.StartsWith("With Values:") && p.Contains("closest_target"));
    }

    [Fact]
    public void Validate_holds_onFail_to_a_set_condition_child_of_a_roll()
    {
        var problems = PropertiesJson.Validate(Document(
            Entry("Under Roll", Row(EffectKind.Roll, SetCondition("won"), SetCondition("lost", onFail: true))),
            Entry("Top Level", SetCondition("lost", onFail: true)),
            Entry("Under Test", Row(EffectKind.TakeTest, SetCondition("lost", onFail: true))),
            Entry("Override Child", Row(EffectKind.Roll, Row(EffectKind.OverrideResult) with { OnFail = true }))));
        Assert.DoesNotContain(problems, p => p.StartsWith("Under Roll:"));
        Assert.Contains(problems, p => p.StartsWith("Top Level:") && p.Contains("onFail"));
        Assert.Contains(problems, p => p.StartsWith("Under Test:") && p.Contains("onFail"));
        Assert.Contains(problems, p => p.StartsWith("Override Child:") && p.Contains("onFail"));
    }

    [Fact]
    public void The_document_round_trips_closest_target_and_onFail()
    {
        var doc = Document(Entry("Near", HitMod(1, Closest)), Entry("Gamble", Row(EffectKind.Roll, SetCondition("won"), SetCondition("lost", onFail: true))));
        Assert.Empty(PropertiesJson.Validate(doc));
        var text = System.Text.Json.JsonSerializer.Serialize(doc, PropertiesJson.Options);
        Assert.Contains("\"closest_target\"", text);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "\"onFail\""));
        var back = PropertiesJson.Parse(text);
        Assert.Equal(PropertiesJson.Canonical(doc), PropertiesJson.Canonical(back));
        var set = PropertiesJson.ToSet(back, Guid.CreateVersion7);
        Assert.Equal(ConditionKind.ClosestTarget, set.Entry("Near")!.Effects[0].Conditions[0].Kind);
        Assert.Equal([false, true], set.Entry("Gamble")!.Effects[0].Children.Select(c => c.OnFail));
        Assert.DoesNotContain("\"onFail\"", PropertiesJson.Canonical(TestProperties.RulebookDocument));
    }

    [Fact]
    public void Reads_finds_the_predicate_through_a_grant()
    {
        var set = PropertiesJson.ToSet(Document(
            Entry("A", Grant("B")), Entry("B", HitMod(1, Closest)), Entry("C", HitMod(1)),
            Entry("D", Row(EffectKind.Roll, HitMod(1, Closest)))), Guid.CreateVersion7);
        Assert.True(set.Reads(ConditionKind.ClosestTarget, ["A"]));
        Assert.True(set.Reads(ConditionKind.ClosestTarget, ["B"]));
        Assert.True(set.Reads(ConditionKind.ClosestTarget, ["D"]));   // on a child row
        Assert.False(set.Reads(ConditionKind.ClosestTarget, ["C"]));
        Assert.False(set.Reads(ConditionKind.ClosestTarget, ["Nothing"]));
    }
}
