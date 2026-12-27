using System.Text.RegularExpressions;
using Tabletop.Management.Persistence;
using Tabletop.Protocol;

namespace Tabletop.Management.Tests;

/// <summary>The database takes every level a computer's seat may have: the last migration to say which is read as text, so the unit suite holds it too.</summary>
public class ComputerLevelMigrationTests
{
    [Fact]
    public void The_column_takes_every_level()
    {
        var assembly = typeof(Migrator).Assembly;
        var check = assembly.GetManifestResourceNames().Where(n => n.EndsWith(".sql")).Order(StringComparer.Ordinal)
            .Select(n => new StreamReader(assembly.GetManifestResourceStream(n)!).ReadToEnd())
            .Select(sql => Regex.Match(sql, @"computer in \(([^)]*)\)")).Last(m => m.Success).Groups[1].Value;
        Assert.Equal([ComputerSeats.Easy, ComputerSeats.Medium, ComputerSeats.Hard], check.Split(',').Select(l => l.Trim(' ', '\'')));
    }
}
