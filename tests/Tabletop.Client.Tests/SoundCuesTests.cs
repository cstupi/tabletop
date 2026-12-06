using Tabletop.Client.Core; using Tabletop.Geometry; using Tabletop.Protocol;
namespace Tabletop.Client.Tests;

public class SoundCuesTests
{
    static readonly Guid Squad = TableUx.Squad.Id, Orcs = TableUx.Orcs.Id;
    static readonly Guid A = TableUx.ModelOf(TableUx.Squad), B = TableUx.ModelOf(TableUx.Squad, 1), O = TableUx.ModelOf(TableUx.Orcs);
    static readonly Guid Rifle1 = TableUx.Squad.Models[0].Weapons[0].Id, Rifle2 = TableUx.Squad.Models[1].Weapons[0].Id, Pistol = TableUx.Squad.Models[2].Weapons[0].Id;
    static long _seq;
    static GameEvent Ev(EventPayload p) => new(++_seq, TableUx.P1, p, null);
    static GameEvent Start(Guid frame, string sequence, Guid actor, params Guid[] targets) => Ev(new SequenceStarted(frame, sequence, new SequenceContext(actor, targets, [], "Hold")));
    static GameEvent Group(Guid frame, Guid weapon) => Ev(new SequenceStarted(frame, "attack-sequence", new SequenceContext(Squad, [Orcs], [weapon], "Hold")));
    static GameEvent Step(Guid frame, params StateChange[] changes) => Ev(new StepCompleted(frame, "s", null, [], changes));
    static GameEvent Rolled(Guid frame, string roll, params bool[] successes) =>
        Ev(new StepCompleted(frame, roll, null, [new RollRecord(Guid.CreateVersion7(), roll, 4, [], successes.Select(s => new Die(s ? 5 : 2, s ? 5 : 2, s)).ToList())], []));
    /// <summary>n dice, the first `hits` of them hits.</summary>
    static GameEvent Hits(Guid frame, int n, int hits = 1) => Rolled(frame, "hit", Enumerable.Range(0, n).Select(i => i < hits).ToArray());
    static GameEvent Picked(Guid frame, params Guid[] pieces) => Ev(new StepCompleted(frame, "targets", new SelectedPieces(pieces), [], []));
    static Location At(double x) => new OnTable(new Placement(new Point3(x, 10, 0), new Yaw(0)));
    static ModelRelocation Shelve(Guid model) => new(model, At(10), new OnShelf());
    static ModelRelocation Walk(Guid model) => new(model, At(10), At(14));
    static Guid Id() => Guid.CreateVersion7();

    readonly SoundCues _cues = new();
    readonly Projection _p = TableUx.After(TableUx.Deploy);
    Names N => new(TableUx.Game, _p);
    IReadOnlyList<CueAt> Played(bool silent, params GameEvent[] batch) => _cues.OnBatch(batch, _p, silent, N);
    IReadOnlyList<CueAt> Played(params GameEvent[] batch) => Played(false, batch);
    IReadOnlyList<Cue> Of(bool silent, params GameEvent[] batch) => Played(silent, batch).Select(c => c.Cue).ToList();
    IReadOnlyList<Cue> Of(params GameEvent[] batch) => Of(false, batch);
    static IReadOnlyList<Cue> Squash(IEnumerable<CueAt> cues) => cues.Select(c => c.Cue).Aggregate(new List<Cue>(), (l, c) => { if (l.Count == 0 || l[^1] != c) l.Add(c); return l; });

    /// <summary>A shooting frame with one weapon group open.</summary>
    Guid Shooting(Guid weapon)
    {
        var attack = Id();
        Of(Start(Id(), "shooting", Squad), Group(attack, weapon));
        return attack;
    }

    Guid Melee(Guid striker, Guid target)
    {
        var attack = Id();
        Of(Start(Id(), "melee", striker, target), Start(attack, "attack-sequence", striker, target));
        return attack;
    }

    [Fact]
    public void A_shooting_frame_and_its_groups_starting_are_silent_until_their_dice()
    {
        Assert.Empty(Of(Start(Id(), "shooting", Squad), Group(Id(), Rifle1)));
    }

