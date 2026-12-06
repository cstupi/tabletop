namespace Tabletop.Sounds;

/// <summary>One shipped sound: its file name, the loudness it is mastered to (the loudest 400 ms window, LUFS), the CC0 recording it is
/// cut from (a download URL, and the file inside it when that is a zip), where the recording is published and by whom, and how the clip is
/// cut (<see cref="Recordings.Cut"/>).</summary>
public sealed record Recording(string Name, double Lufs, string Url, string? Member, string Page, string Author, string Clip);

/// <summary>The table's sounds, each cut from a CC0 recording and mastered to its loudness. Picked by ear in blind rounds against each
/// other and the generated sounds they replaced (spec 2026-10-24-sound-effects → Sounds).</summary>
public static class Recordings
{
    static Recording Free(string name, double lufs, string preview, string author, string clip) =>
        new(name, lufs, $"https://cdn.freesound.org/previews/{preview.Split('_')[0][..^3]}/{preview}-hq.mp3", null,
            $"https://freesound.org/people/{author}/sounds/{preview.Split('_')[0]}/", author, clip);
    static Recording Oga(string name, double lufs, string zip, string member, string page, string author, string clip) =>
        new(name, lufs, $"https://opengameart.org/sites/default/files/{zip}", member, $"https://opengameart.org/content/{page}", author, clip);

    public static IReadOnlyList<Recording> All { get; } =
    [
        Free("shoot-1", -15, "407251_7237186", "pointparkcinema", "lead:1.4:0.7"),
        Free("shoot-2", -15, "396324_7542558", "SuperPhat", "peak:1.0"),
        Free("shoot-3", -16, "466868_8430571", "MikeE63", "peak:1.0"),
        Oga("shoot-4", -13, "sounds.zip", "sounds/shotty.wav", "gunshot-sounds", "tabasco", "peak:1.3"),
        Free("shoot-5", -16, "395038_7487276", "AslakHostaker", "peak:2.0"),
        Free("impact", -14, "435642_7482766", "DylanTheFish", "peak:0.6"),
        Free("miss", -18, "368175_6512973", "Jofae", "peak:0.8"),
        Free("melee", -15, "434896_6090639", "TheBuilder15", "peak:0.7"),
        Free("whiff", -19, "471097_9856191", "spycrah", "peak:0.6"),
        Free("block", -15, "182112_3371145", "PixelsphereStudios", "peak:0.6"),
        Free("wound", -14, "319222_3443504", "worthahep88", "peak:0.6"),
        Oga("cast-friendly", -17, "curemagic.zip", "Cure1.wav", "cure-magic", "someoneman", "peak:1.5"),
        Free("cast-enemy", -16, "455206_6142149", "LilMati", "whole:1.6"),
        Oga("fizzle", -19, "80-CC0-RPG-SFX_0.zip", "spell_01.ogg", "80-cc0-rpg-sfx", "rubberduck", "peak:1.0"),
        Free("move", -21, "429589_3173615", "superfreq", "window:1.0:1.6"),
        Free("wipe", -15, "442288_4774366", "rockittt", "peak:2.5"),
    ];

    /// <summary>
    /// Cuts the clip a recipe names from a decoded recording: `peak:max` the one sound holding the recording's loudest moment (split where
    /// the level stays 40 dB under the peak for 80 ms), trimmed to start where it does and to at most `max` seconds; `whole:max` the
    /// recording trimmed the same way; `window:start:length` that stretch of a long recording (a march), faded in and out; `lead:before:after`
    /// from `before` seconds ahead of the loudest moment to `after` past it (a charge-up and its shot).
    /// </summary>
    public static float[] Cut(float[] x, string recipe)
    {
        var p = recipe.Split(':'); double D(int i) => double.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
        return p[0] switch
        {
            "peak" => Trim(PeakEvent(x), D(1)),
            "whole" => Trim(x, D(1)),
            "window" => Fade(x[Math.Min(x.Length - 1, Samples(D(1)))..Math.Min(x.Length, Samples(D(1) + D(2)))], 0.06, 0.25),
            "lead" => Fade(x[Math.Max(0, PeakAt(x) - Samples(D(1)))..Math.Min(x.Length, PeakAt(x) + Samples(D(2)))], 0.02, 0.15),
            _ => throw new ArgumentException($"unknown clip recipe {recipe}"),
        };
    }

    static int Samples(double seconds) => (int)(seconds * Wav.Rate);
    static float Peak(float[] x) => x.Length == 0 ? 0 : x.Max(Math.Abs);
    static int PeakAt(float[] x) { var top = Peak(x); return Array.FindIndex(x, v => Math.Abs(v) >= top); }

    static float[] PeakEvent(float[] x)
    {
        var thr = Peak(x) * 0.01f; var gap = Samples(0.08); var pk = PeakAt(x);
        int a = pk, e = pk, quiet = 0;
        while (a > 0) { if (Math.Abs(x[a - 1]) > thr) quiet = 0; else if (++quiet > gap) break; a--; }
        a += quiet; quiet = 0;
        while (e < x.Length - 1) { if (Math.Abs(x[e + 1]) > thr) quiet = 0; else if (++quiet > gap) break; e++; }
        return x[Math.Max(0, a - 200)..Math.Min(x.Length, e + Wav.Rate / 10)];
    }

    static float[] Trim(float[] x, double max)
    {
        var thr = Peak(x) * 0.0056f; var a = Array.FindIndex(x, v => Math.Abs(v) > thr); if (a < 0) return x;
        a = Math.Max(0, a - 50); var last = Array.FindLastIndex(x, v => Math.Abs(v) > thr * 0.3f);
        var n = Math.Min(Math.Max(last - a, 1), Samples(max));
        return Fade(x[a..(a + n)], 0, Math.Min(0.08, n / (double)Wav.Rate / 3));
    }

    static float[] Fade(float[] y, double fin, double fout) { Mastering.Fade(y, fin, fout); return y; }
}
