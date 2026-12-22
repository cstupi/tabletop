using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>The attack a roll belongs to (combat-log spec → Attack): the frame whose hits it resolves, who attacks whom, whether it is a
/// melee, the rule that dealt the hits when no weapon did (Impact, a spell, Deathstrike), the weapons, and what the server multiplied each
/// of its wounds by (`wound_multiplier` on its assign steps, or `wound_multiplier_&lt;attack frame&gt;` on a shooting's or strike's pooled assign,
/// Deadly; 1 without). Profile: its weapons' special rules as the army lists them (`AP(1), Rending`), ` / ` between weapons that differ; empty
/// for hits a rule dealt. ActorId: the attacking unit. Rolls of one attack share Frame.</summary>
public sealed record AttackTag(Guid Frame, string Actor, string Targets, bool Melee, string? Source, string Weapons, int WoundMultiplier = 1, string Profile = "", Guid? ActorId = null);

public static partial class CombatLog
{
    /// <summary>
    /// Each frame's parent and sequence, read ahead of the build: a frame started while others are open is a child of the innermost one
    /// still open; a finish or abandonment closes it and any opened inside it, an undo closes those started after its seq. Tag names the
    /// attack of a roll in a frame: the parent of the innermost `resolve-hits` frame at or above it (a block, a roll per wound), else the
    /// frame itself (a hit roll, Impact's roll); a roll in a frame with no hits to resolve, or in the attack frame by a step that pushed no
    /// `resolve-hits` frame (Unpredictable Fighter at melee-start), gets a tag no other roll shares. A pooled assign (a
    /// shooting's or strike's wounds dealt once) names the attack of each roll it made, `ignore_&lt;roll index&gt;_&lt;attack frame&gt;`.
    /// </summary>
    sealed class FrameTree
    {
        readonly Dictionary<Guid, Guid?> _parent = [];
        readonly Dictionary<Guid, SequenceStarted> _started = [];
        readonly Dictionary<Guid, string> _applied = [];   // the latest rule a roll-less step of the frame applied, so far in the build
        readonly Dictionary<Guid, int> _woundMultiplier = [];   // by attack frame, from its assign steps' `wound_multiplier`
        readonly HashSet<(Guid Frame, string Step)> _pushers = [];   // the steps that pushed a `resolve-hits` frame: the last completed in its parent before it

        public static FrameTree Of(IReadOnlyList<GameEvent> log)
        {
            var t = new FrameTree();
            var open = new List<(Guid Frame, long Seq)>();
            var lastStep = new Dictionary<Guid, string>();
            void CloseFrom(int i) { if (i >= 0) open.RemoveRange(i, open.Count - i); }
            foreach (var e in log)
                switch (e.Payload)
                {
                    case SequenceStarted s:
                        if (!t._started.ContainsKey(s.FrameId)) { t._parent[s.FrameId] = open.Count > 0 ? open[^1].Frame : null; t._started[s.FrameId] = s; }
                        if (s.Sequence == "resolve-hits" && open.Count > 0 && lastStep.TryGetValue(open[^1].Frame, out var pusher)) t._pushers.Add((open[^1].Frame, pusher));
                        open.Add((s.FrameId, e.Seq));
                        break;
                    case SequenceFinished f: CloseFrom(open.FindLastIndex(x => x.Frame == f.FrameId)); break;
                    case SequenceAbandoned a: CloseFrom(open.FindLastIndex(x => x.Frame == a.FrameId)); break;
                    case Undone u: CloseFrom(open.FindIndex(x => x.Seq > u.ToSeq)); break;
                    case StepCompleted step:
                        lastStep[step.FrameId] = step.Step;
                        if (step.Values is not { } v) break;
                        if (v.TryGetValue("wound_multiplier", out var times) && times > 1) t._woundMultiplier[t.AttackFrame(step.FrameId)] = times;
                        foreach (var (key, x) in v)
                            if (x > 1 && key.StartsWith(PooledMultiplier, StringComparison.Ordinal) && Guid.TryParseExact(key[PooledMultiplier.Length..], "N", out var attack)) t._woundMultiplier[attack] = x;
                        break;
                }
            return t;
        }

