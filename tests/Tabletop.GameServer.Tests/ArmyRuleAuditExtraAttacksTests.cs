using Tabletop.Content;
using Tabletop.Engine.Rules;
using Tabletop.GameServer.Tests.Infrastructure;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;
using Tabletop.Rules.Opr;
using static Tabletop.GameServer.Tests.Infrastructure.Armies;

namespace Tabletop.GameServer.Tests;

/// <summary>"For each unmodified roll of 6 to hit when attacking, this model may roll +1 attack with that weapon": the extra attack is rolled
/// unasked, as Predator's and Primal's are; a Hazardous weapon's is the roller's choice.</summary>
public class ArmyRuleAuditExtraAttacksTests
{
    [Theory]
    [InlineData(RuleSets.Gf360Id, new[] { "Bloodborn" }, "Bloodborn")]
    [InlineData(RuleSets.Gf360Id, new[] { "Clan Warrior" }, "Clan Warrior")]
    [InlineData(RuleSets.Gf360Id, new[] { "Bloodborn", "Enhanced Bloodborn" }, "Enhanced Bloodborn")]
    [InlineData(RuleSets.Gf360Id, new[] { "Clan Warrior", "Enhanced Clan Warrior" }, "Enhanced Clan Warrior")]
    [InlineData(RuleSets.Gf351Id, new[] { "Bloodborn" }, "Bloodborn")]
    [InlineData(RuleSets.Gf351Id, new[] { "Clan Warrior" }, "Clan Warrior")]
    [InlineData(RuleSets.Gf351Id, new[] { "Primal" }, "Primal")]
    [InlineData(RuleSets.Gf351Id, new[] { "Predator Shooter" }, "Predator Shooter")]
    public void The_extra_attack_is_rolled_unasked_and_recorded(string rules, string[] held, string named)
    {
        var shooter = Unit("Shooter", "4+", "4+", [], 1, held.Select(h => P(h)).ToArray(), Gun("Rifle", "24\"", 2));
        var target = Unit("T", "4+", "6+", [], 1, [P(GfNames.Tough, 20)]);
        // A 5 and a 6: the 6 is the plain rule's, the 5 is only the Enhanced rule's.
        var sim = Sim.Gf(rules, State([shooter], [target], x1: -4, x2: 4), named.StartsWith("Enhanced") ? [5, 1, 1, 1, 1, 1, 1] : [6, 1, 1, 1, 1, 1, 1]);
        sim.Start(GfNames.AttackSequence, new SequenceContext(shooter.Id, [target.Id], shooter.Models.SelectMany(m => m.Weapons.Select(w => w.Id)).ToList(), GfNames.Hold));
        Assert.DoesNotContain(sim.Emitted.OfType<AskOpened>(), a => a.Ask.Question == GfNames.ExtraAttacks);
        Assert.Contains(named, sim.Steps("roll-to-hit").Last().Applied ?? []);
        Assert.Equal([2, 1], sim.Steps("roll-to-hit").SelectMany(s => s.Rolls).Select(r => r.Dice.Count));
    }
}
