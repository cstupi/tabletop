namespace Tabletop.Geometry.Tests;

/// <summary>Trig is the platform-independent sine, cosine and arctangent (cstupi/tabletop#144): accurate, and the same bits everywhere.</summary>
public class TrigTests
{
    static long Ulps(double a, double b) =>
        a == b ? 0 : Math.Abs(BitConverter.DoubleToInt64Bits(a) - BitConverter.DoubleToInt64Bits(b));

    // The platform's libm is within an ulp of the true value, and so is Trig: they differ by at most two.
    const long Close = 2;

    [Fact]
    public void Sine_and_cosine_are_within_an_ulp_of_the_platforms()
    {
        for (var i = -200_000; i <= 200_000; i++)
        {
            var x = i * 1.3e-4 * Math.PI;                         // [-26, 26] radians, off the multiples of π/2
            Assert.True(Ulps(Trig.Sin(x), Math.Sin(x)) <= Close, $"sin {x:R}: {Trig.Sin(x):R} vs {Math.Sin(x):R}");
            Assert.True(Ulps(Trig.Cos(x), Math.Cos(x)) <= Close, $"cos {x:R}: {Trig.Cos(x):R} vs {Math.Cos(x):R}");
            Assert.True(Ulps(Trig.Tan(x), Math.Tan(x)) <= 4, $"tan {x:R}: {Trig.Tan(x):R} vs {Math.Tan(x):R}");
        }
        foreach (var x in new[] { 1e-300, 1e-20, 1e-9, 0.785398, 0.7853982, 1000.0, 123456.789, Trig.MaxArgument })
        {
            Assert.True(Ulps(Trig.Sin(x), Math.Sin(x)) <= Close, $"sin {x:R}");
            Assert.True(Ulps(Trig.Cos(x), Math.Cos(x)) <= Close, $"cos {x:R}");
            Assert.Equal(-Trig.Sin(x), Trig.Sin(-x));
            Assert.Equal(Trig.Cos(x), Trig.Cos(-x));
        }
    }

    [Fact]
    public void The_polygon_angles_are_close_to_the_platforms()
    {
        foreach (var n in new[] { 16, 32, 48, 64, 128 })
            for (var k = 0; k <= n; k++)
            {
                var t = 2 * Math.PI * k / n;
                Assert.True(Math.Abs(Trig.Sin(t) - Math.Sin(t)) <= 2e-16, $"sin {t:R}");
                Assert.True(Math.Abs(Trig.Cos(t) - Math.Cos(t)) <= 2e-16, $"cos {t:R}");
            }
    }

    [Fact]
    public void Arctangent_is_within_an_ulp_of_the_platforms()
    {
        var values = new List<double> { 0, 1e-300, 1e-20, 1e-9, 0.25, 0.4375, 0.5, 0.6875, 1, 1.1875, 1.5, 2.4375, 3, 1e3, 1e20, 1e300 };
        for (var i = 1; i <= 400; i++) values.Add(i * 0.0137);
        foreach (var a in values)
            foreach (var b in values)
                foreach (var (y, x) in new[] { (a, b), (-a, b), (a, -b), (-a, -b) })
                    Assert.True(Ulps(Trig.Atan2(y, x), Math.Atan2(y, x)) <= Close, $"atan2({y:R}, {x:R}): {Trig.Atan2(y, x):R} vs {Math.Atan2(y, x):R}");
    }

    [Fact]
    public void Arctangent_edge_cases_are_the_platforms_exactly()
    {
        double[] special = [0.0, -0.0, 1.0, -1.0, double.PositiveInfinity, double.NegativeInfinity, double.NaN, 1e-310, -1e-310, 1e308];
        foreach (var y in special)
            foreach (var x in special)
                Assert.Equal(BitConverter.DoubleToInt64Bits(Math.Atan2(y, x)), BitConverter.DoubleToInt64Bits(Trig.Atan2(y, x)));
    }

    [Fact]
    public void Non_finite_angles_are_nan_and_huge_ones_wrap()
    {
        Assert.True(double.IsNaN(Trig.Sin(double.NaN)));
        Assert.True(double.IsNaN(Trig.Cos(double.PositiveInfinity)));
        foreach (var x in new[] { 1e7, -1e7, 1e18, -1e300, double.MaxValue })   // a client may send any finite yaw
        {
            Assert.Equal(Trig.Sin(x % Math.Tau), Trig.Sin(x));
            Assert.Equal(Trig.Cos(x % Math.Tau), Trig.Cos(x));
            Assert.Equal(1, Trig.Sin(x) * Trig.Sin(x) + Trig.Cos(x) * Trig.Cos(x), 12);
        }
    }

    /// <summary>The contract across platforms: these bits were the answer on x64 Linux, arm64 Linux and arm64 macOS alike.</summary>
    [Theory]
    [InlineData("sin", 0.5, 0.0, PinSin05)]
    [InlineData("cos", 0.5, 0.0, PinCos05)]
    [InlineData("sin", 2.4, 0.0, PinSin24)]
    [InlineData("cos", 17.3, 0.0, PinCos173)]
    [InlineData("atan2", 0.3, -1.7, PinAtan2)]
    [InlineData("atan2", -5.0, 2.0, PinAtan2b)]
    public void The_bits_are_pinned(string f, double a, double b, string bits)
    {
        var v = f switch { "sin" => Trig.Sin(a), "cos" => Trig.Cos(a), _ => Trig.Atan2(a, b) };
        Assert.Equal(bits, BitConverter.DoubleToInt64Bits(v).ToString("X16"));
    }

    const string PinSin05 = "3FDEAEE8744B05F0", PinCos05 = "3FEC1528065B7D50", PinSin24 = "3FE59D64F5C3D19B", PinCos173 = "3F95BFA04A0C1C68",
        PinAtan2 = "4007BC40CA9216FE", PinAtan2b = "BFF30B6D796A4DA8";

    /// <summary>The library calls Trig, never Math's trigonometry, which differs by platform.</summary>
    [Fact]
    public void The_library_calls_no_platform_trigonometry()
    {
        var dir = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(ReferenceScene.SourceFixture("x"))))!;
        var lib = Path.Combine(Path.GetDirectoryName(dir)!, "libs", "Tabletop.Geometry");
        var platform = new System.Text.RegularExpressions.Regex(@"\bMathF?\.(Sin|Cos|Tan|Asin|Acos|Atan|Atan2|SinCos|Sinh|Cosh|Tanh|Exp|Log|Log2|Log10|Pow|Cbrt|Hypot)\s*\(");
        var files = Directory.GetFiles(lib, "*.cs").Where(f => Path.GetFileName(f) != "Trig.cs").ToList();
        Assert.NotEmpty(files);
        var offenders = files.SelectMany(f => File.ReadLines(f).Select((line, i) => (f, i, line)))
            .Where(t => platform.IsMatch(t.line)).Select(t => $"{Path.GetFileName(t.f)}:{t.i + 1}").ToList();
        Assert.Empty(offenders);
    }
}
