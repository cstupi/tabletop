using Tabletop.Client.Core;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;

namespace Tabletop.Client.Tests;

public class LogSheetTests
{
    static readonly Guid Enemy = Guid.Parse("0198b7ac-2222-7000-8000-000000000002");
    static Guid Rifle => Samples.Army.Units[0].Models[0].Weapons[0].Id;
    static readonly RoundStarted Round1 = new(1, [Samples.Team1, Samples.Team2], []);
    static Guid F(int n) => Guid.Parse($"01a1e0aa-0000-7000-8000-{n:D12}");
    static Die D(int raw, bool success, params string[] triggered) => new(raw, raw, success, triggered.Length == 0 ? null : triggered);
    static RollRecord Roll(string roll, int threshold, RollModifier[] modifiers, Die[] dice, ThresholdBasis? basis = null, CoverVerdict? cover = null) =>
        new(Guid.CreateVersion7(), roll, threshold, modifiers, dice, null, basis, cover);

    static IReadOnlyList<LogEntry> Build(params EventPayload[] history)
    {
        var a = new EventApplier(Samples.Board, Samples.Game);
        a.ApplyAll(history.Select((p, i) => new GameEvent(i + 1, Samples.P1, p, null)));
        return CombatLog.Build(a.Log, new Names(Samples.Game, a.Projection));
    }

    static string Unit => Samples.Army.Units[0].Name;

    /// <summary>A Hold with one shooting attack: a hit roll of eight dice (two sixes set off Relentless), then a block in cover with AP(1),
    /// then a model wounded.</summary>
    static EventPayload[] Shooting(RollRecord hit, RollRecord block, StateChange[]? changes = null)
    {
        var attack = new SequenceContext(Samples.Unit, [Enemy], [Rifle], "Hold");
        return
        [
            Round1,
            new SequenceStarted(F(1), "hold", new SequenceContext(Samples.Unit, [], [], "Hold")),
            new SequenceStarted(F(2), "attack-sequence", attack),
            new StepCompleted(F(2), "roll-to-hit", null, [hit], [], ["Relentless"]),
            new SequenceStarted(F(3), "resolve-hits", attack),
            new StepCompleted(F(3), "roll-to-block", null, [block], []),
            new SequenceStarted(F(4), "deal-wounds", attack),
            new StepCompleted(F(4), "assign", null, [], changes ?? []),
            new SequenceFinished(F(4)), new SequenceFinished(F(3)), new SequenceFinished(F(2)), new SequenceFinished(F(1)),
        ];
    }

    static readonly RollRecord Hit = Roll("hit", 4, [], [D(1, false), D(2, false), D(3, false), D(4, true), D(5, true), D(6, true, "Relentless +1 hit"), D(6, true, "Relentless +1 hit"), D(4, true)],
        new ThresholdBasis("Quality", 4, []));
    static readonly RollRecord Block = Roll("defense", 5, [new RollModifier("AP", -1), new RollModifier("cover", 1)],
        [D(1, false), D(2, false), D(5, true), D(6, true), D(3, false), D(4, false), D(5, true)], new ThresholdBasis("Defense", 5, []), new CoverVerdict(true, 3, 4));

