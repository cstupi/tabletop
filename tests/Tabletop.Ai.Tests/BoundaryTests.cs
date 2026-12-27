using System.Runtime.CompilerServices;
using Tabletop.Ai.Armies;

namespace Tabletop.Ai.Tests;

/// <summary>The AI can be taken out whole: it needs libs/ alone, and one file of the host and the simulator are all that name it.</summary>
public class BoundaryTests
{
    static string Root([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));

    [Fact]
    public void It_references_libs_only() => Assert.Empty(typeof(ComputerArmies).Assembly.GetReferencedAssemblies().Select(a => a.Name!)
        .Where(n => n.StartsWith("Tabletop.")).Except(["Tabletop.Geometry", "Tabletop.Content", "Tabletop.Protocol"]));

    [Fact]
    public void Only_the_hosts_registration_and_the_simulator_name_it()
    {
        var allowed = new[] { "server/game/Tabletop.GameServer.csproj", "server/game/Computer/ShippedComputers.cs" };
        var named = new[] { "server", "libs", "client/src", "viewer/src" }.Select(d => Path.Combine(Root(), d))
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs*", SearchOption.AllDirectories))
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(s => s is "bin" or "obj" or "node_modules") && File.ReadAllText(f).Contains("Tabletop.Ai"))
            .Select(f => Path.GetRelativePath(Root(), f).Replace('\\', '/'));
        Assert.Empty(named.Except(allowed));
    }
}
