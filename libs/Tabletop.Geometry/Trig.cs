namespace Tabletop.Geometry;

/// <summary>
/// Sine, cosine and two-argument arctangent in plain managed arithmetic, a port of fdlibm (FreeBSD msun): the same bits on
/// every platform. <see cref="Math.Sin"/>, <see cref="Math.Cos"/> and <see cref="Math.Atan2"/> call the platform's C
/// library, whose last bit differs between glibc on x64, glibc on arm64, Apple's libm and the browser's WebAssembly build,
/// and a tolerance downstream can turn one bit into a different reach area (cstupi/tabletop#144). The JIT neither fuses a
/// multiply and an add nor reorders, so these give one answer everywhere. Accurate to under one ulp.
/// </summary>
public static class Trig
{
    // __kernel_sin
    private const double S1 = -1.66666666666666324348e-01, S2 = 8.33333333332248946124e-03, S3 = -1.98412698298579493134e-04,
        S4 = 2.75573137070700676789e-06, S5 = -2.50507602534068634195e-08, S6 = 1.58969099521155010221e-10;

    // __kernel_cos
    private const double C1 = 4.16666666666666019037e-02, C2 = -1.38888888888741095749e-03, C3 = 2.48015872894767294178e-05,
        C4 = -2.75573143513906633035e-07, C5 = 2.08757232129817482790e-09, C6 = -1.13596475577881948265e-11;

    // __ieee754_rem_pio2, the medium-size reduction
    private const double InvPio2 = 6.36619772367581382433e-01,
        Pio2_1 = 1.57079632673412561417e+00, Pio2_1t = 6.07710050650619224932e-11,
        Pio2_2 = 6.07710050630396597660e-11, Pio2_2t = 2.02226624879595063154e-21,
        Pio2_3 = 2.02226624871116645580e-21, Pio2_3t = 8.47842766036889956997e-32;

    /// <summary>The largest |x| served to full accuracy (2^19 · π/2); geometry's angles are a few turns at most. A larger one, which a client's
    /// yaw may be (the server asks only that it is finite), is first taken modulo Math.Tau: a sound rotation, never a throw.</summary>
    public const double MaxArgument = 823549.6654864464;

    // atan
    private static readonly double[] AtanHi = [4.63647609000806093515e-01, 7.85398163397448278999e-01, 9.82793723247329054082e-01, 1.57079632679489655800e+00];
    private static readonly double[] AtanLo = [2.26987774529616870924e-17, 3.06161699786838301793e-17, 1.39033110312309984516e-17, 6.12323399573676603587e-17];
    private const double AT0 = 3.33333333333329318027e-01, AT1 = -1.99999999998764832476e-01, AT2 = 1.42857142725034663711e-01,
        AT3 = -1.11111104054623557880e-01, AT4 = 9.09088713343650656196e-02, AT5 = -7.69187620504482999495e-02,
        AT6 = 6.66107313738753120669e-02, AT7 = -5.83357013379057348645e-02, AT8 = 4.97687799461593236017e-02,
        AT9 = -3.65315727442169155270e-02, AT10 = 1.62858201153657823623e-02;

    // atan2
    private const double PiO4 = 7.8539816339744827900E-01, PiO2 = 1.5707963267948965580E+00, Pi = 3.1415926535897931160E+00,
        PiLo = 1.2246467991473531772E-16;

