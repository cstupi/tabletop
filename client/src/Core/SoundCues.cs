using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>The table's cues (spec 2026-10-24-sound-effects → Cues). Shoot has a variant per weapon group (<see cref="SoundCues.VariantOf"/>); the rest one each.
/// A defence roll is a volley of Block and Wound, a die each; Wipe sounds just after a unit's last model falls.</summary>
public enum Cue { Shoot, Impact, Miss, Melee, Whiff, Block, Wound, CastFriendly, CastEnemy, Fizzle, Move, Wipe }

/// <summary>A cue to play Delay seconds after its batch arrives. Variant picks among a cue's files; Pitch scales its playback rate and
/// VolumeDb its level. Volley: one die's sound of a volley, which plays on the volley voices. What the table's effects
/// (<see cref="BattleEffects"/>) draw on the same clock: Frame, the attack frame a volley's die or a result belongs to; Hit, whether
/// that die hit; Actor and Target, the frame's attacking unit and its first target unit; Wounded and Removed, the models a Wound cue
/// stands for (every wound and removal of its segment).</summary>
public sealed record CueAt(Cue Cue, double Delay, int Variant = 0, double Pitch = 1, double VolumeDb = 0, bool Volley = false)
{
    /// <summary>Plays no sound, only times the table's effects: the shake and fall after a defence volley whose dice already sounded the wounds.</summary>
    public bool Muted { get; init; }
    public Guid? Frame { get; init; }
    public bool Hit { get; init; }
    public Guid? Actor { get; init; }
    public Guid? Target { get; init; }
    public IReadOnlyList<Guid> Wounded { get; init; } = [];
    public IReadOnlyList<Guid> Removed { get; init; } = [];
}

/// <summary>
/// Spec 2026-10-24-sound-effects → Cues: the cues a batch of live events plays, in log order. A `hit` roll under `shooting` is a volley:
/// one shot per die in the weapon's variant (by its name), staggered and semi-overlapping (Volley), then straight after it Impact or Miss
/// by its dice. A `hit` roll under `melee` is a clash: per die in die order a strike (Melee) for a hit and a Whiff for a miss, staggered
/// the same way. A `defense` roll blocks every hit or lets a wound through; a `casting` roll that fails fizzles, and a casting frame's
/// `targets` answer casts at the caster's team or another; a ModelsMoved landing a model on the table is a move; WoundsSet totals that
/// rose, or a model leaving the table for the shelf, are a wound, and a rule's step taking a unit's last model off the table a Wipe.
/// The Wound that WoundsSet and removals add carries the shake and fall, Muted after a defence volley that sounded its wounds (any
/// group's, since a pooled deal-wounds lays every group's wounds after the last group rolls); a
/// Wipe follows it by WipeGap. A volley's result (and the fall after a defence volley) follows its last die by ResultGap. Every cue but a volley's plays at most once
/// between volleys, so each weapon group sounds its own result and a step's many wounds one. Each starts after the one before by that
/// one's Gap (a volley's result by ResultGap, its next group by GroupGap). Wounds on the wire are totals, so this keeps each model's
/// last, as WoundNumbers does. A silent batch (catching up), an empty one (a replay's jump redraws, then raises one) or one with an undo
/// plays nothing and re-reads the totals and the open frames from the projection, so a replay's forward step plays from where it stands.
/// </summary>
public sealed class SoundCues
{
    const string Shooting = "shooting", MeleeSeq = "melee", Casting = "casting";
    readonly Dictionary<Guid, int> _wounds = new();
    readonly List<(Guid Id, string Sequence, SequenceContext Context)> _open = [];

    /// <summary>The owner's cap: a volley's last die sound starts at most this long after its first.</summary>
    public const double MaxVolleySeconds = 5;
    /// <summary>The natural spacing of a volley's dice, kept while the volley fits MaxVolleySeconds.</summary>
    public const double VolleyInterval = 0.095;
    /// <summary>The tightest spacing: past it a volley plays MaxVolleySounds of its dice, spread evenly, instead of crowding closer.</summary>
    public const double MinVolleyInterval = 0.03;
    public static int MaxVolleySounds => (int)Math.Floor(MaxVolleySeconds / MinVolleyInterval + 1e-9) + 1;
    /// <summary>Each die sound moves up to this much off its slot (a quarter of the spacing at most), so the dice keep their order.</summary>
    public const double VolleyJitter = 0.012;
    /// <summary>From a volley's last die sound to the next weapon group's first.</summary>
    public const double GroupGap = 0.15;
    /// <summary>Each die sound's playback rate is within PitchSpread of 1, and its level within VolumeSpreadDb below full.</summary>
    public const double PitchSpread = 0.06, VolumeSpreadDb = 3;

