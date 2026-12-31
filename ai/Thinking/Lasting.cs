namespace Tabletop.Ai.Thinking;

/// <summary>Which units the enemy cannot shift quickly: a tank on a marker stays there, where most units are killed or broken off it.</summary>
static class Lasting
{
    /// <summary>The most of itself that a unit which lasts loses to the enemy's attacks on average: it stands through five or more.</summary>
    const double Most = 0.2;

    public static bool Is(Force unit, IReadOnlyCollection<Force> enemies) => enemies.Count > 0 && Loses(unit, enemies) <= Most;

    /// <summary>The share of what is left of it that one attack takes, over the enemy's units, each with the better of its charge and its shooting.</summary>
    public static double Loses(Force unit, IReadOnlyCollection<Force> enemies)
    {
        var target = unit.AsTarget(cover: false);
        return enemies.Average(e => Wounds.Of(Math.Max(Wounds.Melee(e, unit, charging: true),
            e.Bodies.Sum(b => b.Arms.Where(a => a.Range is not null).Sum(a => Wounds.Expect(a, target, distance: a.Range!.Value)))), unit.WoundsLeft).Share);
    }
}
