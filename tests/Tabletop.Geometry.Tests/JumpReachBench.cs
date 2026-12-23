using System.Diagnostics;

namespace Tabletop.Geometry.Tests;

/// <summary>
/// Whole units dragged past their reach with a jump in the move, among CavalryRushScene's 50 models (their units as perimeters) and 18 pieces, a third
/// of its difficult ground dangerous instead: what preparing the unit, its area and one drag frame (every model held and routed) take.
/// `TABLETOP_BENCH=1 dotnet test tests/Tabletop.Geometry.Tests -c Release --filter JumpReachBench --logger "console;verbosity=detailed"`.
/// </summary>
public class JumpReachBench(Xunit.Abstractions.ITestOutputHelper output)
{
    const double In = 1 / 25.4;

    [Fact]
    public void Whole_units()
    {
        if (Environment.GetEnvironmentVariable("TABLETOP_BENCH") != "1") return;
        (string Name, Base Base, double Height, int Count, int Row, double Walk, double Less)[] units =
        [
            ("20 infantry, 32 mm", Base.Circle(32 * In), 1.9, 20, 10, 12, 0), ("10 heavy, 40 mm", Base.Circle(40 * In), 2.2, 10, 5, 12, 0),
            ("10 cavalry, 60 x 35 oval", Base.Oval(60 * In, 35 * In), 4.4, 10, 5, 16, 0),
            ("10 Ethereal cavalry", Base.Oval(60 * In, 35 * In), 4.4, 10, 5, 16, 6), ("6 monsters, 60 mm", Base.Circle(60 * In), 3.5, 6, 3, 12, 0),
            ("3 chariots, 120 x 92 oval", Base.Oval(120 * In, 92 * In), 4.5, 3, 3, 16, 0), ("1 titan, 160 mm", Base.Circle(160 * In), 8, 1, 1, 12, 0),
        ];
        int[] sizes = [9, 6, 6, 10, 11, 1, 5];
        var others = CavalryRushScene.Others.ToList();
        var of = sizes.SelectMany(n => { var id = Guid.NewGuid(); return Enumerable.Repeat(id, n); }).Take(others.Count).ToList();
        while (of.Count < others.Count) of.Add(Guid.NewGuid());
        var perimeters = new MoveUnits(of, Guid.NewGuid());
        var ground = CavalryRushScene.DifficultGround.ToList();
        var dangerous = ground.Where((_, i) => i % 3 == 0).ToList();
        List<WorldVolume> difficult = [.. ground.Where((_, i) => i % 3 != 0), .. CavalryRushScene.Hills];
        foreach (var pass in new[] { false, true })
            foreach (var u in units)
            {
                var starts = Enumerable.Range(0, u.Count).Select(i => new PlacedModel(new ModelBody(u.Base, u.Height), new Placement(new Point3(
                    36 - (u.Row - 1) * (u.Base.A + 0.15) / 2 + i % u.Row * (u.Base.A + 0.15), 0.5 + u.Base.B / 2 + i / u.Row * (u.Base.B + 0.15), 0), new Yaw(0)))).ToList();
                List<MoveReach> Build() => [.. starts.Select(s => MoveReach.Build(s, u.Walk, [CavalryRushScene.Building], difficult, 6, CavalryRushScene.Table, others,
                    CavalryRushScene.Volumes, dangerous, units: perimeters, jump: new JumpTerms(6, u.Less)))];
                double Least(Action run) => Enumerable.Range(0, pass ? 3 : 1).Min(_ => { var w = Stopwatch.StartNew(); run(); return w.Elapsed.TotalMilliseconds; });
                List<MoveReach> reaches = [];
                var prepare = Least(() => { reaches = Build(); foreach (var r in reaches) r.PrepareRoute(); });
                var walk = Least(() => MoveReach.Union(reaches));
                var area = Least(() => MoveReach.JumpUnion(reaches));
                var frames = Enumerable.Range(0, pass ? 100 : 20).Select(n =>
                {
                    double a = Math.PI * (0.1 + 0.8 * (n % 50) / 50.0), r = (u.Walk + 9) * (0.35 + 0.65 * (n * 7 % 50) / 50.0);
                    var by = new Point2(Math.Cos(a) * r, Math.Sin(a) * r);
                    return Least(() => { foreach (var m in reaches) m.Route(m.Clamp(m.Origin + by)); });
                }).Order().ToList();
                if (pass) output.WriteLine($"{u.Name,-26} prepare {prepare,5:0} ms | area {area,5:0} ms (walk's {walk:0}) | frame p50 {frames[50]:0.0} p95 {frames[95]:0.0} worst {frames[^1]:0.0} ms");
            }
    }
}
