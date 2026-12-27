using Tabletop.Client.Core;
using Tabletop.Content;
using Tabletop.Protocol;
using Tabletop.Protocol.Tests;

namespace Tabletop.Client.Tests;

public class DecisionCardTests
{
    static readonly GameInfo Game = Samples.Game;
    static readonly Guid SecondId = Guid.CreateVersion7(), SecondModel = Guid.CreateVersion7();

    static Ask AskOf(string question, LegalSet legal, string prompt = "prompt", Guid? team = null) =>
        new(Guid.CreateVersion7(), question, prompt, [team ?? Samples.Team1], legal, false, false, null, null);

    /// <summary>The sample army with a second unit of one model, and the projection after the payloads.</summary>
    static (Projection P, Guid Second) Two(params EventPayload[] payloads)
    {
        var army = Samples.Army;
        var first = army.Units[0];
        var second = first with { Id = SecondId, Name = "Scouts", Models = [first.Models[0] with { Id = SecondModel }] };
        var board = new Board(Samples.Board.Table, [new ArmyInPlay(Samples.P1, ArmySnapshot.Of(army with { Units = [first, second] }, Guid.CreateVersion7()))]);
        var a = new EventApplier(board, Game);
        foreach (var (x, i) in payloads.Select((x, i) => (x, i))) a.Apply(new GameEvent(i + 1, null, x, null));
        return (a.Projection, second.Id);
    }

    [Fact]
    public void A_unit_past_twelve_wounds_reads_left_over_max_so_its_pips_leave_the_name_room()
    {
        var (p, _) = Two();
        Assert.Equal("●●●", DecisionCard.UnitPips(p, Samples.Unit, new Dictionary<Guid, int> { [Samples.Model] = 3 }));
        Assert.Equal("20/20", DecisionCard.UnitPips(p, Samples.Unit, new Dictionary<Guid, int> { [Samples.Model] = 20 }));
    }

    [Fact]
    public void Activation_options_group_by_unit_with_the_word_after_the_colon_and_keys_continuing()
    {
        var (_, second) = Two();
        var options = new Options([
            new AskOption("h1", "Battle Brothers: Hold", [Samples.Unit]), new AskOption("a1", "Battle Brothers: Advance", [Samples.Unit]),
            new AskOption("h2", "Scouts: Hold", [second], "Shaken: may only Hold"), new AskOption("x", "Scouts: Dance", [second], "Shaken: may only Hold"),
        ]);
        var ask = AskOf(AskQuestions.Activate, options, "Activate a unit");
        var (p, _) = Two(new AskOpened(ask));
        var n = new Names(Game, p);
        var numbered = DecisionView.Of(p, Game, n, Samples.Team1).Numbered;
        var groups = DecisionCard.Groups(ask, options.Choices, numbered, p, Game, n, new Dictionary<Guid, int> { [Samples.Model] = 3 });
        Assert.Equal(2, groups.Count);
        Assert.Equal(("Battle Brothers", 1, "●●●", (string?)null), (groups[0].Unit, groups[0].TeamOrdinal, groups[0].Pips, groups[0].Note));
        Assert.Equal(new[] { (1, "Hold", "hold"), (2, "Advance", "advance") }, groups[0].Tiles.Select(t => (t.Key, t.Word, t.Icon!)));
        Assert.Equal(("Scouts", "Shaken: may only Hold"), (groups[1].Unit, groups[1].Note));
        Assert.Equal(new[] { (3, "Hold", "hold"), (4, "Dance", "activation") }, groups[1].Tiles.Select(t => (t.Key, t.Word, t.Icon!)));
    }

    [Fact]
    public void Other_options_are_one_group_of_whole_labels()
    {
        var options = new Options([new AskOption("strike", "Strike back: now", [Samples.Unit]), new AskOption("pass", "Don't", [])]);
        var ask = AskOf("strike_back", options, "Strike back?");
        var (p, _) = Two(new AskOpened(ask));
        var g = Assert.Single(DecisionCard.Groups(ask, options.Choices, [(1, "Strike back: now", "strike"), (2, "Don't", "pass")], p, Game, new Names(Game, p), new Dictionary<Guid, int>()));
        Assert.Null(g.Unit);
        Assert.Equal(new[] { "Strike back: now", "Don't" }, g.Tiles.Select(t => t.Word));
        Assert.All(g.Tiles, t => Assert.Null(t.Icon));
    }

