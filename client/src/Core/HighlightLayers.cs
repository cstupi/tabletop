namespace Tabletop.Client.Core;

/// <summary>An overlay over a model's play highlight, highest shown first.</summary>
public enum HighlightLayer { Log = 1, Presence = 2 }

/// <summary>A model's highlights: the play colour (Ask glow, selection, casualty picks, a held move's range) under overlays others own
/// (the picked log entry's models, an opponent's cursor or held piece). The highest overlay shows, the latest within a layer; clearing
/// an overlay shows what was under it.</summary>
public sealed class HighlightLayers<T> where T : struct
{
    readonly List<(object Owner, HighlightLayer Layer, T Colour)> _over = [];

    public T? Play { get; set; }

    /// <summary>Sets or (null) clears <paramref name="owner"/>'s overlay on <paramref name="layer"/>. Set again, an overlay keeps its place
    /// among its layer's, so two owners updating one model in turn do not swap it back and forth.</summary>
    public void Set(object owner, HighlightLayer layer, T? colour)
    {
        var at = _over.FindIndex(o => o.Layer == layer && o.Owner.Equals(owner));
        if (colour is not { } c) { if (at >= 0) _over.RemoveAt(at); }
        else if (at >= 0) _over[at] = (owner, layer, c);
        else _over.Add((owner, layer, c));
    }

    public T? Shown
    {
        get
        {
            if (_over.Count == 0) return Play;
            var top = _over[0];
            foreach (var o in _over) if (o.Layer >= top.Layer) top = o;
            return top.Colour;
        }
    }
}
