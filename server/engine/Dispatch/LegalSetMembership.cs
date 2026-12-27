using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Engine.Dispatch;

/// <summary>Set membership over the closed LegalSet shapes. Rules-free: the set was computed by the engine; this only reads it.</summary>
public static class LegalSetMembership
{
    public static bool Contains(Ask ask, AskAnswer answer) => answer switch
    {
        Passed => ask.AllowPass,
        Chosen c => ask.Legal is Options o && o.Choices.Any(x => x.Id == c.OptionId),
        SelectedPieces s => ask.Legal is PieceSelection p && s.PieceIds.Count >= p.Min && s.PieceIds.Count <= p.Max
                            && s.PieceIds.Distinct().Count() == s.PieceIds.Count && s.PieceIds.All(p.Eligible.Contains),
        Allocated a => ask.Legal is Allocation al && a.Counts.Keys.All(al.Targets.Contains) && a.Counts.Values.All(n => n >= 0) && a.Counts.Values.Sum() == al.Amount
                       && (al.MaxTargets is not { } most || a.Counts.Count(kv => kv.Value > 0) <= most),
        // An item may be left out (a weapon group holds fire, p.8: models "may" shoot); nothing assigned is a Passed, not an Assigned.
        Assigned g => ask.Legal is Assignment asg && g.Targets.Count > 0 && g.Targets.Keys.All(k => asg.Items.Any(i => i.Id == k))
                      && g.Targets.All(kv => asg.TargetsOf(kv.Key).Contains(kv.Value)) && g.Targets.Values.All(asg.Targets.Contains)
                      && g.Targets.Values.Distinct().Count() <= asg.MaxDistinctTargets,
        // One relocation per named model, and a placement that is a point: a duplicate or a non-finite coordinate is not a move the set offers. Nor is
        // a jump of a model it offers none, or two of one; how far it goes is judged with the move (IGameRules.AnswerBreach).
        Destinations d => ask.Legal is MoveRegion m && d.Moves.All(x => m.ModelIds.Contains(x.ModelId)) && d.Moves.DistinctBy(x => x.ModelId).Count() == d.Moves.Count
                          && d.Moves.All(x => x.To is not OnTable t || Finite(t.Placement))
                          && (d.Jumps is not { } jumps || (jumps.DistinctBy(j => j.ModelId).Count() == jumps.Count && jumps.All(j => Finite(j.From) && Finite(j.To)
                              && m.Jumps?.Any(o => o.Rule == j.Rule && o.ModelIds.Contains(j.ModelId)) == true))),
        // Keys and per-key caps, and no total: a spend is any number up to a maximum (p.13). Whether the answering
        // team owns a key is the spend step's, as MoveRegion's distance is the move step's — no state answers it here.
        TokensSpent t => ask.Legal is TokenSpend ts && t.Counts.All(kv => ts.MaxByModel.TryGetValue(kv.Key, out var max) && kv.Value >= 0 && kv.Value <= max),
        MarkerPlaced m => ask.Legal is MarkerPlacement mp && double.IsFinite(m.Position.X) && double.IsFinite(m.Position.Y) && double.IsFinite(m.Position.Z)
                          && mp.Allows(m.Position.Horizontal),
        Confirmed => ask.Legal is Confirmation,
        _ => false,
    };

    static bool Finite(Placement p) => double.IsFinite(p.Position.X) && double.IsFinite(p.Position.Y) && double.IsFinite(p.Position.Z) && double.IsFinite(p.Yaw.Degrees);
}
