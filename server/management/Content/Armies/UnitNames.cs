using System.Globalization;
using Tabletop.Content;
using Tabletop.Management.Http;

namespace Tabletop.Management.Content.Armies;

/// <summary>
/// Units of one army that share a name, told apart at import (issue #88: two Company Leaders, one with Precision Shooter Buff and one a Caster,
/// both read "Company Leader" everywhere). Each takes, after its name, the rules and weapons it has that not every unit of the same name has:
/// "Company Leader (Caster(2))", "Company Leader (Precision Shooter Buff)". A joined hero's rules and weapons are its host unit's, since it is a
/// section of that unit. Units still alike after that, or whose name would pass <see cref="Limits.Name"/>, are numbered in list order:
/// "Company Leader #1", "Company Leader #2" (a plain number would read as the slot's, "Company Leader 1"). A name no other unit shares is kept.
/// </summary>
public static class UnitNames
{
    public static IReadOnlyList<Unit> Distinguish(IReadOnlyList<Unit> units)
    {
        var names = units.Select(u => u.Name).ToArray();
        foreach (var group in Enumerable.Range(0, units.Count).GroupBy(i => units[i].Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            var members = group.ToList();
            var labels = members.ToDictionary(i => i, i => Labels(units[i]));
            var common = members.Select(i => labels[i]).Aggregate((a, b) => a.Intersect(b, StringComparer.OrdinalIgnoreCase).ToList());
            foreach (var i in members)
            {
                var own = labels[i].Where(l => !common.Contains(l, StringComparer.OrdinalIgnoreCase)).ToList();
                names[i] = Named(units[i].Name, own);
            }
            // Alike once told apart (the same loadout, or a name cut at the limit): numbered in list order.
            foreach (var alike in members.GroupBy(i => names[i], StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                var n = 0;
                foreach (var i in alike) names[i] = Numbered(names[i], units[i].Name, ++n);
            }
        }
        return units.Select((u, i) => names[i] == u.Name ? u : u with { Name = names[i] }).ToList();
    }

    /// <summary>The unit's rules (its own, then each slot's, rated as "Caster(2)") and then its weapons, once each, in list order.</summary>
    public static IReadOnlyList<string> Labels(Unit unit)
    {
        var labels = new List<string>();
        void Add(string label) { if (!labels.Contains(label, StringComparer.OrdinalIgnoreCase)) labels.Add(label); }
        foreach (var p in unit.Properties) Add(Label(p));
        foreach (var p in unit.Models.SelectMany(m => m.Properties)) Add(Label(p));
        foreach (var w in unit.Models.SelectMany(m => m.Weapons)) Add(w.Name);
        return labels;
    }

    static string Label(PropertyInstance p) => p.Parameter is { } x ? $"{p.Name}({x.ToString(CultureInfo.InvariantCulture)})" : p.Name;

    /// <summary>"Company Leader (Caster(2), Plasma Pistol)": as many of the unit's own labels as fit the name limit; the plain name with none.</summary>
    static string Named(string name, IReadOnlyList<string> own)
    {
        for (var take = own.Count; take > 0; take--)
            if ($"{name} ({string.Join(", ", own.Take(take))})" is { Length: <= Limits.Name } named) return named;
        return name;
    }

    /// <summary>"Company Leader (Caster(2)) #2", or the plain name numbered when that passes the limit.</summary>
    static string Numbered(string named, string plain, int n) =>
        $"{named} #{n}" is { Length: <= Limits.Name } a ? a : $"{plain} #{n}" is { Length: <= Limits.Name } b ? b : $"{plain[..(Limits.Name - 1 - n.ToString(CultureInfo.InvariantCulture).Length - 1)]} #{n}";
}