    [Fact]
    public void The_head_names_the_asks_icon_and_a_short_title()
    {
        var (p, _) = Two();
        var n = new Names(Game, p);
        Assert.Equal(new CardHead("activation", "Activate a unit"), DecisionCard.Head(AskOf(AskQuestions.Activate, new Options([]), "Activate a unit"), p, n));
        Assert.Equal(new CardHead("army", "Deploy one unit"), DecisionCard.Head(AskOf(AskQuestions.Deploy, new PieceSelection([], 1, 1), "Deploy one unit"), p, n));
        Assert.Equal(new CardHead("charge", "Charge which unit?"), DecisionCard.Head(AskOf("charge_target", new PieceSelection([], 1, 1), "Charge which unit?"), p, n));
        var longPrompt = "Spend extra tokens for or against the casting roll";
        Assert.Equal(new CardHead("cast", "Spend extra tokens", null, longPrompt), DecisionCard.Head(AskOf(AskQuestions.SpendTokens, new TokenSpend(new Dictionary<Guid, int>()), longPrompt), p, n));
        Assert.Equal(new CardHead("ready", "End or continue?", null, "4 rounds"), DecisionCard.Head(AskOf(AskQuestions.GameOver, new Options([]), "4 rounds"), p, n));
    }

    [Fact]
    public void A_moves_head_is_the_activations_action_and_its_unit()
    {
        var (p, _) = Two(new RoundStarted(1, [Samples.Team1, Samples.Team2], []),
            new SequenceStarted(Samples.Frame, "advance", new SequenceContext(Samples.Unit, [], [], "Advance")));
        var n = new Names(Game, p);
        var move = AskOf("move", new MoveRegion([Samples.Model], 6, [], [], null), "Move up to 6\"");
        Assert.Equal(new CardHead("advance", "Advance", "Battle Brothers"), DecisionCard.Head(move, p, n));
        Assert.Equal(new CardHead("shoot", "Shoot", "Battle Brothers"), DecisionCard.Head(AskOf("declare_targets", new Assignment([], [], 2)), p, n));
        var (bare, _) = Two();
        Assert.Equal(new CardHead("advance", "Move", "Battle Brothers"), DecisionCard.Head(move, bare, new Names(Game, bare)));
    }

    /// <summary>p.9: the charged unit's models "must move by up to 3”" (the charge's outline step `Target moves`); p.10's consolidation moves run in
    /// the melee frame (`Consolidation`): neither is the Charge, so each is titled by its frame's current step, the charger's own move by the action.</summary>
    [Fact]
    public void A_move_of_another_unit_or_in_a_nested_frame_is_titled_by_the_frames_current_step()
    {
        Guid charge = Guid.CreateVersion7(), melee = Guid.CreateVersion7();
        OutlineStep[] chargeOutline = [new("charge-target", "Pick target"), new("charge", "Charge move"), new("defender-closes", "Target moves"), new("fight", "Melee")];
        var (p, second) = Two(new RoundStarted(1, [Samples.Team1, Samples.Team2], []),
            new SequenceStarted(charge, "charge", new SequenceContext(Samples.Unit, [SecondId], [], "Charge"), chargeOutline),
            new StepCompleted(charge, "charge-target", null, [], []));
        var n = new Names(Game, p);
        Assert.Equal(new CardHead("charge", "Charge", "Battle Brothers"),
            DecisionCard.Head(AskOf("move", new MoveRegion([Samples.Model], 12, [], [], null)) with { FrameId = charge }, p, n));
        var (closing, _) = Two(new RoundStarted(1, [Samples.Team1, Samples.Team2], []),
            new SequenceStarted(charge, "charge", new SequenceContext(Samples.Unit, [SecondId], [], "Charge"), chargeOutline),
            new StepCompleted(charge, "charge-target", null, [], []), new StepCompleted(charge, "charge", null, [], []));
        Assert.Equal(new CardHead("advance", "Target moves", "Scouts"),
            DecisionCard.Head(AskOf("move", new MoveRegion([SecondModel], 3, [], [], null)) with { FrameId = charge }, closing, new Names(Game, closing)));
        var (after, _) = Two(new RoundStarted(1, [Samples.Team1, Samples.Team2], []),
            new SequenceStarted(charge, "charge", new SequenceContext(Samples.Unit, [SecondId], [], "Charge"), chargeOutline),
            new SequenceStarted(melee, "melee", new SequenceContext(Samples.Unit, [SecondId], [], null), [new("compare", "Melee resolution"), new("consolidate", "Consolidation")]),
            new StepCompleted(melee, "compare", null, [], []));
        foreach (var mover in new[] { Samples.Model, SecondModel })
            Assert.Equal("Consolidation", DecisionCard.Head(AskOf("move", new MoveRegion([mover], 3, [], [], null)) with { FrameId = melee }, after, new Names(Game, after)).Title);
        Assert.Equal(second, SecondId);
    }

