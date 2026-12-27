using Tabletop.Content;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Ai.Thinking;

sealed record ModelView(Guid Id, Guid Unit, ModelSlot Slot, Location Location, int Wounds, int Toughness)
{
    public ModelBody Body { get; } = new(Slot.Base, Slot.Height);
    public PlacedModel? At => Location is OnTable t ? new PlacedModel(Body, t.Placement) : null;
    public int WoundsLeft => Math.Max(1, Toughness - Wounds);
}

sealed record UnitView(Guid Id, Guid Team, Unit Definition, IReadOnlyList<ModelView> Models, IReadOnlySet<string> Actions, IReadOnlySet<string> Conditions)
{
    /// <summary>The models on the table.</summary>
    public IReadOnlyList<ModelView> Standing { get; } = [.. Models.Where(m => m.At is not null)];
}

/// <summary>One position, copied out of the game as it stood when the AI began to think, so no later event moves it.</summary>
sealed class Situation
{
    public required Owed Owed { get; init; }
    public required Guid Team { get; init; }
    public required int TeamOrdinal { get; init; }
    /// <summary>A person still plays in the game.</summary>
    public required bool Person { get; init; }
    public required TableSize Size { get; init; }
    public required ZoneLegs Legs { get; init; }
    public required IReadOnlyList<WorldVolume> Volumes { get; init; }
    public required IReadOnlyList<DeploymentZone> Zones { get; init; }
    public required IReadOnlyList<Marker> Markers { get; init; }
    /// <summary>The team that holds each marker held.</summary>
    public required IReadOnlyDictionary<Guid, Guid> Control { get; init; }
    /// <summary>Each marker's name as both clients write it.</summary>
    public required IReadOnlyDictionary<Guid, string> MarkerNames { get; init; }
    public required IReadOnlyDictionary<Guid, UnitView> Units { get; init; }
    public required IReadOnlyDictionary<Guid, ModelView> Models { get; init; }
    public required ModelFacts? Facts { get; init; }
    public required Rulebook Rules { get; init; }
    public required long Seq { get; init; }
    public required int Round { get; init; }
    public required double MarkerRange { get; init; }
    public required UnitCoherency Coherency { get; init; }

    public static Situation Of(Owed owed, Projection p, GameInfo game, Welcome welcome, ModelFacts? facts, Rulebook rules, bool person)
    {
        var teamOf = game.Participants.ToDictionary(x => x.Id, x => x.TeamId ?? Guid.Empty);
        var team = teamOf[welcome.ParticipantId];
        var models = p.Models.Values.Select(m => new ModelView(m.Id, m.UnitId, m.Slot, m.Location, m.Wounds, facts?.MaxWounds.GetValueOrDefault(m.Id, 1) ?? 1)).ToDictionary(m => m.Id);
        return new Situation
        {
            Owed = owed, Team = team, TeamOrdinal = game.Teams.First(t => t.Id == team).Ordinal, Person = person,
            Size = p.Board.Table.Size, Legs = welcome.Zones, Volumes = [.. p.Board.Table.Terrain.SelectMany(t => t.WorldVolumes())], Zones = p.Board.Table.Zones,
            Markers = [.. p.MarkersOnTable], Control = p.Control.ToDictionary(kv => kv.Key, kv => kv.Value),
            MarkerNames = p.Board.Table.Markers.Select((m, i) => (m, i)).ToDictionary(x => x.m.Id, x => string.IsNullOrWhiteSpace(x.m.Label) ? $"objective {x.i + 1}" : x.m.Label.All(char.IsAsciiDigit) ? $"objective {x.m.Label}" : x.m.Label), Models = models, Facts = facts, Rules = rules, Seq = p.LastSeq, Round = p.Scheduler.Round, MarkerRange = welcome.MarkerRange ?? 3, Coherency = welcome.Coherency ?? new UnitCoherency(1, 3, 9),
            Units = p.Units.Values.ToDictionary(u => u.Id, u => new UnitView(u.Id, teamOf.GetValueOrDefault(u.ParticipantId), u.Definition,
                [.. u.Definition.Models.Select(m => models[m.Id])], u.Actions.ToHashSet(), u.Conditions.ToHashSet())),
        };
    }

    public IReadOnlyList<WorldVolume> VolumesOf(IReadOnlyList<Guid>? ids) => ids is not { Count: > 0 } ? [] : [.. Volumes.Where(v => ids.Contains(v.Id))];
    public IEnumerable<ModelView> OnTable => Models.Values.Where(m => m.At is not null);
}