    /// <summary>The spacing of a volley of n die sounds (n already capped at MaxVolleySounds).</summary>
    public static double Interval(int n) => n <= 1 ? 0 : Math.Max(MinVolleyInterval, Math.Min(VolleyInterval, MaxVolleySeconds / (n - 1)));

    /// <summary>From a volley's last die sound to its hit or miss: the result follows the shots at once.</summary>
    public const double ResultGap = 0.12;

    /// <summary>How long after a cue starts the next one in its batch starts: a shot's hit or miss runs straight on into the next weapon
    /// group's volley; a silent cue takes no time, so a wipe sounds with the fall it ends.</summary>
    public static double Gap(Cue cue) => cue switch
    {
        Cue.Impact or Cue.Miss => GroupGap,
        Cue.Wound => WipeGap,
        Cue.CastFriendly or Cue.CastEnemy => 0.5,
        Cue.Shoot or Cue.Melee or Cue.Whiff => 0.45,
        _ => 0.4,
    };

    /// <summary>From a wound to the Wipe of the unit it took the last model of.</summary>
    public const double WipeGap = 0.3;

    /// <summary>The shot variants, by weapon group: the files shoot-1 to shoot-5.</summary>
    public const int Plasma = 0, Ballistic = 1, Las = 2, Heavy = 3, Flame = 4;

    public static int Variants(Cue cue) => cue == Cue.Shoot ? 5 : 1;

    /// <summary>Each weapon group's words, in the order they are tried: a word of the name that starts with one of them.</summary>
    static readonly (int Variant, string[] Words)[] Groups =
    [
        (Plasma, ["plasma", "fusion", "melta", "disintegrat", "psy", "warp", "flux", "graviton"]),
        (Las, ["las", "laser", "beam", "ray", "lance", "gauss", "ion", "particle", "shock", "lightning", "tesla", "arc", "volt"]),
        (Flame, ["flame", "fire", "burn", "incinerat", "inferno", "napalm", "torch", "blaze", "pyre", "scorch"]),
        (Heavy, ["cannon", "launcher", "missile", "rocket", "mortar", "artillery", "howitzer", "grenade", "bomb", "siege", "demolish", "quake"]),
    ];

    /// <summary>A weapon's shot variant, from the words of its name (Plasma Rifle, Lascannon, Heavy Flamer, Missile Launcher), else
    /// Ballistic: the same weapon sounds the same in every game.</summary>
    public static int VariantOf(string weapon)
    {
        var words = System.Text.RegularExpressions.Regex.Split(weapon.ToLowerInvariant(), "[^a-z]+").Where(w => w.Length > 0).ToList();
        foreach (var (variant, starts) in Groups)
            if (words.Any(w => starts.Any(w.StartsWith))) return variant;
        return Ballistic;
    }

    /// <summary>The file a cue's variant plays, in content/sounds without its .wav.</summary>
    public static string File(Cue cue, int variant) => cue switch
    {
        Cue.Shoot => $"shoot-{variant + 1}",
        Cue.CastFriendly => "cast-friendly",
        Cue.CastEnemy => "cast-enemy",
        _ => cue.ToString().ToLowerInvariant(),
    };

    public void Seed(Projection p)
    {
        OnBoard();
        foreach (var m in p.Models.Values) _wounds[m.Id] = m.Wounds;
        foreach (var f in p.Stack) _open.Add((f.Id, f.Sequence, f.Context));
    }

    public void OnBoard() { _wounds.Clear(); _open.Clear(); _chainEnd = double.NegativeInfinity; _woundsSounded = false; }

    /// <summary>When the cue after the last batch's last one may start, on the caller's clock; and whether a defence volley in that run
    /// of batches sounded wounds its fall has not yet spent.</summary>
    double _chainEnd = double.NegativeInfinity; bool _woundsSounded;

