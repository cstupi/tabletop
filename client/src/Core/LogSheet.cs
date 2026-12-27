namespace Tabletop.Client.Core;

/// <summary>One piece of the drawn log: an entry, or an attack's rolls (Entries), as lines of plain text at a depth (two spaces each).
/// Entry is what a click on it picks: the block, the line, the roll, an attack's first roll.</summary>
public sealed record LogParagraph(LogEntry Entry, IReadOnlyList<LogEntry> Entries, int Depth, IReadOnlyList<string> Lines)
{
    public bool Undone => Entry.Undone;

    /// <summary>The lines indented two spaces per depth; an empty line stays empty.</summary>
    public IEnumerable<string> Indented => Lines.Select(l => l.Length == 0 ? l : new string(' ', Depth * 2) + l);
}

/// <summary>
/// The log as plain text (combat-log spec → The log's text; detailed-log spec; summary-log-ledger spec): what both panels draw and what a copy
/// holds, one entry per paragraph. The summary gives a block its Summary header (no round or team), a change line as CombatLog words it, a
/// volley (a unit's attacks at the same targets, one after another) as a ledger (Ledger: a row per weapon profile, tabs before its hits,
/// blocked and wounds), any other roll as `{Label} {target}: rolled {faces}, {result}`. The detailed log gives an attack its weapons, a 1–6
/// table of the faces per roll, a table per reroll and per rule a face set off, the hits, each block's modifiers over its table, and
/// `H: X  W: Y`; any other roll its target, its faces and its result; a change line each model. Words come from CombatLog's entries; no rule
/// is named here.
/// </summary>
public static partial class LogSheet
{
    public static IReadOnlyList<LogParagraph> Of(IReadOnlyList<LogEntry> entries, bool detailed)
    {
        var list = new List<LogParagraph>();
        Add(list, entries, 0, null, detailed);
        return list;
    }

    /// <summary>The paragraphs as one text, a line each.</summary>
    public static string Text(IEnumerable<LogParagraph> paragraphs) => string.Join("\n", paragraphs.SelectMany(p => p.Indented));

    /// <summary>The whole log as plain text: what the panels' Copy puts on the clipboard.</summary>
    public static string Text(IReadOnlyList<LogEntry> entries, bool detailed) => Text(Of(entries, detailed));

    static void Add(List<LogParagraph> into, IReadOnlyList<LogEntry> entries, int depth, Guid? actor, bool detailed)
    {
        // A detailed paragraph of several lines ends with an empty one, so blocks of lines stand apart.
        // The summary keeps an empty line after an activation, ahead of what follows it, so each activation stands apart.
        var gap = false;
        void Para(LogEntry e, IReadOnlyList<LogEntry> group, IReadOnlyList<string> lines)
        {
            into.Add(new LogParagraph(e, group, depth, detailed && lines.Count > 1 ? [.. lines, ""] : gap ? ["", .. lines] : lines));
            gap = false;
        }
        // The targets the block's own unit attacks: one, and its header has named it.
        var aims = entries.OfType<RollEntry>().Where(x => x.InAttack is { Targets.Length: > 0 } t && actor is not null && t.ActorId == actor).Select(x => x.InAttack!.Targets).Distinct().Count();
        string? Head(AttackTag t) =>
            actor is not null && t.ActorId == actor ? (aims <= 1 || t.Targets.Length == 0 ? null : $"→ {t.Targets}")
            : actor is not null && t is { Melee: true, Source: null } ? $"{t.Actor} · strike back" : Who(t);
        // A condition several units of one activation take (both sides of a melee Fatigued) reads once, where the last took it: `A, B · Fatigued`.
        var shared = new Dictionary<LineEntry, (string Text, IReadOnlyList<LogEntry> Lines)?>();
        if (!detailed && depth > 0)
            foreach (var g in entries.OfType<LineEntry>().Where(l => !l.Undone).Select(l => (Line: l, M: ConditionLine().Match(l.Text))).Where(x => x.M.Success).GroupBy(x => x.M.Groups[2].Value).Where(g => g.Count() > 1))
            {
                foreach (var x in g) shared[x.Line] = null;
                shared[g.Last().Line] = ($"{string.Join(", ", g.Select(x => x.M.Groups[1].Value).Distinct())} · {g.Key}", [.. g.Select(x => x.Line)]);
            }
        for (var i = 0; i < entries.Count; i++)
        {
            gap = !detailed && depth == 0 && i > 0 && entries[i - 1] is ActivationBlock;
            switch (entries[i])
            {
                case ActivationBlock b:
                    Para(b, [b], [detailed ? b.Header : depth == 0 && Attacks(b.Entries) && !Reasoned(b.Entries) ? Heads(b.Summary ?? b.Header) : b.Summary ?? b.Header]);
                    Add(into, b.Entries, depth + 1, b.Actor ?? actor, detailed);
                    break;
                case RollEntry r:
                    var group = Run(entries, i); i += group.Count - 1;
                    if (!IsAttack(group)) foreach (var x in group) Para(x, [x], detailed ? RollDetail(x, actor) : Test(x, actor));
                    else if (detailed) Para(r, group, AttackDetail(group));
                    else
                    {
                        // A volley: the attacks that follow of the same unit at the same targets (each weapon is an attack), and the rolls per wound of any of them.
                        var volley = new List<RollEntry>(group); var frames = new HashSet<Guid> { r.InAttack!.Frame }; var who = Who(r.InAttack);
                        while (i + 1 < entries.Count && entries[i + 1] is RollEntry { InAttack: { } tag } next && next.Undone == r.Undone)
                        {
                            var more = Run(entries, i + 1);
                            if (!frames.Contains(tag.Frame) && !(IsAttack(more) && Who(tag) == who)) break;
                            frames.Add(tag.Frame); volley.AddRange(more); i += more.Count;
                        }
                        Para(r, volley, Ledger(volley, Head(r.InAttack)));
                    }
                    break;
                case LineEntry l when shared.TryGetValue(l, out var with):
                    if (with is not null) Para(l, with.Value.Lines, [with.Value.Text]);
                    break;
                case LineEntry l:
                    Para(l, [l], detailed && l.Worked is { } worked ? worked : [!detailed && depth == 1 && i == 0 && Reasoned(entries) && Attacks(entries) ? Heads(l.Text) : l.Text]);
                    break;
            }
        }
    }