    [Fact]
    public void A_single_shot_is_one_report_then_its_hit_a_moment_after_for_groups_whose_dice_arrive_later()
    {
        var played = Played(Hits(Shooting(Rifle1), 1));
        Assert.Equal([Cue.Shoot, Cue.Impact], played.Select(c => c.Cue));
        Assert.Equal(0, played[0].Delay);
        Assert.True(played[0].Volley);
        Assert.Equal(SoundCues.ResultAfter, played[1].Delay, 6);
    }

    [Fact]
    public void Ten_shots_are_a_tight_volley_of_ten_staggered_reports_and_the_result_follows_the_last()
    {
        var played = Played(Hits(Shooting(Rifle1), 10, 0));
        var shots = played.Where(c => c.Cue == Cue.Shoot).ToList();
        Assert.Equal(10, shots.Count);
        Assert.All(shots, s => Assert.True(s.Volley));
        Assert.Equal(0, shots[0].Delay);
        foreach (var (a, b) in shots.Zip(shots.Skip(1))) Assert.InRange(b.Delay - a.Delay, SoundCues.ShotInterval(10) / 2, SoundCues.ShotInterval(10) * 1.5);
        Assert.True(shots[^1].Delay <= SoundCues.ShotSeconds);
        Assert.Equal(Cue.Miss, played[^1].Cue);
        Assert.Equal(shots[^1].Delay + SoundCues.ResultGap, played[^1].Delay, 6);
    }

    [Fact]
    public void A_volley_varies_each_shot_a_little_in_time_pitch_and_level()
    {
        var shots = Played(Hits(Shooting(Rifle1), 12)).Where(c => c.Volley).ToList();
        Assert.All(shots, s => { Assert.InRange(s.Pitch, 1 - SoundCues.PitchSpread, 1 + SoundCues.PitchSpread); Assert.InRange(s.VolumeDb, -SoundCues.VolumeSpreadDb, 0); });
        Assert.True(shots.Select(s => s.Pitch).Distinct().Count() > 6);
        Assert.True(shots.Select(s => s.VolumeDb).Distinct().Count() > 6);
        var gaps = shots.Zip(shots.Skip(1), (a, b) => Math.Round(b.Delay - a.Delay, 6)).Distinct().Count();
        Assert.True(gaps > 4, "the spacing is jittered, not machine-even");
    }

    [Fact]
    public void A_volley_is_the_same_every_time_its_frame_is_played()
    {
        var shooting = Id(); var attack = Id();
        GameEvent[] Batch() => [Start(shooting, "shooting", Squad), Group(attack, Rifle1), Hits(attack, 8)];
        var once = new SoundCues().OnBatch(Batch(), _p, false, N); var twice = new SoundCues().OnBatch(Batch(), _p, false, N);
        Assert.Equal(once, twice);
        var other = Played(Hits(Shooting(Rifle1), 8));
        Assert.NotEqual(once.Select(c => c.Pitch), other.Select(c => c.Pitch));
    }

    [Fact]
    public void A_volley_keeps_its_natural_spacing_up_to_five_seconds_then_compresses_then_caps_the_sounds()
    {
        Assert.Equal(5, SoundCues.MaxVolleySeconds);
        double Span(int dice)
        {
            var attack = Id();
            var cues = new SoundCues(); cues.OnBatch([Start(Id(), "melee", Squad, Orcs), Start(attack, "attack-sequence", Squad, Orcs)], _p, false, N);
            var s = cues.OnBatch([Hits(attack, dice)], _p, false, N).Where(c => c.Volley).ToList();
            return s[^1].Delay - s[0].Delay;
        }
        Assert.Equal(SoundCues.VolleyInterval, SoundCues.Interval(10));
        Assert.Equal(SoundCues.VolleyInterval, SoundCues.Interval(53));                  // 52 × 95 ms = 4.94 s
        Assert.Equal(5.0 / 59, SoundCues.Interval(60), 9);                                // compressed to fit
        Assert.InRange(SoundCues.Interval(SoundCues.MaxVolleySounds), SoundCues.MinVolleyInterval, SoundCues.MinVolleyInterval + 0.001);   // the floor, where the count caps
        Assert.Equal(SoundCues.MinVolleyInterval, SoundCues.Interval(1000));
        Assert.InRange(SoundCues.MinVolleyInterval, 0.025, 0.03);
        Assert.InRange(SoundCues.VolleyInterval, 0.07, 0.12);
        Assert.InRange(Span(10), 9 * 0.095 - 0.012, 9 * 0.095);
        Assert.InRange(Span(60), 4.9, 5.0);
        var attack = Shooting(Rifle1);
        var huge = Played(Hits(attack, 500)).Where(c => c.Volley).ToList();
        Assert.Equal(SoundCues.ShotSounds, huge.Count);                                    // a shooting's shots fit ShotSeconds
        Assert.True(huge[^1].Delay - huge[0].Delay <= SoundCues.ShotSeconds);
        Assert.All(huge.Zip(huge.Skip(1)), p => Assert.True(p.Second.Delay > p.First.Delay, "the shots keep their order"));
    }

