using System.Text;

namespace Tabletop.Client.Core;

/// <summary>How the log panel draws one paragraph: struck (undone), its colour (`#rrggbbaa`, faded or a team's) and its tint (picked), each optional.</summary>
public sealed record ParagraphLook(bool Struck = false, string? Colour = null, string? Tint = null);

/// <summary>
/// LogSheet's paragraphs as one RichTextLabel text, a line each: every non-empty line a link to its paragraph (`[url=i]`, which a click picks),
/// struck, coloured and tinted by its look, `[` written as `[lb]`. The tags draw only: the label's text without them, and so what a selection
/// of it copies, is LogSheet.Text. LineOf: each paragraph's first line, for a scroll to it.
/// </summary>
public static class LogBbcode
{
    public static string Of(IReadOnlyList<LogParagraph> paragraphs, Func<LogParagraph, ParagraphLook> look, out IReadOnlyList<int> lineOf) =>
        Of(paragraphs, look, null, out lineOf);

    /// <summary>Fits: whether a ledger line's label (the text before its first tab, LogSheet.Ledger) ends short of the first tab stop. One
    /// that does not is drawn as two lines, the label over its cells, so the columns hold; the drawn text then has that one line end more.</summary>
    public static string Of(IReadOnlyList<LogParagraph> paragraphs, Func<LogParagraph, ParagraphLook> look, Func<string, bool>? fits, out IReadOnlyList<int> lineOf) =>
        Of(paragraphs, look, fits, null, out lineOf);

    /// <summary>Ink: the coloured runs of a paragraph's line (LogInk, each with its `#rrggbb`), drawn inside the paragraph's own colour.</summary>
    public static string Of(IReadOnlyList<LogParagraph> paragraphs, Func<LogParagraph, ParagraphLook> look, Func<string, bool>? fits,
        Func<LogParagraph, string, IReadOnlyList<(int Start, int Length, string Colour)>>? ink, out IReadOnlyList<int> lineOf)
    {
        var starts = new List<int>(); var sb = new StringBuilder(); var line = 0;
        for (var i = 0; i < paragraphs.Count; i++)
        {
            var p = paragraphs[i]; var l = look(p); starts.Add(line);
            foreach (var (text, whole, at) in p.Indented.SelectMany(t => Split(t, fits).Select((piece, k) => (piece, t, k == 0 ? 0 : t.Length - piece.Length))))
            {
                if (line++ > 0) sb.Append('\n');
                if (text.Length == 0) continue;
                var words = Inked(text, at, ink?.Invoke(p, whole));
                if (l.Struck) words = $"[s]{words}[/s]";
                if (l.Colour is { } c) words = $"[color={c}]{words}[/color]";
                if (l.Tint is { } t) words = $"[bgcolor={t}]{words}[/bgcolor]";
                sb.Append($"[url={i}]{words}[/url]");
            }
        }
        lineOf = starts;
        return sb.ToString();
    }

    /// <summary>A drawn piece of a line (from `at` in it) with its runs coloured and `[` written as `[lb]`.</summary>
    static string Inked(string text, int at, IReadOnlyList<(int Start, int Length, string Colour)>? runs)
    {
        static string Esc(string s) => s.Replace("[", "[lb]");
        if (runs is null || runs.Count == 0) return Esc(text);
        var sb = new StringBuilder(); var i = 0;
        foreach (var (start, length, colour) in runs.OrderBy(r => r.Start))
        {
            var from = Math.Max(start - at, i); var to = Math.Min(start + length - at, text.Length);
            if (to <= from) continue;
            sb.Append(Esc(text[i..from])).Append($"[color={colour}]").Append(Esc(text[from..to])).Append("[/color]");
            i = to;
        }
        return sb.Append(Esc(text[i..])).ToString();
    }

    static IEnumerable<string> Split(string line, Func<string, bool>? fits) =>
        fits is not null && line.IndexOf('\t') is > 0 and var tab && !fits(line[..tab]) ? [line[..tab], line[tab..]] : [line];

    /// <summary>The text the tags draw: every tag dropped, `[lb]` read as `[`.</summary>
    public static string Plain(string bbcode) =>
        System.Text.RegularExpressions.Regex.Replace(bbcode, @"\[(?:lb|/?(?:s|url|color|bgcolor)(?:=[^\]]*)?)\]", m => m.Value == "[lb]" ? "[" : "");
}