    /// <summary>A test its frame gives a reason for (a morale test's `melee`, `wounds`) as two lines: who tests and why, `Looters lose melee`,
    /// then the roll under it, what it led to without the unit's name again: `  Morale Quality 5+: rolled 3, failed → Fled!`. Any other roll its line.</summary>
    static IReadOnlyList<string> Test(RollEntry r, Guid? actor)
    {
        if (!RollEntry.IsTest(r.Record, r.Sequence) || r.Roller is not null || r.Unit is not { } unit || Why(r.Context.Action) is not { } why) return [RollLine(r, actor)];
        return [$"{unit} {why}", "  " + RollLine(r, r.Context.ActorUnitId).Replace($" → {unit} · ", " → ").Replace($" → {unit} ", " → ")];
    }

    static string? Why(string? action) => action switch { "melee" => "lose melee", "wounds" => "at half strength", _ => null };

    /// <summary>`{unit} · {Condition}`: a change line that sets a condition on a unit (CombatLog.OtherLines).</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"^([^·:]+) · ([A-Z][A-Za-z ]*)$")] private static partial System.Text.RegularExpressions.Regex ConditionLine();

    /// <summary>A block, or a block in it, holds an attack: its summary header carries the column heads, or the computer's reason under it.</summary>
    static bool Attacks(IReadOnlyList<LogEntry> entries) => entries.Any(e => e is RollEntry { InAttack: not null, Record.Roll: "hit" or "defense" } || e is ActivationBlock inner && Attacks(inner.Entries));

    /// <summary>A block's entries open with a computer's reason for the activation.</summary>
    static bool Reasoned(IReadOnlyList<LogEntry> entries) => entries is [LineEntry { Event.Payload: Tabletop.Protocol.AskAnswered }, ..];

    static string Heads(string label) => Row(label, LedgerHeads[0], LedgerHeads[1], LedgerHeads[2]);

    static bool PerWound(RollEntry r) => RollWords.PerWound(r.Record.Roll, r.Sequence);
    static bool Defense(RollEntry r) => r.Record.Roll == "defense";

    /// <summary>`{unit} → {targets}`, with ` (Impact)` for hits a rule dealt and ` (melee)` for a melee weapon's.</summary>
    static string Who(AttackTag t) =>
        string.Join(" → ", new[] { t.Actor, t.Targets }.Where(s => s.Length > 0)) + (t.Source is { } s ? $" ({s})" : t.Melee ? " (melee)" : "");