        /// <summary>A roll-less step's first applied rule: the rule that dealt the hits a later block of the frame resolves.</summary>
        public void See(StepCompleted step)
        {
            if (step.Rolls.Count == 0 && step.Applied is [var first, ..]) _applied[step.FrameId] = first;
        }

        IEnumerable<Guid> Up(Guid frame)
        {
            for (Guid? f = frame; f is { } id; f = _parent.GetValueOrDefault(id)) yield return id;
        }

        string? Sequence(Guid frame) => _started.GetValueOrDefault(frame)?.Sequence;

        const string PooledMultiplier = "wound_multiplier_", PooledRoll = "ignore_";

        /// <summary>The attack a pooled assign's roll ignores wounds of: `ignore_&lt;index&gt;_&lt;frame&gt;` for the roll's index in the step.</summary>
        static Guid? PooledAttack(StepCompleted step, RollRecord roll)
        {
            if (step.Values is not { } v) return null;
            var prefix = $"{PooledRoll}{step.Rolls.ToList().FindIndex(r => r.Id == roll.Id)}_";
            foreach (var key in v.Keys)
                if (key.StartsWith(prefix, StringComparison.Ordinal) && Guid.TryParseExact(key[prefix.Length..], "N", out var attack)) return attack;
            return null;
        }

        /// <summary>The parent of the innermost `resolve-hits` frame at or above the frame, else the frame itself.</summary>
        Guid AttackFrame(Guid frame)
        {
            var resolve = Up(frame).Cast<Guid?>().FirstOrDefault(f => Sequence(f!.Value) == "resolve-hits");
            return resolve is { } r && _parent.GetValueOrDefault(r) is { } p ? p : frame;
        }

        static string Profile(SequenceContext c, Names n) => string.Join(" / ", n.WeaponsOf(c.WeaponIds).Select(w => w.Weapon).DistinctBy(w => w.Name)
            .Select(w => string.Join(", ", w.Properties.Select(p => p.Parameter is { } x ? $"{p.Name}({x})" : p.Name))).Where(s => s.Length > 0).Distinct());

        public AttackTag Tag(StepCompleted step, RollRecord roll, SequenceContext rollContext, Names n)
        {
            var frame = PooledAttack(step, roll) is { } pooled && _started.ContainsKey(pooled) ? pooled : AttackFrame(step.FrameId);
            // A rule's own roll in the attack frame by a step that dealt no hits (Unpredictable Fighter at melee-start, beside Impact's roll)
            // is no part of the attack: its tag is its own.
            if (step.FrameId == frame && roll.Roll is not ("hit" or "defense") && _started.ContainsKey(frame) && !_pushers.Contains((frame, step.Step))) frame = roll.Id;
            var c = _started.GetValueOrDefault(frame)?.Context is { ActorUnitId: not null } fc ? fc : rollContext;
            var melee = Up(frame).Any(f => Sequence(f) == "melee");
            var source = Sequence(frame) == "attack-sequence" ? null
                : step.FrameId == frame && roll.Roll is not ("hit" or "defense") && step.Applied is [var own, ..] ? (step.Applied.Contains(roll.Roll) ? roll.Roll : own)   // Heavy Impact's roll, not the Impact it grants
                : _applied.GetValueOrDefault(frame);
            return new AttackTag(frame, c.ActorUnitId is { } a ? n.Unit(a) : "", string.Join(", ", c.TargetUnitIds.Select(n.Unit)), melee, source,
                string.Join(", ", c.WeaponIds.Select(n.Weapon).Distinct()), _woundMultiplier.GetValueOrDefault(frame, 1), source is null ? Profile(c, n) : "", c.ActorUnitId);
        }
    }
}
