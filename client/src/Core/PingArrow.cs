namespace Tabletop.Client.Core;

/// <summary>A ping's arrow in screen pixels (the viewer's pings.ts): vertical, its tip on the point pinged, held and then faded.</summary>
public static class PingArrow
{
    public const float Ring = 14;
    const double Holds = 2.5, Fades = 0.8;                                  // seconds
    const float Head = 16, Length = 62, Half = 11, Shaft = 4;

    /// <summary>The alpha <paramref name="age"/> seconds after it came: whole while it holds, 0 once it has faded.</summary>
    public static double Alpha(double age) => age <= Holds ? 1 : Math.Max(0, 1 - (age - Holds) / Fades);

    /// <summary>Its outline from the tip round to the tip, y down the screen.</summary>
    public static IReadOnlyList<(float X, float Y)> Outline { get; } =
        [(0, 0), (Half, -Head), (Shaft, -Head), (Shaft, -Length), (-Shaft, -Length), (-Shaft, -Head), (-Half, -Head)];
}
