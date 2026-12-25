using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>
/// The remove-casualties pick (in-game UX spec → Casualties). A click adds one wound to an offered model up to its wounds left, and on a
/// model that can take no more puts it back; the browser's right-click takes one away; Clear empties the pick; Auto fills the rest in the Ask's order. Required is the lesser of the amount and what the models it may
/// use can take, so a pick whose wounds outnumber the models still completes. A model takes wounds only once every picked model is full (p.15:
/// a Tough model is filled until it is killed before the next). Under the Ask's MaxTargets of one, a click on another model
/// moves the pick there. The answer is Allocated, summing to the amount, any surplus on the last model counted for the server to carry over (p.8).
/// A pooled card (Allocation.Batches: a whole shooting's or strike's wounds) counts picks: the models' counts, in the order first picked, take the
/// batches' picks in order, Deadly first; a Deadly(X) pick lays X of a model's wounds left (at least one, the excess lost), an ordinary one lays one,
/// and a model is full when its wounds left are laid (Laid). Removing a pick lays the rest again.
/// </summary>
public sealed class CasualtyPick
{
    readonly Allocation _legal;
    readonly IReadOnlyDictionary<Guid, int> _woundsLeft;
    readonly Dictionary<Guid, int> _counts = new();
    readonly int? _total;

    /// <summary>`total`: the wounds the Ask's frame started with (TotalOf), when the Ask asks for what an earlier segment left of them.</summary>
    public CasualtyPick(Allocation legal, IReadOnlyDictionary<Guid, int> woundsLeft, int? total = null) { _legal = legal; _woundsLeft = woundsLeft; _total = total; }

    /// <summary>The wounds the Ask's deal-wounds frame started with (`wounds_total`, which the server writes on each segment it completed); null on
    /// its first segment, which asks for them all.</summary>
    public static int? TotalOf(Projection p, Ask ask) =>
        p.Stack.FirstOrDefault(f => f.Id == ask.FrameId)?.Steps.LastOrDefault(s => s.Values?.ContainsKey("wounds_total") == true)?.Values!["wounds_total"];

    /// <summary>`1 of 2 wounds assigned`: the frame's wounds an earlier segment already placed, so the card agrees with the block's count; null when none.</summary>
    public string? Assigned => _total is { } t && t > _legal.Amount ? $"{t - _legal.Amount} of {t} wounds assigned" : null;

    public IReadOnlyDictionary<Guid, int> Counts => _counts;
    public int Chosen => _counts.Values.Sum();
    public bool Complete => Chosen == Required;

    /// <summary>The wounds the pick lays on the model: its count, or on a pooled card what its picks lay.</summary>
    public int Laid(Guid modelId) => _legal.Batches is null ? _counts.GetValueOrDefault(modelId) : Lay(_counts).Laid.GetValueOrDefault(modelId);

    /// <summary>Each pick's wounds, in order: the batches' multipliers, Deadly first.</summary>
    IReadOnlyList<int> Picks => [.. (_legal.Batches ?? []).SelectMany(b => Enumerable.Repeat(Math.Max(1, b.Multiplier), b.Amount))];

    /// <summary>The counts laid in their order over the picks: each model's wounds and the picks it took (a count past a full model takes none).</summary>
    (Dictionary<Guid, int> Laid, Dictionary<Guid, int> Placed) Lay(IReadOnlyDictionary<Guid, int> counts)
    {
        var picks = Picks; var next = 0;
        var laid = new Dictionary<Guid, int>(); var placed = new Dictionary<Guid, int>();
        foreach (var (m, n) in counts)
            for (var i = 0; i < n && next < picks.Count; i++)
            {
                var room = Capacity(m) - laid.GetValueOrDefault(m);
                if (room <= 0) break;
                laid[m] = laid.GetValueOrDefault(m) + Math.Min(room, picks[next++]);
                placed[m] = placed.GetValueOrDefault(m) + 1;
            }
        return (laid, placed);
    }

    int Room(Guid modelId) => Capacity(modelId) - Laid(modelId);

    /// <summary>The models it may still use: all of them, or under MaxTargets the ones counted once that many are, else the roomiest.</summary>
    public int Required
    {
        get
        {
            if (_legal.Batches is not null)
            {
                var copy = new CasualtyPick(_legal, _woundsLeft, _total);
                foreach (var (m, n) in _counts) copy._counts[m] = n;
                copy.FillPooled();
                return copy.Chosen;
            }
            var targets = _legal.Targets.Distinct().ToList();
            if (_legal.MaxTargets is { } most && most < targets.Count)
                targets = _counts.Count >= most ? [.. _counts.Keys] : [.. targets.OrderByDescending(Capacity).Take(most)];
            return Math.Min(_legal.Amount, targets.Sum(Capacity));
        }
    }