    [Fact]
    public void A_weapon_sounds_the_same_whichever_frame_fires_it()
    {
        var v1 = Played(Hits(Shooting(Rifle1), 3)).First().Variant;
        var v2 = Played(Hits(Shooting(Rifle2), 3)).First().Variant;   // another model's rifle
        Assert.Equal(SoundCues.VariantOf("Rifle"), v1);
        Assert.Equal(v1, v2);
        Assert.Equal(SoundCues.VariantOf("Pistol"), Played(Hits(Shooting(Pistol), 1)).First().Variant);
    }

    [Fact]
    public void Weapon_groups_fire_together_then_the_hits_and_misses_then_the_blocks_and_wounds()
    {
        var shooting = Id(); var a1 = Id(); var a2 = Id();
        var played = Played(Start(shooting, "shooting", Squad),
            Group(a1, Rifle1), Hits(a1, 4, 2), Rolled(a1, "defense", true, false), Ev(new SequenceFinished(a1)),
            Group(a2, Pistol), Hits(a2, 2, 1), Rolled(a2, "defense", false));
        var shots = played.Where(c => c.Cue == Cue.Shoot).ToList(); var results = played.Where(c => c.Cue is Cue.Impact or Cue.Miss).ToList();
        var defence = played.Where(c => c.Volley && c.Cue is Cue.Block or Cue.Wound).ToList();
        Assert.Equal(6, shots.Count); Assert.Equal(3, defence.Count);
        Assert.Equal(2, shots.Count(s => s.Delay == 0));                                   // both groups' first shots together
        Assert.True(results.Min(r => r.Delay) > shots.Max(s => s.Delay));
        Assert.True(defence.Min(d => d.Delay) > results.Max(r => r.Delay));
        Assert.Equal(results[0].Delay, results[1].Delay, 6);
        Assert.False(results[0].Muted); Assert.True(results[1].Muted);                     // both groups hit: one impact sounds
    }

    [Fact]
    public void A_wiped_unit_yells_after_the_fall_after_the_wounds()
    {
        var shooting = Id(); var a1 = Id(); var deal = Id();
        var gone = TableUx.After(TableUx.Deploy, new ModelsMoved([Shelve(O)]));
        var played = _cues.OnBatch([Start(shooting, "shooting", Squad), Group(a1, Rifle1), Hits(a1, 2, 2), Rolled(a1, "defense", false, false), Ev(new SequenceFinished(a1)),
            Start(deal, "deal-wounds", Squad, Orcs), Step(deal, new WoundsSet(O, 1), new ModelsMoved([Shelve(O)]))], gone, false, new Names(TableUx.Game, gone));
        Assert.Equal([Cue.Shoot, Cue.Impact, Cue.Wound, Cue.Wipe], Squash(played));
        Assert.Equal(played.Single(c => c.Cue == Cue.Wound && !c.Volley).Delay + SoundCues.WipeGap, played[^1].Delay, 6);
    }

    [Fact]
    public void A_pooled_fall_after_every_group_is_muted_when_an_earlier_groups_defense_sounded_its_wounds()
    {
        // Spec 2026-12-05-pooled-wound-allocation: each group rolls to hit and to block, then one deal-wounds lays every group's wounds.
        var shooting = Id(); var a1 = Id(); var a2 = Id(); var deal = Id();
        var played = Played(Start(shooting, "shooting", Squad),
            Group(a1, Rifle1), Hits(a1, 2, 2), Rolled(a1, "defense", false, true), Ev(new SequenceFinished(a1)),
            Group(a2, Pistol), Hits(a2, 2, 2), Rolled(a2, "defense", true, true), Ev(new SequenceFinished(a2)),
            Start(deal, "deal-wounds", Squad, Orcs), Step(deal, new WoundsSet(O, 1)));
        Assert.Equal([Cue.Shoot, Cue.Impact, Cue.Wound, Cue.Block, Cue.Shoot, Cue.Impact, Cue.Block, Cue.Wound], Squash(played));
        Assert.Equal(1, played.Count(c => c.Cue == Cue.Wound && c.Volley));
        Assert.True(played[^1].Muted);                                          // the first group's die already sounded the wound
        Assert.Equal(played.Where(c => c.Volley).Max(c => c.Delay) + SoundCues.ResultGap, played[^1].Delay, 6);   // the fall follows the last die
    }