    /// <summary>The block's header names who attacks whom, so its unit's rows stand under it bare; the other unit's attack in the melee is
    /// headed `{unit} · strike back`, its rows under that.</summary>
    [Fact]
    public void A_melee_reads_the_actors_rows_bare_and_the_other_units_under_strike_back()
    {
        var charge = new SequenceContext(Samples.Unit, [Enemy], [], "Charge");
        IEnumerable<EventPayload> Attack(int f, SequenceContext c) =>
        [
            new SequenceStarted(F(f), "attack-sequence", c),
            new StepCompleted(F(f), "roll-to-hit", null, [Roll("hit", 4, [], [D(5, true), D(2, false)], new ThresholdBasis("Quality", 4, []))], []),
            new SequenceStarted(F(f + 1), "resolve-hits", c),
            new StepCompleted(F(f + 1), "roll-to-block", null, [Roll("defense", 5, [], [D(2, false)], new ThresholdBasis("Defense", 5, []))], []),
            new SequenceFinished(F(f + 1)), new SequenceFinished(F(f)),
        ];
        var lines = LogSheet.Text(Build(
        [
            Round1,
            new SequenceStarted(F(1), "charge", charge),
            new SequenceStarted(F(2), "melee", charge),
            .. Attack(10, new SequenceContext(Samples.Unit, [Enemy], [Rifle], "Charge")),
            new StepCompleted(F(2), "fatigue", null, [], [new ConditionSet(new Subject(SubjectKind.Unit, Samples.Unit), "fatigued", true)]),
            .. Attack(20, new SequenceContext(Enemy, [Samples.Unit], [], "Charge")),
            new StepCompleted(F(2), "fatigue-back", null, [], [new ConditionSet(new Subject(SubjectKind.Unit, Samples.Unit), "fatigued", true)]),
            new SequenceFinished(F(2)), new SequenceFinished(F(1)),
        ]), false).Split('\n');
        Assert.Equal(
        [
            "Round 1",
            $"{Unit} · Charge → {EnemyName}\tHits\tBlocks\tWounds",
            "  Heavy Rifle · AP(1)\t1\t0\t1",
            $"  {EnemyName} · strike back",
            "    Hits\t1\t0\t1",
            $"  {Unit} · Fatigued",   // set after each attack: said once, where the last was (two units read `A, B · Fatigued`)
        ], lines);
    }

    /// <summary>LogInk: unit names in their team's colour, a header's other words and a row's profile muted, a granted modifier a warning,
    /// the loss line's count left muted, the round in the accent over muted heads, a zero under Wnds muted.</summary>
    [Fact]
    public void The_summary_inks_units_by_team_and_mutes_what_only_qualifies()
    {
        var units = new Dictionary<string, int> { ["Looters"] = 1, ["Berserkers"] = 2 };
        var block = new ActivationBlock(1, new GameEvent(1, null, Round1, null), false, "", null, [], [], []);
        var round = new LineEntry(1, new GameEvent(1, null, Round1, null), false, "Round 1");
        var roll = LogSheet.Of(Build(Shooting(Hit, Block)), false).First(p => p.Entry is RollEntry);
        string Read(LogParagraph p, string line) => string.Join("|", LogInk.Of(p, line, units).Select(r => $"{r.Ink}{(r.Team > 0 ? r.Team : "")}:{line.Substring(r.Start, r.Length)}"));
        LogParagraph P(LogEntry e) => new(e, [e], 0, []);
        Assert.Equal("Team1:Looters|Muted: · Charge → |Team2:Berserkers|Muted: · moved 3\"", Read(P(block), "Looters · Charge → Berserkers · moved 3\""));
        Assert.EndsWith("|Muted: · moved 3\"\tHits\tBlocks\tWounds", Read(P(block), "Looters · Charge → Berserkers · moved 3\"\tHits\tBlocks\tWounds"));
        Assert.Equal("Accent:Round 1", Read(P(round), "Round 1"));
        Assert.Equal("Muted: · AP(1) · |Warn:Rending AP(+4)|Muted:0", Read(roll, "  Rifle · AP(1) · Rending AP(+4)\t2\t2\t0"));
        Assert.Equal("Muted:  Total", Read(roll, "  Total\t7\t3\t4"));
        Assert.Equal("Team2:Berserkers|Muted: · strike back", Read(roll, "  Berserkers · strike back"));
        Assert.Equal("Team1:Looters|Muted: · 1 of 3 left", Read(P(round with { Event = new GameEvent(1, null, new SequenceFinished(F(1)), null) }), "  Looters lose 2 models · 1 of 3 left"));
        Assert.Equal("Good:passed", Read(roll, "Morale Quality 4+: rolled 5, passed"));
        Assert.Equal("Bad:failed|Warn: → |Team1:Looters|Warn: Fled!", Read(roll, "Morale Quality 5+: rolled 3, failed → Looters Fled!"));
    }

