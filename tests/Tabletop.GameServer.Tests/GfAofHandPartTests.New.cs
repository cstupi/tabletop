using Tabletop.Content;
using Tabletop.Engine.Effects;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>F and G: the new rows (army-books spec → F) and the engine reads (→ G), each reached by the shipped AoF entry's name.</summary>
public partial class GfAofHandPartTests
{
    // ---- F ---------------------------------------------------------------------------------------------------------------------------------

    /// <summary>The entry's once rows granted as pick-rule writes them: on A for a friendly pick, on B for an enemy pick.</summary>
    static (Sim Sim, Unit A, Unit B) Granted(string entry, bool onA)
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Tough", 3)], Gun("Gun", "24\"", 1), Melee("Blade", 1));
        var b = Unit("B", "4+", "4+", [], 1, [], Gun("Gun", "24\"", 1));
        var sim = Sim.Aof(State([a], [b], x1: -12, x2: 0), 6, 1, 3);
        foreach (var row in TestProperties.CoreAof.Entry(entry)!.Effects.Where(e => e.Duration == EffectDuration.Once))
            sim.Append([new GrantAdded(onA ? a.Id : b.Id, new Grant(Guid.CreateVersion7(), row.Id, entry, a.Id, 1))]);
        return (sim, a, b);
    }

    static int MoraleBonus(Sim sim, string source) =>
        sim.Steps("test").SelectMany(s => s.Rolls).Where(r => r.Roll == GfNames.Morale).SelectMany(r => r.Modifiers).Where(m => m.Source == source).Sum(m => m.Amount);

    [Fact]
    public void Great_Sergeant_blocks_at_minus_2()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Great Sergeant")], Gun("Gun", "24\"", 1));
        var b = Unit("B", "4+", "4+", [], 1, [P("Tough", 9)]);
        var sim = Sim.Aof(State([a], [b]), 6);
        sim.Start(GfNames.AttackSequence, new SequenceContext(a.Id, [b.Id], a.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Hold));
        Assert.Contains(sim.Steps("roll-to-block").SelectMany(s => s.Rolls).SelectMany(r => r.Modifiers), m => m is { Source: "AP", Amount: -2 });
    }

    [Fact]
    public void Great_Banners_picked_unit_tests_morale_at_plus_1_once()
    {
        var (sim, a, b) = Granted("Great Banner", onA: true);
        sim.Start(GfNames.AttackSequence, new SequenceContext(b.Id, [a.Id], b.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Hold));
        sim.Start(GfNames.MoraleTest, new SequenceContext(a.Id, [], [], "wounds"));
        Assert.Equal(1, MoraleBonus(sim, "Great Banner"));
        sim.Start(GfNames.MoraleTest, new SequenceContext(a.Id, [], [], "wounds"));
        Assert.Equal(1, MoraleBonus(sim, "Great Banner"));          // the grant is spent: the second test added none
    }

    [Fact]
    public void Defense_Buff_and_Great_Musician_act_once_on_the_picked_unit()
    {
        var (s, a, b) = Granted("Defense Buff", onA: true);
        Assert.Equal(1, Mod(Live(s, b, a, AttackKind.Shooting), Side.Defender, "defense"));
        var (m, ma, mb) = Granted("Great Musician", onA: true);
        var live = Live(m, ma, mb, AttackKind.Melee);
        Assert.Equal([7.0, 13.0, 13.0], new[] { GfNames.Advance, GfNames.Rush, GfNames.Charge }.Select(x => StatReader.ActionDistance(live, Side.Attacker, x)));
    }

    [Fact]
    public void Piercing_Fighting_Mark_gives_AP_1_in_melee_against_the_marked_unit_only()
    {
        var (s, a, b) = Granted("Piercing Fighting Mark", onA: false);
        Assert.Equal(1, Live(s, a, b, AttackKind.Melee).Parameter(Side.Attacker, "AP"));
        Assert.Null(Live(s, a, b, AttackKind.Shooting).Parameter(Side.Attacker, "AP"));
    }

    [Theory]
    [InlineData("Bane in Melee", "Bane")]
    [InlineData("Brace in Melee", "Brace")]
    public void The_melee_grants_give_their_rule_in_melee_only(string entry, string granted)
    {
        var a = Unit("A", "4+", "4+", [], 1, [P(entry)], Gun("Gun", "24\"", 1), Melee("Blade", 1));
        var b = Unit("B", "4+", "4+", [], 1, []);
        var sim = Sim.Aof(State([a], [b]));
        Assert.True(Live(sim, a, b, AttackKind.Melee).Has(Side.Attacker, granted));
        Assert.False(Live(sim, a, b, AttackKind.Shooting).Has(Side.Attacker, granted));
    }

    /// <summary>"This model gets Brace(1) on its weapons in melee.": the Impact roll it shortens lists Brace in Melee beside Brace.</summary>
    [Fact]
    public void Brace_in_Melee_takes_an_impact_die_and_is_listed()
    {
        var riders = Unit("Riders", "4+", "4+", [], 1, [P("Impact", 3), P("Tough", 3)], Melee("Lance", 1));
        var spears = Unit("Spears", "4+", "4+", [], 5, [P("Brace in Melee")], Melee("Spear", 1));
        var sim = Sim.Aof(State([riders], [spears], x1: -3, x2: 0), [.. Enumerable.Repeat(1, 40)]);
        sim.Start(GfNames.Melee, new SequenceContext(riders.Id, [spears.Id], [.. riders.Models.SelectMany(m => m.Weapons).Select(w => w.Id)], GfNames.Charge));
        var impact = sim.Steps("impact").First();
        Assert.Equal(2, impact.Rolls.Sum(r => r.Dice.Count));
        Assert.Contains("Brace in Melee", impact.Applied ?? []);
        Assert.Contains(GfNames.Brace, impact.Applied ?? []);
    }

    [Fact]
    public void Piercing_Fighter_gives_AP_1_in_melee_and_Takedown_when_Shooting_grants_Takedown_shooting()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Piercing Fighter"), P("Takedown when Shooting")], Gun("Gun", "24\"", 1), Melee("Blade", 1));
        var b = Unit("B", "4+", "4+", [], 1, []);
        var sim = Sim.Aof(State([a], [b]));
        Assert.Equal(1, Live(sim, a, b, AttackKind.Melee).Parameter(Side.Attacker, "AP"));
        Assert.Null(Live(sim, a, b, AttackKind.Shooting).Parameter(Side.Attacker, "AP"));
        Assert.True(Live(sim, a, b, AttackKind.Shooting).Has(Side.Attacker, GfNames.Takedown));
        Assert.False(Live(sim, a, b, AttackKind.Melee).Has(Side.Attacker, GfNames.Takedown));
    }

    [Fact]
    public void Grounded_Protection_ignores_on_5_plus_only_when_most_models_are_within_1_inch_of_terrain()
    {
        LiveSet Of(IReadOnlyList<string> terrain)
        {
            var a = Unit("A", "4+", "4+", [], 1, [], Gun("Gun", "24\"", 1));
            var b = Unit("B", "4+", "4+", [], 3, [P("Grounded Protection")]);
            var sim = Sim.Aof(State([a], [b]));
            var s = sim.State;
            var weapons = s.Projection.Models.Values.Where(m => m.UnitId == a.Id).SelectMany(m => m.Slot.Weapons).Select(w => w.Id).ToList();
            return LiveProperties.Settle(new Interaction(s, TestProperties.CoreAof, Party.Of(s, a.Id, Lookup.AliveModels(s, a.Id), weapons), Party.Whole(s, b.Id), AttackKind.Shooting, null, 12, terrain));
        }
        var roll = Assert.Single(RollEffects.OwnRolls(Of(["near"]), Side.Defender, c => c is { Kind: EffectKind.OverrideResult, TargetResult: TargetResult.Wound }));
        Assert.Equal(("Grounded Protection", 5), (roll.Source.Entry.Name, roll.Roll.Threshold));
        Assert.Empty(RollEffects.OwnRolls(Of([]), Side.Defender, c => c is { Kind: EffectKind.OverrideResult, TargetResult: TargetResult.Wound }));
    }

    [Fact]
    public void Predator_Fighter_offers_extra_melee_attacks_on_a_raw_6()
    {
        var row = Assert.Single(TestProperties.CoreAof.Entry("Predator Fighter")!.Effects);
        Assert.Equal((EffectKind.AddHit, TargetQuantity.Attacks, true), (row.Kind, row.TargetQuantity, row.Optional));
        Assert.Contains(row.Conditions, c => c.Kind == ConditionKind.AttackKind && c.Values.SequenceEqual(["melee"]));
    }

    // ---- G ---------------------------------------------------------------------------------------------------------------------------------

    static ModelRelocation At(Sim sim, Guid m, double x, double y) => new(m, sim.Model(m).Location, new OnTable(new Placement(new Point3(x, y, 0), new Yaw(0))));

    static void Act(Sim sim, Guid unit, string sequence, string action)
    {
        sim.Append([new ActionRecorded(unit, action)]);
        sim.Start(sequence, new SequenceContext(unit, [], [], action));
    }

    [Fact]
    public void Traversal_passes_through_units_by_its_content_row()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P(GfNames.Traversal)]);
        var e = Unit("E", "4+", "4+", [], 2, []);
        var sim = Sim.Aof(State([a], [e], enforcement: Enforcement.Strict));
        sim.Append([new ModelsMoved([At(sim, a.Models[0].Id, 2, -10), At(sim, e.Models[0].Id, 5, -13), At(sim, e.Models[1].Id, 5, -7)])]);
        Act(sim, a.Id, GfNames.AdvanceSeq, GfNames.Advance);
        Assert.True(Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).PassesModels);
    }

    [Fact]
    public void Ethereal_offers_the_placement_and_slows_the_move()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Ethereal")]);
        var sim = Sim.Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])]));
        Act(sim, a.Id, GfNames.HoldSeq, GfNames.Hold);
        sim.Answer(Samples.Team1, new Chosen(Assert.Single(((Options)sim.AskFor(Samples.Team1).Legal).Choices, c => c.Label.StartsWith("Ethereal", StringComparison.Ordinal)).Id));
        Assert.Equal(6.0, Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).Allowance);
        var at = ((OnTable)sim.Model(a.Models[0].Id).Location).Placement.Position;
        sim.Answer(Samples.Team1, new Destinations([At(sim, a.Models[0].Id, at.X + 5, at.Y)]));
        Assert.Contains(GfNames.Ethereal, sim.Model(a.Models[0].Id).Conditions);
    }

    [Fact]
    public void Grounded_Speed_adds_2_inches_to_an_Advance_beside_terrain()
    {
        var wood = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("piece"), new Point3(-9.5, -20, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Area, Footprint.Rect(2, 2), new Point2(0, 0), new Yaw(0), 0, 3, TerrainDeclarations.Cover | TerrainDeclarations.Difficult, null))]);
        var a = Unit("A", "4+", "4+", [], 1, [P("Grounded Speed")]);
        var sim = Sim.Aof(State([a], [Unit("E", "4+", "4+", [], 1, [])], terrain: [wood]));
        Act(sim, a.Id, GfNames.AdvanceSeq, GfNames.Advance);
        Assert.Equal(8.0, Assert.IsType<MoveRegion>(sim.AskFor(Samples.Team1).Legal).Allowance);
    }

    [Theory]
    [InlineData("Piercing Feat")]
    [InlineData("Precision Feat")]
    public void A_Feat_asks_use_rule_when_its_unit_attacks(string feat)
    {
        var a = Unit("A", "4+", "4+", [], 1, [P(feat)], Gun("Rifle", "24\"", 1));
        var b = Unit("B", "4+", "4+", [], 1, [P("Tough", 9)]);
        var sim = Sim.Aof(State([a], [b]), 5);
        sim.Start(GfNames.Shooting, new SequenceContext(a.Id, [], [], GfNames.Hold));
        sim.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Rifle"] = b.Id }));
        var ask = sim.AskFor(Samples.Team1);
        Assert.Equal(GfAttack.UseRule, ask.Question);
        Assert.Contains(feat, ask.Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void Reckless_Piercing_asks_at_the_activation()
    {
        var r = Unit("R", "4+", "4+", [], 1, [P("Reckless Piercing")], Gun("Rifle", "24\"", 1));
        var sim = Sim.Aof(State([r], [Unit("E", "4+", "4+", [], 1, [])]), 5);
        Act(sim, r.Id, GfNames.HoldSeq, GfNames.Hold);
        var ask = sim.AskFor(Samples.Team1);
        Assert.Equal(GfAttack.UseRule, ask.Question);
        Assert.Contains("Reckless Piercing", ask.Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void Retreating_Strike_is_played_and_asks_for_its_target_after_a_melee()
    {
        var entry = TestProperties.CoreDocumentAof.Entries.Single(e => e.Name == GfNames.RetreatingStrike);
        Assert.True(entry.TakesParameter);
        Assert.NotEqual(false, entry.Played);
        var charger = Unit("C", "4+", "4+", [], 1, [P(GfNames.RetreatingStrike, 2), P("Tough", 12)], Melee("Axe", 1));
        var defender = Unit("D", "4+", "4+", [], 1, [P("Tough", 12)]);
        var sim = Sim.Aof(State([charger], [defender], x1: -3, x2: 0), 1);
        sim.Start(GfNames.Melee, new SequenceContext(charger.Id, [defender.Id], charger.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Charge));
        var asked = false;
        for (var i = 0; i < 20 && sim.State.Projection.OpenAsks.Values.FirstOrDefault(x => x.Ask.Teams.Any(t => !x.Answers.ContainsKey(t))) is { } open; i++)
        {
            asked |= open.Ask.Question == GfNames.RuleTarget;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            sim.Answer(team, open.Ask switch
            {
                { Question: "strike_back" } => new Chosen("strike"),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                { AllowPass: true } => new Passed(),
                { Legal: Options o } => new Chosen(o.Choices.Any(c => c.Id == "pass") ? "pass" : o.Choices[0].Id),
                _ => new Passed(),
            });
        }
        Assert.True(asked);
    }

    [Fact]
    public void Bloodthirsty_Fighter_offers_an_extra_attack_on_a_raw_1_to_block()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Bloodthirsty Fighter")], Melee("Axe", 3));
        var t = Unit("T", "4+", "4+", [], 1, [P(GfNames.Tough, 20)]);
        var sim = Sim.Aof(State([a], [t], x1: -1, x2: 1), 6, 6, 6, 1, 1, 5);
        sim.Start(GfNames.AttackSequence, new SequenceContext(a.Id, [t.Id], a.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Charge));
        Assert.Equal(GfNames.ExtraAttacks, sim.AskFor(Samples.Team1).Question);
    }
}