    IReadOnlyList<CueAt> At(double now, params GameEvent[] batch) => _cues.OnBatch(batch, _p, false, N, now);

    [Fact]
    public void A_batch_arriving_while_the_last_ones_cues_still_play_follows_them_instead_of_starting_over()
    {
        // The server sends each engine batch as its own message: a shooting's groups and their blocks arrive a few milliseconds apart.
        var a1 = Id(); var a2 = Id();
        At(0, Start(Id(), "shooting", Squad), Group(a1, Rifle1));
        var first = At(10, Hits(a1, 4, 2));
        var second = At(10.03, Ev(new SequenceFinished(a1)), Group(a2, Pistol), Hits(a2, 3, 0));
        Assert.Equal(0, first[0].Delay);
        Assert.Equal(0, second[0].Delay);                                                      // the next group fires with the first
        var impact = 10 + first[^1].Delay;
        Assert.True(10.03 + second.Last(c => c.Cue == Cue.Shoot).Delay <= impact - SoundCues.ResultGap + 1e-9);   // squeezed in before the hit
        Assert.Equal(impact, 10.03 + second[^1].Delay, 6);                                     // its miss with the hit
        Assert.Equal(0, At(30, Rolled(a2, "defense", true))[0].Delay);                         // after a pause (a card answered): at once
    }

    [Fact]
    public void A_pooled_fall_in_its_own_batch_right_after_the_dice_is_muted_and_after_a_pause_it_sounds()
    {
        var a1 = Id(); var a2 = Id(); var deal = Id();
        At(0, Start(Id(), "shooting", Squad), Group(a1, Rifle1));
        At(10, Hits(a1, 2, 2)); At(10.01, Rolled(a1, "defense", false, true));
        At(10.02, Ev(new SequenceFinished(a1)), Group(a2, Pistol), Hits(a2, 1, 1)); At(10.03, Rolled(a2, "defense", true));
        var fall = At(10.04, Ev(new SequenceFinished(a2)), Start(deal, "deal-wounds", Squad, Orcs), Step(deal, new WoundsSet(O, 1)));
        Assert.True(fall.Single().Muted);                                                       // the first group's die sounded the wound
        At(20, Hits(a1, 1, 1)); At(20.01, Rolled(a1, "defense", false));
        Assert.False(At(40, Step(deal, new WoundsSet(O, 2))).Single().Muted);                   // picked on the card later: the fall sounds
    }

    [Fact]
    public void Two_groups_whose_dice_come_together_play_back_to_back_with_a_short_gap()
    {
        var a1 = Id(); var a2 = Id();
        var played = Played(Start(Id(), "shooting", Squad), Group(a1, Rifle1), Hits(a1, 3, 0), Group(a2, Pistol), Hits(a2, 3, 0));
        Assert.Equal([Cue.Shoot, Cue.Miss, Cue.Shoot, Cue.Miss], Squash(played));
    }

    [Fact]
    public void A_shooting_hit_roll_plays_an_impact_when_any_die_hits_and_a_miss_when_none_does()
    {
        var attack = Shooting(Rifle1);
        Assert.Equal(Cue.Impact, Of(Rolled(attack, "hit", false, true, false))[^1]);
        Assert.Equal(Cue.Miss, Of(Rolled(attack, "hit", false, false))[^1]);
    }

