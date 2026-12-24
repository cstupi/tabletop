using System.Diagnostics.Metrics;
using Tabletop.Engine.Effects;
using Tabletop.Geometry;
using Tabletop.Protocol;
using Tabletop.Sim.Answers;
using Tabletop.Sim.Drivers;
using Tabletop.Sim.Run;
using Tabletop.Sim.Scenarios;
using Xunit.Abstractions;

namespace Tabletop.Sim.Tests;

/// <summary>
/// The server's work per command over the performance review's reference game (15 units of 5 a side, a ruin and two forests, seed 1). It counts work
/// and not time, so a busy machine cannot fail it. Commands got about 7 times slower between October and December with every rule still right (issue
/// #156). A change that is meant to cost more raises the limit here, with the reason.
/// </summary>
public class CommandCostTests(ITestOutputHelper output)
{
    /// <summary>One game's counts. The session's loop starts inside the test, so it carries this value and no other test's games are counted.</summary>
    sealed class Work { public long Gathers, WeaponSearchModels; }
    static readonly AsyncLocal<Work?> Counting = new();

    [Fact]
    public async Task A_command_in_the_reference_game_stays_within_its_work()
    {
        var work = Counting.Value = new Work();
        using var listener = new MeterListener { InstrumentPublished = (i, l) => { if (i.Meter.Name == EngineWork.MeterName) l.EnableMeasurementEvents(i); } };
        listener.SetMeasurementEventCallback<long>((instrument, n, _, _) =>
        {
            if (Counting.Value is not { } mine) return;
            if (instrument.Name == EngineWork.RuleGathers) Interlocked.Add(ref mine.Gathers, n);
            if (instrument.Name == EngineWork.WeaponSearchModels) Interlocked.Add(ref mine.WeaponSearchModels, n);
        });
        listener.Start();

        var scenario = Reference();
        var compiled = ScenarioCompiler.Compile(scenario);
        await using var driver = await InProcessDriver.StartAsync(compiled, CancellationToken.None);
        var loop = new RunLoop(driver, compiled, new ComposedAnswers(scenario.Script, scenario.Policy()), HandPlacement.ChooserFor(1), new RunSettings(CheckInvariants: false, Record: false));
        var report = await loop.RunAsync(CancellationToken.None);

        Assert.True(report.Passed, string.Join("\n", report.Failures));
        Assert.Equal(4, report.Rounds);
        var (gathers, searched) = (work.Gathers / report.AsksAnswered, work.WeaponSearchModels / report.AsksAnswered);
        output.WriteLine($"{report.AsksAnswered} answers; per answer {gathers} rule gathers, {searched} models searched for weapons");
        // 926 and 5,627 when written, from 2,647 and 397,117. The nearest known way back is 1,091 gathers (SlowestDistance settling its slowest model twice).
        Assert.InRange(gathers, 1, 1_050);
        Assert.InRange(searched, 1, 8_000);
    }

    static Scenario Reference()
    {
        static Volume Ruin() => new(VolumeKind.Solid, Footprint.Rect(6, 6), new Point2(0, 0), new Yaw(0), 0, 3, TerrainDeclarations.BlocksLineOfSight | TerrainDeclarations.Cover, null);
        static Volume Forest() => new(VolumeKind.Area, Footprint.Circle(4), new Point2(0, 0), new Yaw(0), 0, 2, TerrainDeclarations.Difficult | TerrainDeclarations.Cover, null);
        return new ScenarioBuilder("command-cost", 1).Rules("grimdark-future-3.6").Army("Red", 15, 5).Army("Blue", 15, 5)
            .Terrain("ruin", new Point3(36, 24, 0), volumes: [Ruin()])
            .Terrain("forest", new Point3(18, 30, 0), volumes: [Forest()])
            .Terrain("forest", new Point3(54, 18, 0), volumes: [Forest()])
            .Build();
    }
}