    /// <summary>An attack's totals. Hits: the dice its blocks rolled (every hit that reached them), else the hits its rolls scored with the
    /// extra hits their faces set off, multiplied. Bonus: the hits past the ones rolled. Wounds: the blocks' failures and the extra wounds
    /// their faces set off, times the server's wound multiplier (Deadly; past what a model has left too), less the wounds a roll per wound
    /// ignored. Cover: a block's cover verdict applied.</summary>
    sealed record Totals(int Rolled, int Bonus, int Hits, int Wounds, bool Cover);

    static Totals Sum(IReadOnlyList<RollEntry> group)
    {
        var hitRolls = group.Where(r => !Defense(r) && !PerWound(r)).ToList();
        var blocks = group.Where(Defense).ToList();
        var rolled = hitRolls.Sum(r => r.Successes);
        var multiplier = hitRolls.Select(r => r.HitMultiplier).DefaultIfEmpty(1).Max();
        var hits = blocks.Count > 0 ? blocks.Sum(b => b.Dice.Count) : (rolled + hitRolls.Sum(r => Extra(r.Dice, "hit"))) * multiplier;
        var wounds = blocks.Sum(b => b.Dice.Count(d => !d.Success) + Extra(b.Dice, "wound")) * group[0].InAttack!.WoundMultiplier - group.Where(PerWound).Sum(r => r.Successes);
        return new Totals(rolled, Math.Max(0, hits - rolled), hits, Math.Max(0, wounds), blocks.Any(b => b.Record.Cover is { InCover: true, IgnoredBy: null }));
    }

    /// <summary>The extra things (`hit`, `wound`) the faces set off: `Rule +N things` on each die.</summary>
    static int Extra(IReadOnlyList<DieView> dice, string word) =>
        dice.SelectMany(d => d.Triggered ?? []).Select(RollWords.Parse).Where(t => t.Word == word).Sum(t => t.Amount);

    /// <summary>The rolls from index start on that share its attack (and its undone state); a roll of no attack alone.</summary>
    static List<RollEntry> Run(IReadOnlyList<LogEntry> entries, int start)
    {
        var first = (RollEntry)entries[start]; var run = new List<RollEntry> { first };
        for (var i = start + 1; first.InAttack is { } tag && i < entries.Count && entries[i] is RollEntry next && next.InAttack?.Frame == tag.Frame && next.Undone == first.Undone; i++)
            run.Add(next);
        return run;
    }

    static bool IsAttack(IReadOnlyList<RollEntry> group) => group.Any(x => x.Record.Roll is "hit" or "defense");

    /// <summary>The ledger's column heads, each after a tab on the summary's header of an activation that holds an attack, or on the computer's reason under it.</summary>
    public static readonly IReadOnlyList<string> LedgerHeads = ["Hits", "Blocks", "Wounds"];

    static string Row(string label, object? a, object? b, object? c) => $"{label}\t{a}\t{b}\t{c}";

    sealed class LedgerRow(string key) { public string Key => key; public List<string> Names { get; } = []; public int Hits; public int? Blocked, Wounds; }

