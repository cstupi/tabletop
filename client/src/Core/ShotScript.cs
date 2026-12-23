using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>One step of a shot script (spec 2026-12-16-client-shot-script-design.md), with the line it came from.</summary>
public abstract record ScriptStep(int Line);
public sealed record AccountStep(int Line, string Name) : ScriptStep(Line);
public sealed record GameStep(int Line, Guid Id) : ScriptStep(Line);
public sealed record WindowStep(int Line, int Width, int Height) : ScriptStep(Line);
public sealed record FocusUnitStep(int Line, string Unit) : ScriptStep(Line);
public sealed record FocusPointStep(int Line, double X, double Y) : ScriptStep(Line);
public sealed record ZoomStep(int Line, double Inches) : ScriptStep(Line);
public sealed record HoverStep(int Line, string Unit) : ScriptStep(Line);
public sealed record ClickStep(int Line, string Unit) : ScriptStep(Line);
public sealed record KeyStep(int Line, string Key) : ScriptStep(Line);
public sealed record PlaceStep(int Line, double X, double Y) : ScriptStep(Line);
/// <summary>The unit picked up by its first model and carried until that model is over the point, then held there.</summary>
public sealed record DragStep(int Line, string Unit, double X, double Y) : ScriptStep(Line);
/// <summary>The held unit let go where it is.</summary>
public sealed record DropStep(int Line) : ScriptStep(Line);
public sealed record WaitStep(int Line, double Seconds) : ScriptStep(Line);
/// <summary>A picture of the window as <c>Name.png</c>; with <c>Around</c>, also a <c>Width</c>×<c>Height</c> crop centred on that unit.</summary>
public sealed record ShotStep(int Line, string Name, string? Around = null, int Width = 0, int Height = 0) : ScriptStep(Line);

/// <summary>A parsed script: its steps, or every error with its line (then no steps run).</summary>
public sealed record ParsedScript(IReadOnlyList<ScriptStep> Steps, IReadOnlyList<string> Errors)
{
    public bool Ok => Errors.Count == 0;
}

/// <summary>Spec → The script: one step a line, <c>#</c> comments, blank lines skipped; <c>account</c> first, then <c>game</c>, once each.</summary>
public static class ShotScript
{
    static readonly Regex Size = new(@"^(\d{1,5})x(\d{1,5})$", RegexOptions.CultureInvariant);
    static readonly Regex FileName = new(@"^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.CultureInvariant);

    /// <summary>A token of a line: its text, and whether it was in double quotes (a unit's name).</summary>
    readonly record struct Token(string Text, bool Quoted);

    public static ParsedScript Parse(string text)
    {
        var steps = new List<ScriptStep>(); var errors = new List<string>();
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = i + 1;
            if (Tokens(lines[i]) is not { } tokens) { errors.Add($"line {line}: a quote is not closed"); continue; }
            if (tokens.Count == 0) continue;
            try { steps.Add(Step(line, tokens)); }
            catch (FormatException e) { errors.Add($"line {line}: {e.Message}"); }
        }
        var accounts = steps.OfType<AccountStep>().ToList(); var games = steps.OfType<GameStep>().ToList();
        if (accounts.Count != 1 || steps.Count == 0 || steps[0] is not AccountStep) errors.Add("the script starts with one `account <name>` line");
        if (games.Count != 1 || steps.Count < 2 || steps[1] is not GameStep) errors.Add("`game <id>` comes once, right after `account`");
        return errors.Count == 0 ? new(steps, []) : new([], errors);
    }

