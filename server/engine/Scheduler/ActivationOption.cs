using Tabletop.Protocol;

namespace Tabletop.Engine.Scheduler;

/// <summary>The activate Ask's option id names the unit and the action, so an out-of-set answer still says what it meant. Declared here
/// with the seam because a ruleset's turn-end hook reads Idle.</summary>
public static class ActivationOption
{
    /// <summary>Not an action row: a Shaken unit's only activation (page 10), resolved by the scheduler with no sequence.</summary>
    public const string Idle = "Idle";

    /// <summary>Not an action row: opens a unit's activation before its action is declared. The ruleset offers it, its sequence asks the action, and
    /// action_recorded follows inside that sequence.</summary>
    public const string Activate = "Activate";

    public static string Id(Guid unitId, string action) => $"{unitId:N}/{action}";

    public static bool TryParse(string id, out Guid unitId, out string action)
    {
        unitId = default; action = "";
        var slash = id.IndexOf('/');
        if (slash != 32 || slash == id.Length - 1) return false;
        if (!Guid.TryParseExact(id[..slash], "N", out unitId)) return false;
        action = id[(slash + 1)..];
        return true;
    }

    /// <summary>Note: the ruleset's reason the unit's actions are limited (AskOption.Note), on every option of that unit.</summary>
    public static AskOption For(UnitInPlay unit, string action, string? note = null) => new(Id(unit.Id, action), $"{unit.Definition.Name}: {action}", [unit.Id], note);
}
