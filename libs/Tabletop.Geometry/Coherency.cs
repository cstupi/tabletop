namespace Tabletop.Geometry;

/// <summary>Which models are out of coherency, by index into the input. Flagged, never prevented.</summary>
public sealed record CoherencyResult(bool Coherent, IReadOnlyList<int> OutOfCoherency);

/// <summary>Which half of p.7 a model breaks: the 1" chain (outside the largest chain) or the 9" spread (inside it, too far from another).</summary>
public enum CoherencyBreak { Chain, Spread }

/// <summary>Why one model is out of coherency (Coherency.Gaps): the model and the one it is measured to, by index into the input, the edge to
/// edge distance, the distance that pair needs, and the closest points of the two bases.</summary>
public sealed record CoherencyGap(int Model, int To, CoherencyBreak Break, double Distance, double Needed, Point2 OnModel, Point2 OnTo);

/// <summary>Rulebook p.7: within chainDistance of at least one other model, forming one uninterrupted chain, and within maxSpread of every other model in it. p.11 allows elevatedChainDistance to a model at a different elevation.</summary>
public static class Coherency
{
    public static CoherencyResult Check(IReadOnlyList<PlacedModel> models, double chainDistance, double elevatedChainDistance, double maxSpread)
    {
        var j = Judge(models, chainDistance, elevatedChainDistance, maxSpread);
        return new CoherencyResult(j.OutOf.Count == 0, j.OutOf);
    }

    /// <summary>
    /// Why each model Check flags is out, in Check's order: a model outside the largest chain (Chain) with the nearest model of that chain, the
    /// distance edge to edge and the chain distance that pair needs (elevatedChainDistance at different elevation); a model of the chain beyond
    /// maxSpread of another (Spread) with the farthest one. The points are the two bases' closest points. Empty when the unit is coherent.
    /// </summary>
    public static IReadOnlyList<CoherencyGap> Gaps(IReadOnlyList<PlacedModel> models, double chainDistance, double elevatedChainDistance, double maxSpread)
    {
        var j = Judge(models, chainDistance, elevatedChainDistance, maxSpread);
        var gaps = new List<CoherencyGap>();
        foreach (var i in j.OutOf)
        {
            var others = j.Body.Where(k => k != i).ToList();
            if (others.Count == 0) continue;
            var inChain = j.Body.Contains(i);
            var to = inChain ? others.MaxBy(k => j.D[i, k]) : others.MinBy(k => j.D[i, k]);
            var (d, onI, onTo) = Outline.Separation(models[i].BaseOutline(), models[to].BaseOutline());
            gaps.Add(new CoherencyGap(i, to, inChain ? CoherencyBreak.Spread : CoherencyBreak.Chain, d, inChain ? maxSpread : j.Chain[i, to], onI, onTo));
        }
        return gaps;
    }

    /// <summary>The pair distances and chain distances, the largest chain (the earliest of equal ones) and the flagged models.</summary>
    static (double[,] D, double[,] Chain, List<int> Body, List<int> OutOf) Judge(IReadOnlyList<PlacedModel> models, double chainDistance, double elevatedChainDistance, double maxSpread)
    {
        var (d, chain, chains) = Chains(models, chainDistance, elevatedChainDistance);
        return (d, chain, chains[0], OutOf(d, chains[0], maxSpread));
    }

    /// <summary>How far the unit is from coherency, in inches: for each model outside the largest chain its distance to the nearest model of it,
    /// and for each model of the chain beyond maxSpread of another, the excess. Of several largest chains, the one it is nearest by, whatever order the models come in. Zero when coherent; a move
    /// towards coherency lowers it.</summary>
    public static double Shortfall(IReadOnlyList<PlacedModel> models, double chainDistance, double elevatedChainDistance, double maxSpread)
    {
        var (d, _, chains) = Chains(models, chainDistance, elevatedChainDistance);
        return chains.TakeWhile(c => c.Count == chains[0].Count).Min(From);

        double From(List<int> chain)
        {
            var outOf = OutOf(d, chain, maxSpread);
            if (outOf.Count == 0) return 0;
            var body = Enumerable.Range(0, models.Count).Except(outOf).ToList();
            if (body.Count == 0) body = [0];
            double total = 0;
            foreach (var i in outOf)
            {
                var others = body.Where(j => j != i).ToList();
                if (others.Count == 0) continue;
                var nearest = others.Min(j => d[i, j]);
                total += nearest > chainDistance ? nearest : Math.Max(0, others.Max(j => d[i, j]) - maxSpread);
            }
            return total;
        }
    }

    /// <summary>Check's flagged models as each chain of the unit in turn would have them, the largest chain's first.</summary>
    internal static IEnumerable<IReadOnlyList<int>> OutOfEach(IReadOnlyList<PlacedModel> models, double chainDistance, double elevatedChainDistance, double maxSpread)
    {
        var (d, _, chains) = Chains(models, chainDistance, elevatedChainDistance);
        return chains.Select(c => OutOf(d, c, maxSpread));
    }

    /// <summary>The models outside the chain, and those of it beyond maxSpread of another.</summary>
    static List<int> OutOf(double[,] d, List<int> chain, double maxSpread)
    {
        var body = chain.ToHashSet();
        return [.. Enumerable.Range(0, d.GetLength(0)).Where(i => !body.Contains(i) || chain.Any(j => j != i && d[i, j] > maxSpread + Tolerance.Distance))];
    }

    /// <summary>The pair distances, the distance each pair chains at, and every chain, the largest first and the earliest of equal ones; one empty chain for no models.</summary>
    static (double[,] D, double[,] Chain, List<List<int>> Each) Chains(IReadOnlyList<PlacedModel> models, double chainDistance, double elevatedChainDistance)
    {
        var n = models.Count;
        var d = new double[n, n];
        var chain = new double[n, n];
        if (n <= 1) return (d, chain, [[.. Enumerable.Range(0, n)]]);
        for (var i = 0; i < n; i++)
            for (var j = i + 1; j < n; j++)
            {
                d[i, j] = d[j, i] = Distance.EdgeToEdge(models[i], models[j]);
                // p.11: a pair at different elevation is chained at the wider distance. The precondition
                // ("if not all models can fit on elevation") is deliberately not tested — see the plan text.
                var elevated = Distance.Vertical(models[i], models[j]) > Tolerance.Distance;
                chain[i, j] = chain[j, i] = elevated ? elevatedChainDistance : chainDistance;
            }

        var component = new int[n];
        Array.Fill(component, -1);
        var count = 0;
        for (var s = 0; s < n; s++)
        {
            if (component[s] >= 0) continue;
            var stack = new Stack<int>();
            stack.Push(s);
            component[s] = count;
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                for (var j = 0; j < n; j++)
                    if (component[j] < 0 && d[i, j] <= chain[i, j] + Tolerance.Distance)
                    {
                        component[j] = count;
                        stack.Push(j);
                    }
            }
            count++;
        }

        return (d, chain, [.. Enumerable.Range(0, count).Select(c => Enumerable.Range(0, n).Where(i => component[i] == c).ToList()).OrderByDescending(c => c.Count)]);
    }
}
