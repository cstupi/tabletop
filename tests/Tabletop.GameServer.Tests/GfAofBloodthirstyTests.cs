using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Geometry;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// Bloodthirsty Fighter (AoF 3.6.1, army-books spec → G row 7): "For each unmodified roll of 1 that enemies roll when blocking hits from this model's
/// weapons in melee, this model may roll +1 attack with that weapon. This rule doesn't apply to newly generated attacks." An optional add_hit attacks
/// row, subject opponent, under `roll_result eq 1 [defense, raw]` and `attack_kind eq melee`: `roll-to-block` counts the raw 1s as they stand, asks
/// the attacker's team `extra_attacks`, and on Yes the attack-sequence's `attack-end` pushes one more attack-sequence of that weapon, marked
/// `generated`, whose blocks add none. The entry is built here; the content lands in Task 2.10.
/// </summary>
public class GfAofBloodthirstyTests
{
    const string Bloodthirsty = "Bloodthirsty Fighter", Reroll = "Test Reroll Ones";

    static readonly EntryDocument BloodthirstyEntry = new(Bloodthirsty, CatalogKind.Model, false, Aggregation.Any, null, null, "Bloodthirsty.", null,
        [new(EffectSubject.Opponent, 30, EffectKind.AddHit, null, null, null, null, TargetQuantity.Attacks, null, null, 1, false, null, null, null, EffectDuration.Interaction,
            [new(ConditionKind.AttackKind, null, Comparison.Eq, null, ["melee"]), new(ConditionKind.RollResult, null, Comparison.Eq, 1, [GfNames.DefenseRoll, "raw"])], [], Optional: true)]);

    /// <summary>Bane's shape on the 1s: the target must re-roll unmodified Defense results of 1.</summary>
    static readonly EntryDocument RerollEntry = new(Reroll, CatalogKind.Weapon, false, null, null, null, "Reroll.", null,
        [new(EffectSubject.Opponent, 20, EffectKind.ForceReroll, GfNames.DefenseRoll, null, null, null, null, null, null, null, false, null, null, null, EffectDuration.Interaction,
            [new(ConditionKind.RollResult, null, Comparison.Eq, 1, [GfNames.DefenseRoll, "raw"])], [])]);

    static PropertySetDocument Document()
    {
        var doc = TestProperties.CoreDocumentAof;
        var names = new HashSet<string> { Bloodthirsty, Reroll };
        return doc with { Entries = [.. doc.Entries.Where(e => !names.Contains(e.Name)), BloodthirstyEntry, RerollEntry] };
    }

    static readonly PropertySet Props = PropertiesJson.ToSet(Document(), Guid.CreateVersion7);

    static Sim Aof(GameState state, params int[] dice) => new(state.Under(RuleSets.Aof36Id), GrimdarkFutureRules.Aof36, Props, new ScriptedDice(dice));

    static IReadOnlyList<Guid> Weapons(Unit u) => [.. u.Models.SelectMany(m => m.Weapons.Select(w => w.Id))];
    static Unit Target() => Unit("T", "4+", "4+", [], 1, [P(GfNames.Tough, 20)]);

    /// <summary>A single-model attacker holding the rule strikes a Tough(20) target with a three-attack weapon, as the melee's striking step pushes it.</summary>
    static (Sim Sim, Unit Attacker, Unit Target) Strike(Weapon weapon, params int[] dice)
    {
        var a = Unit("A", "4+", "4+", [], 1, [P(Bloodthirsty)], weapon); var t = Target();
        var sim = Aof(State([a], [t], x1: -1, x2: 1), dice);
        sim.Start(GfNames.AttackSequence, new SequenceContext(a.Id, [t.Id], Weapons(a), GfNames.Charge));
        return (sim, a, t);
    }

    /// <summary>A Hazardous weapon, whose extra attacks are asked for: a 1 to hit wounds its own model.</summary>
    static Weapon Asking(int attacks, params PropertyInstance[] rules) => Melee("Axe", attacks, [.. rules, P(GfNames.Hazardous)]);

    static List<SequenceStarted> Attacks(Sim sim) => [.. sim.Emitted.OfType<SequenceStarted>().Where(s => s.Sequence == GfNames.AttackSequence)];
    static IEnumerable<Ask> ExtraAttackAsks(Sim sim) => sim.Emitted.OfType<AskOpened>().Select(a => a.Ask).Where(a => a.Question == GfNames.ExtraAttacks);