    static ScriptStep Step(int line, IReadOnlyList<Token> t)
    {
        var args = t.Skip(1).ToList();
        switch (t[0].Text)
        {
            case "account": return new AccountStep(line, Word(args, "account <name>"));
            case "game": return Guid.TryParse(One(args, "game <id>").Text, out var id) ? new GameStep(line, id) : throw new FormatException("`game` takes a game id");
            case "window": { var (w, h) = SizeOf(One(args, "window <w>x<h>").Text); return new WindowStep(line, w, h); }
            case "focus":
                return args is [{ Quoted: true } u] ? new FocusUnitStep(line, u.Text)
                    : args is [{ Quoted: false } x, { Quoted: false } y] ? new FocusPointStep(line, Number(x.Text), Number(y.Text))
                    : throw new FormatException("`focus` takes a \"unit\" or a point <x> <y>");
            case "zoom": return new ZoomStep(line, Positive(One(args, "zoom <inches>").Text));
            case "hover": return new HoverStep(line, UnitOf(args, "hover \"<unit>\""));
            case "click": return new ClickStep(line, UnitOf(args, "click \"<unit>\""));
            case "key": return new KeyStep(line, Word(args, "key <key>"));
            case "place": return args is [{ Quoted: false } px, { Quoted: false } py] ? new PlaceStep(line, Number(px.Text), Number(py.Text)) : throw new FormatException("`place` takes a point <x> <y>");
            case "drag": return args is [{ Quoted: true } held, { Quoted: false } dx, { Quoted: false } dy] ? new DragStep(line, held.Text, Number(dx.Text), Number(dy.Text)) : throw new FormatException("`drag` takes a \"unit\" and a point <x> <y>");
            case "drop": return args.Count == 0 ? new DropStep(line) : throw new FormatException("`drop` takes nothing");
            case "wait": return new WaitStep(line, Positive(One(args, "wait <seconds>").Text));
            case "shot":
                if (args.Count == 0 || args[0].Quoted || !FileName.IsMatch(args[0].Text)) throw new FormatException("`shot` takes a name of letters, digits, '.', '-' and '_'");
                if (args.Count == 1) return new ShotStep(line, args[0].Text);
                if (args is [_, { Text: "around", Quoted: false }, { Quoted: true } unit, { Quoted: false } size])
                {
                    var (w, h) = SizeOf(size.Text);
                    return new ShotStep(line, args[0].Text, unit.Text, w, h);
                }
                throw new FormatException("`shot <name>` or `shot <name> around \"<unit>\" <w>x<h>`");
            default: throw new FormatException($"no step `{t[0].Text}`");
        }
    }

    static Token One(IReadOnlyList<Token> args, string form) => args is [{ Quoted: false } a] ? a : throw new FormatException($"`{form}`");
    static string Word(IReadOnlyList<Token> args, string form) => args is [var a] && a.Text.Length > 0 ? a.Text : throw new FormatException($"`{form}`");
    static string UnitOf(IReadOnlyList<Token> args, string form) => args is [{ Quoted: true } a] && a.Text.Length > 0 ? a.Text : throw new FormatException($"`{form}`");

    static double Number(string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : throw new FormatException($"`{s}` is not a number");
    static double Positive(string s) => Number(s) is > 0 and var v ? v : throw new FormatException($"`{s}` is not above zero");
    static (int W, int H) SizeOf(string s) =>
        Size.Match(s) is { Success: true } m && int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) is > 0 and var w && int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) is > 0 and var h
            ? (w, h) : throw new FormatException($"`{s}` is not a size <w>x<h>");

    /// <summary>A line's tokens up to a <c>#</c> outside quotes; null when a quote is not closed.</summary>
    static List<Token>? Tokens(string line)
    {
        var tokens = new List<Token>(); var current = new StringBuilder(); var quoted = false; var inToken = false;
        foreach (var c in line)
        {
            if (quoted) { if (c == '"') { tokens.Add(new(current.ToString(), true)); current.Clear(); quoted = false; inToken = false; } else current.Append(c); continue; }
            if (c == '#') break;
            if (c == '"') { if (inToken) { tokens.Add(new(current.ToString(), false)); current.Clear(); } quoted = true; inToken = false; continue; }
            if (char.IsWhiteSpace(c)) { if (inToken) { tokens.Add(new(current.ToString(), false)); current.Clear(); inToken = false; } continue; }
            current.Append(c); inToken = true;
        }
        if (quoted) return null;
        if (inToken) tokens.Add(new(current.ToString(), false));
        return tokens;
    }

    /// <summary>The unit with this roster name; an error when none has it, or when several do (naming their teams).</summary>
    public static (Guid? Unit, string? Error) FindUnit(Projection p, GameInfo game, string name)
    {
        var found = p.Units.Values.Where(u => u.Definition.Name == name).ToList();
        if (found.Count == 1) return (found[0].Id, null);
        if (found.Count == 0) return (null, $"no unit named \"{name}\"");
        var names = new Names(game, p);
        var teams = found.Select(u => names.TeamOfUnit(u.Id) is { } t ? names.Team(t) : "no team").Distinct();
        return (null, $"{found.Count} units are named \"{name}\" ({string.Join(", ", teams)})");
    }
}