    /// <summary>Every offered model takes one wound: the pick is which models are removed.</summary>
    public bool OneEach => _legal.Targets.All(m => Capacity(m) <= 1);

    public string Title => OneEach ? $"Remove {Required} {(Required == 1 ? "model" : "models")}"
        : _legal.Batches is { } batches ? "Assign " + string.Join(", then ", batches.Where(b => b.Amount > 0).Select(b => $"{b.Amount} {(b.Multiplier > 1 ? b.Label + " " : "")}{(b.Amount == 1 ? "wound" : "wounds")}"))
        : $"Assign {_legal.Amount} {(_legal.Amount == 1 ? "wound" : "wounds")}" + (_legal.MaxTargets == 1 ? " to one model" : _legal.Targets.Distinct().Count(m => Capacity(m) > 1) > 1 ? ", one model at a time" : "");

    public string Status => $"{Chosen} of {Required} chosen";

    /// <summary>Wounds left; a model the facts do not name takes one.</summary>
    int Capacity(Guid modelId) => Math.Max(0, _woundsLeft.GetValueOrDefault(modelId, 1));

    public void Add(Guid modelId)
    {
        if (!_legal.Targets.Contains(modelId)) return;
        if (_legal.Batches is not null)
        {
            if (Chosen >= _legal.Amount || Room(modelId) <= 0) return;
            // p.15: a new model waits for every picked one to be full.
            if (!_counts.ContainsKey(modelId) && _counts.Keys.Any(m => Room(m) > 0)) return;
            _counts[modelId] = _counts.GetValueOrDefault(modelId) + 1;
            return;
        }
        if (!_counts.ContainsKey(modelId) && _legal.MaxTargets is { } most && _counts.Count >= most)
        {
            if (most != 1) return;
            _counts.Clear();                                                // one model at a time: the click moves the pick
        }
        if (Chosen >= Required || _counts.GetValueOrDefault(modelId) >= Capacity(modelId)) return;
        // p.15: a Tough model takes wounds until it is killed before the next takes any, so a new model waits for every picked one to be full.
        if (!_counts.ContainsKey(modelId) && _counts.Any(kv => kv.Value < Capacity(kv.Key))) return;
        _counts[modelId] = _counts.GetValueOrDefault(modelId) + 1;
    }

    /// <summary>A left click: a picked model that can take no more (its wounds left, or the pick full) is put back, anything else is Add.</summary>
    public void Click(Guid modelId)
    {
        if (_legal.Batches is not null && _counts.ContainsKey(modelId) && (Chosen >= Required || Room(modelId) <= 0)) { _counts.Remove(modelId); Relay(); }
        else if (_legal.Batches is null && _counts.ContainsKey(modelId) && (Chosen >= Required || _counts[modelId] >= Capacity(modelId))) _counts.Remove(modelId);
        else Add(modelId);
    }

    /// <summary>A pooled card after a pick is taken away: the counts laid again, each cut to the picks it still takes.</summary>
    void Relay()
    {
        if (_legal.Batches is null) return;
        var placed = Lay(_counts).Placed;
        foreach (var m in _counts.Keys.ToList())
            if (placed.GetValueOrDefault(m) is var n and > 0) _counts[m] = n; else _counts.Remove(m);
    }

    void FillPooled()
    {
        foreach (var m in _legal.Targets)
            while (Chosen < _legal.Amount && Room(m) > 0 && (_counts.ContainsKey(m) || !_counts.Keys.Any(x => Room(x) > 0))) _counts[m] = _counts.GetValueOrDefault(m) + 1;
    }

    public void Remove(Guid modelId)
    {
        if (!_counts.TryGetValue(modelId, out var n)) return;
        if (n <= 1) _counts.Remove(modelId); else _counts[modelId] = n - 1;
        Relay();
    }

    public void Clear() => _counts.Clear();

    public void Auto()
    {
        if (_legal.Batches is not null) { FillPooled(); return; }
        foreach (var m in _legal.Targets)
        {
            if (!_counts.ContainsKey(m) && _legal.MaxTargets is { } most && _counts.Count >= most) continue;
            while (Chosen < Required && _counts.GetValueOrDefault(m) < Capacity(m)) Add(m);
        }
    }

    public AskAnswer? Answer()
    {
        if (!Complete) return null;
        var counts = new Dictionary<Guid, int>(_counts);
        var last = _counts.Count > 0 ? _counts.Keys.Last() : _legal.Targets.LastOrDefault();
        if (_legal.Amount > Chosen && last != Guid.Empty) counts[last] = counts.GetValueOrDefault(last) + _legal.Amount - Chosen;
        return new Allocated(counts);
    }
}
