using Tabletop.Content;
using Tabletop.Engine.Dice;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>
/// AoF army books' "the closest valid target" (army-books spec → A; main spec → Rulings 3): judged for the unit; a valid target is p.8's for shooting
/// and p.9's for a charge; distance is unit to unit; units tied for closest are all the closest. The target Asks record it (`closest_&lt;unit&gt;` on
/// the shooting or charge frame) and carry it (`Closest`) only for a unit whose rules read `closest_target`; `GfAttack.AttackInteraction` reads it.
/// "Keen" is a test entry in Ferocious's shape with `closest_target` in place of the distance bands.
/// </summary>
public class GfAofClosestTargetTests
{
    const string KeenJson = """
        {"name":"Test Entries","gameRules":"age-of-fantasy-3.6","stats":[],"actions":[],"rolls":[],"entries":[
         {"name":"Keen","kind":"model","aggregation":"all","ruleText":"Keen.","effects":[
          {"subject":"self","ordinal":30,"kind":"add_hit","amount":1,"conditions":[
           {"kind":"attack_kind","comparison":"eq","values":["shooting"]},{"kind":"closest_target","comparison":"eq"},
           {"kind":"roll_result","comparison":"eq","number":6,"values":["hit","raw"]}]},
          {"subject":"self","ordinal":30,"kind":"add_hit","amount":1,"conditions":[
           {"kind":"action_taken","subject":"self","comparison":"eq","values":["Charge"]},{"kind":"attack_kind","comparison":"eq","values":["melee"]},
           {"kind":"closest_target","comparison":"eq"},{"kind":"roll_result","comparison":"eq","number":6,"values":["hit","raw"]}]}]},
         {"name":"Near Strike","kind":"model","aggregation":"all","ruleText":"Near Strike.","effects":[
          {"subject":"self","ordinal":30,"kind":"add_hit","amount":1,"conditions":[
           {"kind":"attack_kind","comparison":"eq","values":["melee"]},{"kind":"closest_target","comparison":"eq"},
           {"kind":"roll_result","comparison":"eq","number":6,"values":["hit","raw"]}]}]}]}
        """;

    static readonly IReadOnlyList<EntryDocument> TestEntries = PropertiesJson.Parse(KeenJson).Entries;

    static PropertySet With(string rules)
    {
        var doc = GameModules.Shipped.Documents.Single(d => d.GameRules == rules);
        return PropertiesJson.ToSet(doc with { Entries = [.. doc.Entries, .. TestEntries] }, Guid.CreateVersion7);
    }

    static readonly PropertySet Aof = With(RuleSets.Aof36Id);

    /// <summary>An Age of Fantasy 3.6.1 game with the test entries, every die a 6 (hits score, blocks hold).</summary>
    static Sim AofSim(GameState state) => new(state.Under(RuleSets.Aof36Id), GrimdarkFutureRules.Aof36, Aof, new ScriptedDice(6));

    static Sim SimFor(string rules, GameState state) =>
        rules == RuleSets.Aof36Id ? AofSim(state) : new(state.Under(rules), GrimdarkFutureRules.V360, With(rules), new ScriptedDice(6));

    static Unit Shooter(params PropertyInstance[] rules) => Unit("A", "4+", "4+", [], 1, rules, Gun("Bow", "24\"", 1), Melee("Blade", 1));
    static Unit E(string n, params PropertyInstance[] rules) => Unit(n, "4+", "4+", [], 1, [P("Tough", 9), .. rules], Melee("Fist", 1));

    static void Place(Sim sim, params (Unit Unit, double X, double Y)[] at) =>
        sim.Append([new ModelsMoved([.. at.Select(a => new ModelRelocation(a.Unit.Models[0].Id, sim.Model(a.Unit.Models[0].Id).Location,
            new OnTable(new Placement(new Point3(a.X, a.Y, 0), new Yaw(0)))))])]);

