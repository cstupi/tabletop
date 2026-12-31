using System.Numerics;
using static Tabletop.TableTextures.Field;

namespace Tabletop.TableTextures;

/// <summary>The city prints: <c>city-block</c>, <c>ruined-city</c>, <c>medieval-city</c> and <c>industrial</c>. The first three carry one street
/// each way per 12" repeat round a block terrain stands on. The board's shader lays a second copy of the print at (0.5 − u, 0.75 − v), so the
/// streets are centred on that turn's fixed lines, u = 0.25 and v = 0.375, and meet in both copies.</summary>
public static class CityBoards
{
    public const float StreetU = 0.25f, StreetV = 0.375f;
    const float Inches = 12, Road = 1.6f, Kerb = 1.76f, Pavement = 2.5f;   // from a street's middle

    /// <summary>Signed inches from the nearest line u = <paramref name="line"/>, in [−6, 6].</summary>
    static float From(float u, float line) { var d = u - line; return (d - MathF.Round(d)) * Inches; }

    /// <summary>1 on a line of <paramref name="half"/> inches either side of zero, fading over a pixel or two.</summary>
    static float Line(float inches, float half) => Smooth(half + 0.02f, half - 0.01f, MathF.Abs(inches));

    /// <summary>Slabs of <paramref name="side"/> inches counted from a street's middle: the inches to the nearest joint and the slab's id.</summary>
    static (float Joint, uint Id) Slabs(float x, float y, float side, float from, int seed)
    {
        float Offset(float d, out int cell) { var s = (MathF.Abs(d) - from) / side; cell = (int)MathF.Floor(s) * (d < 0 ? -1 : 1) + (d < 0 ? 50 : 0); s -= MathF.Floor(s); return MathF.Min(s, 1 - s) * side; }
        var jx = Offset(x, out var cx); var jy = Offset(y, out var cy);
        return (MathF.Min(jx, jy), Hash(cx, cy, seed));
    }

    static float Unit(uint id, int shift = 0) => (id >> shift & 0xFF) / 255f;

    /// <summary>Broken stone over the ground where <paramref name="amount"/> is above 0: its cover, colour and height, two sizes of it.</summary>
    static (float Mask, Vector3 Rgb, float Height) Rubble(float u, float v, float amount, int seed, Vector3 pale, Vector3 dark)
    {
        (float, Vector3, float) best = (0, dark, 0);
        foreach (var (period, size) in new[] { (72, 0.62f), (40, 0.5f) })
        {
            var (f1, f2, id) = Cells(u, v, period, seed + period);
            if (Unit(id) > amount) continue;
            var edge = f2 - f1;                                                         // angular chunks: the cell's own straight sides
            f1 *= 0.85f + 0.5f * MathF.Abs(Gradient(u, v, period * 2, seed + 5)) + 0.35f * Fbm(u, v, period, 2, seed + 6);   // no two sides alike
            var mask = Smooth(0.06f, 0.14f, edge) * Smooth(size, size - 0.08f, f1);
            if (mask <= best.Item1) continue;
            var lit = 0.72f + 0.35f * Unit(id, 8) + 0.25f * Smooth(0.1f, 0.5f, edge);
            best = (mask, Mix(dark, pale, Unit(id, 16)) * lit, 0.55f + 0.4f * Smooth(0.05f, 0.45f, edge));
        }
        return best;
    }

    static (Vector3, float) Asphalt(float u, float v, int s)
    {
        var speck = Grain(u, v, 1024, s); var macro = Fbm(u, v, 3, 4, s + 1);
        var c = Mix(Rgb(0.17f, 0.17f, 0.18f), Rgb(0.27f, 0.265f, 0.26f), macro) * (0.84f + 0.32f * speck);
        if (speck > 0.965f) c *= 1.45f;                                                 // pale aggregate
        return (c, 0.42f + 0.05f * speck);
    }

    static float Crack(float u, float v, int period, int seed, float width)
    {
        var bend = 0.012f;
        var (f1, f2, _) = Cells(u + bend * (Fbm(u, v, 14, 3, seed + 1) - 0.5f), v + bend * (Fbm(u, v, 14, 3, seed + 2) - 0.5f), period, seed);
        return Smooth(width, width * 0.25f, f2 - f1);
    }