    [Fact]
    public void A_defense_roll_is_a_volley_of_a_block_per_blocked_die_and_a_wound_per_die_through_landing_together()
    {
        var attack = Shooting(Rifle1); var deal = Id();
        Of(Start(deal, "deal-wounds", Squad, Orcs));
        Assert.Equal([Cue.Block, Cue.Block], Of(Rolled(deal, "defense", true, true)));
        var mixed = Played(Rolled(deal, "defense", true, false, false, true));
        Assert.Equal([Cue.Block, Cue.Wound, Cue.Wound, Cue.Block], mixed.Select(c => c.Cue));
        Assert.All(mixed, c => Assert.True(c.Volley));
        foreach (var (a, b) in mixed.Zip(mixed.Skip(1))) Assert.InRange(b.Delay - a.Delay, 0.07, 0.12);
        Assert.Empty(Of(Rolled(attack, "defense")));                      // no dice, no hits to block
    }

    [Fact]
    public void A_blocked_die_that_sets_off_an_extra_wound_sounds_a_wound()
    {
        var deal = Id();
        Of(Start(deal, "deal-wounds", Squad, Orcs));
        var roll = new RollRecord(Id(), "defense", 4, [], [new Die(5, 5, true, ["+1 wound"]), new Die(6, 6, true)]);
        Assert.Equal([Cue.Wound, Cue.Block], Of(Ev(new StepCompleted(deal, "defense", null, [roll], []))));
    }

    [Fact]
    public void After_a_defense_volley_sounds_the_wounds_the_fall_is_muted_and_follows_at_once()
    {
        var deal = Id();
        Of(Start(deal, "deal-wounds", Squad, Orcs));
        var played = Played(Rolled(deal, "defense", false, true), Step(deal, new WoundsSet(O, 1)));
        Assert.Equal([Cue.Wound, Cue.Block, Cue.Wound], played.Select(c => c.Cue));
        Assert.True(played[^1].Muted);
        Assert.Equal(played[1].Delay + SoundCues.ResultGap, played[^1].Delay, 6);
        Assert.False(Played(Rolled(deal, "defense", true), Step(deal, new WoundsSet(O, 2)))[^1].Muted);   // every die blocked: a wound from elsewhere sounds
        Assert.False(Played(Step(Id(), new WoundsSet(A, 1)))[0].Muted);                                    // no defense roll (a rule's wounds): it sounds
    }

    [Fact]
    public void A_shot_sounds_volley_then_hit_back_to_back_and_its_wound_follows()
    {
        var shooting = Id(); var attack = Id(); var deal = Id();
        var played = Played(Start(shooting, "shooting", Squad), Group(attack, Rifle1), Hits(attack, 2, 2),
            Start(deal, "deal-wounds", Squad, Orcs), Rolled(deal, "defense", false, true), Step(deal, new WoundsSet(O, 1)));
        Assert.Equal([Cue.Shoot, Cue.Impact, Cue.Wound, Cue.Block, Cue.Wound], Squash(played));
        var impact = played.Single(c => c.Cue == Cue.Impact); var first = played.First(c => c.Cue == Cue.Wound);
        Assert.Equal(Math.Max(played.Last(c => c.Cue == Cue.Shoot).Delay + SoundCues.ResultGap, SoundCues.ResultAfter), impact.Delay, 6);
        Assert.Equal(impact.Delay + SoundCues.GroupGap, first.Delay, 6);
        Assert.True(played[^1].Muted);
    }

    [Fact]
    public void A_melee_clash_plays_a_strike_per_hit_and_a_whiff_per_miss_in_die_order_then_the_wound()
    {
        var attack = Melee(Squad, Orcs);
        var played = Played(Rolled(attack, "hit", true, false, true, true, false), Rolled(attack, "defense", false));
        Assert.Equal([Cue.Melee, Cue.Whiff, Cue.Melee, Cue.Melee, Cue.Whiff, Cue.Wound], played.Select(c => c.Cue));
        var dice = played.Take(5).ToList();
        Assert.All(played, d => Assert.True(d.Volley));
        foreach (var (a, b) in dice.Zip(dice.Skip(1))) Assert.InRange(b.Delay - a.Delay, 0.07, 0.12);
        Assert.Equal(dice[^1].Delay + SoundCues.GroupGap, played[^1].Delay, 6);
        Assert.Equal([Cue.Melee, Cue.Block], Squash(Played(Rolled(attack, "hit", true), Rolled(attack, "defense", true))));
    }

