using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>The position with what thinking reads off it: each side's units on the table, the ground, the sight blockers.</summary>
sealed class Battle
{
    readonly Dictionary<Guid, Force> _forces = [];

    public Battle(Situation s)
    {
        Situation = s;
        foreach (var u in s.Units.Values)
            if (u.Standing.Count > 0) _forces[u.Id] = new Force(u, s.Facts?.Threats?.GetValueOrDefault(u.Id), s.Rules);
        Mine = [.. _forces.Values.Where(f => f.Team == s.Team)];
        Theirs = [.. _forces.Values.Where(f => f.Team != s.Team)];
        // Other units block sight as the ground their models hold (the game's own default); a line's two units are left out of it.
        Sight = new SightBlockers(s.Volumes, [.. _forces.Values.Select(f => Bodies.Perimeter(f.Id, [.. f.Bodies.Select(b => b.Model.At!.Value)]))]);
        InCover = (s.Facts?.InCover ?? []).ToHashSet();
        Cover = [.. s.Volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Cover))];
        BadGround = [.. s.Volumes.Where(v => (v.Volume.Declarations & (TerrainDeclarations.Difficult | TerrainDeclarations.Dangerous)) != 0)];
        Difficult = [.. s.Volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Difficult))];
        Dangerous = [.. s.Volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Dangerous))];
        Impassable = [.. s.Volumes.Where(v => v.Volume.Declarations.HasFlag(TerrainDeclarations.Impassable))];
    }

    public Situation Situation { get; }
    public IReadOnlyCollection<Force> All => _forces.Values;
    public IReadOnlyList<Force> Mine { get; }
    public IReadOnlyList<Force> Theirs { get; }
    public SightBlockers Sight { get; }
    public IReadOnlyList<WorldVolume> Cover { get; }
    public IReadOnlyList<WorldVolume> BadGround { get; }
    public IReadOnlyList<WorldVolume> Difficult { get; }
    public IReadOnlyList<WorldVolume> Dangerous { get; }
    public IReadOnlyList<WorldVolume> Impassable { get; }

    public IReadOnlySet<Guid> InCover { get; }
    /// <summary>The game is over at this round's end: nothing threatens after it.</summary>
    public bool LastRound => Situation.Round >= Rounds;
    public const int Rounds = 4;
    /// <summary>How far behind on the game's score the side is, 0 to 1: 1 is a marker's whole pay every round so far, for every marker.</summary>
    public double Behind
    {
        get
        {
            if (Situation.Facts?.Scores is not { } line || Situation.Markers.Count == 0) return 0;
            var gap = line.Teams.Where(t => t.Key != Situation.Team).Select(t => t.Value).DefaultIfEmpty(0).Max() - line.Teams.GetValueOrDefault(Situation.Team);
            var most = Situation.Markers.Count * (line.Word == "VP" ? Situation.Round * (Situation.Round + 1) / 2.0 : 1);
            return Math.Clamp(gap / most, 0, 1);
        }
    }

    public bool Sees(Force mine, PlacedModel from, Force theirs, PlacedModel to) => Sight.Check(from, to, id => id == mine.Id || id == theirs.Id).Clear;

    /// <summary>Most of the unit stands whole inside cover there.</summary>
    public bool Covered(Force f, IReadOnlyList<Point2> places) => Cover.Count > 0 && Standing(f, places, Cover, whole: true) * 2 > places.Count;
    public bool OnBadGround(Force f, IReadOnlyList<Point2> places) => !f.Flying && !f.Strider && BadGround.Count > 0 && Standing(f, places, BadGround, whole: false) > 0;

    static int Standing(Force f, IReadOnlyList<Point2> places, IReadOnlyList<WorldVolume> volumes, bool whole)
    {
        var n = 0;
        for (var i = 0; i < places.Count; i++)
        {
            var m = f.Stood(i, places[i]);
            if ((whole ? Containment.VolumesFullyContaining(m, volumes) : Containment.VolumesContaining(m, volumes)).Count > 0) n++;
        }
        return n;
    }

    public Force Force(Guid unit) => _forces[unit];
    public Force? Find(Guid unit) => _forces.GetValueOrDefault(unit);
}