    [Fact]
    public void Each_raw_1_to_block_offers_an_attack_with_that_weapon()
    {
        var (sim, a, t) = Strike(Asking(3), 6, 6, 6, 1, 1, 5, 6, 6, 5, 5);
        var ask = sim.AskFor(Samples.Team1);
        Assert.Equal((GfNames.ExtraAttacks, $"{Bloodthirsty}: roll 2 extra attacks?", true), (ask.Question, ask.Prompt, ask.AllowPass));
        Assert.Equal(["Yes", "No"], ((Options)ask.Legal).Choices.Select(c => c.Label));
        sim.Answer(Samples.Team1, new Chosen("yes"));
        var attacks = Attacks(sim);
        Assert.Equal(2, attacks.Count);
        Assert.Equal(Weapons(a), attacks[1].Context.WeaponIds);
        Assert.Equal([t.Id], attacks[1].Context.TargetUnitIds);
        Assert.Equal(a.Id, attacks[1].Context.ActorUnitId);
        var generated = sim.Steps("determine-attacks").Single(s => s.FrameId == attacks[1].FrameId).Values!;
        Assert.Equal((2, 1), (generated["attacks"], generated["generated"]));
        Assert.DoesNotContain("generated", sim.Steps("determine-attacks").Single(s => s.FrameId == attacks[0].FrameId).Values!.Keys);
        Assert.Equal([3, 2], sim.Steps("roll-to-hit").SelectMany(s => s.Rolls).Select(r => r.Dice.Count));
        Assert.Contains(Bloodthirsty, sim.Steps("roll-to-block").SelectMany(s => s.Applied ?? []));
        Assert.Empty(sim.State.Projection.Stack);
    }

    [Fact]
    public void Without_Hazardous_the_attacks_are_rolled_unasked()
    {
        var (sim, _, _) = Strike(Melee("Axe", 3), 6, 6, 6, 1, 1, 5, 6, 6, 5, 5);
        Assert.Empty(ExtraAttackAsks(sim));
        Assert.Equal([3, 2], sim.Steps("roll-to-hit").SelectMany(s => s.Rolls).Select(r => r.Dice.Count));
        Assert.Contains(Bloodthirsty, sim.Steps("roll-to-block").SelectMany(s => s.Applied ?? []));
        Assert.Empty(sim.State.Projection.Stack);
    }

    [Fact]
    public void The_generated_attacks_add_none()
    {
        var (sim, _, _) = Strike(Asking(3), 6, 6, 6, 1, 1, 5, 6, 6, 1, 1);
        sim.Answer(Samples.Team1, new Chosen("yes"));
        Assert.Single(ExtraAttackAsks(sim));
        Assert.Null(sim.AskForOrNull(Samples.Team1));
        Assert.Equal(2, Attacks(sim).Count);
        Assert.Equal(2, sim.Steps("roll-to-block").Last().Rolls.Single().Dice.Count(d => d.Raw == 1));
        Assert.Empty(sim.State.Projection.Stack);
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(1, 1)]
    public void A_rerolled_1_counts_as_it_stands(int rerolled, int offered)
    {
        var (sim, _, _) = Strike(Asking(3, P(Reroll)), 6, 6, 6, 1, 5, 5, rerolled, 5, 5);
        Assert.Contains(sim.Emitted, e => e is DiceRerolled);
        var ask = sim.AskForOrNull(Samples.Team1);
        if (offered == 0) { Assert.Null(ask); Assert.Single(Attacks(sim)); }
        else Assert.Equal($"{Bloodthirsty}: roll 1 extra attack?", ask!.Prompt);
    }