    public static double Sin(double x)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix <= 0x3fe921fb)                                    // |x| <= π/4
            return ix < 0x3e500000 ? x : KernelSin(x, 0, false); // |x| < 2^-26: sin x is x
        if (ix >= 0x7ff00000) return double.NaN;
        var n = Reduce(x, out var y0, out var y1);
        return (n & 3) switch
        {
            0 => KernelSin(y0, y1, true),
            1 => KernelCos(y0, y1),
            2 => -KernelSin(y0, y1, true),
            _ => -KernelCos(y0, y1),
        };
    }

    public static double Cos(double x)
    {
        var ix = High(x) & 0x7fffffff;
        if (ix <= 0x3fe921fb)
            return ix < 0x3e46a09e ? 1.0 : KernelCos(x, 0); // |x| < 2^-27·√2: cos x is 1
        if (ix >= 0x7ff00000) return double.NaN;
        var n = Reduce(x, out var y0, out var y1);
        return (n & 3) switch
        {
            0 => KernelCos(y0, y1),
            1 => -KernelSin(y0, y1, true),
            2 => -KernelCos(y0, y1),
            _ => KernelSin(y0, y1, true),
        };
    }

    /// <summary>sin x / cos x: the same bits everywhere, within two ulps.</summary>
    public static double Tan(double x) => Sin(x) / Cos(x);

    public static double Atan2(double y, double x)
    {
        if (double.IsNaN(x) || double.IsNaN(y)) return double.NaN;
        if (x == 1.0) return Atan(y);
        int hx = High(x), hy = High(y), ix = hx & 0x7fffffff, iy = hy & 0x7fffffff;
        var m = ((hy >> 31) & 1) | ((hx >> 30) & 2);             // 2·sign(x) + sign(y)
        if (y == 0)
            return m switch { 0 or 1 => y, 2 => Pi, _ => -Pi };
        if (x == 0) return hy < 0 ? -PiO2 : PiO2;
        if (double.IsInfinity(x))
        {
            if (double.IsInfinity(y))
                return m switch { 0 => PiO4, 1 => -PiO4, 2 => 3 * PiO4, _ => -3 * PiO4 };
            return m switch { 0 => 0.0, 1 => -0.0, 2 => Pi, _ => -Pi };
        }
        if (double.IsInfinity(y)) return hy < 0 ? -PiO2 : PiO2;
        var k = (iy - ix) >> 20;
        double z;
        if (k > 60) { z = PiO2 + 0.5 * PiLo; m &= 1; }           // |y/x| > 2^60
        else if (hx < 0 && k < -60) z = 0.0;                      // |y|/x < -2^-60
        else z = Atan(Math.Abs(y / x));
        return m switch
        {
            0 => z,
            1 => -z,
            2 => Pi - (z - PiLo),
            _ => (z - PiLo) - Pi,
        };
    }

    private static double Atan(double x)
    {
        var hx = High(x);
        var ix = hx & 0x7fffffff;
        if (ix >= 0x44100000)                                     // |x| >= 2^66
        {
            if (double.IsNaN(x)) return x;
            return hx > 0 ? AtanHi[3] + AtanLo[3] : -AtanHi[3] - AtanLo[3];
        }
        int id;
        if (ix < 0x3fdc0000)                                      // |x| < 0.4375
        {
            if (ix < 0x3e400000) return x;                        // |x| < 2^-27
            id = -1;
        }
        else
        {
            x = Math.Abs(x);
            if (ix < 0x3ff30000)                                  // |x| < 1.1875
            {
                if (ix < 0x3fe60000) { id = 0; x = (2.0 * x - 1.0) / (2.0 + x); } // 7/16 <= |x| < 11/16
                else { id = 1; x = (x - 1.0) / (x + 1.0); }                          // 11/16 <= |x| < 19/16
            }
            else if (ix < 0x40038000) { id = 2; x = (x - 1.5) / (1.0 + 1.5 * x); }  // |x| < 39/16
            else { id = 3; x = -1.0 / x; }                                           // 39/16 <= |x| < 2^66
        }
        var z = x * x;
        var w = z * z;
        var s1 = z * (AT0 + w * (AT2 + w * (AT4 + w * (AT6 + w * (AT8 + w * AT10)))));
        var s2 = w * (AT1 + w * (AT3 + w * (AT5 + w * (AT7 + w * AT9))));
        if (id < 0) return x - x * (s1 + s2);
        z = AtanHi[id] - ((x * (s1 + s2) - AtanLo[id]) - x);
        return hx < 0 ? -z : z;
    }

    /// <summary>sin(x + y) on [-π/4, π/4], y the tail of x; <paramref name="tail"/> false when y is zero.</summary>
    private static double KernelSin(double x, double y, bool tail)
    {
        var z = x * x;
        var w = z * z;
        var r = S2 + z * (S3 + z * S4) + z * w * (S5 + z * S6);
        var v = z * x;
        return tail ? x - ((z * (0.5 * y - v * r) - y) - v * S1) : x + v * (S1 + z * r);
    }

    /// <summary>cos(x + y) on [-π/4, π/4], y the tail of x.</summary>
    private static double KernelCos(double x, double y)
    {
        var z = x * x;
        var w = z * z;
        var r = z * (C1 + z * (C2 + z * C3)) + w * w * (C4 + z * (C5 + z * C6));
        var hz = 0.5 * z;
        w = 1.0 - hz;
        return w + (((1.0 - w) - hz) + (z * r - x * y));
    }

    /// <summary>x reduced by the nearest multiple n of π/2 to y0 + y1 on [-π/4, π/4]; returns n.</summary>
    private static int Reduce(double x, out double y0, out double y1)
    {
        if (Math.Abs(x) > MaxArgument) x %= Math.Tau;              // the remainder is exact, so still the same bits everywhere
        var j = (High(x) >> 20) & 0x7ff;
        var fn = Math.Round(x * InvPio2, MidpointRounding.ToEven);
        var n = (int)fn;
        var r = x - fn * Pio2_1;
        var w = fn * Pio2_1t;                                      // first round, good to 85 bits
        y0 = r - w;
        if (j - ((High(y0) >> 20) & 0x7ff) > 16)                  // second round, good to 118 bits
        {
            var t = r;
            w = fn * Pio2_2;
            r = t - w;
            w = fn * Pio2_2t - ((t - r) - w);
            y0 = r - w;
            if (j - ((High(y0) >> 20) & 0x7ff) > 49)              // third round, good to 151 bits
            {
                t = r;
                w = fn * Pio2_3;
                r = t - w;
                w = fn * Pio2_3t - ((t - r) - w);
                y0 = r - w;
            }
        }
        y1 = (r - y0) - w;
        return n;
    }

    private static int High(double x) => (int)(BitConverter.DoubleToInt64Bits(x) >> 32);
}
