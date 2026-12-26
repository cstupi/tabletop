using System.Globalization;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>The combat log's headers and change words (combat-log spec → The log).</summary>
public static partial class CombatLog
{
    /// <summary>
    /// What a step did to the table: models wounded, models removed (wounded to the shelf), a unit that left the table unwounded fled,
    /// each condition set or cleared (a unit other than actor, or a model's unit, named first), each grant (`{unit} gets {entry}`).
    /// Outside an action a deployment and an objective's control also read, in LogText's words.
    /// </summary>
    static IEnumerable<string> ChangeLines(IReadOnlyList<StateChange> changes, Names n, bool outside, Guid? actor, Func<Guid, int>? before = null) =>
        ChangeEntries(changes, n, outside, actor, before).Select(x => x.Text);

    /// <summary>ChangeLines with what the detailed log draws for each (detailed-log spec → Wounds): a wounded line lists each model with the
    /// wounds the step put on it, a removed line each model removed; any other line draws as it reads. Before: a model's wounds ahead of the
    /// step (WoundsBefore); a model the step left at those wounds (a wound Regeneration ignored) is not wounded, and one it left with fewer is restored
    /// (back from the shelf) or healed. A condition names its unit
    /// unless it is actor's (null: always).</summary>
    static IEnumerable<(string Text, IReadOnlyList<string>? Worked)> ChangeEntries(IReadOnlyList<StateChange> changes, Names n, bool outside, Guid? actor,
        Func<Guid, int>? before = null, Func<Guid, (int Left, int Of)?>? left = null)
    {
        var shelved = changes.OfType<ModelsMoved>().SelectMany(m => m.Moves).Where(m => m.To is OnShelf).Select(m => m.ModelId).ToHashSet();
        var woundedIds = changes.OfType<WoundsSet>().Select(w => w.ModelId).ToHashSet();
        var lastWounds = new Dictionary<Guid, int>();
        foreach (var w in changes.OfType<WoundsSet>()) lastWounds[w.ModelId] = w.Wounds;
        var returned = changes.OfType<ModelsMoved>().SelectMany(m => m.Moves).Where(m => m is { From: OnShelf, To: OnTable }).Select(m => m.ModelId).ToHashSet();
        int Healed(KeyValuePair<Guid, int> kv) => (before?.Invoke(kv.Key) ?? 0) - kv.Value;
        var changed = lastWounds.Where(kv => !shelved.Contains(kv.Key) && (before is null || Healed(kv) != 0)).ToList();
        var woundedNow = changed.Where(kv => Healed(kv) <= 0).ToList();
        var healedNow = changed.Where(kv => Healed(kv) > 0).ToList();
        // A line per unit: `{unit}: 2 models wounded`, `{unit} lose 3 models · 7 of 10 left` (the count where left gives it); a model of no known unit reads without one.
        string Of(Guid? unit) => unit is { } u ? $"{n.Unit(u)}: " : "";
        foreach (var g in woundedNow.GroupBy(kv => n.UnitOfModel(kv.Key)))
            yield return ($"{Of(g.Key)}{RollWords.Plural(g.Count(), "model")} wounded",
                g.Select(kv => $"{n.Model(kv.Key)} · {RollWords.Plural(kv.Value - (before?.Invoke(kv.Key) ?? 0), "wound")}").ToList());
        foreach (var g in lastWounds.Keys.Where(shelved.Contains).GroupBy(n.UnitOfModel))
            yield return ((g.Key is { } named ? $"{n.Unit(named)} lose {RollWords.Plural(g.Count(), "model")}" : $"{RollWords.Plural(g.Count(), "model")} removed") + (g.Key is { } u && left?.Invoke(u) is { } l ? $" · {l.Left} of {l.Of} left" : ""),
                g.Select(m => $"{n.Model(m)} · removed").ToList());
        foreach (var g in healedNow.Where(kv => returned.Contains(kv.Key)).GroupBy(kv => n.UnitOfModel(kv.Key)))
            yield return ($"{Of(g.Key)}{RollWords.Plural(g.Count(), "model")} restored", g.Select(kv => $"{n.Model(kv.Key)} · restored").ToList());
        foreach (var g in healedNow.Where(kv => !returned.Contains(kv.Key)).GroupBy(kv => n.UnitOfModel(kv.Key)))
            yield return ($"{Of(g.Key)}{RollWords.Plural(g.Sum(Healed), "wound")} healed", g.Select(kv => $"{n.Model(kv.Key)} · {RollWords.Plural(Healed(kv), "wound")} healed").ToList());
        foreach (var line in OtherLines(changes, n, outside, actor, shelved, woundedIds)) yield return (line, null);
    }

