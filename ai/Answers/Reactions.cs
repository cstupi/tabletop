using Tabletop.Ai.Thinking;
using Tabletop.Protocol;

namespace Tabletop.Ai.Answers;

/// <summary>The questions inside an activation that are neither a move nor a target: who falls, and whether to strike back.</summary>
static class Reactions
{
    /// <summary>The wounded first, then the models whose weapons do least, a Hero last.</summary>
    public static AskAnswer? Casualties(Allocation a, Situation s)
    {
        if (a.Targets.Count == 0 || a.Targets.Any(t => !s.Models.ContainsKey(t))) return null;
        var anyone = new Target(4, Models: 5);
        double Worth(ModelView m)
        {
            var unit = s.Units[m.Unit].Definition;
            var rules = m.Slot.Properties.Concat(unit.Properties).ToList();
            return m.Slot.Weapons.Sum(w => Wounds.Expect(Arm.Of(w, 4, rules), anyone) * (w.Stats.ContainsKey("Range") ? 1 : 0.5)) + (rules.Any(p => p.Name == "Hero") ? 100 : 0);
        }
        return new Allocated(FallbackAnswers.Lay(a, s, a.Targets.Select(t => s.Models[t]).OrderByDescending(m => m.Wounds).ThenBy(Worth).Select(m => m.Id)));
    }

    /// <summary>Always strikes, says yes to its own rules and takes an effect it may pick; null for any other choice.</summary>
    public static AskAnswer? Choice(Ask ask, Options o) =>
        (o.Choices.FirstOrDefault(c => c.Id is "strike" or "yes") ?? (ask.Question == "choose_effect" ? o.Choices.FirstOrDefault() : null)) is { } takes ? new Chosen(takes.Id) : null;
}