    /// <summary>A live batch on the caller's clock (seconds): the server sends each engine batch as its own message, so a shooting's
    /// groups, their blocks and the pooled fall arrive a few milliseconds apart. A batch that arrives while the cues before it still
    /// run follows them, as one batch's next group would (its Delays count from now); one after a pause (a card answered) starts at once.</summary>
    public IReadOnlyList<CueAt> OnBatch(IReadOnlyList<GameEvent> batch, Projection p, bool silent, Names names, double now)
    {
        if (now >= _chainEnd) _woundsSounded = false;
        var cues = Read(batch, p, silent, names);
        if (cues.Count == 0) return cues;
        var offset = Math.Max(0, _chainEnd - now);
        var last = cues[^1];
        _chainEnd = now + offset + last.Delay + (last.Volley ? GroupGap : Gap(last.Cue));
        return offset == 0 ? cues : [.. cues.Select(c => c with { Delay = c.Delay + offset })];
    }

    /// <param name="names">A unit's team, to tell a friendly spell target from an enemy one; a weapon's name, for its shot.</param>
    public IReadOnlyList<CueAt> OnBatch(IReadOnlyList<GameEvent> batch, Projection p, bool silent, Names names)
    {
        _woundsSounded = false;
        return Read(batch, p, silent, names);
    }