    static IEnumerable<string> OtherLines(IReadOnlyList<StateChange> changes, Names n, bool outside, Guid? actor, HashSet<Guid> shelved, HashSet<Guid> woundedIds)
    {
        foreach (var unit in shelved.Where(m => !woundedIds.Contains(m)).Select(m => n.UnitOfModel(m)).OfType<Guid>().Distinct())
            yield return $"{n.Unit(unit)} Fled!";
        foreach (var c in changes.OfType<ConditionSet>().Where(c => Bookkeeping.Shown(c.Condition)))   // not Bookkeeping's: the header's "moved 2\"" already says it
        {
            var unit = c.Subject.Kind == SubjectKind.Unit ? c.Subject.Id : n.UnitOfModel(c.Subject.Id) ?? c.Subject.Id;
            yield return (unit == actor ? "" : $"{n.Unit(unit)} · ") + RollEntry.Capital(c.Condition) + (c.Present ? "" : " cleared");
        }
        foreach (var g in changes.OfType<GrantAdded>()) yield return $"{n.Unit(g.UnitId)} gets {g.Grant.EntryName}";
        foreach (var c in changes.Where(c => c is ObjectiveCarried or ObjectiveDropped)) yield return LogText.RoundChange(c, n);
        if (!outside) yield break;
        foreach (var c in changes)
            if (c is ModelsMoved { Moves: [{ From: OnShelf, To: OnTable }, ..] } or ObjectiveControlSet) yield return Change(c, n);
    }

    /// <summary>LogText's words for a step's change, without the actor: the engine applied it.</summary>
    static string Change(StateChange c, Names n)
    {
        var text = LogText.Describe(new GameEvent(0, null, c, null), n); var engine = n.Participant(null) + " ";
        return text.StartsWith(engine, StringComparison.Ordinal) ? text[engine.Length..] : text;
    }

    /// <summary>One line per unit a player placed from the shelf: `{Team} · {unit} deployed`.</summary>
    static IEnumerable<string> Deployed(ModelsMoved m, Names n) => m.Moves.Select(x => n.UnitOfModel(x.ModelId) ?? x.ModelId).Distinct()
        .Select(u => string.Join(" · ", new[] { n.TeamOfUnit(u) is { } t ? n.Team(t) : null, n.Unit(u) }.OfType<string>()) + " deployed");

    /// <summary>How many of a unit's models are left after each event that takes one of them to the shelf, read ahead of the build in log order:
    /// its models less those that have left the table or a transport for the shelf and not come back; an undo drops what moved after its seq.</summary>
    sealed class Standing
    {
        readonly Dictionary<(long Seq, Guid Unit), (int Left, int Of)> _after = [];

        public (int Left, int Of)? After(long seq, Guid unit) => _after.TryGetValue((seq, unit), out var x) ? x : null;

        public static Standing Of(IReadOnlyList<GameEvent> log, Names n)
        {
            var s = new Standing();
            var history = new List<(long Seq, Guid Model, bool Gone)>(); var gone = new HashSet<Guid>(); var sizes = new Dictionary<Guid, int>();
            void Apply(Guid model, bool left) { if (left) gone.Add(model); else gone.Remove(model); }
            foreach (var e in log)
            {
                if (e.Payload is Undone u)
                {
                    history.RemoveAll(h => h.Seq > u.ToSeq);
                    gone.Clear();
                    foreach (var h in history) Apply(h.Model, h.Gone);
                }
                IEnumerable<ModelRelocation> moves = e.Payload switch
                {
                    StepCompleted step => step.Changes.OfType<ModelsMoved>().SelectMany(m => m.Moves), ModelsMoved m => m.Moves, _ => [],
                };
                var units = new HashSet<Guid>();
                foreach (var m in moves.Where(m => m.From is OnShelf != m.To is OnShelf))
                {
                    Apply(m.ModelId, m.To is OnShelf); history.Add((e.Seq, m.ModelId, m.To is OnShelf));
                    if (m.To is OnShelf && n.UnitOfModel(m.ModelId) is { } unit) units.Add(unit);
                }
                foreach (var unit in units)
                {
                    if (!sizes.TryGetValue(unit, out var size)) sizes[unit] = size = n.ModelsIn(unit);
                    s._after[(e.Seq, unit)] = (size - gone.Count(m => n.UnitOfModel(m) == unit), size);
                }
            }
            return s;
        }
    }

