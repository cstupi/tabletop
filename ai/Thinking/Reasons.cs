using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>A plan in one line for the log: what the unit does and why, with no number but an objective's.</summary>
static class Reasons
{
    public const int Longest = 160;

    public static string Of(Battle battle, Plan p)
    {
        var name = Plain(p.Unit.View.Definition.Name);
        var target = p.Target is { } t ? Plain(t.View.Definition.Name) : null;
        var marker = p.Marker is { } m ? battle.Situation.MarkerNames.GetValueOrDefault(m, "an objective") : "an objective";
        var held = p.Marker is not { } id || !battle.Situation.Control.TryGetValue(id, out var by) ? "nobody holds it" : by == battle.Situation.Team ? "to keep it" : "the enemy holds it";
        var does = p.Action switch
        {
            Actions.Advance => "advance", Actions.Rush => "rush", Actions.Charge => "charge", Actions.Idle => "stay idle", _ => "hold",
        };
        var shoots = target is null ? "" : p.Action == Actions.Charge ? $" {target}" : $" and shoot {target}";
        // The marker's reason stands with the marker, the target after it.
        string At(string why) => target is null ? $"{marker}: {why}" : why.StartsWith("to ", StringComparison.Ordinal) ? $"{marker} {why}{shoots}" : $"{marker} ({why}){shoots}";
        var line = p.Aim switch
        {
            Aim.Rest => $"{name} {does}: they are Shaken",
            Aim.Take or Aim.Approach when p.Action is Actions.Rush => $"{name} rush {(p.Aim == Aim.Take ? "to" : "toward")} {marker}: {held}",
            Aim.Take or Aim.Approach when p.Action is Actions.Advance => $"{name} advance {(p.Aim == Aim.Take ? "to" : "toward")} {At(held)}",
            Aim.Take when p.Action is not Actions.Charge => $"{name} hold at {At(held)}",
            Aim.Hold when p.Action is not Actions.Charge => $"{name} {(p.Moves ? "move" : "stay")} at {At("to keep it")}",
            Aim.Help when p.For is { } other && target is not null => $"{name} {does}{shoots}: they block {Plain(other.View.Definition.Name)}",
            Aim.Help when p.For is { } other => $"{name} {does}: out of the way of {Plain(other.View.Definition.Name)}",
            Aim.Close when p.For is { } enemy => $"{name} {does} toward {Plain(enemy.View.Definition.Name)}: to attack them next round",
            Aim.Safe => $"{name} {does}: away from the enemy's reach",
            _ when target is not null && p.Action == Actions.Charge => $"{name} charge {target}: the best fight in reach",
            _ when p.Target is { } from && p.Action == Actions.Advance && Gap(p.Unit, p.Places, from) > Gap(p.Unit, p.Unit.Places, from) + 1 => $"{name} fall back{shoots}",
            _ when target is not null => $"{name} {does}{shoots}: the best target in range",
            _ => $"{name} {does}: nothing better in reach",
        };
        return line.Length <= Longest ? line : line[..Longest];
    }

    static double Gap(Force u, IReadOnlyList<Point2> places, Force enemy) => places.Select((p, i) => enemy.EdgeFrom(p, u.Bodies[i].Radius)).Min();

    /// <summary>A unit's name on one line, without the upgrades in brackets.</summary>
    static string Plain(string name)
    {
        var bracket = name.IndexOf(" (", StringComparison.Ordinal);
        var bare = (bracket > 0 ? name[..bracket] : name).ReplaceLineEndings(" ").Trim();
        return bare.Length <= 50 ? bare : bare[..50].TrimEnd();
    }
}
