namespace Tabletop.Sounds;

/// <summary>Levels a clip to its target loudness under a ceiling, so every sound sits in one mix whatever its recording's level.</summary>
public static class Mastering
{
    const double Rate = Wav.Rate;

    /// <summary>The ceiling every sound's samples stay under, in dBFS.</summary>
    public const double CeilingDb = -1.2;

    /// <summary>
    /// DC and rumble below 25 Hz out, then the gain that brings the loudest 400 ms window (<see cref="Measure.MomentaryMax"/>) to
    /// <paramref name="lufs"/>, through a soft limiter whose knee starts 4.4 dB under <see cref="CeilingDb"/>, so a transient is rounded
    /// instead of clipped; then the 2 ms fade in and 15 ms fade out.
    /// </summary>
    public static float[] Master(float[] x, double lufs)
    {
        var clean = HighPass(x, 25, 0.6);
        double lo = -40, hi = 40; float[] y = clean;
        for (var step = 0; step < 36; step++)
        {
            var mid = (lo + hi) / 2; y = Limit(clean, Math.Pow(10, mid / 20));
            if (Measure.MomentaryMax(y) < lufs) lo = mid; else hi = mid;
        }
        Fade(y, 0.002, 0.015);
        return y;
    }

    /// <summary>Fades in and out linearly so the clip starts and ends at zero: no click.</summary>
    public static void Fade(float[] x, double inSeconds, double outSeconds)
    {
        int a = (int)(inSeconds * Rate), b = (int)(outSeconds * Rate);
        for (var i = 0; i < a && i < x.Length; i++) x[i] *= (float)i / a;
        for (var i = 0; i < b && i < x.Length; i++) x[x.Length - 1 - i] *= (float)i / b;
    }

    /// <summary>A 12 dB/octave state-variable high pass.</summary>
    static float[] HighPass(float[] x, double hz, double q)
    {
        var y = new float[x.Length]; double ic1 = 0, ic2 = 0; var k = 1 / q; var g = Math.Tan(Math.PI * hz / Rate);
        var a1 = 1 / (1 + g * (g + k)); var a2 = g * a1; var a3 = g * a2;
        for (var i = 0; i < x.Length; i++)
        {
            var v3 = x[i] - ic2; var v1 = a1 * ic1 + a2 * v3; var v2 = ic2 + a2 * ic1 + a3 * v3;
            ic1 = 2 * v1 - ic1; ic2 = 2 * v2 - ic2;
            y[i] = (float)(x[i] - k * v1 - v2);
        }
        return y;
    }

    static float[] Limit(float[] x, double gain)
    {
        var c = Math.Pow(10, CeilingDb / 20); var k = 0.6 * c;
        return x.Select(v =>
        {
            var a = Math.Abs(v * gain);
            var o = a <= k ? a : k + (c - k) * Math.Tanh((a - k) / (c - k));
            return (float)(Math.Sign(v) * o);
        }).ToArray();
    }
}