    [Fact]
    public void Twenty_melee_dice_stagger_and_a_huge_melee_caps_like_a_volley()
    {
        var attack = Melee(Squad, Orcs);
        var twenty = Played(Hits(attack, 20, 10));
        Assert.Equal(10, twenty.Count(c => c.Cue == Cue.Melee)); Assert.Equal(10, twenty.Count(c => c.Cue == Cue.Whiff));
        Assert.Equal(20, twenty.Select(c => c.Delay).Distinct().Count());
        var huge = Played(Hits(attack, 400, 200));
        Assert.Equal(SoundCues.MaxVolleySounds, huge.Count);
        Assert.InRange(huge.Count(c => c.Cue == Cue.Melee), SoundCues.MaxVolleySounds / 2 - 1, SoundCues.MaxVolleySounds / 2 + 1);   // spread over the dice
        Assert.True(huge[^1].Delay - huge[0].Delay <= SoundCues.MaxVolleySeconds);
    }

    [Fact]
    public void The_strike_back_clashes_in_its_own_turn()
    {
        var melee = Id(); var strike = Id(); var back = Id();
        var played = Played(Start(melee, "melee", Squad, Orcs), Start(strike, "attack-sequence", Squad, Orcs), Hits(strike, 3, 3), Ev(new SequenceFinished(strike)),
            Start(back, "attack-sequence", Orcs, Squad), Hits(back, 2, 0));
        Assert.Equal([Cue.Melee, Cue.Whiff], Squash(played));
        Assert.Equal(played[2].Delay + SoundCues.GroupGap, played[3].Delay, 6);
    }

    [Fact]
    public void A_hit_roll_outside_shooting_and_melee_is_silent_and_a_closed_frame_stops_counting()
    {
        var hits = Id();
        Assert.Empty(Of(Start(hits, "spell-hits", Squad, Orcs), Rolled(hits, "hit", true, true)));
        var shooting = Id(); var attack = Id();
        Of(Start(shooting, "shooting", Squad), Ev(new SequenceFinished(shooting)));
        Assert.Empty(Of(Start(attack, "attack-sequence", Squad, Orcs), Hits(attack, 2)));
    }

    [Fact]
    public void A_spell_on_a_friendly_unit_plays_the_friendly_cast_and_on_an_enemy_the_enemy_cast()
    {
        var cast = Id();
        Assert.Empty(Of(Start(cast, "casting", Squad), Rolled(cast, "casting", true)));
        Assert.Equal([Cue.CastFriendly], Of(Picked(cast, Squad)));
        var hex = Id();
        Of(Start(hex, "casting", Squad), Rolled(hex, "casting", true));
        Assert.Equal([Cue.CastEnemy], Of(Picked(hex, O)));                 // a model-grain spell names the model
    }

    [Fact]
    public void A_spells_hits_follow_its_cast_with_the_block_or_the_wound()
    {
        var cast = Id(); var hits = Id(); var deal = Id();
        Of(Start(cast, "casting", Squad), Rolled(cast, "casting", true));
        var played = Played(Picked(cast, Orcs), Start(hits, "spell-hits", Squad, Orcs), Rolled(hits, "hit", true),
            Start(deal, "deal-wounds", Squad, Orcs), Rolled(deal, "defense", false), Step(deal, new WoundsSet(O, 1)));
        Assert.Equal([Cue.CastEnemy, Cue.Wound, Cue.Wound], played.Select(c => c.Cue));
        Assert.True(played[1].Volley); Assert.True(played[2].Muted);      // the die sounds the wound; the fall after it is silent
    }

    [Fact]
    public void A_failed_cast_fizzles()
    {
        var cast = Id();
        Assert.Equal([Cue.Fizzle], Of(Start(cast, "casting", Squad), Rolled(cast, "casting", false)));
    }

    [Fact]
    public void A_target_answer_outside_a_casting_frame_is_silent()
    {
        var pick = Id();
        Assert.Empty(Of(Start(pick, "pick-rule", Squad), Picked(pick, Orcs)));
    }

    [Fact]
    public void A_move_is_any_model_landing_on_the_table_in_a_step_by_hand_or_from_the_shelf()
    {
        var frame = Id();
        Assert.Equal([Cue.Move], Of(Step(frame, new ModelsMoved([Walk(A)]))));
        Assert.Equal([Cue.Move], Of(Ev(new ModelsMoved([Walk(A)]))));
        Assert.Equal([Cue.Move], Of(Ev(new ModelsMoved([new(A, new OnShelf(), At(14))]))));
        Assert.DoesNotContain(Cue.Move, Of(Step(frame, new ModelsMoved([Shelve(A)]))));
    }