    [Fact]
    public void The_bar_reads_the_farthest_model_over_the_allowance()
    {
        var bar = DecisionCard.Bar([MoveRuler.Read(3, 12), MoveRuler.Read(7.5, 12)], 12, null);
        Assert.Equal(("7.5\" of 12\"", 0.625, false), (bar.Text, bar.Fraction, bar.Over));
        var over = DecisionCard.Bar([MoveRuler.Read(13, 12)], 12, 9);
        Assert.Equal((true, 1.0, 0.75), (over.Over, over.Fraction, over.MinimumFraction!.Value));
        Assert.Equal("0\" of 6\"", DecisionCard.Bar([], 6, null).Text);
    }

    [Fact]
    public void An_ask_not_mine_is_a_quiet_band_per_waiting_team()
    {
        var theirs = AskOf("remove_casualties", new Allocation([], 1), team: Samples.Team2);
        var mine = AskOf(AskQuestions.Activate, new Options([]));
        var (p, _) = Two(new AskOpened(theirs), new AskOpened(mine));
        Assert.Equal([new QuietBand(Samples.Team1, 1, "Team 1", "activating", true), new QuietBand(Samples.Team2, 2, "Team 2", "removing casualties", false)],
            DecisionCard.Quiet(p, Game, [Samples.Team1]));
        var n = new Names(Game, p);
        Assert.Equal("Strike back?", DecisionCard.Doing(AskOf("strike_back", new Options([]), "Strike back?", Samples.Team2), p, n));
        Assert.Equal("Charge target", DecisionCard.Doing(AskOf("charge_target", new Options([]), "", Samples.Team2), p, n));
    }

    [Fact]
    public void A_sealed_choice_reveals_the_option_chosen()
    {
        var r = new SealedReveals(); var n = new Names(Game, null);
        var ask = Samples.Ask with { Id = Guid.CreateVersion7(), Teams = [Samples.Team1, Samples.Team2], Sealed = true };
        r.Read([new GameEvent(1, null, new AskOpened(ask), null), new GameEvent(2, null, new AskClosed(ask.Id, [new TeamAnswer(Samples.Team2, new Chosen("continue"))]), null)], n);
        Assert.Equal(new RevealChip(2, "Team 2", "continue"), Assert.Single(Assert.Single(r.Shown(card: false)!)));
    }

    [Fact]
    public void A_target_the_ask_lists_as_closest_is_tagged()
    {
        var (p, far) = Two();
        var n = new Names(Game, p);
        var ask = AskOf("declare_targets", new Assignment([], [Samples.Unit, far], 2, Closest: [Samples.Unit]));
        Assert.Equal("Battle Brothers · closest", DecisionCard.TargetText(ask, Samples.Unit, "Battle Brothers"));
        Assert.Equal("Scouts", DecisionCard.TargetText(ask, far, "Scouts"));
        Assert.Equal(new[] { new TargetRow(Samples.Unit, "Battle Brothers · closest") }, DecisionCard.ClosestRows(ask, n));
    }

    [Fact]
    public void A_charge_target_is_tagged_the_same_way()
    {
        var (_, far) = Two();
        var ask = AskOf("charge_target", new PieceSelection([Samples.Unit, far], 1, 1, Closest: [far]));
        Assert.Equal("Scouts · closest", DecisionCard.TargetText(ask, far, "Scouts"));
        Assert.Equal("Battle Brothers", DecisionCard.TargetText(ask, Samples.Unit, "Battle Brothers"));
        Assert.Equal(new[] { far }, DecisionCard.Closest(ask));
    }

    [Fact]
    public void An_ask_with_no_closest_list_tags_nothing()
    {
        var (p, far) = Two();
        var n = new Names(Game, p);
        foreach (var ask in new[]
        {
            AskOf("declare_targets", new Assignment([], [Samples.Unit, far], 2)), AskOf("declare_targets", new Assignment([], [Samples.Unit, far], 2, Closest: [])),
            AskOf("charge_target", new PieceSelection([Samples.Unit, far], 1, 1)), AskOf("charge_target", new PieceSelection([Samples.Unit, far], 1, 1, Closest: [])),
        })
        {
            Assert.Equal("Battle Brothers", DecisionCard.TargetText(ask, Samples.Unit, "Battle Brothers"));
            Assert.Empty(DecisionCard.ClosestRows(ask, n));
        }
    }

