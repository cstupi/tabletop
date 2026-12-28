using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Thinking;

/// <summary>Every unit's activations weighed: many from rough footprints, the best of them again with the models where the rules would put them.</summary>
sealed class Planner
{
    /// <summary>How many rough plans of one unit and action go on to be formed up, and how many plans are formed up at least.</summary>
    const int PerAction = 4, AtLeast = 12;

    readonly Battle _battle;
    readonly Weights _weights;
    readonly DangerMap _danger;
    readonly Markers _markers;
    readonly Helping _helping;
    readonly Prospects _next;
    readonly double _damage, _taken;

    Planner(Battle battle, Weights weights, IReadOnlySet<Guid> waiting, Deadline deadline)
    {
        (_battle, _weights) = (battle, weights);
        _danger = new DangerMap(battle, weights);
        _markers = new Markers(battle, weights);
        _next = new Prospects(battle, weights);
        _taken = weights.Taken * (1 - weights.Bold * battle.Behind * battle.Situation.Round / Battle.Rounds);
        _damage = battle.LastRound ? weights.LastRoundDamage : 1;
        _helping = new Helping(battle, _markers, waiting, deadline);
    }

    /// <summary>The plans the options offer, best first, each formed up as the rules would have it. Never empty when an option names a unit on the table:
    /// with no time at all, a unit holds.</summary>
    public static IReadOnlyList<Plan> Rank(Battle battle, Weights weights, IReadOnlyList<AskOption> offers, Deadline deadline, bool broad = false)
    {
        var units = offers.Where(o => o.Id.IndexOf('/') == 32 && Guid.TryParse(o.Id[..32], out _)).GroupBy(o => Guid.Parse(o.Id[..32]), o => o.Id[33..])
            .Where(g => battle.Find(g.Key) is not null).Select(g => (Unit: battle.Force(g.Key), Actions: g.ToHashSet())).ToList();
        var ready = units.Select(u => u.Unit.Id).ToHashSet();
        var planner = new Planner(battle, weights, ready, deadline);
        var rough = new List<Plan>();
        var ranked = new List<Plan>();
        foreach (var (unit, actions) in units)
        {
            // The plan that is always there, and what the rest are measured from.
            var still = planner.Still(unit, actions);
            ranked.Add(still);
            if (!deadline.Past) rough.AddRange(planner.Rough(unit, actions, deadline));
        }
        var tried = 0;
        foreach (var plan in rough.OrderByDescending(p => p.Score))
        {
            if (deadline.Past || tried >= AtLeast && ranked.Max(p => p.Score) >= plan.Score) break;
            tried++;
            if (planner.Exact(plan) is { } exact) ranked.Add(exact);
        }
        // To look ahead from, the best of each unit's ways too, however they score.
        if (broad)
            foreach (var plan in rough.OrderByDescending(p => p.Score).DistinctBy(p => (p.Unit.Id, p.Action, p.Target?.Id, p.Marker)).ToList())
            {
                if (deadline.Past) break;
                if (ranked.Any(r => (r.Unit.Id, r.Action, r.Target?.Id, r.Marker) == (plan.Unit.Id, plan.Action, plan.Target?.Id, plan.Marker))) continue;
                if (planner.Exact(plan) is { } exact) ranked.Add(exact);
            }
        return [.. ranked.OrderByDescending(p => p.Score)];
    }

    /// <summary>Staying put: at rest when that is all it may do.</summary>
    Plan Still(Force u, IReadOnlySet<string> actions)
    {
        var action = new[] { Actions.Hold, Actions.Idle, Actions.Activate, Actions.Advance, Actions.Rush, Actions.Charge }.FirstOrDefault(actions.Contains) ?? actions.First();
        if (action == Actions.Idle) return new Plan(u, action, u.Lead.At, u.Places, null, u.Points * _weights.Rests, Aim.Rest);
        var targets = action is Actions.Hold or Actions.Advance or Actions.Activate ? Shots(u, u.Places) : [];
        return targets.Select(t => Weigh(u, action, u.Lead.At, u.Places, t)).Append(Weigh(u, action, u.Lead.At, u.Places, null)).MaxBy(p => p.Score)!;
    }

    IEnumerable<Plan> Rough(Force u, IReadOnlySet<string> offered, Deadline deadline)
    {
        // A unit with something to do before its action is offered Activate alone; its action is asked after.
        var any = offered.Contains(Actions.Activate);
        var reach = new Reach(_battle, u);
        var plans = new List<Plan>();
        var advance = any || offered.Contains(Actions.Advance);
        if (advance || any || offered.Contains(Actions.Rush))
        {
            var far = any || offered.Contains(Actions.Rush) ? Math.Max(u.Rush, u.Advance) : u.Advance;
            foreach (var at in Spots.For(_battle, u, far))
            {
                if (deadline.Past) break;
                var near = advance && reach.Gets(at, u.Advance);
                if (!near && (far <= u.Advance || !reach.Gets(at, far))) continue;
                var places = u.Shifted(at);
                plans.Add(Weigh(u, near ? Actions.Advance : Actions.Rush, at, places, null));
                if (near) plans.AddRange(Shots(u, places).Select(t => Weigh(u, Actions.Advance, at, places, t)));
            }
        }
        if ((any || offered.Contains(Actions.Charge)) && u.CanCharge)
            foreach (var enemy in _battle.Theirs)
            {
                var gap = u.Bodies.Min(b => enemy.EdgeFrom(b.At, b.Radius));
                if (gap > u.Charges(enemy)) continue;
                var toward = enemy.Lead.At - u.Lead.At;
                var at = u.Lead.At + toward * (gap / Math.Max(gap, toward.Length));
                plans.Add(Weigh(u, Actions.Charge, at, u.Shifted(at), enemy));
            }
        return plans.GroupBy(p => (p.Action, p.Target?.Id)).SelectMany(g => g.OrderByDescending(p => p.Score).Take(PerAction));
    }