    /// <summary>Issue 114: a charge whose melee frame rolls Unpredictable Fighter at melee-start and then Impact. The Impact roll and its block are
    /// one attack named `(Impact)`; Unpredictable Fighter's roll, which dealt no hits, is a line of its own.</summary>
    [Fact]
    public void A_rule_roll_at_melee_start_stays_out_of_the_impact_attack()
    {
        var melee = new SequenceContext(Samples.Unit, [Enemy], [], "Charge");
        var hits = new SequenceContext(Samples.Unit, [Enemy], [], "Charge");
        var unpredictable = Roll("Unpredictable Fighter", 1, [], [D(3, true)]);
        var impact = Roll("Impact", 2, [], [D(2, true), D(5, true), D(1, false), D(6, true)]);
        var block = Roll("defense", 4, [], [D(4, true), D(1, false), D(5, true)], new ThresholdBasis("Defense", 4, []));
        var lines = LogSheet.Text(Build(
            Round1,
            new SequenceStarted(F(1), "charge", new SequenceContext(Samples.Unit, [Enemy], [], "Charge")),
            new SequenceStarted(F(2), "melee", melee),
            new StepCompleted(F(2), "melee-start", null, [unpredictable], [], ["Unpredictable Fighter"]),
            new StepCompleted(F(2), "impact", null, [impact], [], ["Impact"]),
            new SequenceStarted(F(3), "resolve-hits", hits),
            new StepCompleted(F(3), "roll-to-block", null, [block], []),
            new SequenceFinished(F(3)), new SequenceFinished(F(2)), new SequenceFinished(F(1))), false).Split('\n');
        var enemy = new Names(Samples.Game, null).Unit(Enemy);
        Assert.Contains(lines, l => l.Contains("Unpredictable Fighter", StringComparison.Ordinal) && l.Contains("rolled 3", StringComparison.Ordinal));
        Assert.Contains("  Impact\t3\t2\t1", lines);
        Assert.DoesNotContain(lines, l => l.Contains("(Unpredictable Fighter)", StringComparison.Ordinal));
    }

    /// <summary>AI opponent spec: a reason stands between the header and the ledger, so the column heads move onto its line, next to their numbers.</summary>
    [Fact]
    public void A_computers_reason_carries_the_column_heads_to_the_ledger_under_it()
    {
        var entries = Build(Shooting(Hit, Block)); var block = entries.OfType<ActivationBlock>().Single();
        var why = new LineEntry(1, new GameEvent(1, null, new AskAnswered(F(9), Samples.Team1, new Chosen("x"), false) { Reason = "Looters hold" }, null), false, "Looters hold");
        var sheet = LogSheet.Of([entries[0], block with { Entries = [why, .. block.Entries] }], false);
        Assert.Equal(["Round 1", $"{Unit} · Hold → {EnemyName}", "  Looters hold\tHits\tBlocks\tWounds", "  Heavy Rifle · AP(1) · cover\t7\t3\t4"], LogSheet.Text(sheet).Split('\n'));
        Assert.Equal(["Muted:\tHits\tBlocks\tWounds"], LogInk.Of(sheet[2], "  Looters hold\tHits\tBlocks\tWounds", new Dictionary<string, int>()).Select(r => $"{r.Ink}:{"  Looters hold\tHits\tBlocks\tWounds".Substring(r.Start, r.Length)}"));
        Assert.Equal(["Round 1", block.Summary!, "  Looters hold"], LogSheet.Text(LogSheet.Of([entries[0], block with { Entries = [why] }], false)).Split('\n'));
    }

    [Fact]
    public void An_attack_is_a_ledger_row_of_its_weapon_and_profile_under_the_column_heads()
    {
        var lines = LogSheet.Text(Build(Shooting(Hit, Block)), false).Split('\n');
        Assert.Equal(
        [
            "Round 1",
            $"{Unit} · Hold → {EnemyName}\tHits\tBlocks\tWounds",                       // the summary's header: no round, no team
            "  Heavy Rifle · AP(1) · cover\t7\t3\t4",
        ], lines);
        Assert.StartsWith($"R1 · Team 1 · {Unit} · Hold", LogSheet.Text(Build(Shooting(Hit, Block)), true).Split('\n')[1]);
    }