    /// <summary>
    /// A volley as a ledger (summary-log-ledger spec), under the column heads its round's line carries: its head when the block's header does
    /// not say who attacks whom (a strike back, another target of several), its rows indented under it, then a row per weapon profile, tab between
    /// its label and its hits, blocked and wounds: `{weapons} · {profile}[ · {granted modifiers}][ · cover]`. A block is a row; blocks of the
    /// same weapons alike in everything else are one row (two Sniper Rifles), each other weapon its own; an attack no block followed reads its hits
    /// alone. Hits: the block's dice. Wounds: its failures and the extra wounds its faces set off, times the attack's wound multiplier. Then a
    /// row per roll per wound, `Regeneration 5+: rolled 6 2, 1 ignored` with `-1` under the wounds, and `Total` when there is more than one row.
    /// </summary>
    static IReadOnlyList<string> Ledger(IReadOnlyList<RollEntry> volley, string? head)
    {
        var rows = new List<LedgerRow>();
        LedgerRow At(AttackTag tag, string key)
        {
            var name = tag.Source ?? tag.Weapons;
            if (rows.FirstOrDefault(x => x.Key == key && x.Names.Contains(name)) is not { } row) { rows.Add(row = new LedgerRow(key)); row.Names.Add(name); }
            return row;
        }
        foreach (var attack in volley.GroupBy(x => x.InAttack!.Frame).Select(g => g.ToList()))
        {
            var tag = attack[0].InAttack!; var blocks = attack.Where(Defense).ToList();
            if (blocks.Count == 0 && attack.Any(x => !PerWound(x))) At(tag, tag.Profile).Hits += Sum(attack).Hits;
            foreach (var b in blocks)
            {
                var mods = b.Record.Modifiers;
                var own = mods.Where(m => m.Via is null && m.Source != "cover" && (tag.Profile.Length == 0 || m.Source != "AP")).Select(RollWords.Modifier);
                var cover = mods.Any(m => m.Source == "cover") || b.Record.Cover is { InCover: true, IgnoredBy: null };
                var key = string.Join(" · ", new[] { tag.Profile, string.Join(", ", own), string.Join(", ", mods.Where(m => m.Via is not null).Select(RollWords.Modifier)), cover ? "cover" : "" }
                    .Where(x => x.Length > 0));
                var row = At(tag, key);
                row.Hits += b.Dice.Count;
                row.Blocked = (row.Blocked ?? 0) + b.Successes;
                row.Wounds = (row.Wounds ?? 0) + (b.Dice.Count(d => !d.Success) + Extra(b.Dice, "wound")) * tag.WoundMultiplier;
            }
        }
        var lines = new List<string>(); var pad = head is null ? "" : "  ";
        if (head is not null) lines.Add(head);
        foreach (var row in rows)
        {
            var label = string.Join(" · ", new[] { string.Join(", ", row.Names), row.Key }.Where(x => x.Length > 0));
            lines.Add(Row(pad + (label.Length == 0 ? "Hits" : label), row.Hits, row.Blocked, row.Wounds));
        }
        var ignores = volley.Where(PerWound).ToList();
        foreach (var r in ignores)
        {
            var what = r.Target.Length == 0 ? r.Label : $"{r.Label} {r.Target}";
            lines.Add(Row($"{pad}{what}: rolled {string.Join(" ", r.Dice.Select(d => d.Raw))}, {r.Successes} ignored"
                + string.Concat(r.Amendments.Where(a => !a.Undone).Select(a => " · " + a.Text)), null, null, $"-{r.Successes}"));
        }
        if (rows.Count + ignores.Count > 1)
            lines.Add(Row(pad + "Total", rows.Sum(x => x.Hits), rows.Sum(x => x.Blocked ?? 0), Math.Max(0, rows.Sum(x => x.Wounds ?? 0) - ignores.Sum(r => r.Successes))));
        return lines;
    }

    /// <summary>The unit ahead of its line, `Blue unit 1 · `: always for a roll its step names a roller for (an attack-start table roll, where
    /// either side may roll), else for a test whose unit is not the block's actor.</summary>
    static string Prefix(RollEntry r, Guid? actor) =>
        RollEntry.IsTest(r.Record, r.Sequence) && r.Unit is { } unit && (r.Roller is not null || r.Context.ActorUnitId != actor) ? $"{unit} · " : "";

    /// <summary>`{Label} {target}: rolled {faces}, {result}`, a table roll `Unpredictable Fighter: rolled 2 → AP(+1)` (a roll its modifiers add to: `Cast Hex: rolled 1 +1 token = 2, needs 4+, failed`) and each live reroll or edit; a roll-off `Roll-off: Team 1 rolled 3 · Team 2 rolled 2, Team 1 wins`.</summary>
    public static string RollLine(RollEntry r, Guid? actor)
    {
        if (r.Sum is { } sum && r.Record.Threshold is { } t)
            return $"{Prefix(r, actor)}{r.Label}: {sum}, needs {t}+{(r.Outcome.Length == 0 ? "" : $", {r.Outcome}")}" + string.Concat(r.Amendments.Where(a => !a.Undone).Select(a => " · " + a.Text));
        var what = r.Target.Length == 0 ? r.Label : $"{r.Label} {r.Target}";
        var faces = Labelled(r) is { } labels
            ? string.Join(" · ", r.Dice.Select((d, i) => $"{labels[i]} rolled {d.Raw}"))
            : $"rolled {string.Join(" ", r.Dice.Select(d => d.Raw))}";
        var outcome = r.Outcome.Length == 0 ? "" : RollWords.Table(r.Record) ? $" → {r.Outcome}" : $", {r.Outcome}";
        return $"{Prefix(r, actor)}{what}: {faces}{outcome}" + string.Concat(r.Amendments.Where(a => !a.Undone).Select(a => " · " + a.Text));
    }

    static IReadOnlyList<string>? Labelled(RollEntry r) => r.DieLabels is { Count: > 0 } labels && labels.Count == r.Dice.Count ? labels : null;
}