    [Fact]
    public void It_acts_in_melee_only_and_for_the_holding_models_weapons()
    {
        // Shooting: the 1s offer nothing.
        var (shot, _, _) = Strike(Gun("Bow", "24\"", 3), 6, 6, 6, 1, 1, 5);
        Assert.Empty(ExtraAttackAsks(shot));
        Assert.Single(Attacks(shot));

        // Melee: a unit of two, one model holding the rule; each part strikes once, every hit lands and every block is a 1.
        var a = Unit("A", "4+", "4+", [], 2, [], Asking(1));
        a = a with { Models = [a.Models[0] with { Properties = [P(Bloodthirsty)] }, a.Models[1]] };
        var t = Unit("T", "4+", "4+", [], 1, [P(GfNames.Tough, 20)]);
        var sim = Aof(State([a], [t], x1: -1, x2: 1), 6, 1);
        sim.Start(GfNames.Melee, new SequenceContext(a.Id, [t.Id], Weapons(a), GfNames.Charge));
        for (var i = 0; i < 20 && sim.State.Projection.Stack.Count > 0; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(x => x.Ask.Teams.Any(team => !x.Answers.ContainsKey(team)));
            if (open is null) break;
            var team = open.Ask.Teams.First(x => !open.Answers.ContainsKey(x));
            sim.Answer(team, open.Ask.Question == GfNames.ExtraAttacks ? new Chosen("yes") : new Passed());
        }
        var ask = Assert.Single(ExtraAttackAsks(sim));
        Assert.Equal($"{Bloodthirsty}: roll 1 extra attack?", ask.Prompt);
        var attacks = Attacks(sim).Where(s => s.Context.ActorUnitId == a.Id).ToList();
        Assert.Equal(3, attacks.Count);
        var generated = Assert.Single(attacks, s => sim.Steps("determine-attacks").Single(d => d.FrameId == s.FrameId).Values!.ContainsKey("generated"));
        Assert.Equal([a.Models[0].Weapons[0].Id], generated.Context.WeaponIds);
        Assert.Equal(1, sim.Steps("determine-attacks").Single(s => s.FrameId == generated.FrameId).Values!["attacks"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_adds_nothing_and_a_pass_is_No(bool pass)
    {
        var (sim, _, _) = Strike(Asking(3), 6, 6, 6, 1, 1, 5);
        sim.Answer(Samples.Team1, pass ? new Passed() : new Chosen("no"));
        Assert.Single(Attacks(sim));
        Assert.Single(sim.Steps("roll-to-hit"));
        Assert.DoesNotContain(Bloodthirsty, sim.Steps("roll-to-block").SelectMany(s => s.Applied ?? []));
        Assert.Single(sim.Steps("attack-end"));
        Assert.Empty(sim.State.Projection.Stack);
    }

    /// <summary>"+1 attack with that weapon" is part of the attack: tokens removed for it reach the generated attacks and none are asked again.</summary>
    [Fact]
    public void The_generated_attacks_keep_the_spotter_tokens_and_ask_none()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P(Bloodthirsty)], Asking(3)); var t = Target();
        var sim = Aof(State([a], [t], x1: -1, x2: 1), 6, 6, 6, 1, 1, 5, 6, 6, 5, 5);
        var row = Props.Entry("Piercing Spotter")!.Effects[0].Children[0];
        sim.Append([new GrantAdded(t.Id, new Grant(Guid.CreateVersion7(), row.Id, "Piercing Spotter", a.Id, 1)), new GrantAdded(t.Id, new Grant(Guid.CreateVersion7(), row.Id, "Piercing Spotter", a.Id, 1))]);
        sim.Start(GfNames.AttackSequence, new SequenceContext(a.Id, [t.Id], Weapons(a), GfNames.Charge));
        Assert.Equal(GfChoice.RemoveTokens, sim.AskFor(Samples.Team1).Question);
        sim.Answer(Samples.Team1, new Chosen("1"));
        sim.Answer(Samples.Team1, new Chosen("yes"));
        Assert.Single(sim.Emitted.OfType<AskOpened>(), o => o.Ask.Question == GfChoice.RemoveTokens);
        var blocks = sim.Steps("roll-to-block").SelectMany(s => s.Rolls).Select(r => r.Modifiers.Select(m => (m.Source, m.Amount)).ToList()).ToList();
        Assert.Equal(2, blocks.Count);
        Assert.Equal(blocks[0], blocks[1]);
        Assert.Contains(blocks[1], m => m.Amount < 0);
        Assert.Empty(sim.State.Projection.Stack);
    }

    /// <summary>Versatile Defense's "each time the unit is attacked": the generated attacks are not a new attack, so the defender picks once.</summary>
    [Fact]
    public void The_generated_attacks_ask_the_defender_no_second_choice()
    {
        var charger = Unit("Charger", "4+", "4+", [], 1, [P(Bloodthirsty)], Asking(1));
        var defender = Unit("Defender", "4+", "4+", [], 1, [P("Versatile Defense"), P(GfNames.Tough, 6)]);
        var sim = Aof(State([charger], [defender], x1: -12, x2: 0), 6, 1);
        sim.Start(GfNames.ChargeSeq, new SequenceContext(charger.Id, [], [], GfNames.Charge));
        sim.Answer(Samples.Team1, new SelectedPieces([defender.Id]));
        var (from, to) = (sim.Model(charger.Models[0].Id).Location, (OnTable)sim.Model(defender.Models[0].Id).Location);
        sim.Answer(Samples.Team1, new Destinations([new ModelRelocation(charger.Models[0].Id, from, new OnTable(new Placement(to.Placement.Position with { X = to.Placement.Position.X - 1.3 }, new Yaw(0))))]));
        Drain(sim);
        Assert.Single(ExtraAttackAsks(sim));
        Assert.Single(Attacks(sim), s => s.Context.ActorUnitId == charger.Id && sim.Steps("determine-attacks").Single(d => d.FrameId == s.FrameId).Values!.ContainsKey("generated"));
        Assert.Single(sim.Emitted.OfType<AskOpened>(), o => o.Ask.Question == "choose_effect");
    }

