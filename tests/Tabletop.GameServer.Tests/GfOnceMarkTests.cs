using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>Every one-time mark in the shipped sets (a mark or spell placed on an enemy, "friendly units get X against it once") is spent the first
/// time it applies. Each is put on B, then A holds and shoots, rushes and shoots (Quick Shot), or charges B, in games that differ in range and dice, until one uses the mark; a game
/// in which the mark applied and stayed fails at once. A new mark that no game here reaches fails too.</summary>
public class GfOnceMarkTests
{
    static PropertySet Set(string rules) => rules == RuleSets.Aof36Id ? TestProperties.CoreAof : rules == RuleSets.Gf360Id ? TestProperties.Core36 : TestProperties.Core;

    public static TheoryData<string, string> Marks()
    {
        var data = new TheoryData<string, string>();
        foreach (var rules in new[] { RuleSets.Aof36Id, RuleSets.Gf360Id, RuleSets.Gf351.Id })
            foreach (var entry in Set(rules).Entries.Where(e => e.Effects.Any(f => f is { Duration: EffectDuration.Once, Subject: EffectSubject.Opponent })).OrderBy(e => e.Name))
                data.Add(rules, entry.Name);
        return data;
    }

    [Theory]
    [MemberData(nameof(Marks))]
    public void A_one_time_mark_is_spent_the_first_time_it_applies(string rules, string mark)
    {
        var rows = Set(rules).Entry(mark)!.Effects.Where(f => f.Duration == EffectDuration.Once).ToList();
        // Gap 8 or 15 (some rules act only over 9"); a Stealth target gives Unstoppable a penalty to ignore.
        foreach (var action in new[] { GfNames.Hold, GfNames.Rush, GfNames.Charge })
        foreach (var gap in action == GfNames.Charge ? new[] { 8.0 } : [8.0, 15.0])
        foreach (var stealth in new[] { false, true })
        foreach (var dice in new int[][] { [5], [2], [6, 2], [6, 6, 6, 2, 2, 2] })
        {
            var a = Unit("A", "4+", "4+", [], 1, [P("Tough", 30)], Gun("Gun", "24\"", 3), Melee("Blade", 3));
            var b = Unit("B", "4+", "4+", [], 1, [P("Tough", 30), .. stealth ? new[] { P("Stealth") } : []], Gun("Gun", "24\"", 3), Melee("Blade", 3));
            var state = State([a], [b], x1: -12, x2: -12 + gap + 1.26);
            var sim = rules == RuleSets.Aof36Id ? Sim.Aof(state, dice) : Sim.Gf(rules, state, dice);
            foreach (var row in rows) sim.Append([new GrantAdded(b.Id, new Grant(Guid.CreateVersion7(), row.Id, mark, a.Id, 1))]);
            var from = sim.Emitted.Count;

            Play(sim, a, b, action, gap);

            if (sim.Unit(b.Id).Grants.Count == 0) return;
            Assert.False(sim.Emitted.Skip(from).OfType<StepCompleted>().Any(s => s.Applied?.Contains(mark) == true),
                $"{mark} applied and stayed on its target ({action}, {gap}\", dice {string.Join(",", dice)})");
        }
        Assert.Fail($"no game here used {mark}");
    }

    /// <summary>A takes the action; it shoots every group at B, moves 3" on a rush and into contact on a charge, and everything else is passed or taken as offered.</summary>
    static void Play(Sim sim, Unit a, Unit b, string action, double gap)
    {
        sim.Append([new ActionRecorded(a.Id, action)]);
        sim.Start(action == GfNames.Charge ? GfNames.ChargeSeq : action == GfNames.Rush ? GfNames.RushSeq : GfNames.HoldSeq, new SequenceContext(a.Id, [], [], action));
        var moved = false;
        for (var i = 0; i < 60; i++)
        {
            if (sim.State.Projection.OpenAsks.Values.FirstOrDefault(x => x.Ask.Teams.Any(t => !x.Answers.ContainsKey(t))) is not { } open) return;
            var team = open.Ask.Teams.First(t => !open.Answers.ContainsKey(t));
            AskAnswer answer = open.Ask switch
            {
                { Question: "move" } when !moved && team == Samples.Team1 => Toward(action == GfNames.Charge ? gap : 3),
                { Question: "strike_back" } => new Chosen("strike"),
                { Question: AskQuestions.Confirm } => new Confirmed(),
                { Legal: Assignment asg } => new Assigned(asg.Items.ToDictionary(x => x.Id, _ => b.Id)),
                { Legal: Allocation al } => new Allocated(new Dictionary<Guid, int> { [al.Targets[0]] = al.Amount }),
                { Legal: PieceSelection ps } when ps.Min > 0 => new SelectedPieces([ps.Eligible[0]]),
                { AllowPass: true } => new Passed(),
                { Legal: Options o } => new Chosen(o.Choices.Any(c => c.Id == "pass") ? "pass" : o.Choices[0].Id),
                _ => new Passed(),
            };
            sim.Answer(team, answer);
        }

        Destinations Toward(double distance)
        {
            moved = true;
            var model = a.Models[0].Id;
            var at = ((OnTable)sim.Model(model).Location).Placement;
            return new Destinations([new ModelRelocation(model, sim.Model(model).Location, new OnTable(at with { Position = at.Position with { X = at.Position.X + distance } }))]);
        }
    }
}
