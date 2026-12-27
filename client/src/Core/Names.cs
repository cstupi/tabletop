using Tabletop.Content;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>Ids to words. Falls back to the id's first eight characters rather than throwing: a name is presentation. <c>me</c>: the
/// reader's participant row, whose account's own rows <see cref="Other"/> leaves unnamed; null names every participant (a replay, a fixture).</summary>
public sealed class Names(GameInfo game, Projection? projection, Guid? me = null)
{
    public string Participant(Guid? id) => id is null ? "the game" : game.Participants.FirstOrDefault(p => p.Id == id)?.Name ?? Short(id.Value);
    /// <summary>The participant is the AI's seat.</summary>
    public bool IsComputer(Guid? id) => id is not null && game.Participants.Any(p => p.Id == id && p.Computer is not null);
    /// <summary>The participant's name when it is another player than the reader (another account), else null.</summary>
    public string? Other(Guid? id)
    {
        if (id is null) return null;
        var mine = me is { } m ? game.Participants.FirstOrDefault(p => p.Id == m) : null;
        var row = game.Participants.FirstOrDefault(p => p.Id == id);
        return mine is not null && row is not null && row.SameHolder(mine) ? null : Participant(id);
    }
    /// <summary>The game's teams by ordinal.</summary>
    public IReadOnlyList<Team> Teams => [.. game.Teams.OrderBy(t => t.Ordinal)];
    public string Team(Guid id) => game.Teams.FirstOrDefault(t => t.Id == id) is { } t ? $"Team {t.Ordinal}" : Short(id);
    public string Unit(Guid id) => projection?.Units.GetValueOrDefault(id)?.Definition.Name ?? Short(id);
    public string Model(Guid id) => projection?.Models.GetValueOrDefault(id) is { } m ? $"{Unit(m.UnitId)} ({m.Slot.Name})" : Short(id);
    /// <summary>The team of the participant whose army the model belongs to.</summary>
    public Guid? TeamOfModel(Guid modelId) => projection?.Models.GetValueOrDefault(modelId) is { } m && projection.Units.GetValueOrDefault(m.UnitId) is { } u
        ? game.Participants.FirstOrDefault(x => x.Id == u.ParticipantId)?.TeamId : null;
    /// <summary>A weapon by its snapshot name, from the slot that carries it.</summary>
    public string Weapon(Guid id) => projection?.Models.Values.SelectMany(m => m.Slot.Weapons).FirstOrDefault(w => w.Id == id)?.Name ?? Short(id);
    /// <summary>Each weapon found, in the order asked, with the model whose slot carries it; an id no slot carries is left out.</summary>
    public IReadOnlyList<(Guid ModelId, Weapon Weapon)> WeaponsOf(IEnumerable<Guid> ids) => projection is null ? []
        : ids.Select(id => projection.Models.Values.Select(m => (m.Id, W: m.Slot.Weapons.FirstOrDefault(w => w.Id == id))).FirstOrDefault(x => x.W is not null))
            .Where(x => x.W is not null).Select(x => (x.Id, x.W!)).ToList();
    public Guid? TeamOfUnit(Guid unitId) => projection?.Units.GetValueOrDefault(unitId) is { } u ? game.Participants.FirstOrDefault(x => x.Id == u.ParticipantId)?.TeamId : null;
    /// <summary>How many models the unit has, on the table or off it.</summary>
    /// <summary>Each unit name to its team's ordinal; a name units of two teams share is left out.</summary>
    public IReadOnlyDictionary<string, int> UnitTeams() => projection is null ? new Dictionary<string, int>()
        : projection.Units.Keys.Select(id => (Name: Unit(id), Team: TeamOfUnit(id) is { } t ? game.Teams.FirstOrDefault(x => x.Id == t)?.Ordinal ?? 0 : 0))
            .GroupBy(x => x.Name).Where(g => g.Select(x => x.Team).Distinct().Count() == 1 && g.First().Team > 0).ToDictionary(g => g.Key, g => g.First().Team);

    public int ModelsIn(Guid unitId) => projection?.Models.Values.Count(m => m.UnitId == unitId) ?? 0;
    public Guid? UnitOfModel(Guid modelId) => projection?.Models.GetValueOrDefault(modelId)?.UnitId;
    public string Piece(Guid id) => projection is null ? Short(id)
        : projection.Units.ContainsKey(id) ? Unit(id) : projection.Models.ContainsKey(id) ? Model(id) : projection.Markers.ContainsKey(id) || projection.Board.Table.Markers.Any(m => m.Id == id) ? Marker(id) : Short(id);
    /// <summary>
    /// An objective marker by its label, its moved copy's first. One with no label is "Objective" and its place in setup's order
    /// ("Objective 2"), never an id.
    /// </summary>
    public string Marker(Guid id) => projection is null ? Short(id) : MarkerOf(projection, id);
    public static string MarkerOf(Projection p, Guid id)
    {
        var marker = p.Markers.GetValueOrDefault(id) ?? p.Board.Table.Markers.FirstOrDefault(m => m.Id == id);
        if (marker is null) return Short(id);
        if (!string.IsNullOrWhiteSpace(marker.Label)) return marker.Label;
        return $"Objective {p.Board.Table.Markers.Select(m => m.Id).ToList().IndexOf(id) + 1}";
    }
    public static string Short(Guid id) => id.ToString("N")[..8];
}