    /// <summary>Each model's wounds ahead of each event that sets them (a step's `WoundsSet`s, a hand edit), read ahead of the build in log
    /// order: an undo drops what was set after its seq, so an event reads the wounds its own timeline gave the model; 0 before any.</summary>
    sealed class WoundsBefore
    {
        readonly Dictionary<(long Seq, Guid Model), int> _before = [];

        public int Before(long seq, Guid model) => _before.GetValueOrDefault((seq, model));

        public static WoundsBefore Of(IReadOnlyList<GameEvent> log)
        {
            var w = new WoundsBefore();
            var history = new List<(long Seq, Guid Model, int Wounds)>(); var now = new Dictionary<Guid, int>();
            foreach (var e in log)
            {
                IEnumerable<WoundsSet> set = e.Payload switch { StepCompleted s => s.Changes.OfType<WoundsSet>(), WoundsSet x => [x], _ => [] };
                if (e.Payload is Undone u)
                {
                    history.RemoveAll(h => h.Seq > u.ToSeq);
                    now = [];
                    foreach (var h in history) now[h.Model] = h.Wounds;
                }
                var list = set.ToList();
                foreach (var x in list) w._before.TryAdd((e.Seq, x.ModelId), now.GetValueOrDefault(x.ModelId));
                foreach (var x in list) { now[x.ModelId] = x.Wounds; history.Add((e.Seq, x.ModelId, x.Wounds)); }
            }
            return w;
        }
    }

    /// <summary>What later steps settle about a roll, read ahead of the build. A judged single die (RollEntry.IsTest) takes the change
    /// words of its frame's later steps up to the frame's finish or the next step with a roll (those steps draw no change line:
    /// Absorbed). A roll-off record's dice belong, in ordinal order, to the teams whose faces so far (live amendments applied) equal
    /// another team's, every team for the first record, the reading the server's roll-off makes; the record after which no team is
    /// tied (else the step's last) takes winner_ordinal.</summary>
    sealed class Aftermath
    {
        readonly Dictionary<Guid, List<string>> _words = [];
        public Dictionary<Guid, IReadOnlyList<string>> Labels { get; } = [];
        public HashSet<long> Absorbed { get; } = [];

        public string? Consequence(Guid roll) => _words.TryGetValue(roll, out var w) && w.Count > 0 ? string.Join(", ", w) : null;

        public static Aftermath Of(IReadOnlyList<GameEvent> log, Dictionary<Guid, SequenceStarted> frames, Func<GameEvent, bool> isDead, Names n,
            ILookup<Guid, (GameEvent Event, bool Dead)> amendments, WoundsBefore wounds)
        {
            var a = new Aftermath();
            var test = new Dictionary<Guid, (Guid Roll, bool Dead)>(); var rollOff = new Dictionary<Guid, (Guid Roll, bool Dead)>();
            var teams = n.Teams;
            foreach (var e in log)
            {
                var dead = isDead(e);
                switch (e.Payload)
                {
                    case SequenceStarted s: test.Remove(s.FrameId); rollOff.Remove(s.FrameId); break;
                    case SequenceFinished f when test.TryGetValue(f.FrameId, out var t) && t.Dead == dead: test.Remove(f.FrameId); break;
                    case SequenceAbandoned f when test.TryGetValue(f.FrameId, out var t) && t.Dead == dead: test.Remove(f.FrameId); break;
                    case StepCompleted step:
                        var started = frames.GetValueOrDefault(step.FrameId);
                        if (step.Rolls.Count > 0) test.Remove(step.FrameId);   // a later roll's changes are its own
                        else if (test.TryGetValue(step.FrameId, out var pending) && pending.Dead == dead
                            && ChangeLines(step.Changes, n, false, started?.Context.ActorUnitId, m => wounds.Before(e.Seq, m)).ToList() is { Count: > 0 } words)
                        {
                            a._words[pending.Roll].AddRange(words); a.Absorbed.Add(e.Seq);
                        }
                        foreach (var r in step.Rolls.Where(r => RollEntry.IsTest(r, started?.Sequence))) { test[step.FrameId] = (r.Id, dead); a._words[r.Id] = []; }
                        if (step.Rolls.Where(r => r.Roll == "roll-off").ToList() is { Count: > 0 } offs) rollOff[step.FrameId] = (a.RollOff(offs, teams, n, amendments), dead);
                        if (step.Values is { } values && values.TryGetValue("winner_ordinal", out var k) && rollOff.TryGetValue(step.FrameId, out var won) && won.Dead == dead
                            && teams.FirstOrDefault(x => x.Ordinal == k) is { } winner)
                            a._words[won.Roll] = [$"{n.Team(winner.Id)} wins"];
                        break;
                }
            }
            return a;
        }

