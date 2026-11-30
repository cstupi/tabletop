namespace Tabletop.Content;

/// <summary>The edition an army was imported under; <see cref="GameSystem.ImportsAs"/> names the rule set, and so the edition, an Army Forge import stamps.</summary>
public static class ArmyEditions
{
    public const string V35 = "3.5";
    public const string V36 = "3.6";
    public static readonly IReadOnlyList<string> All = [V35, V36];
}
