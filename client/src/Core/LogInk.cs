using System.Text.RegularExpressions;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>What a stretch of a summary line is drawn as: a unit's name in its team's colour, the words that only qualify (a header's action,
/// a row's profile, `· 7 of 10 left`, the column heads, a zero under Wnds) muted, a test's `passed` and `failed`, what a failure led to and a
/// modifier a rule granted (`Rending AP(+4)`) as a warning, `Round N` in the accent.</summary>
public enum Ink { Plain, Team, Muted, Good, Bad, Warn, Accent }

/// <summary>A run of one ink in a line; Team: the team's ordinal for Ink.Team.</summary>
public readonly record struct InkRun(int Start, int Length, Ink Ink, int Team = 0);

/// <summary>The summary log's colours (summary-log-ledger spec → Colour): the runs of a drawn line that are not plain text. It reads the
/// line LogSheet wrote and the paragraph's entry; it changes no text, so a copy is the sheet's.</summary>
public static partial class LogInk
{
    /// <summary>Units: each unit name to its team's ordinal (Names.UnitTeams), a name two teams share left out.</summary>
    public static IReadOnlyList<InkRun> Of(LogParagraph p, string line, IReadOnlyDictionary<string, int> units)
    {
        var ink = new (Ink Ink, int Team)[line.Length];
        void Paint(int from, int to, Ink k, int team = 0) { for (var i = Math.Max(0, from); i < Math.Min(to, line.Length); i++) ink[i] = (k, team); }
        var tab = line.IndexOf('\t'); var label = tab < 0 ? line.Length : tab;
        switch (p.Entry)
        {
            case ActivationBlock: Paint(0, line.Length, Ink.Muted); break;
            case LineEntry { Event.Payload: RoundStarted }: Paint(0, line.Length, Ink.Accent); break;
            case LineEntry when tab >= 0: Paint(tab, line.Length, Ink.Muted); break;
            case RollEntry when tab >= 0:
                var text = line[..label];
                if (text.Trim() == "Total" || text.Contains(": rolled ", StringComparison.Ordinal)) Paint(0, label, Ink.Muted);
                else if (text.IndexOf(" · ", StringComparison.Ordinal) is >= 0 and var dot)
                {
                    Paint(dot, label, Ink.Muted);
                    for (var at = dot; at < label;)
                    {
                        var end = text.IndexOf(" · ", at + 3, StringComparison.Ordinal) is >= 0 and var next ? next : label;
                        if (text[at..end].Contains("(+", StringComparison.Ordinal)) Paint(at + 3, end, Ink.Warn);
                        at = end;
                    }
                }
                if (line.EndsWith("\t0", StringComparison.Ordinal)) Paint(line.Length - 1, line.Length, Ink.Muted);
                break;
            case RollEntry { InAttack: not null } when StrikeBack().Match(line) is { Success: true } m: Paint(m.Index, line.Length, Ink.Muted); break;
        }
        if (Left().Match(line) is { Success: true } left) Paint(left.Index, line.Length, Ink.Muted);
        foreach (Match m in Passed().Matches(line)) Paint(m.Index, m.Index + m.Length, Ink.Good);
        foreach (Match m in Failed().Matches(line))
        {
            Paint(m.Index, m.Index + m.Length, Ink.Bad);
            if (line.AsSpan(m.Index + m.Length).StartsWith(" → ")) Paint(m.Index + m.Length, line.Length, Ink.Warn);
        }
        foreach (var (name, team) in units.OrderByDescending(u => u.Key.Length))
            for (var at = line.IndexOf(name, StringComparison.Ordinal); at >= 0; at = line.IndexOf(name, at + name.Length, StringComparison.Ordinal))
            {
                var end = at + name.Length;
                if ((at > 0 && char.IsLetterOrDigit(line[at - 1])) || (end < line.Length && char.IsLetterOrDigit(line[end])) || ink[at].Ink == Ink.Team || ink[end - 1].Ink == Ink.Team) continue;
                Paint(at, end, Ink.Team, team);
            }
        var runs = new List<InkRun>();
        for (var i = 0; i < line.Length;)
        {
            var j = i + 1;
            while (j < line.Length && ink[j] == ink[i]) j++;
            if (ink[i].Ink != Ink.Plain) runs.Add(new InkRun(i, j - i, ink[i].Ink, ink[i].Team));
            i = j;
        }
        return runs;
    }

    [GeneratedRegex(@" · strike back$")] private static partial Regex StrikeBack();
    [GeneratedRegex(@" · \d+ of \d+ left$")] private static partial Regex Left();
    [GeneratedRegex(@"\bpassed\b")] private static partial Regex Passed();
    [GeneratedRegex(@"\bfailed\b")] private static partial Regex Failed();
}