    IReadOnlyList<CueAt> Read(IReadOnlyList<GameEvent> batch, Projection p, bool silent, Names names)
    {
        if (silent || batch.Count == 0 || batch.Any(e => e.Payload is Undone)) { Seed(p); return []; }
        var cues = new List<CueAt>(); var segment = 0;
        double Next(bool volley) => cues.Count == 0 ? 0
            : cues[^1].Delay + (cues[^1].Volley ? (volley ? GroupGap : cues[^1].Cue is Cue.Shoot or Cue.Block or Cue.Wound ? ResultGap : Gap(cues[^1].Cue)) : Gap(cues[^1].Cue));
        var wiped = new HashSet<Guid>();
        void Add(Cue c, Guid? frame = null, Guid? wounded = null, Guid? removed = null)
        {
            var at = cues.FindIndex(segment, x => x.Cue == c && !x.Volley);
            if (at < 0)
            {
                var f = frame is { } id ? Frame(id) : null;
                cues.Add(new CueAt(c, Next(false)) { Frame = frame, Actor = f?.Context.ActorUnitId, Target = f?.Context.TargetUnitIds.FirstOrDefault() is { } t && t != Guid.Empty ? t : null,
                    Muted = c == Cue.Wound && _woundsSounded });
                at = cues.Count - 1;
                if (c == Cue.Wound) _woundsSounded = false;   // the fall spends the volley's wounds; a later one sounds
            }
            if (wounded is { } w && !cues[at].Wounded.Contains(w)) cues[at] = cues[at] with { Wounded = [.. cues[at].Wounded, w] };
            if (removed is { } r && !cues[at].Removed.Contains(r)) cues[at] = cues[at] with { Removed = [.. cues[at].Removed, r] };
        }
        void Volley(IReadOnlyList<Cue> dice, IReadOnlyList<bool> hits, Guid frame, int variant)
        {
            var context = Frame(frame)?.Context; var target = context?.TargetUnitIds.FirstOrDefault() is { } t && t != Guid.Empty ? t : (Guid?)null;
            var n = Math.Min(dice.Count, MaxVolleySounds); var interval = Interval(n); var start = Next(true); var id = frame.ToByteArray();
            for (var i = 0; i < n; i++)
            {
                var die = n == dice.Count ? i : (int)((long)i * dice.Count / n);
                double U(uint salt) => Fnv(id, (uint)i * 4 + salt) / (double)uint.MaxValue;
                var jitter = i == 0 ? 0 : (2 * U(1) - 1) * Math.Min(VolleyJitter, interval / 4);
                if (i == n - 1) jitter = -Math.Abs(jitter);   // the last never starts past the cap
                cues.Add(new CueAt(dice[die], start + i * interval + jitter, variant, 1 + (2 * U(2) - 1) * PitchSpread, -VolumeSpreadDb * U(3), Volley: true)
                    { Frame = frame, Hit = hits[die], Actor = context?.ActorUnitId, Target = target });
            }
            segment = cues.Count;
        }
        void Rolled(Guid frame, RollRecord roll)
        {
            var hits = roll.Dice.Count(d => d.Success);
            switch (roll.Roll)
            {
                case "hit" when roll.Dice.Count > 0 && Kind() is { } kind:
                    var each = roll.Dice.Select(d => d.Success).ToList();
                    if (kind.Sequence == MeleeSeq) { Volley(roll.Dice.Select(d => d.Success ? Cue.Melee : Cue.Whiff).ToList(), each, frame, 0); break; }
                    var weapon = Frame(frame)?.Context.WeaponIds is [var first, ..] ? names.Weapon(first) : null;
                    Volley(Enumerable.Repeat(Cue.Shoot, roll.Dice.Count).ToList(), each, frame, weapon is null ? Ballistic : VariantOf(weapon));
                    Add(hits > 0 ? Cue.Impact : Cue.Miss, frame);
                    break;
                case "defense" when roll.Dice.Count > 0:
                    // A die sounds a block when it blocks and sets off no extra wound (`+1 wound`), else a wound: the blocks and the wounds
                    // land together, as the dice tray shows them.
                    var blocks = roll.Dice.Select(d => d.Success && d.Triggered?.Any(t => t.EndsWith(" wound") || t.EndsWith(" wounds")) != true).ToList();
                    Volley(blocks.Select(b => b ? Cue.Block : Cue.Wound).ToList(), blocks, frame, 0);
                    _woundsSounded |= blocks.Contains(false);
                    break;
                case Casting when roll.Dice.Count > 0 && hits == 0: Add(Cue.Fizzle); break;
            }
        }
        foreach (var e in batch)
        {
            switch (e.Payload)
            {
                case SequenceStarted s: _open.Add((s.FrameId, s.Sequence, s.Context)); break;
                case SequenceFinished f: Close(f.FrameId); break;
                case SequenceAbandoned f: Close(f.FrameId); break;
                case StepCompleted step:
                    foreach (var roll in step.Rolls) Rolled(step.FrameId, roll);
                    if (step.Answer is SelectedPieces picked && step.Step == "targets" && Frame(step.FrameId) is { Sequence: Casting } cast
                        && cast.Context.ActorUnitId is { } caster && picked.PieceIds.Count > 0)
                    {
                        var target = p.Models.TryGetValue(picked.PieceIds[0], out var model) ? model.UnitId : picked.PieceIds[0];
                        Add(names.TeamOfUnit(target) is { } t && t == names.TeamOfUnit(caster) ? Cue.CastFriendly : Cue.CastEnemy);
                    }
                    break;
            }
            IReadOnlyList<StateChange> changes = e.Payload switch { StepCompleted s => s.Changes, StateChange c => [c], _ => [] };
            foreach (var change in changes)
            {
                if (change is ModelsMoved moved)
                {
                    if (moved.Moves.Any(m => m.To is OnTable)) Add(Cue.Move);
                    foreach (var m in moved.Moves.Where(m => m.From is OnTable && m.To is OnShelf))
                    {
                        Add(Cue.Wound, removed: m.ModelId);
                        // A rule's step taking a unit's last model off the table wipes it out; a hand move to the shelf is no casualty.
                        if (e.Payload is StepCompleted && p.Models.TryGetValue(m.ModelId, out var gone)
                            && !p.Models.Values.Any(x => x.UnitId == gone.UnitId && x.Location is OnTable) && wiped.Add(gone.UnitId)) Add(Cue.Wipe);
                    }
                }
                else if (change is WoundsSet w)
                {
                    if (w.Wounds > _wounds.GetValueOrDefault(w.ModelId)) Add(Cue.Wound, wounded: w.ModelId);
                    _wounds[w.ModelId] = w.Wounds;
                }
            }
        }
        return cues;
    }

    /// <summary>The innermost open attack frame: shooting or melee, unless a casting or another sequence that deals hits sits inside it.</summary>
    (Guid Id, string Sequence, SequenceContext Context)? Kind()
    {
        for (var i = _open.Count - 1; i >= 0; i--)
            if (_open[i].Sequence is Shooting or MeleeSeq or Casting or "spell-hits" or "rule-hits" or "pick-rule")
                return _open[i].Sequence is Shooting or MeleeSeq ? _open[i] : null;
        return null;
    }

    (Guid Id, string Sequence, SequenceContext Context)? Frame(Guid id) => _open.FindIndex(f => f.Id == id) is var i and >= 0 ? _open[i] : null;

    /// <summary>Pops the frame and everything opened after it.</summary>
    void Close(Guid id) { if (_open.FindIndex(f => f.Id == id) is var i and >= 0) _open.RemoveRange(i, _open.Count - i); }

    /// <summary>FNV-1a over a salt and the bytes: a stable hash (string.GetHashCode differs per process).</summary>
    static uint Fnv(byte[] bytes, uint salt)
    {
        var h = 2166136261u;
        foreach (var b in BitConverter.GetBytes(salt).Concat(bytes)) { h ^= b; h *= 16777619; }
        return h;
    }
}
