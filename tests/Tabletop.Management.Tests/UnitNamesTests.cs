using Tabletop.Content;
using Tabletop.Management.Content.Armies;

namespace Tabletop.Management.Tests;

/// <summary>Issue #88: units of one army that share a name are told apart at import by what each has that the others don't; Army Forge's custom unit
/// name is the unit's name.</summary>
public class UnitNamesTests
{
    static readonly Dictionary<string, PropertyLevel> Catalog = new() { ["Tough"] = PropertyLevel.Model, ["Caster"] = PropertyLevel.Model, ["Precision Shooter Buff"] = PropertyLevel.Model };

    static string Leader(string selection, string rules, string weapon = "Pistol", string? custom = null, string? joinTo = null) => $$"""
        {"selectionId":"{{selection}}","name":"Company Leader","size":1,"quality":4,"defense":4,"combined":false,"joinToUnit":{{(joinTo is null ? "null" : $"\"{joinTo}\"")}},
         {{(custom is null ? "" : $"\"customName\":\"{custom}\",")}}"rules":[{"name":"Hero"},{"name":"Tough","rating":3}{{rules}}],"bases":{"round":"32","square":"32"},
         "loadout":[{"name":"{{weapon}}","type":"ArmyBookWeapon","count":1,"range":12,"attacks":1,"specialRules":[]}]}
        """;

    static string Squad(string selection) => $$"""
        {"selectionId":"{{selection}}","name":"Infantry Squad","size":2,"quality":5,"defense":5,"combined":false,"joinToUnit":null,"rules":[],
         "bases":{"round":"25","square":"25"},"loadout":[{"name":"Rifle","type":"ArmyBookWeapon","count":2,"range":24,"attacks":1,"specialRules":[]}]}
        """;

    static IReadOnlyList<string> Names(params string[] units) =>
        ArmyForgeImport.ToArmy(ArmyForgeClient.Parse($$"""{"id":"t","name":"T","gameSystem":"gf","units":[{{string.Join(",", units)}}]}"""), "x", Catalog, RuleSets.Gf360)
            .Units.Select(u => u.Name).ToList();

    [Fact]
    public void Two_leaders_of_one_name_take_what_each_has_that_the_other_does_not()
    {
        Assert.Equal(["Company Leader (Caster(2))", "Company Leader (Precision Shooter Buff)"],
            Names(Leader("a", """,{"name":"Caster","rating":2}"""), Leader("b", """,{"name":"Precision Shooter Buff"}""")));
    }

    [Fact]
    public void Only_the_unit_with_something_extra_is_named_for_it_and_weapons_count()
    {
        Assert.Equal(["Company Leader (Caster(2))", "Company Leader"], Names(Leader("a", """,{"name":"Caster","rating":2}"""), Leader("b", "")));
        Assert.Equal(["Company Leader (Pistol)", "Company Leader (Plasma Pistol)"], Names(Leader("a", ""), Leader("b", "", weapon: "Plasma Pistol")));
    }

    [Fact]
    public void Alike_units_are_numbered_in_list_order_and_a_unique_name_is_kept()
    {
        Assert.Equal(["Company Leader #1", "Infantry Squad", "Company Leader #2"], Names(Leader("a", ""), Squad("s"), Leader("b", "")));
        Assert.Equal(["Company Leader (Caster(2))", "Company Leader #1", "Company Leader #2"],
            Names(Leader("a", """,{"name":"Caster","rating":2}"""), Leader("b", ""), Leader("c", "")));
    }

    [Fact]
    public void Squads_with_a_joined_leader_each_are_told_apart_by_the_leaders()
    {
        Assert.Equal(["Infantry Squad (Caster(2))", "Infantry Squad (Precision Shooter Buff)"],
            Names(Squad("s1"), Squad("s2"), Leader("a", """,{"name":"Caster","rating":2}""", joinTo: "s1"), Leader("b", """,{"name":"Precision Shooter Buff"}""", joinTo: "s2")));
    }

    [Fact]
    public void An_army_forge_custom_name_is_the_units_name_and_is_told_apart_like_any()
    {
        Assert.Equal(["Lt. Vance", "Company Leader"], Names(Leader("a", "", custom: "  Lt. Vance "), Leader("b", "", custom: "")));
        Assert.Equal(["Lt. Vance (Caster(2))", "Lt. Vance"], Names(Leader("a", """,{"name":"Caster","rating":2}""", custom: "Lt. Vance"), Leader("b", "", custom: "Lt. Vance")));
    }

    [Fact]
    public void A_custom_name_past_the_limit_is_refused()
    {
        var e = Assert.Throws<InvalidArmyException>(() => Names(Leader("a", "", custom: new string('x', 65))));
        Assert.Contains("Unit custom name", e.Message);
    }

    [Fact]
    public void A_name_that_would_pass_the_limit_keeps_the_labels_that_fit_then_numbers()
    {
        var leader = new string('L', 50);
        var units = UnitNames.Distinguish([Of(leader, "Caster", "Precision Shooter Buff"), Of(leader, "Fearless")]);
        Assert.All(units, u => Assert.True(u.Name.Length <= 64, u.Name));
        Assert.Equal([$"{leader} (Caster)", $"{leader} (Fearless)"], units.Select(u => u.Name));
        var long2 = UnitNames.Distinguish([Of(new string('M', 63), "A"), Of(new string('M', 63), "B")]);
        Assert.Equal([$"{new string('M', 61)} #1", $"{new string('M', 61)} #2"], long2.Select(u => u.Name));
    }

    static Unit Of(string name, params string[] rules) =>
        new(Guid.NewGuid(), 1, name, new Dictionary<string, string>(), [.. rules.Select(r => new PropertyInstance(r, null))], []);
}