    /// <summary>Three attacks of one shooting, each weapon its own attack frame: the two whose blocks are alike share a row, the block a granted
    /// modifier changed (Rending's AP on a 6) is a row of its own, and the rows are totalled.</summary>
    [Fact]
    public void A_volley_is_one_ledger_with_a_row_per_profile_and_a_total()
    {
        var attack = new SequenceContext(Samples.Unit, [Enemy], [Rifle], "Hold");
        var hit = Roll("hit", 4, [], [D(5, true), D(6, true)], new ThresholdBasis("Quality", 4, []));
        RollRecord Blocked(params RollModifier[] mods) => Roll("defense", 5, mods, [D(1, false), D(6, true)], new ThresholdBasis("Defense", 5, []));
        IEnumerable<EventPayload> Attack(int f, RollRecord block) =>
        [
            new SequenceStarted(F(f), "attack-sequence", attack),
            new StepCompleted(F(f), "roll-to-hit", null, [hit with { Id = Guid.CreateVersion7() }], []),
            new SequenceStarted(F(f + 1), "resolve-hits", attack),
            new StepCompleted(F(f + 1), "roll-to-block", null, [block], []),
            new SequenceFinished(F(f + 1)), new SequenceFinished(F(f)),
        ];
        var ap = new RollModifier("AP", -1);
        var entries = Build(
        [
            Round1,
            new SequenceStarted(F(1), "hold", new SequenceContext(Samples.Unit, [], [], "Hold")),
            new SequenceStarted(F(2), "shooting", new SequenceContext(Samples.Unit, [], [], "Hold")),
            .. Attack(10, Blocked(ap)), .. Attack(20, Blocked(ap, new RollModifier("AP", -4, "Rending"))), .. Attack(30, Blocked(ap)),
            new SequenceFinished(F(2)), new SequenceFinished(F(1)),
        ]);
        var volley = LogSheet.Of(entries, false).Single(p => p.Entries.Count == 6);
        Assert.Equal(
        [
            "Heavy Rifle · AP(1)\t4\t2\t2",
            "Heavy Rifle · AP(1) · Rending AP(+4)\t2\t1\t1",
            "Total\t6\t3\t3",
        ], volley.Lines);
        Assert.Equal(3, LogSheet.Of(entries, true).Count(p => p.Entries.Count == 2));   // the detailed log keeps an attack a paragraph
    }

    [Fact]
    public void An_attack_that_scored_no_hits_is_a_row_of_its_hits_alone()
    {
        var miss = Roll("hit", 4, [], [D(1, false), D(2, false)], new ThresholdBasis("Quality", 4, []));
        var attack = new SequenceContext(Samples.Unit, [Enemy], [Rifle], "Hold");
        var lines = LogSheet.Text(Build(
            Round1,
            new SequenceStarted(F(1), "hold", new SequenceContext(Samples.Unit, [], [], "Hold")),
            new SequenceStarted(F(2), "attack-sequence", attack),
            new StepCompleted(F(2), "roll-to-hit", null, [miss], []),
            new SequenceFinished(F(2)), new SequenceFinished(F(1))), false).Split('\n');
        Assert.Equal("  Heavy Rifle · AP(1)\t0\t\t", lines[^1]);
    }

    static string EnemyName => new Names(Samples.Game, null).Unit(Enemy);