    static void Shoot(Sim sim, Unit shooter)
    {
        sim.Append([new ActionRecorded(shooter.Id, GfNames.Hold)]);
        sim.Start(GfNames.Shooting, new SequenceContext(shooter.Id, [], [], GfNames.Hold));
    }

    static Assignment Declare(Sim sim) => Assert.IsType<Assignment>(sim.AskFor(Samples.Team1).Legal);

    static void Drain(Sim sim)
    {
        for (var i = 0; i < 80; i++)
        {
            var open = sim.State.Projection.OpenAsks.Values.FirstOrDefault(a => a.Ask.Teams.Any(t => !a.Answers.ContainsKey(t)));
            if (open is null) return;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            AskAnswer answer = open.Ask switch
            {
                { Question: "strike_back" } => new Chosen("strike"),
                { Question: "counter" } => new Chosen("pass"),
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                _ => new Passed(),
            };
            sim.Answer(team, answer);
        }
    }

    /// <summary>The extra hits each attack of the unit scored, by its target.</summary>
    static Dictionary<Guid, int> ExtraHits(Sim sim, Guid unit)
    {
        var frames = sim.Emitted.OfType<SequenceStarted>().Where(s => s.Sequence == GfNames.AttackSequence && s.Context.ActorUnitId == unit).ToList();
        return frames.ToDictionary(f => f.Context.TargetUnitIds.Single(), f => sim.Steps("score-hits").Single(s => s.FrameId == f.FrameId).Values!["extra_hits"]);
    }

    static Dictionary<Guid, int> ShootAt(Unit shooter, Func<Sim, Dictionary<string, Guid>> declare, Action<Sim> place)
    {
        var sim = AofSim(State([shooter], [], x1: 20));
        return ShootAt(sim, shooter, declare, place);
    }

    static Dictionary<Guid, int> ShootAt(Sim sim, Unit shooter, Func<Sim, Dictionary<string, Guid>> declare, Action<Sim> place)
    {
        place(sim);
        Shoot(sim, shooter);
        sim.Answer(Samples.Team1, new Assigned(declare(sim)));
        Drain(sim);
        return ExtraHits(sim, shooter.Id);
    }

    [Fact]
    public void Shooting_the_closest_valid_target_fires_the_rule()
    {
        foreach (var (pick, expected) in new[] { (0, 1), (1, 0) })
        {
            var a = Shooter(P("Keen"));
            var (near, far) = (E("Near"), E("Far"));
            var sim = AofSim(State([a], [near, far]));
            var hits = ShootAt(sim, a, _ => new() { ["Bow"] = pick == 0 ? near.Id : far.Id }, s => Place(s, (a, 20, 24), (near, 30, 24), (far, 20, 38)));
            Assert.Equal(expected, hits[pick == 0 ? near.Id : far.Id]);                                  // 10" fires it; 14" does not
        }
    }

    [Fact]
    public void Two_targets_tied_for_closest_both_count()
    {
        var a = Shooter(P("Keen"));
        var (one, two) = (E("One"), E("Two"));
        var sim = AofSim(State([a], [one, two]));
        Place(sim, (a, 20, 24), (one, 30, 24), (two, 20, 34));
        Shoot(sim, a);
        Assert.Equal(new[] { one.Id, two.Id }.Order(), Declare(sim).Closest!.Order());
        foreach (var target in new[] { one, two })
        {
            var b = Shooter(P("Keen"));
            var (x, y) = (E("One"), E("Two"));
            var bs = AofSim(State([b], [x, y]));
            var hits = ShootAt(bs, b, _ => new() { ["Bow"] = target == one ? x.Id : y.Id }, s => Place(s, (b, 20, 24), (x, 30, 24), (y, 20, 34)));
            Assert.Equal(1, hits.Values.Single());
        }
    }