    /// <summary>Streets' paint at (x, y) inches from the two street middles: dashed middle lines, and a crossing on each arm of the junction.</summary>
    static float Paint(float x, float y)
    {
        float Arm(float along, float across)
        {
            var a = MathF.Abs(along);
            if (a < Kerb || MathF.Abs(across) > Road) return 0;
            if (a < 2.55f) { var bar = MathF.Abs(across) / 0.4f + 0.5f; return a is > 1.9f and < 2.5f && MathF.Abs(across) < 1.5f ? Smooth(0.24f, 0.2f, MathF.Abs(bar - MathF.Round(bar))) : 0; }
            var dash = (a - 2.95f) / 1.02f;                                             // three dashes to an arm, so they meet over the seam
            return Line(across, 0.045f) * (dash - MathF.Floor(dash) < 0.6f && dash >= 0 ? 1 : 0);
        }
        return MathF.Max(Arm(y, x), Arm(x, y));
    }

    public static (Vector3, float) CityBlock(float u, float v)
    {
        const int s = 800;
        float x = From(u, StreetU), y = From(v, StreetV), near = MathF.Min(MathF.Abs(x), MathF.Abs(y));
        var speck = Grain(u, v, 1024, s + 1); var grime = Fbm(u, v, 28, 3, s + 2); var stain = Smooth(0.58f, 0.8f, Fbm(u, v, 4, 4, s + 3));
        Vector3 c; float h;
        if (near < Road)
        {
            (c, h) = Asphalt(u, v, s + 4);
            var patch = Smooth(0.62f, 0.635f, Fbm(u, v, 3, 2, s + 9));                  // a relaid stretch, darker
            c *= 1 - 0.28f * patch;
            var crack = Crack(u, v, 6, s + 5, 0.03f) * Smooth(0.42f, 0.6f, Fbm(u, v, 3, 3, s + 6));
            c *= 1 - 0.6f * crack; h -= 0.18f * crack;
            var wear = Smooth(0.3f, 0.52f, Fbm(u, v, 40, 3, s + 7) + 0.25f * (Fbm(u, v, 5, 2, s + 8) - 0.4f));
            c = Mix(c, Rgb(0.70f, 0.68f, 0.60f) * (0.85f + 0.2f * speck), Paint(x, y) * wear * 0.85f);
            c *= 1 - 0.3f * Smooth(1.25f, 1.6f, near);                                  // dirt in the gutter
            var lid = Vector2.Distance(new(x, y), new(0.62f, 0.55f));
            if (lid < 0.36f)
            {
                var tread = MathF.Max(Line(MathF.Abs((x * 9) % 1) - 0.5f, 0.2f), Line(MathF.Abs((y * 9) % 1) - 0.5f, 0.2f));
                c = Rgb(0.25f, 0.23f, 0.21f) * (0.75f + 0.4f * tread) * (lid > 0.31f ? 0.6f : 1); h = 0.4f + 0.08f * tread - (lid > 0.31f ? 0.15f : 0);
            }
        }
        else if (near < Kerb)
        {
            var stone = MathF.Abs(x) < MathF.Abs(y) ? y : x; var cut = stone / 0.75f; var joint = MathF.Abs(cut - MathF.Round(cut)) * 0.75f;
            c = Rgb(0.60f, 0.585f, 0.55f) * (0.8f + 0.2f * grime + 0.1f * speck) * (1 - 0.5f * Line(joint, 0.015f)); h = 0.78f - 0.3f * Line(joint, 0.015f);
            c *= 1 - 0.55f * Smooth(0.035f, 0, near - Road);
        }
        else if (near < Pavement)
        {
            var (joint, id) = Slabs(x, y, (Pavement - Kerb) / 1, Kerb, s + 10);
            c = Mix(Rgb(0.46f, 0.45f, 0.42f), Rgb(0.56f, 0.545f, 0.51f), Unit(id)) * (0.84f + 0.2f * grime + 0.1f * speck);
            var seam = Line(joint, 0.018f); c *= 1 - 0.5f * seam; h = 0.72f + 0.03f * Unit(id, 8) - 0.25f * seam;
        }
        else
        {
            var (joint, id) = Slabs(x, y, 1.75f, Pavement, s + 11);                     // the block: four bays of cast concrete each way
            c = Mix(Rgb(0.385f, 0.375f, 0.355f), Rgb(0.47f, 0.455f, 0.425f), 0.6f * Unit(id) + 0.4f * Fbm(u, v, 20, 3, s + 12)) * (0.85f + 0.22f * grime);
            if (speck < 0.07f) c *= 0.75f;
            var crack = Crack(u, v, 5, s + 13, 0.028f) * (Unit(id, 8) < 0.4f ? 1 : 0);
            var seam = Line(joint, 0.022f);
            c *= (1 - 0.55f * crack) * (1 - 0.6f * seam); h = 0.7f + 0.04f * Unit(id, 16) - 0.22f * crack - 0.3f * seam;
            var weed = seam * Smooth(0.55f, 0.7f, Fbm(u, v, 10, 3, s + 14)); c = Mix(c, Rgb(0.24f, 0.29f, 0.13f), weed * 0.7f);
        }
        return (c * (1 - 0.2f * stain), h);
    }