    /// <summary>The generated attacks' wounds are dealt and count toward the melee's result.</summary>
    [Fact]
    public void The_generated_attacks_wounds_are_dealt()
    {
        var (sim, _, t) = Strike(Melee("Axe", 3), 6, 6, 6, 1, 1, 5, 6, 6, 2, 2);
        Assert.Equal(4, sim.Unit(t.Id).WoundsThisActivation);
        Assert.Equal(4, sim.Steps("roll-to-block").Sum(s => s.Values!.GetValueOrDefault("wounds")));
    }

    /// <summary>"This model may roll": no holder alive at the push, nothing is pushed.</summary>
    [Fact]
    public void A_holder_killed_before_the_push_rolls_none()
    {
        var (sim, a, _) = Strike(Asking(3), 6, 6, 6, 1, 1, 5, 6, 6, 5, 5);
        sim.Append([new ModelsMoved([new ModelRelocation(a.Models[0].Id, sim.Model(a.Models[0].Id).Location, new OnShelf())])]);
        sim.Answer(Samples.Team1, new Chosen("yes"));
        Assert.Single(Attacks(sim));
        Assert.Empty(sim.State.Projection.Stack);
    }

    /// <summary>Without the row nothing is offered or recorded, under either game.</summary>
    [Theory]
    [InlineData(RuleSets.Gf360Id)]
    [InlineData(RuleSets.Aof36Id)]
    public void Without_the_row_no_key_is_written(string rules)
    {
        var a = Unit("A", "4+", "4+", [], 1, [], Melee("Axe", 3)); var t = Target();
        var state = State([a], [t], x1: -1, x2: 1);
        var sim = rules == RuleSets.Aof36Id ? Sim.Aof(state, 6, 6, 6, 1, 1, 5) : Sim.Gf36(state, 6, 6, 6, 1, 1, 5);
        sim.Start(GfNames.AttackSequence, new SequenceContext(a.Id, [t.Id], Weapons(a), GfNames.Charge));
        Assert.Empty(ExtraAttackAsks(sim));
        Assert.DoesNotContain(sim.Emitted.OfType<StepCompleted>().SelectMany(s => s.Values?.Keys ?? []),
            k => k.StartsWith("offer_attacks_") || k == "added_attacks" || k.StartsWith("generated"));
        Assert.Single(sim.Steps("attack-end"));
        Assert.Single(sim.Steps("roll-to-block"));
    }

    static void Drain(Sim sim)
    {
        for (var i = 0; i < 60; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(x => x.Ask.Teams.Any(team => !x.Answers.ContainsKey(team)));
            if (open is null) return;
            var team = open.Ask.Teams.First(x => !open.Answers.ContainsKey(x));
            AskAnswer answer = open.Ask switch
            {
                { Question: GfNames.ExtraAttacks } => new Chosen("yes"),
                { Question: "choose_effect", Legal: Options o } => new Chosen(o.Choices[0].Id),
                { Question: "strike_back" } => new Chosen("strike"),
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                _ => new Passed(),
            };
            sim.Answer(team, answer);
        }
    }

    [Fact]
    public void Validate_holds_an_opponent_attacks_row_to_optional()
    {
        Assert.DoesNotContain(PropertiesJson.Validate(Document()), p => p.StartsWith($"{Bloodthirsty}:"));
        var mandatory = BloodthirstyEntry with { Name = "Mandatory", Effects = [BloodthirstyEntry.Effects[0] with { Optional = false }] };
        var doc = Document();
        Assert.Contains(PropertiesJson.Validate(doc with { Entries = [.. doc.Entries, mandatory] }), p => p.StartsWith("Mandatory:") && p.Contains("optional"));
    }
}