    [Fact]
    public void A_move_then_a_volley_waits_for_the_move()
    {
        var a = Id();
        var played = Played(Step(Id(), new ModelsMoved([Walk(A)])), Start(Id(), "shooting", Squad), Group(a, Rifle1), Hits(a, 1));
        Assert.Equal([Cue.Move, Cue.Shoot, Cue.Impact], played.Select(c => c.Cue));
        Assert.Equal(SoundCues.Gap(Cue.Move), played[1].Delay, 6);
    }

    [Fact]
    public void Wounds_that_rise_or_a_casualty_play_one_wound_per_batch()
    {
        var frame = Id();
        Assert.Equal([Cue.Wound], Of(Step(frame, new WoundsSet(A, 1), new WoundsSet(O, 1))));
        Assert.Equal([Cue.Wound], Of(Step(frame, new WoundsSet(B, 1)), Step(frame, new WoundsSet(A, 2))));
        Assert.Empty(Of(Step(frame, new WoundsSet(A, 2))));           // no more than it already had
        Assert.Empty(Of(Step(frame, new WoundsSet(A, 0))));           // healed
        Assert.Equal([Cue.Wound], Of(Step(frame, new ModelsMoved([Shelve(B)]))));
    }

    [Fact]
    public void A_batch_holds_each_cue_once_in_order_of_first_appearance()
    {
        var frame = Id();
        Assert.Equal([Cue.Move, Cue.Wound], Of(Step(frame, new ModelsMoved([Walk(A)]), new WoundsSet(O, 1)), Step(frame, new ModelsMoved([Walk(B)]), new WoundsSet(O, 2))));
    }

    [Fact]
    public void A_silent_batch_or_an_undo_plays_nothing_and_rereads_the_totals()
    {
        var frame = Id();
        Assert.Empty(Of(true, Step(frame, new WoundsSet(A, 1), new ModelsMoved([Walk(B)]))));
        var after = TableUx.After(TableUx.Deploy, new WoundsSet(A, 1));
        _cues.Seed(after);
        Assert.Empty(_cues.OnBatch([Step(frame, new WoundsSet(A, 1))], after, false, N));
        Assert.Empty(Of(Ev(new Undone(1)), Step(frame, new WoundsSet(B, 1), new ModelsMoved([Walk(A)]))));
    }

    [Fact]
    public void An_empty_batch_after_a_new_board_rereads_the_totals_and_frames()
    {
        // A replay's jump: the board redraws at the new position, then an empty batch; the next step played forward reads from there.
        var shooting = Id(); var attack = Id();
        var at = TableUx.After(TableUx.Deploy, new WoundsSet(A, 1), new SequenceStarted(shooting, "shooting", new SequenceContext(Squad, [], [], "Hold")),
            new SequenceStarted(attack, "attack-sequence", new SequenceContext(Squad, [Orcs], [Rifle1], "Hold")));
        _cues.OnBoard();
        Assert.Empty(_cues.OnBatch([], at, false, new Names(TableUx.Game, at)));
        Assert.Empty(_cues.OnBatch([Step(attack, new WoundsSet(A, 1))], at, false, new Names(TableUx.Game, at)));
        Assert.Equal([Cue.Shoot, Cue.Miss], _cues.OnBatch([Rolled(attack, "hit", false)], at, false, new Names(TableUx.Game, at)).Select(c => c.Cue));
    }

    [Fact]
    public void Frames_open_at_a_reseed_still_read_their_dice()
    {
        var shooting = Id(); var attack = Id();
        var mid = TableUx.After(TableUx.Deploy, new SequenceStarted(shooting, "shooting", new SequenceContext(Squad, [], [], "Hold")),
            new SequenceStarted(attack, "attack-sequence", new SequenceContext(Squad, [Orcs], [Rifle1], "Hold")));
        _cues.Seed(mid);
        Assert.Equal([Cue.Shoot, Cue.Miss], _cues.OnBatch([Rolled(attack, "hit", false)], mid, false, new Names(TableUx.Game, mid)).Select(c => c.Cue));
    }

