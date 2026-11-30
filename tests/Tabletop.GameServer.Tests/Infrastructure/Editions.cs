using Tabletop.Content;

namespace Tabletop.GameServer.Tests.Infrastructure;

/// <summary>Theory data for a behaviour checked under each Grimdark Future rule set: [MemberData(nameof(Editions.Gf), MemberType = typeof(Editions))].</summary>
public static class Editions
{
    public static TheoryData<string> Gf => [RuleSets.Gf351Id, RuleSets.Gf360Id];
}
