using System.Text.Json;
using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// The Age of Fantasy 3.6.1 hand part (army-books spec → C, E). C: Fragment, Obliterate and Reap make the target re-roll successful unmodified
/// Defense results of 4-6. E: the AoF names carry the rows of the Grimdark Future 3.6 entries that print the same sentence.
/// </summary>
public partial class GfAofHandPartTests
{
    // ---- C: Defense re-rolls on 4-6 -------------------------------------------------------------------------------------------------------

    /// <summary>A shooter with `weapon` (three shots, all hitting) against `target`; the block dice are 4, 5, 6 and every re-roll a 1. The block-roll indices re-rolled.</summary>
    static int[] Rerolled(PropertyInstance weapon, Func<Unit> target, string? condition = null)
    {
        var a = Unit("A", "2+", "4+", [], 1, [], Gun("Rifle", "24\"", 3, weapon));
        var b = target();
        var sim = Sim.Aof(State([a], [b]), 2, 2, 2, 4, 5, 6, 1, 1, 1);
        if (condition is not null) sim.Append([new ConditionSet(new Subject(SubjectKind.Unit, b.Id), condition, true)]);
        sim.Start(GfNames.Shooting, new SequenceContext(a.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = b.Id }));
        return [.. sim.Emitted.OfType<DiceRerolled>().SelectMany(r => r.Replaced).Select(r => r.Index).Order()];
    }

    [Fact]
    public void Fragment_rerolls_successful_raw_4_to_6_against_Defense_4_plus_and_nothing_against_3_plus()
    {
        Assert.Equal([0, 1, 2], Rerolled(P("Fragment"), () => Unit("B", "4+", "4+", [], 3, [])));
        Assert.Empty(Rerolled(P("Fragment"), () => Unit("B", "4+", "3+", [], 3, [])));
    }

    [Fact]
    public void Obliterate_rerolls_a_successful_raw_4_against_Tough_3_and_not_against_Tough_2()
    {
        Assert.Equal([0, 1, 2], Rerolled(P("Obliterate"), () => Unit("B", "4+", "4+", [], 1, [P("Tough", 3)])));
        Assert.Empty(Rerolled(P("Obliterate"), () => Unit("B", "4+", "4+", [], 1, [P("Tough", 2)])));
    }

    [Fact]
    public void Reap_rerolls_a_successful_raw_4_against_a_Shaken_or_Fatigued_unit_and_not_a_steady_one()
    {
        Assert.Equal([0, 1, 2], Rerolled(P("Reap"), () => Unit("B", "4+", "4+", [], 3, []), GfNames.Shaken));
        Assert.Equal([0, 1, 2], Rerolled(P("Reap"), () => Unit("B", "4+", "4+", [], 3, []), GfNames.Fatigued));
        Assert.Empty(Rerolled(P("Reap"), () => Unit("B", "4+", "4+", [], 3, [])));
    }

    // ---- E: AoF names for rules already played ---------------------------------------------------------------------------------------------

    static PropertySetDocument Aof => TestProperties.CoreDocumentAof;
    static PropertySetDocument Gf36 => TestProperties.CoreDocument36;

    /// <summary>(AoF name, the GF 3.6 entry it takes its rows from, the GF names its rows read and the AoF names that replace them).</summary>
    public static TheoryData<string, string, string, string> Pairs => new()
    {
        { "Bestial", "Mischievous", "", "" },
        { "Enhanced Bestial", "Enhanced Mischievous", "Mischievous", "Bestial" },
        { "Cursed Undead", "Protected", "", "" },
        { "Enhanced Cursed Undead", "Enhanced Plaguebound", "Plaguebound", "Cursed Undead" },
        { "Ossified", "Fortified", "", "" },
        { "Warden", "Fortified", "", "" },
        { "Enhanced Ossified", "Enhanced Guardian", "Guardian", "Ossified" },
        { "Enhanced Warden", "Enhanced Guardian", "Guardian", "Warden" },
        { "Royal Legion", "Highborn", "", "" },
        { "Enhanced Royal Legion", "Enhanced Highborn", "Highborn", "Royal Legion" },
        { "Royal Warrior", "Predator", "", "" },
        { "Enhanced Royal Warrior", "Enhanced Primal", "Primal", "Royal Warrior" },
        { "Wave-Step", "Rapid Blink", "", "" },
        { "Enhanced Wave-Step", "Enhanced Rapid Blink", "Rapid Blink", "Wave-Step" },
        { "Good Fighter", "Precision Fighter", "", "" },
        { "Ignores Cover", "Anti-Cover", "", "" },
        { "Ignores Regeneration", "Anti-Regen", "", "" },
        { "Surge Mark", "Bane Mark", "Bane", "Surge" },
        { "Unmovable", "Steadfast", "", "" },
        { "Vale Oath", "Steadfast", "", "" },
        { "Drakesworn", "Fanatic", "", "" },
    };

    static string Rows(EntryDocument e, string from, string to)
    {
        var json = JsonSerializer.Serialize(e.Effects);
        return from == "" ? json : json.Replace($"\"{from}\"", $"\"{to}\"");
    }

    [Theory, MemberData(nameof(Pairs))]
    public void An_AoF_entry_has_the_rows_of_its_GF_3_6_entry(string name, string gfName, string from, string to)
    {
        var aof = Aof.Entries.Single(e => e.Name == name);
        var gf = Gf36.Entries.Single(e => e.Name == gfName);
        Assert.Equal((gf.Kind, gf.Aggregation, gf.Targeting), (aof.Kind, aof.Aggregation, aof.Targeting));
        Assert.Equal(Rows(gf, from, to), Rows(aof, "", ""));
    }

    /// <summary>No rows: `rally` reads it by name (GfNames.EnhancedOf), rolling 3+.</summary>
    [Fact]
    public void Enhanced_Vale_Oath_is_read_by_name_and_carries_the_rally_text()
    {
        var e = Aof.Entries.Single(x => x.Name == "Enhanced Vale Oath");
        Assert.Equal("If most models in this unit have Vale Oath, they stops being Shaken on rolls of 3+ from Vale Oath (instead of only on 4+).", e.RuleText);
        Assert.Empty(e.Effects);
        Assert.Equal(Aggregation.Majority, e.Aggregation);
    }

    [Fact]
    public void Ignores_Cover_suppresses_the_covers_plus_one()
    {
        var wood = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("wood"), new Point3(5, -17.75, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(3, 3), new Point2(0, 0), new Yaw(0), 0, 3, TerrainDeclarations.Cover, null))]);
        bool Covered(PropertyInstance[] rules)
        {
            var shooter = Unit("Shooter", "4+", "4+", [], 1, [], Gun("Rifle", "24\"", 1, rules)); var t = Unit("T", "4+", "6+", [], 1, []);
            var sim = Sim.Aof(State([shooter], [t], x1: -5, x2: 5, terrain: [wood]), 5, 2);
            sim.Start(GfNames.Shooting, new SequenceContext(shooter.Id, [], [], GfNames.Hold));
            sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = t.Id }));
            return sim.Steps("roll-to-block").Single().Rolls.Single().Modifiers.Any(m => m.Source == "cover" && m.Amount == 1);
        }
        Assert.True(Covered([]));
        Assert.False(Covered([P("Ignores Cover")]));
    }
}