    public static (Vector3, float) RuinedCity(float u, float v)
    {
        const int s = 900;
        float x = From(u, StreetU), y = From(v, StreetV), near = MathF.Min(MathF.Abs(x), MathF.Abs(y));
        var speck = Grain(u, v, 1024, s + 1); var grime = Fbm(u, v, 28, 3, s + 2); var broken = Fbm(u, v, 4, 4, s + 3);
        near += (Fbm(u, v, 24, 3, s + 4) - 0.5f) * 0.28f * Smooth(0.4f, 0.65f, broken);  // kerbs knocked out of line
        var earth = Mix(Rgb(0.27f, 0.23f, 0.18f), Rgb(0.42f, 0.37f, 0.30f), Fbm(u, v, 14, 3, s + 5)) * (0.8f + 0.36f * speck);
        Vector3 c; float h; float gone;                                                 // gone: how far the surface is broken away to earth
        if (near < Road)
        {
            (c, h) = Asphalt(u, v, s + 6);
            c = Mix(c, Rgb(0.36f, 0.34f, 0.31f), 0.3f);                                 // dust
            var crack = MathF.Max(Crack(u, v, 7, s + 7, 0.045f), Crack(u, v, 17, s + 8, 0.06f) * Smooth(0.48f, 0.6f, broken));
            c *= 1 - 0.68f * crack; h -= 0.25f * crack;
            var wear = Smooth(0.46f, 0.62f, Fbm(u, v, 30, 3, s + 9));
            c = Mix(c, Rgb(0.62f, 0.60f, 0.53f), Paint(x, y) * wear * 0.6f * (1 - crack));
            gone = Smooth(0.61f, 0.64f, broken + 0.10f * (Fbm(u, v, 22, 3, s + 10) - 0.5f));
        }
        else if (near < Pavement)
        {
            var kerb = near < Kerb;
            var (joint, id) = Slabs(x, y, Pavement - Kerb, Kerb, s + 11);
            c = Mix(Rgb(0.42f, 0.41f, 0.38f), Rgb(0.55f, 0.53f, 0.49f), kerb ? 0.9f : Unit(id)) * (0.78f + 0.26f * grime + 0.1f * speck);
            var seam = kerb ? 0 : Line(joint, 0.022f); var crack = Crack(u, v, 19, s + 12, 0.05f) * (Unit(id, 8) < 0.5f ? 1 : 0);
            c *= (1 - 0.55f * seam) * (1 - 0.55f * crack); h = 0.72f + 0.12f * (Unit(id, 16) - 0.5f) - 0.28f * MathF.Max(seam, crack);
            c *= 1 - 0.5f * Smooth(0.04f, 0, near - Road);
            gone = MathF.Max(Unit(id, 4) < 0.16f && !kerb ? 1 : 0, Smooth(0.60f, 0.63f, broken));
        }
        else
        {
            var (joint, id) = Slabs(x, y, 0.875f, Pavement, s + 13);                    // a fallen building's floor, its tiles half gone
            var tile = (id & 1) == 0 ? Rgb(0.47f, 0.44f, 0.40f) : Rgb(0.37f, 0.345f, 0.32f);
            c = tile * (0.78f + 0.3f * grime + 0.1f * speck);
            var seam = Line(joint, 0.02f); var crack = Crack(u, v, 9, s + 14, 0.045f);
            c *= (1 - 0.5f * seam) * (1 - 0.6f * crack); h = 0.68f + 0.08f * (Unit(id, 8) - 0.5f) - 0.25f * MathF.Max(seam, crack);
            gone = Smooth(0.47f, 0.51f, broken + 0.16f * (Fbm(u, v, 18, 3, s + 15) - 0.5f) + 0.06f * (Unit(id, 16) - 0.5f));
        }
        c = Mix(c, earth, gone); h = Lerp(h, 0.24f + 0.08f * speck, gone);
        var weed = Smooth(0.64f, 0.74f, Fbm(u, v, 16, 3, s + 16)) * gone;
        c = Mix(c, Rgb(0.27f, 0.29f, 0.15f) * (0.7f + 0.6f * speck), weed * 0.8f);
        var strewn = 0.008f + 0.34f * gone * Smooth(0.4f, 0.7f, Fbm(u, v, 9, 3, s + 17)) + 0.04f * Smooth(0.45f, 0.6f, broken);
        var brick = 0.8f * Smooth(0.56f, 0.66f, Fbm(u, v, 5, 2, s + 18));
        var (mask, stone, top) = Rubble(u, v, strewn, s + 19, Mix(Rgb(0.50f, 0.475f, 0.43f), Rgb(0.42f, 0.28f, 0.22f), brick), Mix(Rgb(0.34f, 0.32f, 0.29f), Rgb(0.29f, 0.19f, 0.155f), brick));
        c = Mix(c, stone, mask); h = Lerp(h, top, mask);
        var (f1, _, spot) = Cells(u, v, 3, s + 20);                                     // shell strikes: scorched, their middles blown out
        var burn = (spot & 3) == 0 ? Smooth(0.36f, 0.02f, f1 + 0.14f * (Fbm(u, v, 18, 3, s + 21) - 0.5f)) : 0;
        c = Mix(c, Rgb(0.08f, 0.07f, 0.065f), burn * 0.75f); h -= 0.2f * burn * burn;
        return (c, Math.Clamp(h, 0, 1));
    }