    [Fact]
    public void A_closer_unit_out_of_sight_is_no_valid_target()
    {
        var a = Shooter(P("Keen"));
        var (hidden, seen) = (E("Hidden"), E("Seen"));
        var wall = new TerrainPlacement(Guid.CreateVersion7(), VisualRef.OfBuiltin("wall"), new Point3(30, 27.5, 0), new Yaw(0), 1,
            [new TerrainVolume(Guid.CreateVersion7(), new Volume(VolumeKind.Solid, Footprint.Rect(8, 1), new Point2(0, 0), new Yaw(0), 0, 6, TerrainDeclarations.BlocksLineOfSight, null))]);
        var sim = AofSim(State([a], [hidden, seen], terrain: [wall]));
        var hits = ShootAt(sim, a, s =>
        {
            var declare = Declare(s);
            Assert.Equal([seen.Id], declare.Targets);
            Assert.Equal([seen.Id], declare.Closest!);
            return new() { ["Bow"] = seen.Id };
        }, s => Place(s, (a, 30, 24), (hidden, 30, 30), (seen, 40, 24)));
        Assert.Equal(1, hits[seen.Id]);
    }

    [Fact]
    public void Two_groups_at_two_targets_fire_it_on_the_closest_alone()
    {
        var a = Unit("A", "4+", "4+", [], 1, [P("Keen")], Gun("Bow", "24\"", 1), Gun("Sling", "24\"", 1));
        var (near, far) = (E("Near"), E("Far"));
        var sim = AofSim(State([a], [near, far]));
        var hits = ShootAt(sim, a, _ => new() { ["Bow"] = far.Id, ["Sling"] = near.Id }, s => Place(s, (a, 20, 24), (near, 30, 24), (far, 20, 38)));
        Assert.Equal(1, hits[near.Id]);
        Assert.Equal(0, hits[far.Id]);
    }

    static (Sim Sim, Unit Charger, Unit Near, Unit Far) ChargeSetup(PropertyInstance[] chargerRules, PropertyInstance[] targetRules)
    {
        var a = Unit("A", "4+", "4+", [], 1, chargerRules, Melee("Blade", 1));
        var (near, far) = (E("Near", targetRules), E("Far", targetRules));
        var sim = AofSim(State([a], [near, far]));
        Place(sim, (a, 30, 24), (near, 34, 24), (far, 30, 31));
        sim.Append([new ActionRecorded(a.Id, GfNames.Charge)]);
        sim.Start(GfNames.ChargeSeq, new SequenceContext(a.Id, [], [], GfNames.Charge));
        return (sim, a, near, far);
    }

    static Dictionary<Guid, int> Charge(Sim sim, Unit charger, Unit target)
    {
        sim.Answer(Samples.Team1, new SelectedPieces([target.Id]));
        var at = ((OnTable)sim.Model(target.Models[0].Id).Location).Placement.Position;
        sim.Answer(Samples.Team1, new Destinations([new ModelRelocation(charger.Models[0].Id, sim.Model(charger.Models[0].Id).Location,
            new OnTable(new Placement(at with { X = at.X - 1.3 }, new Yaw(0))))]));
        Drain(sim);
        return ExtraHits(sim, charger.Id);
    }

    [Fact]
    public void Charging_the_closest_charge_target_fires_it_and_a_strike_back_does_not()
    {
        var (sim, a, near, _) = ChargeSetup([P("Keen")], [P("Near Strike")]);
        Assert.Equal([near.Id], Assert.IsType<PieceSelection>(sim.AskFor(Samples.Team1).Legal).Closest!);
        Assert.Equal(1, Charge(sim, a, near)[near.Id]);
        Assert.Equal(0, ExtraHits(sim, near.Id)[a.Id]);                                                 // the strike back: no charge, and the charger is not its closest target

        var (farSim, b, _, far) = ChargeSetup([P("Keen")], []);
        Assert.Equal(0, Charge(farSim, b, far)[far.Id]);
    }