    [Fact]
    public void A_casters_tokens_left_are_said_in_words()
    {
        var (three, _) = Two(new SpellTokensSet(Samples.Model, 3));
        Assert.Equal("3 tokens left", DecisionCard.TokensLeft(three, Samples.Model, 2));   // what it holds, not the Ask's cap
        var (one, _) = Two(new SpellTokensSet(Samples.Model, 1));
        Assert.Equal("1 token left", DecisionCard.TokensLeft(one, Samples.Model, 1));
        Assert.Equal("2 tokens left", DecisionCard.TokensLeft(one, Guid.CreateVersion7(), 2));   // a model the projection lacks
    }

    [Fact]
    public void Key_caps()
    {
        Assert.Equal(("3", "0", ""), (DecisionCard.KeyCap(3), DecisionCard.KeyCap(10), DecisionCard.KeyCap(0)));
        Assert.Equal(("Hold", "Red unit 1"), (DecisionCard.Word("Red unit 1: Hold"), DecisionCard.Word("Red unit 1")));
    }

    /// <summary>#151: a rule's move is titled by the rule, with its roll and distance, and its buttons are named for it.</summary>
    [Fact]
    public void A_rules_move_is_named_for_the_rule_on_the_card_its_buttons_and_over_the_unit()
    {
        var ask = AskOf("move", new MoveRegion([Samples.Model], 2, [], [], null), "Wave-Step: rolled 3, move up to 2\"") with { Rule = "Wave-Step", AllowPass = true };
        var (p, _) = Two(new SequenceStarted(Samples.Frame, "activate", new SequenceContext(Samples.Unit, [], [], "Activate")),
            new ModelsMoved([new ModelRelocation(Samples.Model, new OnShelf(), new OnTable(new(new(10, 10, 0), new(0))))]), new AskOpened(ask));
        Assert.Equal(new CardHead("advance", "Wave-Step", "Battle Brothers", "Rolled 3, move up to 2\""), DecisionCard.Head(ask, p, new Names(Game, p)));
        Assert.Equal(new[] { "Wave-Step", "Skip Wave-Step" }, CardActions.Of(ask, AskMode.Move, p).Select(a => a.Word));
        var bar = UnitActionsView.Of(p, Game, Samples.Team1, null, watching: false)!;
        Assert.Equal((Samples.Unit, "Wave-Step", null), (bar.UnitId, bar.Actions[0].Word, bar.Actions[0].Icon));   // no icon: the button reads the name
    }

    [Fact]
    public void A_choice_of_effect_is_titled_by_its_rule_and_lists_the_effects_without_it()
    {
        var options = new Options([new AskOption("a", "Vinci Tech: AP(+1)", [Samples.Unit]), new AskOption("b", "Vinci Tech: +1 to hit", [Samples.Unit])]);
        var ask = AskOf("choose_effect", options, "Vinci Tech: pick one effect") with { Rule = "Vinci Tech", AllowPass = true };
        var (p, _) = Two(new SequenceStarted(Samples.Frame, "activate", new SequenceContext(Samples.Unit, [], [], "Activate")), new AskOpened(ask));
        Assert.Equal(new CardHead("activation", "Vinci Tech", "Battle Brothers", "Pick one effect"), DecisionCard.Head(ask, p, new Names(Game, p)));
        Assert.Equal(new[] { "AP(+1)", "+1 to hit" }, DecisionCard.Groups(ask, options.Choices, [], p, Game, new Names(Game, p), new Dictionary<Guid, int>()).Single().Tiles.Select(t => t.Word));
        Assert.Equal("Skip Vinci Tech", Assert.Single(CardActions.Of(ask, AskMode.Choose, p)).Word);
    }

    /// <summary>#163: the charge's target died before contact.</summary>
    [Fact]
    public void A_charge_whose_target_is_gone_says_so_and_may_be_ended()
    {
        var (p, _) = Two(new SequenceStarted(Samples.Frame, "charge", new SequenceContext(Samples.Unit, [], [], "Charge")));
        Ask Of(IReadOnlyList<Guid>? contact) => AskOf("move", new MoveRegion([Samples.Model], 12, [], [], null, ContactWith: contact), "E is destroyed. Move up to 12\" in any direction, or end the charge")
            with { AllowPass = true, FrameId = Samples.Frame };
        Assert.Equal(new CardHead("charge", "Charge", "Battle Brothers", Of(null).Prompt), DecisionCard.Head(Of(null), p, new Names(Game, p)));
        Assert.Equal(new[] { "Commit", "End charge" }, CardActions.Of(Of(null), AskMode.Move, p).Select(a => a.Word));
        Assert.Equal(new[] { "Commit", "Pass" }, CardActions.Of(Of([SecondModel]), AskMode.Move, p).Select(a => a.Word));
    }
}