    [Fact]
    public void A_units_last_model_falling_in_a_step_wipes_it_out_just_after_its_wound()
    {
        var gone = TableUx.After(TableUx.Deploy, new ModelsMoved([Shelve(O)]));
        var played = _cues.OnBatch([Step(Id(), new WoundsSet(O, 1), new ModelsMoved([Shelve(O)]))], gone, false, new Names(TableUx.Game, gone));
        Assert.Equal([Cue.Wound, Cue.Wipe], played.Select(c => c.Cue));
        Assert.Equal(played[0].Delay + SoundCues.WipeGap, played[1].Delay, 6);
    }

    [Fact]
    public void A_casualty_with_models_left_or_a_hand_move_to_the_shelf_is_no_wipe()
    {
        Assert.DoesNotContain(Cue.Wipe, Of(Step(Id(), new ModelsMoved([Shelve(B)]))));      // the squad keeps two
        var gone = TableUx.After(TableUx.Deploy, new ModelsMoved([Shelve(O)]));
        Assert.DoesNotContain(Cue.Wipe, _cues.OnBatch([Ev(new ModelsMoved([Shelve(O)]))], gone, false, new Names(TableUx.Game, gone)).Select(c => c.Cue));
    }

    [Fact]
    public void Every_cue_names_its_files()
    {
        Assert.Equal("shoot-1", SoundCues.File(Cue.Shoot, 0));
        Assert.Equal("shoot-3", SoundCues.File(Cue.Shoot, 2));
        Assert.Equal("cast-friendly", SoundCues.File(Cue.CastFriendly, 0));
        Assert.Equal("wound", SoundCues.File(Cue.Wound, 0));
        Assert.Equal("shoot-5", SoundCues.File(Cue.Shoot, SoundCues.Flame));
        Assert.Equal("wipe", SoundCues.File(Cue.Wipe, 0));
        Assert.Equal("block", SoundCues.File(Cue.Block, 0));
        Assert.Equal(16, Enum.GetValues<Cue>().Sum(SoundCues.Variants));
    }

    [Theory]
    [InlineData("Plasma Rifle", SoundCues.Plasma), InlineData("Fusion Pistol", SoundCues.Plasma), InlineData("Plasma Cannon", SoundCues.Plasma)]
    [InlineData("Lascannon", SoundCues.Las), InlineData("Laser Rifle", SoundCues.Las), InlineData("Gauss Rifle", SoundCues.Las), InlineData("Arc Rifle", SoundCues.Las)]
    [InlineData("Heavy Flamer", SoundCues.Flame), InlineData("Fireballs", SoundCues.Flame), InlineData("Flamethrower", SoundCues.Flame)]
    [InlineData("Missile Launcher", SoundCues.Heavy), InlineData("Autocannon", SoundCues.Ballistic), InlineData("Battle Cannon", SoundCues.Heavy), InlineData("Rocket Pod", SoundCues.Heavy)]
    [InlineData("Rifle", SoundCues.Ballistic), InlineData("Heavy Rifle", SoundCues.Ballistic), InlineData("Assault Rifle", SoundCues.Ballistic), InlineData("Spore Gun", SoundCues.Ballistic), InlineData("Pistol", SoundCues.Ballistic)]
    public void A_weapon_sounds_by_its_group_read_off_the_words_of_its_name(string weapon, int variant) =>
        Assert.Equal(variant, SoundCues.VariantOf(weapon));

    [Fact]
    public void A_volleys_dice_carry_their_frame_hit_and_units_for_the_tables_effects()
    {
        var attack = Shooting(Rifle1);
        var played = Played(Hits(attack, 3, 2));
        var shots = played.Where(c => c.Volley).ToList();
        Assert.Equal([true, true, false], shots.Select(c => c.Hit));
        Assert.All(shots, c => { Assert.Equal(attack, c.Frame); Assert.Equal(Squad, c.Actor); Assert.Equal(Orcs, c.Target); });
        Assert.Equal(attack, played.Single(c => c.Cue == Cue.Impact).Frame);
    }

    [Fact]
    public void A_wound_cue_names_every_model_wounded_or_removed_in_its_segment()
    {
        var wound = Played(Step(Id(), new WoundsSet(A, 1), new WoundsSet(B, 1)), Step(Id(), new ModelsMoved([Shelve(O)]))).Single(c => c.Cue == Cue.Wound);
        Assert.Equal([A, B], wound.Wounded);
        Assert.Equal([O], wound.Removed);
    }
}