    [Fact]
    public void A_detailed_attack_tables_the_faces_adds_what_the_faces_set_off_in_a_line_and_lists_the_block_modifiers_with_their_signs()
    {
        var lines = LogSheet.Of(Build(Shooting(Hit, Block)), true).Single(p => p.Entries.Count == 2).Lines;
        Assert.Equal(
        [
            $"{Unit} → {new Names(Samples.Game, null).Unit(Enemy)} · {Samples.Army.Units[0].Models[0].Weapons[0].Name}",
            "Hit roll · Quality 4+ (8 dice)",
            " 1  2  3  4  5  6",
            " 1  1  1  2  1  2",
            "+2 hits (Relentless)",
            "5 hits · 2 bonus hits",
            "",
            "Defense 5+ · AP(1) -1 · Cover +1 · needs 5+ (7 dice)",
            " 1  2  3  4  5  6",
            " 1  1  1  1  2  1",
            "H: 7  W: 4",
            "Rules: Relentless",
            "",
        ], lines.Where(l => !l.StartsWith("  ", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_rule_a_face_set_off_rolls_no_table_of_its_own_on_either_side()
    {
        var hit = Roll("hit", 4, [], [D(6, true, "Rending"), D(6, true, "Rending"), D(2, false)], new ThresholdBasis("Quality", 4, []));
        var block = Roll("defense", 5, [], [D(1, false, "Shred +1 wound"), D(5, true)], new ThresholdBasis("Defense", 5, []));
        var lines = LogSheet.Of(Build(Shooting(hit, block)), true).Single(p => p.Entries.Count == 2).Lines;
        Assert.Contains("Rending (6s: 2 dice)", lines);
        Assert.Contains("+1 wound (Shred)", lines);
        Assert.Equal(2, lines.Count(l => l == " 1  2  3  4  5  6"));   // the hit roll's and the block's, no more
        Assert.Contains("H: 2  W: 2", lines);
    }

    [Fact]
    public void A_table_widens_its_columns_for_a_count_past_99() =>
        Assert.Equal(["  1   2   3   4   5   6", "100   0   0   0   0   1"], LogSheet.Table([.. Enumerable.Repeat(1, 100), 6]));

    [Fact]
    public void A_multiplied_attack_counts_the_blocked_dice_as_its_hits_and_the_rest_as_bonus()
    {
        var hit = Roll("hit", 4, [], [D(5, true), D(2, false)], new ThresholdBasis("Quality", 4, []));
        var block = Roll("defense", 5, [], [D(1, false), D(2, false), D(6, true)], new ThresholdBasis("Defense", 5, []), new CoverVerdict(false, 0, 5));
        var events = Shooting(hit, block);
        events[3] = ((StepCompleted)events[3]) with { Values = new Dictionary<string, int> { ["hit_multiplier"] = 3 } };
        var paragraph = LogSheet.Of(Build(events), true).Single(p => p.Entries.Count == 2);
        Assert.Contains("Hits ×3", paragraph.Lines);
        Assert.Contains("1 hit · 2 bonus hits", paragraph.Lines);
        Assert.Contains("Defense 5+ (3 dice)", paragraph.Lines);
        Assert.Contains("H: 3  W: 2", paragraph.Lines);
    }

    [Fact]
    public void Wounds_a_roll_per_wound_ignores_come_off_the_attack_and_the_roll_reads_under_it()
    {
        var regen = Roll("Regeneration", 5, [], [D(6, true), D(2, false), D(3, false), D(1, false)]);
        var events = Shooting(Hit, Block);
        events[7] = new StepCompleted(F(4), "assign", null, [regen], []);
        var summary = LogSheet.Of(Build(events), false).Single(p => p.Entries.Count == 3).Lines;
        Assert.Equal(
        [
            "Heavy Rifle · AP(1) · cover\t7\t3\t4",
            "Regeneration 5+: rolled 6 2 3 1, 1 ignored\t\t\t-1",
            "Total\t7\t3\t3",
        ], summary);
        var detailed = LogSheet.Of(Build(events), true).Single(p => p.Entries.Count == 3).Lines;
        Assert.Contains("Regeneration · 5+ (4 wounds)", detailed);
        Assert.Contains("1 ignored", detailed);
    }

    [Fact]
    public void A_wound_multiplier_the_server_applied_multiplies_the_wounds_before_a_roll_per_wound_takes_any_off()
    {
        var events = Shooting(Hit, Block);   // four blocks fail
        events[7] = new StepCompleted(F(4), "assign", null, [], []) { Values = new Dictionary<string, int> { ["wound_multiplier"] = 3 } };
        Assert.Equal("Heavy Rifle · AP(1) · cover\t7\t3\t12", LogSheet.Of(Build(events), false).Single(p => p.Entries.Count == 2).Lines[0]);
        Assert.Contains("Wounds ×3", LogSheet.Of(Build(events), true).Single(p => p.Entries.Count == 2).Lines);

        var regen = Roll("Regeneration", 5, [], [D(6, true), D(5, true), D(2, false)]);
        events = Shooting(Hit, Block);
        events[7] = new StepCompleted(F(4), "assign", null, [regen], []);
        var after = new StepCompleted(F(4), "assign", null, [], []) { Values = new Dictionary<string, int> { ["wound_multiplier"] = 3 } };
        var summary = LogSheet.Of(Build([.. events[..8], after, .. events[8..]]), false).Single(p => p.Entries.Count == 3).Lines;
        Assert.Equal("Total\t7\t3\t10", summary[^1]);
    }

    /// <summary>A shooting's pooled deal-wounds (owner ruling 2026-12-05) sits under the shooting, not under the attack: its assign names each roll's
    /// attack (`ignore_&lt;i&gt;_&lt;frame&gt;`) and each Deadly attack's multiplier (`wound_multiplier_&lt;frame&gt;`).</summary>
    [Fact]
    public void A_pooled_assign_puts_its_rolls_and_multipliers_under_the_attack_they_belong_to()
    {
        var attack = new SequenceContext(Samples.Unit, [Enemy], [Rifle], "Hold");
        var regen = Roll("Regeneration", 5, [], [D(6, true), D(2, false)]);
        EventPayload[] events =
        [
            Round1,
            new SequenceStarted(F(1), "hold", new SequenceContext(Samples.Unit, [], [], "Hold")),
            new SequenceStarted(F(5), "shooting", new SequenceContext(Samples.Unit, [], [], "Hold")),
            new SequenceStarted(F(2), "attack-sequence", attack),
            new StepCompleted(F(2), "roll-to-hit", null, [Hit], [], ["Relentless"]),
            new SequenceStarted(F(3), "resolve-hits", attack),
            new StepCompleted(F(3), "roll-to-block", null, [Block], []),
            new SequenceFinished(F(3)), new SequenceFinished(F(2)),
            new SequenceStarted(F(4), "deal-wounds", attack),
            new StepCompleted(F(4), "assign", null, [regen], []) { Values = new Dictionary<string, int> { [$"ignore_0_{F(2):N}"] = 1 } },
            new StepCompleted(F(4), "assign", null, [], []) { Values = new Dictionary<string, int> { [$"wound_multiplier_{F(2):N}"] = 3 } },
            new SequenceFinished(F(4)), new SequenceFinished(F(5)), new SequenceFinished(F(1)),
        ];
        var summary = LogSheet.Of(Build(events), false).Single(p => p.Entries.Count == 3).Lines;
        Assert.Equal("Total\t7\t3\t11", summary[^1]);                                               // four failed blocks ×3, one ignored
        Assert.Contains("Wounds ×3", LogSheet.Of(Build(events), true).Single(p => p.Entries.Count == 3).Lines);
    }

    [Fact]
    public void A_step_that_leaves_a_models_wounds_where_they_were_draws_no_wounded_line()
    {
        var events = Shooting(Hit, Block, [new WoundsSet(Samples.Model, 0)]);
        Assert.DoesNotContain(LogSheet.Of(Build(events), false), p => p.Lines.Any(l => l.EndsWith("wounded", StringComparison.Ordinal)));
        var later = Shooting(Hit, Block, [new WoundsSet(Samples.Model, 1)]).ToList();
        later.Insert(8, new StepCompleted(F(4), "assign", null, [], [new WoundsSet(Samples.Model, 1)]));
        var lines = LogSheet.Of(Build([.. later]), false).SelectMany(p => p.Lines).Where(l => l.EndsWith("wounded", StringComparison.Ordinal)).ToList();
        Assert.Equal([$"{Unit}: 1 model wounded"], lines);   // the second step left it at 1
    }

    [Fact]
    public void A_wounded_model_reads_the_wounds_this_step_put_on_it()
    {
        var events = Shooting(Hit, Block, [new WoundsSet(Samples.Model, 1)]).ToList();
        events.Insert(8, new StepCompleted(F(4), "assign", null, [], [new WoundsSet(Samples.Model, 3)]));
        var model = new Names(Samples.Game, new EventApplier(Samples.Board, Samples.Game).Projection).Model(Samples.Model);
        var worked = LogSheet.Of(Build([.. events]), true).Where(p => p.Entry is LineEntry && p.Depth > 0).Select(p => p.Lines[0]).ToList();
        Assert.Equal([$"{model} · 1 wound", $"{model} · 2 wounds"], worked);
    }

    [Fact]
    public void A_reroll_gets_its_own_table_of_the_new_faces_and_the_first_table_keeps_the_faces_as_rolled()
    {
        var events = Shooting(Hit, Block).ToList();
        events.Insert(6, new DiceRerolled(F(3), Block.Id, [new DieReplacement(2, D(5, true), D(1, false), "Bane"), new DieReplacement(3, D(6, true), D(2, false), "Bane")]));
        var lines = LogSheet.Of(Build([.. events]), true).Single(p => p.Entries.Count == 2).Lines.ToList();
        var at = lines.IndexOf("Rerolled (Bane) (2 dice)");
        Assert.Equal([" 1  2  3  4  5  6", " 1  1  0  0  0  0"], lines[(at + 1)..(at + 3)]);
        Assert.Equal(" 1  1  1  1  2  1", lines[at - 1]);
        Assert.Contains("H: 7  W: 6", lines);
    }

    /// <summary>Issue 121: both sides' Unpredictable Fighter at melee-start, as the server records it (target 1, raw face 1+). Each line names the
    /// unit that rolled (the step's `rolled_&lt;unit&gt;_&lt;rule&gt;`), the block's actor too, and a table roll reads no pass or fail but what
    /// its face picked (Die.Triggered).</summary>
    [Fact]
    public void A_table_roll_names_the_unit_that_rolled_and_reads_what_it_picked_not_pass_or_fail()
    {
        var melee = new SequenceContext(Samples.Unit, [Enemy], [], "Charge");
        var mine = Roll("Unpredictable Fighter", 1, [], [D(5, true, "+1 to hit")]) with { RequiredRaw = 1 };
        var theirs = Roll("Unpredictable Fighter", 1, [], [D(2, true, "AP(+1)")]) with { RequiredRaw = 1 };
        var values = new Dictionary<string, int>
        {
            [$"face_{Samples.Unit:N}_Unpredictable Fighter"] = 5, [$"rolled_{Samples.Unit:N}_Unpredictable Fighter"] = 0,
            [$"face_{Enemy:N}_Unpredictable Fighter"] = 2, [$"rolled_{Enemy:N}_Unpredictable Fighter"] = 1,
        };
        var entries = Build(
            Round1,
            new SequenceStarted(F(1), "charge", melee),
            new SequenceStarted(F(2), "melee", melee),
            new StepCompleted(F(2), "melee-start", null, [mine, theirs], [], ["Unpredictable Fighter"]) { Values = values },
            new SequenceFinished(F(2)), new SequenceFinished(F(1)));
        var lines = LogSheet.Text(entries, false).Split('\n');
        Assert.Contains($"  {Unit} · Unpredictable Fighter: rolled 5 → +1 to hit", lines);
        Assert.Contains($"  {new Names(Samples.Game, null).Unit(Enemy)} · Unpredictable Fighter: rolled 2 → AP(+1)", lines);
        var detailed = LogSheet.Text(entries, true);
        Assert.Contains("AP(+1)", detailed, StringComparison.Ordinal);
        Assert.DoesNotContain("pass", detailed, StringComparison.Ordinal);
        Assert.DoesNotContain("1+", detailed, StringComparison.Ordinal);
    }

    [Fact]
    public void A_test_names_its_unit_when_it_is_not_the_acting_one_and_reads_its_die_and_result()
    {
        var morale = Roll("morale", 4, [], [D(3, false)], new ThresholdBasis("Quality", 4, []));
        var text = LogSheet.Text(Build(
        [
            Round1,
            new SequenceStarted(F(1), "hold", new SequenceContext(Samples.Unit, [], [], "Hold")),
            new SequenceStarted(F(5), "morale-test", new SequenceContext(Enemy, [], [], null)),
            new StepCompleted(F(5), "test", null, [morale], []),
            new SequenceFinished(F(5)), new SequenceFinished(F(1)),
        ]), false);
        Assert.EndsWith($"  {new Names(Samples.Game, null).Unit(Enemy)} · Morale Quality 4+: rolled 3, failed", text);
    }

    /// <summary>The summary keeps an empty line after an activation, so the next one stands apart; a melee's loser is named over its morale
    /// test (`{unit} lose melee`), the roll indented under it and what it led to without the unit's name again.</summary>
    [Fact]
    public void Activations_stand_a_line_apart_and_a_melees_loser_is_named_over_its_test()
    {
        var morale = Roll("morale", 4, [], [D(3, false)], new ThresholdBasis("Quality", 4, []));
        var lines = LogSheet.Text(Build(
        [
            Round1,
            new SequenceStarted(F(1), "charge", new SequenceContext(Samples.Unit, [], [], "Charge")),
            new SequenceStarted(F(5), "morale-test", new SequenceContext(Samples.Unit, [], [], "melee")),
            new StepCompleted(F(5), "test", null, [morale], []),
            new StepCompleted(F(5), "consequence", null, [], [new ConditionSet(new Subject(SubjectKind.Unit, Samples.Unit), "shaken", true)]),
            new SequenceFinished(F(5)), new SequenceFinished(F(1)),
            new SequenceStarted(F(7), "hold", new SequenceContext(Samples.Unit, [], [], "Hold")),
            new SequenceFinished(F(7)),
        ]), false).Split('\n');
        Assert.Equal(
        [
            "Round 1",
            $"{Unit} · Charge",
            $"  {Unit} lose melee",
            "    Morale Quality 4+: rolled 3, failed → Shaken",
            "",
            $"{Unit} · Hold",
        ], lines);
    }

    [Fact]
    public void Paragraphs_indent_two_spaces_a_depth_and_the_text_is_one_line_each()
    {
        var paragraphs = LogSheet.Of(Build(Shooting(Hit, Block)), false);
        Assert.Equal([0, 0, 1], paragraphs.Select(p => p.Depth));
        Assert.Equal(string.Join("\n", paragraphs.SelectMany(p => p.Indented)), LogSheet.Text(paragraphs));
    }

    [Fact]
    public void Modifiers_read_with_the_sign_the_roll_applies()
    {
        Assert.Equal("AP(1) -1", LogSheet.Modifier(new RollModifier("AP", -1)));
        Assert.Equal("Rending AP(4) -4", LogSheet.Modifier(new RollModifier("AP", -4, "Rending")));
        Assert.Equal("Cover +1", LogSheet.Modifier(new RollModifier("cover", 1)));
        Assert.Equal("Stealth -1", LogSheet.Modifier(new RollModifier("Stealth", -1)));
    }

    /// <summary>Issue 120: Heavy Impact's step lists `Impact` (which it grants) before `Heavy Impact`; the row takes the name of the rule that rolled.</summary>
    [Fact]
    public void A_heavy_impact_attack_is_named_heavy_impact()
    {
        var charge = new SequenceContext(Samples.Unit, [Enemy], [], "Charge");
        var heavy = Roll("Heavy Impact", 2, [], [D(2, true), D(5, true), D(1, false)]);
        var block = Roll("defense", 4, [new RollModifier("AP", -1)], [D(4, true), D(1, false)], new ThresholdBasis("Defense", 4, []));
        var lines = LogSheet.Text(Build(
            Round1,
            new SequenceStarted(F(1), "melee", charge),
            new StepCompleted(F(1), "impact", null, [heavy], [], ["Impact", "Heavy Impact"]),
            new SequenceStarted(F(2), "resolve-hits", charge),
            new StepCompleted(F(2), "roll-to-block", null, [block], []),
            new SequenceFinished(F(2)), new SequenceFinished(F(1))), false).Split('\n');
        Assert.Contains("  Heavy Impact · AP(1)\t2\t1\t1", lines);
    }
}