    public static (Vector3, float) MedievalCity(float u, float v)
    {
        const int s = 1000;
        float x = From(u, StreetU), y = From(v, StreetV);
        var rag = (Fbm(u, v, 9, 3, s + 1) - 0.5f) * 0.8f;
        float ax = MathF.Abs(x), ay = MathF.Abs(y), near = MathF.Min(ax, ay) + rag;
        var speck = Grain(u, v, 1024, s + 2); var damp = Fbm(u, v, 4, 4, s + 3);
        var mud = Mix(Rgb(0.25f, 0.19f, 0.13f), Rgb(0.40f, 0.32f, 0.22f), Fbm(u, v, 10, 4, s + 4)) * (0.8f + 0.34f * speck);
        var straw = Smooth(0.72f, 0.82f, Gradient(u, v, 28, 150, s + 5) * 0.5f + 0.5f) * Smooth(0.5f, 0.65f, Fbm(u, v, 5, 3, s + 6));
        mud = Mix(mud, Rgb(0.58f, 0.48f, 0.27f), straw * 0.75f);
        var mudH = 0.26f + 0.12f * Fbm(u, v, 30, 3, s + 7) + 0.1f * straw;
        Vector3 c; float h, bare;                                                       // bare: how far the stones are lost under the mud
        if (near < 1.95f)
        {
            var (f1, f2, id) = Cells(u, v, 40, s + 8, 0.6f);                            // cobbles, about 0.3" each
            var tone = Mix(Rgb(0.33f, 0.325f, 0.32f), Rgb(0.53f, 0.50f, 0.45f), Unit(id));
            if (Unit(id, 8) < 0.12f) tone = Rgb(0.44f, 0.34f, 0.27f);
            var dome = Smooth(0.0f, 0.42f, f2 - f1);
            c = Mix(mud * 0.55f, tone * (0.68f + 0.45f * dome) * (0.92f + 0.14f * speck), Smooth(0.05f, 0.16f, f2 - f1)); h = 0.3f + 0.5f * dome;
            var gutter = Smooth(0.13f, 0.05f, MathF.Abs(MathF.Min(ax, ay) + 0.1f * (Fbm(u, v, 12, 2, s + 9) - 0.5f))) * Smooth(0.2f, 0.7f, MathF.Max(ax, ay));   // the drain down the street's middle
            c = Mix(c, Rgb(0.15f, 0.13f, 0.10f), gutter * 0.45f); h -= 0.12f * gutter;
            bare = Smooth(0.62f, 0.70f, damp);
            bare = MathF.Max(bare, Smooth(1.70f, 1.92f, near + 0.25f * (Unit(id, 16) - 0.5f)));   // the outer stones go one by one under the mud
        }
        else
        {
            var (f1, f2, id) = Cells(u, v, 15, s + 10, 0.75f);                          // the yards: worn flags sunk in earth
            var edge = f2 - f1 + 0.05f * (Fbm(u, v, 40, 2, s + 11) - 0.5f);
            var tone = Mix(Rgb(0.42f, 0.39f, 0.34f), Rgb(0.57f, 0.53f, 0.45f), Unit(id)) * (0.78f + 0.32f * Fbm(u, v, 26, 3, s + 12));
            c = Mix(mud * 0.7f, tone * (0.92f + 0.14f * speck), Smooth(0.05f, 0.09f, edge)); h = Lerp(0.25f, 0.66f + 0.1f * Unit(id, 8), Smooth(0.04f, 0.12f, edge));
            var moss = Smooth(0.14f, 0.04f, edge) * Smooth(0.45f, 0.62f, Fbm(u, v, 7, 3, s + 13));
            c = Mix(c, Rgb(0.25f, 0.30f, 0.12f) * (0.75f + 0.5f * speck), moss * 0.85f);
            bare = MathF.Max(Smooth(2.12f, 1.98f, near), MathF.Max(Smooth(0.50f, 0.58f, damp + 0.08f * (Unit(id, 16) - 0.5f)), Unit(id, 4) < 0.18f ? 1 : 0));
        }
        c = Mix(c, mud, bare * 0.93f); h = Lerp(h, mudH, bare);
        var wet = Smooth(0.72f, 0.80f, damp); c *= 1 - 0.3f * wet;
        return (c, Math.Clamp(h, 0, 1));
    }