    Plan? Exact(Plan p)
    {
        var inches = p.Action == Actions.Advance ? p.Unit.Advance : p is { Action: Actions.Charge, Target: { } at } ? p.Unit.Charges(at) : p.Unit.Rush;
        return Reach.Formed(_battle, p.Unit, inches, p.Lead, p.Action == Actions.Charge ? p.Target : null, _weights.Crowds) is { } places ? Weigh(p.Unit, p.Action, p.Lead, places, p.Target, exact: true) : null;
    }

    /// <summary>The enemy units this one could hurt from these places.</summary>
    IEnumerable<Force> Shots(Force u, IReadOnlyList<Point2> places) => !u.CanShoot || u.Shaken || u.Longest <= 0 ? []
        : _battle.Theirs.Where(e => Nearest(u, places, e) <= u.Longest);

    static double Nearest(Force u, IReadOnlyList<Point2> places, Force e)
    {
        var least = double.MaxValue;
        for (var i = 0; i < places.Count; i++) least = Math.Min(least, e.EdgeFrom(places[i], u.Bodies[i].Radius));
        return least;
    }

    Plan Weigh(Force u, string action, Point2 lead, IReadOnlyList<Point2> places, Force? target, bool exact = false)
    {
        var (dealt, taken, share, kills, wounds) = (0.0, 0.0, 0.0, 0.0, 0.0);
        if (target is not null)
        {
            var charge = action == Actions.Charge;
            wounds = charge ? Wounds.Melee(u, target, charging: true) : Fire(u, places, target, exact, held: action == Actions.Hold);
            (share, kills) = Wounds.Of(wounds, target.WoundsLeft);
            dealt = target.WorthOf(share * target.WoundsLeft, _weights, charge) * (target.Acted ? 1 : 1 + _weights.ActsFirst);
            if (charge)
            {
                var back = target.Shaken ? 0 : Wounds.Melee(target, u, charging: false, share: 1 - share) + share * target.WoundsLeft * Wounds.Spite(target, u);
                // The one that deals more in a melee tests nothing.
                taken = u.WorthOf(back, _weights, melee: back + target.Rules.Dread > wounds + u.Rules.Dread);
            }
        }
        var cover = _battle.Covered(u, places);
        var spared = target is null ? ((Guid, double)?)null : (target.Id, kills + (action == Actions.Charge ? (1 - kills) * 0.3 : 0));
        var danger = _danger.Over(u, places, cover, spared);
        var before = _danger.Over(u, u.Places, _battle.InCover.Contains(u.Id));
        var (markers, aim, marker) = _markers.At(u, places, target is null ? null : (target.Id, kills));
        var stays = _markers.At(u, u.Places).Worth;
        var (help, helped) = _helping.By(u, places, target, kills);
        var (ahead, whom) = _next.From(u, places, target is null ? null : (target.Id, kills));
        var closer = _weights.Next * (ahead - _next.From(u, u.Places).Worth);
        // Being safer is no end of its own: it counts in full only beside an attack or a marker.
        var safer = Math.Max(0, before - danger) * (target is null && markers <= stays ? _weights.Shelter : 1) - Math.Max(0, danger - before);
        var score = _damage * (_weights.Dealt * dealt - _taken * (taken - safer) + closer) + markers - stays + _weights.Help * help
            + (u.Acted ? 0 : _weights.ActNow * before * _damage) - (_battle.OnBadGround(u, places) && action != Actions.Hold ? _weights.BadGround : 0);
        if (_weights.Together > 0 && _battle.Mine.Where(f => f.Id != u.Id).Select(f => f.EdgeFrom(lead, u.Radius)).DefaultIfEmpty(0).Min() is > 6 and var apart) score -= _weights.Together * (apart - 6);
        var why = help * _weights.Help > Math.Max(dealt, markers - stays) ? Aim.Help
            : action == Actions.Charge ? Aim.Charge
            : target is not null && dealt * _damage >= markers ? Aim.Kill
            : aim != Aim.Stay ? aim
            : target is not null ? Aim.Kill
            : closer > 0 ? Aim.Close
            : danger < before * 0.7 ? Aim.Safe : Aim.Stay;
        return new Plan(u, action, lead, places, target, score, why, marker, why == Aim.Close ? whom : helped) { Wounds = wounds };
    }

    /// <summary>The wounds a unit's shooting deals from there, counting only what sees the target: its lead alone for a rough plan, each model for an exact one.</summary>
    double Fire(Force u, IReadOnlyList<Point2> places, Force target, bool exact, bool held)
    {
        var cover = _battle.InCover.Contains(target.Id);
        if (!exact)
        {
            var lead = 0;
            for (var i = 0; i < u.Bodies.Count; i++) if (ReferenceEquals(u.Bodies[i], u.Lead)) lead = i;
            return Sees(u, lead, places[lead], target) ? Wounds.Shooting(u, places, target, cover, held: held) : 0;
        }
        var seen = new bool[places.Count];
        for (var i = 0; i < seen.Length; i++) seen[i] = u.Bodies[i].Longest > 0 && Sees(u, i, places[i], target);
        return Wounds.Shooting(u, places, target, cover, seen, held);
    }

    /// <summary>One model sees the target: one of the two of its models that stand nearest.</summary>
    bool Sees(Force u, int body, Point2 at, Force target)
    {
        var from = u.Stood(body, at);
        return target.Bodies.OrderBy(b => b.At.DistanceTo(at)).Take(2).Any(b => _battle.Sees(u, from, target, b.Model.At!.Value));
    }
}