        /// <summary>Labels one roll-off step's records by the teams tied before each; the record the winner goes on.</summary>
        Guid RollOff(List<RollRecord> records, IReadOnlyList<Team> teams, Names n, ILookup<Guid, (GameEvent Event, bool Dead)> amendments)
        {
            var keys = teams.ToDictionary(t => t.Id, _ => new List<int>());
            List<Team> Tied() => teams.Where(t => teams.Any(o => o.Id != t.Id && keys[o.Id].SequenceEqual(keys[t.Id]))).ToList();
            Guid? settled = null;
            foreach (var r in records)
            {
                var tied = Tied();
                var faces = r.Dice.Select(d => d.Raw).ToArray();
                foreach (var (x, _) in amendments[r.Id].Where(x => !x.Dead))
                    foreach (var d in x.Payload is DiceRerolled re ? re.Replaced : ((DiceEdited)x.Payload).Replaced)
                        if (d.Index >= 0 && d.Index < faces.Length) faces[d.Index] = d.New.Raw;
                Labels[r.Id] = faces.Length == tied.Count ? tied.Select(t => n.Team(t.Id)).ToList() : [];
                for (var i = 0; i < Math.Min(tied.Count, faces.Length); i++) keys[tied[i].Id].Add(faces[i]);
                if (settled is null && tied.Count > 0 && Tied().Count == 0) settled = r.Id;
            }
            return settled ?? records[^1].Id;
        }
    }

    /// <summary>An open block: its entries and chain so far, and what its header gathers from the events seen while it is open. A live
    /// block reads only live events; an undone one reads all of its own.</summary>
    sealed class Draft
    {
        readonly SequenceStarted s; readonly bool startDead, nested; readonly Names n; readonly int round;
        /// <summary>The action, and the frame whose picks are its targets: of an activation opened before its action is picked, the declared one's.</summary>
        string word; Guid _frame;
        /// <summary>The inner sequences whose targets are the action's: a placement's (Spawn, Split) is the unit it places, not a target.</summary>
        static readonly HashSet<string> AttackSequences = ["shooting", "attack-sequence", "melee", "charge"];
        readonly List<Guid> _targets = [];
        readonly Dictionary<string, string> _labels = [];
        readonly Dictionary<Guid, double> _moved = [];
        /// <summary>By rule, in the order first taken: each model's jumps by it.</summary>
        readonly List<(string Rule, Dictionary<Guid, double> By)> _jumped = [];
        string? _verb, _chosen;

        /// <summary>Word: the action, or `Cast` for a nested casting frame, whose own targets are not its header's.</summary>
        public Draft(GameEvent start, SequenceStarted s, bool startDead, Names n, int round, string word, bool nested = false)
        {
            Start = start; this.s = s; this.startDead = startDead; this.n = n; this.round = round; this.word = word; this.nested = nested; _frame = s.FrameId;
            if (!nested) Target(s.Context.TargetUnitIds);
        }

        public GameEvent Start { get; }
        public List<LogEntry> Entries { get; } = [];
        public List<string> Chain { get; } = [];
        public Guid? Actor => s.Context.ActorUnitId;
        /// <summary>A casting block's spell once picked, by its label's name (`Hex`), else null.</summary>
        public string? Spell => !nested || _chosen is not { } c ? null : _labels.GetValueOrDefault(c) is { } label ? SpellText.Split(label).Name : SpellText.NameOfOption(c);