    [Fact]
    public void The_asks_carry_the_closest_units_only_for_a_unit_that_reads_it()
    {
        foreach (var (rules, closest) in new[] { (new[] { P("Keen") }, true), (Array.Empty<PropertyInstance>(), false) })
        {
            var a = Shooter(rules);
            var (near, far) = (E("Near"), E("Far"));
            var sim = AofSim(State([a], [near, far]));
            Place(sim, (a, 20, 24), (near, 30, 24), (far, 20, 38));
            Shoot(sim, a);
            Assert.Equal(closest ? [near.Id] : null, Declare(sim).Closest);

            var (charge, _, cnear, _) = ChargeSetup(rules, []);
            Assert.Equal(closest ? [cnear.Id] : null, Assert.IsType<PieceSelection>(charge.AskFor(Samples.Team1).Legal).Closest);
        }
    }

    [Theory]
    [InlineData(RuleSets.Gf360Id)]
    [InlineData(RuleSets.Aof36Id)]
    public void A_unit_without_the_predicate_writes_no_key(string rules)
    {
        var a = Shooter();
        var (near, far) = (E("Near"), E("Far"));
        var shooting = SimFor(rules, State([a], [near, far]));
        ShootAt(shooting, a, _ => new() { ["Bow"] = near.Id }, s => Place(s, (a, 20, 24), (near, 30, 24), (far, 20, 38)));

        var b = Unit("B", "4+", "4+", [], 1, [], Melee("Blade", 1));
        var (cnear, cfar) = (E("Near"), E("Far"));
        var charge = SimFor(rules, State([b], [cnear, cfar]));
        Place(charge, (b, 30, 24), (cnear, 34, 24), (cfar, 30, 31));
        charge.Append([new ActionRecorded(b.Id, GfNames.Charge)]);
        charge.Start(GfNames.ChargeSeq, new SequenceContext(b.Id, [], [], GfNames.Charge));
        Charge(charge, b, cnear);

        foreach (var sim in new[] { shooting, charge })
        {
            Assert.NotEmpty(sim.Steps("score-hits"));
            Assert.DoesNotContain(sim.Emitted.OfType<StepCompleted>(), s => s.Values?.Keys.Any(k => k.StartsWith("closest_", StringComparison.Ordinal)) == true);
        }
    }

    /// <summary>A game paused inside a shooting frame whose declare-targets recorded no closest key (a log written before it) hydrates and fires on:
    /// the log is replayed into a fresh applier, as Hydrator does, with the key dropped; the attack reads false.</summary>
    [Fact]
    public void A_frame_without_the_key_reads_false()
    {
        var a = Shooter(P("Keen"));
        var (near, far) = (E("Near"), E("Far"));
        var first = AofSim(State([a], [near, far], waits: true));
        Place(first, (a, 20, 24), (near, 30, 24), (far, 20, 38));
        Shoot(first, a);
        first.Confirm();
        first.Answer(Samples.Team1, new Assigned(new Dictionary<string, Guid> { ["Bow"] = near.Id }));
        var declared = first.Steps("declare-targets").Single(s => s.Answer is not null || s.Values is not null);
        Assert.Equal(1, declared.Values![$"closest_{near.Id:N}"]);
        Assert.Empty(first.Steps("score-hits"));                                                        // paused before the roll

        var applier = new EventApplier(first.State.Board, first.State.Info);
        foreach (var e in first.State.Applier.Log)
            applier.Apply(e.Payload is StepCompleted { Step: "declare-targets", Values: { } v } s
                ? e with { Payload = s with { Values = v.Where(kv => !kv.Key.StartsWith("closest_", StringComparison.Ordinal)).ToDictionary() } } : e);
        var hydrated = new Sim(new GameState(first.State.Info, first.State.Board, applier, GrimdarkFutureRules.Aof36), GrimdarkFutureRules.Aof36, Aof, new ScriptedDice(6));
        hydrated.Run();
        Drain(hydrated);
        Assert.Equal(0, ExtraHits(hydrated, a.Id)[near.Id]);
    }
}
