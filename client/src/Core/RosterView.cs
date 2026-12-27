using Tabletop.Protocol;
namespace Tabletop.Client.Core;

/// <summary>Inside: the name of the unit whose model holds this one (passengers spec: the roster's "in {Transport}"), else null. Reserve: the unit is
/// held off the table until a property places it (ReserveOf), else null. SetAside: during deployment, the rule that lets the unit be held off the table (SetAsideView), else null.</summary>
public sealed record RosterRow(Guid UnitId, string Name, bool Activated, int Left, int Max, bool OffTable, IReadOnlyList<string> Conditions, string? Inside = null, string? Reserve = null,
    bool Acting = false, SetAsideChip? SetAside = null, string? Carries = null)
{
    /// <summary>The row's mark: ○ may still act, ✓ activated, — off the table.</summary>
    public RosterMark Mark => OffTable ? RosterMark.OffTable : Activated ? RosterMark.Activated : RosterMark.MayAct;

    /// <summary>By value, the conditions in order: the roster redraws a row only when what it shows changed.</summary>
    public bool Equals(RosterRow? other) => other is not null && UnitId == other.UnitId && Name == other.Name && Activated == other.Activated && Left == other.Left
        && Max == other.Max && OffTable == other.OffTable && Acting == other.Acting && Inside == other.Inside && Reserve == other.Reserve && SetAside == other.SetAside && Carries == other.Carries && Conditions.SequenceEqual(other.Conditions);
    public override int GetHashCode() => HashCode.Combine(UnitId, Activated, Left, Conditions.Count);
}
public enum RosterMark { MayAct, Activated, OffTable }
/// <summary>Mine: a team the account holds (★ you).</summary>
public sealed record RosterTeam(Guid TeamId, string Name, int Ordinal, IReadOnlyList<RosterRow> Rows, bool Mine = false);

/// <summary>The roster (spec → Army roster) from the projection only, without Bookkeeping's conditions: my team first, the rest by ordinal, rows
/// sorted (Sorted) units that may act, then activated, then off the table, each by name; the active unit's row is Acting. Left is wounds left over
/// models not removed (UnitSheet's Removed: on the shelf with every wound taken); off table is no model on the table, nor inside a container on it.</summary>
public static class RosterView
{
    /// <summary>mine: every team the account holds, each marked Mine; absent, the acted-for team alone.</summary>
    public static IReadOnlyList<RosterTeam> Of(Projection p, GameInfo game, Names n, Guid? myTeam, IReadOnlyDictionary<Guid, int> maxWounds, IReadOnlyCollection<Guid>? mine = null,
        IReadOnlyDictionary<Guid, SetAsideRule>? setAsideRules = null)
    {
        var acting = HeaderView.ActionFrame(p)?.Context.ActorUnitId;
        var rules = setAsideRules ?? new Dictionary<Guid, SetAsideRule>();
        return game.Teams.OrderBy(t => t.Id == myTeam ? 0 : 1).ThenBy(t => t.Ordinal).Select(t => new RosterTeam(t.Id, n.Team(t.Id), t.Ordinal,
            Sorted(p.Units.Values.Where(u => game.Participants.Any(x => x.Id == u.ParticipantId && x.TeamId == t.Id)).Select(u => Row(p, u, maxWounds, acting, rules))),
            mine?.Contains(t.Id) ?? t.Id == myTeam)).ToList();
    }

    /// <summary>May act, then activated, then off the table; each by name (ordinal, case-insensitive), stable on a tie.</summary>
    public static IReadOnlyList<RosterRow> Sorted(IEnumerable<RosterRow> rows) =>
        rows.OrderBy(r => r.Mark).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();

    static RosterRow Row(Projection p, UnitInPlay u, IReadOnlyDictionary<Guid, int> maxWounds, Guid? acting, IReadOnlyDictionary<Guid, SetAsideRule> rules)
    {
        var models = p.Models.Values.Where(m => m.UnitId == u.Id).Select(m => (M: m, Max: maxWounds.GetValueOrDefault(m.Id, 1))).ToList();
        var left = models.Where(x => !(x.M.Location is OnShelf && x.M.Wounds >= x.Max)).Sum(x => Math.Max(0, x.Max - x.M.Wounds));
        var holder = models.Select(x => x.M.Location).OfType<Inside>().Select(i => p.Models.GetValueOrDefault(i.ContainerId)).FirstOrDefault(h => h is not null);
        bool OnTable(ModelInPlay m) => m.Location is OnTable || (m.Location is Inside i && p.Models.GetValueOrDefault(i.ContainerId)?.Location is OnTable);
        return new(u.Id, u.Definition.Name, u.Actions.Count > 0, left, models.Sum(x => x.Max), !models.Any(x => OnTable(x.M)),
            u.Conditions.Concat(models.SelectMany(x => x.M.Conditions)).Where(Bookkeeping.Shown).Distinct().Order(StringComparer.Ordinal).ToList(),
            holder is not null && p.Units.GetValueOrDefault(holder.UnitId) is { } h ? h.Definition.Name : null, ReserveOf(p, u), u.Id == acting, SetAsideView.Of(p, u.Id, rules), CarriedMarkers.Text(p, u.Id));
    }

    /// <summary>"Reserve: {property} ({unit})" for a unit the army holds off the table (every model on the shelf) until that property, held at a model or a unit of the same army,
    /// places it (the snapshot's Unit.Reserve, as imported); null for any other unit. The property is the snapshot's name, not one the client knows.</summary>
    public static string? ReserveOf(Projection p, UnitInPlay u)
    {
        if (u.Definition.Reserve is not { } r) return null;
        if (p.Models.Values.Any(m => m.UnitId == u.Id && (m.Location is not OnShelf || m.Wounds > 0))) return null;   // placed (and maybe since destroyed): no longer held
        var at = p.Units.GetValueOrDefault(r.Of)?.Definition.Name ?? (p.Models.GetValueOrDefault(r.Of) is { } m ? p.Units.GetValueOrDefault(m.UnitId)?.Definition.Name : null);
        return at is null ? $"Reserve: {r.Property}" : $"Reserve: {r.Property} ({at})";
    }

    /// <summary>What a render keeps when both lists hold the same team lines, in any order (one account on both teams puts the team it acts for first):
    /// per team of the new list, each row's unit and whether its drawn line stands (the same row by value in the same team, and selected as before),
    /// whatever its place; null when a team line differs, or there is no earlier list, and the roster rebuilds.</summary>
    public static IReadOnlyList<IReadOnlyList<(Guid Unit, bool Keep)>>? Keep(IReadOnlyList<RosterTeam>? before, Guid? selectedBefore, IReadOnlyList<RosterTeam> after, Guid? selected)
    {
        if (before is null || before.Count != after.Count) return null;
        var kept = new List<IReadOnlyList<(Guid, bool)>>();
        foreach (var b in after)
        {
            if (before.FirstOrDefault(t => t.TeamId == b.TeamId) is not { } a || a.Name != b.Name || a.Ordinal != b.Ordinal || a.Mine != b.Mine) return null;
            var old = a.Rows.ToDictionary(r => r.UnitId);
            kept.Add(b.Rows.Select(r => (r.UnitId, old.TryGetValue(r.UnitId, out var was) && was.Equals(r)
                && (r.UnitId == selectedBefore) == (r.UnitId == selected))).ToList());
        }
        return kept;
    }

    public static string Pips(int left, int max) => new string('●', left) + new string('○', Math.Max(0, max - left));
    /// <summary>A server name as shown: first letter capitalised, a hyphen as a space.</summary>
    public static string Words(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..].Replace('-', ' ');
}