        /// <summary>`R{round} · {Team} · {Unit} · {Action}`: the header before its targets and move, what an undo into it names.</summary>
        public string BaseHeader => string.Join(" · ", new[]
            { $"R{round}", Actor is { } a && n.TeamOfUnit(a) is { } t ? n.Team(t) : null, Actor is { } u ? n.Unit(u) : null, word }.OfType<string>());

        public void See(GameEvent e, bool dead)
        {
            if (dead && !startDead) return;
            if (!nested && word == HeaderView.Opening && e.Payload is SequenceStarted declared && HeaderView.Declares(declared.Sequence, declared.Context, Actor))
                (word, _frame) = (declared.Context.Action!, declared.FrameId);
            switch (e.Payload)
            {
                case SequenceStarted inner when inner.FrameId != s.FrameId && (nested || inner.Context.ActorUnitId == Actor && AttackSequences.Contains(inner.Sequence)):
                    Target(inner.Context.TargetUnitIds);
                    if (!nested && inner.Sequence == "shooting") _verb ??= "shoots";   // the server pushes `shooting` with no targets; its children carry them
                    break;
                case StepCompleted step:
                    if (step.FrameId == _frame && step.Answer is SelectedPieces p) Target(p.PieceIds);
                    if (nested && step.FrameId == s.FrameId && step.Answer is Chosen c) _chosen = c.OptionId;
                    if (!nested) Moved(step.Changes);
                    break;
                case AskOpened { Ask: { Legal: Options o } ask } when nested && ask.FrameId == s.FrameId:
                    foreach (var choice in o.Choices) _labels[choice.Id] = choice.Label;
                    break;
            }
        }

        void Target(IEnumerable<Guid> ids) => _targets.AddRange(ids.Where(id => !_targets.Contains(id)).Distinct().ToList());

        /// <summary>Each model's table-to-table distance, summed over the block's moves, what a rule placed it (a jump) apart from what it walked.</summary>
        void Moved(IEnumerable<StateChange> changes)
        {
            foreach (var moved in changes.OfType<ModelsMoved>())
            {
                var into = moved.Rule is { } rule ? ByRule(rule) : _moved;
                foreach (var m in moved.Moves)
                    if ((m.From, m.To) is (OnTable a, OnTable b))
                        into[m.ModelId] = into.GetValueOrDefault(m.ModelId) + a.Placement.Position.Horizontal.DistanceTo(b.Placement.Position.Horizontal);
            }
        }

        Dictionary<Guid, double> ByRule(string rule)
        {
            if (_jumped.FirstOrDefault(j => j.Rule == rule).By is { } known) return known;
            _jumped.Add((rule, []));
            return _jumped[^1].By;
        }

        /// <summary>The farthest any of the actor's models went, to 0.5", as ` · {words} 6"`; nothing for none.</summary>
        string Farthest(string words, Dictionary<Guid, double> by)
        {
            var farthest = by.Where(kv => Actor is null || n.UnitOfModel(kv.Key) == Actor).Select(kv => kv.Value).DefaultIfEmpty(0).Max();
            var inches = Math.Round(farthest * 2, MidpointRounding.AwayFromZero) / 2;
            return inches > 0 ? $" · {words} {inches.ToString("0.#", CultureInfo.InvariantCulture)}\"" : "";
        }

        /// <summary>The header with its targets and the farthest any of the actor's models moved, to 0.5", then the same of each rule's jump, never added to it; brief:
        /// without the round and team.</summary>
        string Header(bool brief = false)
        {
            var targets = _targets.Count == 0 ? "" : $" → {(_verb is { } verb ? verb + " " : "")}{string.Join(", ", _targets.Select(n.Piece))}";
            if (nested) return $"{word}{(_chosen is { } c && _labels.GetValueOrDefault(c) is { } label ? " " + label : "")}{targets}";
            var head = brief ? string.Join(" · ", new[] { Actor is { } unit ? n.Unit(unit) : null, word }.OfType<string>()) : BaseHeader;
            return head + targets + Farthest("moved", _moved) + string.Concat(_jumped.Select(j => Farthest(j.Rule, j.By)));
        }

        public ActivationBlock Close(bool undone) => new(Start.Seq, Start, undone, Header(), Actor, _targets, Entries, Chain, nested, nested && _chosen is { } c ? SpellText.NameOfOption(c) : null, nested && _chosen is { } k && _labels.GetValueOrDefault(k) is { } l ? SpellText.Split(l).Cost : null, nested ? null : Header(brief: true));
    }
}