    public static (Vector3, float) Industrial(float u, float v)
    {
        const int s = 1100;
        float x = From(u, StreetU), y = From(v, StreetV);
        var side = x < 0 ? -1 : 1;                                                      // a plate is the same kind in both copies: (x, y) and (−x, −y)
        var (joint, id) = Slabs(x * side, y * side, 3, 0, s + 1);                       // 3" plates, their joints on the turn's fixed lines
        var speck = Grain(u, v, 1024, s + 2); var grime = Fbm(u, v, 28, 3, s + 3); var oil = Smooth(0.6f, 0.78f, Fbm(u, v, 4, 4, s + 4));
        var kind = Unit(id); Vector3 c; float h;
        float lx = MathF.Abs(x) % 3 - 1.5f, ly = MathF.Abs(y) % 3 - 1.5f;                // from the plate's middle
        if (kind < 0.5f)
        {
            float p = (x + y) * 5.2f, q = (x - y) * 5.2f; var odd = ((int)MathF.Floor(p) + (int)MathF.Floor(q) & 1) == 0;   // tread plate
            float fp = p - MathF.Floor(p) - 0.5f, fq = q - MathF.Floor(q) - 0.5f; var (along, across) = odd ? (fp, fq) : (fq, fp);
            var lug = Smooth(1, 0.7f, along * along / 0.13f + across * across / 0.013f);
            c = Rgb(0.33f, 0.33f, 0.325f) * (0.85f + 0.2f * grime) * (0.88f + 0.4f * lug); h = 0.5f + 0.2f * lug;
        }
        else
        {
            c = Mix(Rgb(0.34f, 0.335f, 0.32f), Rgb(0.42f, 0.41f, 0.39f), Unit(id, 8)) * (0.84f + 0.24f * grime) * (speck < 0.06f ? 0.75f : 1);
            var crack = Crack(u, v, 6, s + 5, 0.03f) * (Unit(id, 16) < 0.35f ? 1 : 0); c *= 1 - 0.55f * crack; h = 0.58f - 0.2f * crack;
        }
        var bolt = Vector2.Distance(new(1.5f - MathF.Abs(lx), 1.5f - MathF.Abs(ly)), new(0.2f, 0.2f));
        if (bolt < 0.07f) { c = Rgb(0.42f, 0.40f, 0.37f) * (0.7f + 0.5f * Smooth(0.07f, 0.02f, bolt)); h = 0.78f; }
        else c *= 1 - 0.4f * Smooth(0.13f, 0.07f, bolt);
        var lane = MathF.Abs(MathF.Abs(x) - 6);                                         // a line of hazard paint every 12"
        if (lane < 0.2f)
        {
            var stripe = (y * side + MathF.Abs(x)) / 0.5f; stripe -= MathF.Floor(stripe);
            var worn = Smooth(0.36f, 0.5f, Fbm(u, v, 34, 3, s + 6) + 0.2f * (Fbm(u, v, 5, 2, s + 7) - 0.4f));
            c = Mix(c, (stripe < 0.5f ? Rgb(0.66f, 0.50f, 0.13f) : Rgb(0.10f, 0.10f, 0.10f)) * (0.85f + 0.25f * grime), worn * 0.9f * Smooth(0.2f, 0.18f, lane));
        }
        var rim = Smooth(0.3f, 0, joint);
        var rust = Smooth(0.56f, 0.74f, Fbm(u, v, 14, 4, s + 8) + 0.16f * rim) * (kind < 0.5f ? 1 : 0.25f);
        c = Mix(c, Mix(Rgb(0.28f, 0.15f, 0.09f), Rgb(0.44f, 0.25f, 0.14f), speck), rust * 0.5f);
        var seam = Line(joint, 0.028f); c *= 1 - 0.7f * seam; h = Lerp(h, 0.1f, seam);
        return (c * (1 - 0.26f * oil), h);
    }
}
