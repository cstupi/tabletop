using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>The card's title band: the Ask's icon key, its title, the unit it is about, and the prompt as a body line when the title is not it. Reach: a move's walk
/// and the jump in it (`12" + Teleport 6"`), written after the title.</summary>
public sealed record CardHead(string Icon, string Title, string? Subject = null, string? Prompt = null, string? Reach = null)
{
    public string Full => Reach is null ? Title : $"{Title} {Reach}";
}

/// <summary>One option as a tile: the word after the label's colon (the whole label with no unit), its icon key (null: none), its number key (0: none).</summary>
public sealed record OptionTile(string OptionId, int Key, string Word, string? Icon, IReadOnlyList<Guid> Pieces, string Label);

/// <summary>A run of tiles: one unit's options under its name, pips and team band (Unit null: options naming no one unit), and the run's note once.</summary>
public sealed record OptionGroup(Guid? UnitId, string? Unit, int TeamOrdinal, string? Pips, IReadOnlyList<OptionTile> Tiles, string? Note);

/// <summary>A move's allowance as a bar: the farthest held model's distance over what the move allows, and the least it must go; and beside it the jump the move may
/// take, never added to it.</summary>
public sealed record AllowanceBar(double Used, double Allowance, double? Minimum, JumpBar? Jump = null)
{
    public bool Over => Used > Allowance + 1e-6;
    public double Fraction => Allowance <= 0 ? (Used > 0 ? 1 : 0) : Math.Clamp(Used / Allowance, 0, 1);
    public double? MinimumFraction => Minimum is { } m && Allowance > 0 ? Math.Clamp(m / Allowance, 0, 1) : null;
    public string Text => $"{DecisionCard.Inches(Used)} of {DecisionCard.Inches(Allowance)}";
}

/// <summary>The jump's part of the bar: the longest any held model takes over the longest the rule allows.</summary>
public sealed record JumpBar(string Rule, double Used, double Within)
{
    public double Fraction => Within <= 0 ? 0 : Math.Clamp(Used / Within, 0, 1);
    public string Text => $"{DecisionCard.Inches(Used)} of {DecisionCard.Inches(Within)}";
}

/// <summary>An open Ask waiting on a team, as a quiet band: whose it is and what it does. Mine: a team this client holds.</summary>
public sealed record QuietBand(Guid TeamId, int Ordinal, string Team, string Doing, bool Mine);

/// <summary>A target unit as a plain row of the card: its id and its text, the name and any tag.</summary>
public sealed record TargetRow(Guid UnitId, string Text);

/// <summary>One team's answer to a sealed Ask, as its band and a chip.</summary>
public sealed record RevealChip(int Ordinal, string Team, string Choice);

/// <summary>
/// The decision box as a card (UX redesign part 2 → Decision box): the title band, the option tiles grouped by unit, the move's allowance bar,
/// the key caps, and the quiet band for an Ask that is not mine. Words are the server's: a tile's word is its label after the colon.
/// </summary>
public static class DecisionCard
{
    /// <summary>The questions whose options are one unit's actions.</summary>
    public static readonly IReadOnlySet<string> Activations = new HashSet<string>(StringComparer.Ordinal) { AskQuestions.Activate, AskQuestions.ActOrEndPhase };

    static readonly IReadOnlySet<string> Deploys = new HashSet<string>(StringComparer.Ordinal)
        { AskQuestions.Deploy, AskQuestions.DeployScouts, AskQuestions.DeployAmbusher, AskQuestions.DeployReinforcement };

    const int ShortTitle = 36;

    public static string Inches(double d) => $"{Math.Round(d, 1):0.#}\"";

    public static string KeyCap(int key) => key == 10 ? "0" : key > 0 ? key.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";

    /// <summary>The icon of an action word the rulebook uses; null for any other.</summary>
    public static string? ActionIcon(string? word) => word?.Trim().ToLowerInvariant() switch
    {
        "hold" => "hold", "advance" => "advance", "rush" => "rush", "charge" => "charge", "shoot" => "shoot",
        _ => null,
    };

    /// <summary>A label's word after the colon the scheduler prints ("Red unit 1: Hold" is "Hold"); the label itself without one.</summary>
    public static string Word(string label)
    {
        var at = label.IndexOf(": ", StringComparison.Ordinal);
        return at < 0 ? label : label[(at + 2)..];
    }

    public static CardHead Head(Ask ask, Projection p, Names n)
    {
        var acting = HeaderView.ActionFrame(p)?.Context;
        string? Actor() => acting?.ActorUnitId is { } u ? n.Unit(u) : null;
        if (ask.Legal is MoveRegion m)
        {
            var unit = m.ModelIds.Count > 0 && p.Models.GetValueOrDefault(m.ModelIds[0]) is { } lead ? n.Unit(lead.UnitId) : Actor();
            if (ask.Rule is { } moves) return new CardHead("advance", moves, unit, OfRule(ask));
            var gone = TargetGone(ask, p) ? ask.Prompt : null;
            if (MoveRuler.IsDisembark(m)) return new CardHead("advance", "Disembark", unit, gone);
            // A move that is not the acting unit's own action move (the charged unit's close-in, p.9; a consolidation, p.10, in the melee's
            // frame) is titled by its frame's current outline step, the book's name for it, where the frame has one.
            var frame = ask.FrameId is { } fid ? p.Stack.FirstOrDefault(f => f.Id == fid) : null;
            var leadUnit = m.ModelIds.Count > 0 ? p.Models.GetValueOrDefault(m.ModelIds[0])?.UnitId : null;
            var own = frame is null || frame.Id == HeaderView.ActionFrame(p)?.Id && (leadUnit is null || leadUnit == acting?.ActorUnitId);
            if (!own && HeaderView.Outline(frame!).FirstOrDefault(o => o.State == OutlineState.Current) is { } step) return new CardHead("advance", step.Label, unit);
            var action = acting?.Action;
            var (reach, some) = Reach(m);
            return new CardHead(ActionIcon(action) ?? "advance", action ?? "Move", unit, gone ?? some, reach);
        }
        if (ask.Legal is Assignment) return new CardHead("shoot", "Shoot", Actor());
        var icon = ask.Question switch
        {
            _ when Activations.Contains(ask.Question) => "activation",
            _ when Deploys.Contains(ask.Question) => "army",
            "remove_casualties" => "wound",
            "charge_target" => "charge",
            "takedown_target" or "strike_back" or "counter" => "melee",
            "shoot_or_not" => "shoot",
            "cast" or "spell_targets" or AskQuestions.SpendTokens => "cast",
            AskQuestions.EndRound or AskQuestions.Confirm or AskQuestions.GameOver => "ready",
            _ when ask.Legal is MarkerPlacement => CarriedMarkers.Icon,
            _ => "activation",
        };
        if (ask.Legal is MarkerPlacement drop) return new CardHead(icon, $"Place {n.Marker(drop.MarkerId)}", null, ask.Prompt);
        if (ask.Rule is { } rule) return new CardHead(icon, rule, Actor(), OfRule(ask));
        if (ask.Question == AskQuestions.GameOver) return new CardHead(icon, "End or continue?", null, ask.Prompt);
        if (ask.Question == AskQuestions.SpendTokens) return new CardHead(icon, "Spend extra tokens", null, ask.Prompt);   // the spell's cost is already paid
        return ask.Prompt.Length <= ShortTitle && !ask.Prompt.Contains('\n')
            ? new CardHead(icon, ask.Prompt)
            : new CardHead(icon, RosterView.Words(ask.Question.Replace('_', ' ')), null, ask.Prompt);
    }

    /// <summary>What a rule's Ask says after its name, a sentence of its own: "Wave-Step: rolled 3, move up to 2\"" is "Rolled 3, move up to 2\"".</summary>
    static string OfRule(Ask ask) => AfterRule(ask, ask.Prompt) is { Length: > 0 } said ? char.ToUpperInvariant(said[0]) + said[1..] : ask.Prompt;

    static string AfterRule(Ask ask, string text) => ask.Rule is { } rule && text.StartsWith(rule + ": ", StringComparison.Ordinal) ? text[(rule.Length + 2)..] : text;

    /// <summary>The acting unit's charge move once its target is gone (3.6.1 p.7: it "may complete its move in any direction and ends its activation"): the
    /// Ask names nothing to make contact with, and its prompt says so.</summary>
    public static bool TargetGone(Ask ask, Projection p) => ask is { Rule: null, AllowPass: true, Legal: MoveRegion { ContactWith: null or { Count: 0 } } m }
        && HeaderView.ActionFrame(p) is { Context: { Action: "Charge", ActorUnitId: var actor } } frame && frame.Id == ask.FrameId
        && m.ModelIds.Count > 0 && p.Models.GetValueOrDefault(m.ModelIds[0])?.UnitId == actor;

    /// <summary>
    /// The options as tiles. An activation's options are grouped by unit, each run of options naming the same pieces with the same note one
    /// group, its note once; any other Ask's options are one group. The keys are the numbered list's, so they continue across groups.
    /// </summary>
    public static IReadOnlyList<OptionGroup> Groups(Ask ask, IReadOnlyList<AskOption> shown, IReadOnlyList<(int Key, string Label, string OptionId)> numbered,
        Projection p, GameInfo game, Names n, IReadOnlyDictionary<Guid, int> maxWounds)
    {
        var activation = Activations.Contains(ask.Question);
        int KeyOf(AskOption c) => numbered.FirstOrDefault(x => x.OptionId == c.Id).Key;
        OptionTile Tile(AskOption c, bool byUnit)
        {
            var word = byUnit ? Word(c.Label) : AfterRule(ask, c.Label);
            var icon = ActionIcon(word) ?? (activation && byUnit ? "activation" : ask.Question == "cast" ? "cast" : null);
            return new OptionTile(c.Id, KeyOf(c), word, icon, c.Pieces, c.Label);
        }
        if (!activation) return shown.Count == 0 ? [] : [new OptionGroup(null, null, 0, null, shown.Select(c => Tile(c, false)).ToList(), null)];
        var groups = new List<OptionGroup>();
        for (var i = 0; i < shown.Count;)
        {
            var j = i + 1;
            while (j < shown.Count && shown[j].Note == shown[i].Note && shown[j].Pieces.SequenceEqual(shown[i].Pieces)) j++;
            var run = shown.Skip(i).Take(j - i).ToList();
            var unit = DecisionView.UnitNamed(run[0].Pieces, p);
            var ordinal = unit is { } u && n.TeamOfUnit(u) is { } t ? game.Teams.FirstOrDefault(x => x.Id == t)?.Ordinal ?? 0 : 0;
            groups.Add(new OptionGroup(unit, unit is { } id ? n.Unit(id) : null, ordinal, unit is { } uid ? UnitPips(p, uid, maxWounds) : null,
                run.Select(c => Tile(c, unit is not null)).ToList(), run[0].Note));
            i = j;
        }
        return groups;
    }

    /// <summary>The unit's wound pips as the unit card draws them (UnitCardContent.PipsOf): wounds left over its models not removed, past twelve
    /// <c>left/max</c>, so a large unit's pips do not squeeze its name out of the row.</summary>
    public static string UnitPips(Projection p, Guid unitId, IReadOnlyDictionary<Guid, int> maxWounds)
    {
        var models = p.Models.Values.Where(m => m.UnitId == unitId).Select(m => (M: m, Max: maxWounds.GetValueOrDefault(m.Id, 1))).ToList();
        var left = models.Where(x => !(x.M.Location is OnShelf && x.M.Wounds >= x.Max)).Sum(x => Math.Max(0, x.Max - x.M.Wounds));
        return UnitCardContent.PipsOf(left, models.Sum(x => x.Max));
    }

    /// <summary>The spell tokens a caster has left, in words, for its row of the token spend; the Ask's max for a model the projection lacks.</summary>
    public static string TokensLeft(Projection p, Guid modelId, int max)
    {
        var n = p.Models.GetValueOrDefault(modelId)?.SpellTokens ?? max;
        return $"{n} token{(n == 1 ? "" : "s")} left";
    }

    /// <summary>The bar over the held models' readouts (MoveRuler.Read): the farthest one's distance over what it may walk, one past that first; with the move's
    /// jump (JumpOf), the longest one taken by its rule beside it.</summary>
    public static AllowanceBar Bar(IEnumerable<RulerReadout> readouts, double allowance, double? minimum, JumpOffer? jump = null)
    {
        var all = readouts.ToList();
        var farthest = all.MaxBy(r => (r.OverAllowance, r.Distance));
        return new(farthest?.Distance ?? 0, farthest?.Own ?? allowance, minimum, jump is null ? null
            : new JumpBar(jump.Rule, all.Where(r => r.Jump?.Rule == jump.Rule).Select(r => r.Jump!.Length).DefaultIfEmpty(0).Max(), jump.Within));
    }

    /// <summary>The jump a move's bar shows: the one most of its models are offered; null when none is.</summary>
    public static JumpOffer? JumpOf(MoveRegion legal) => legal.Jumps?.MaxBy(o => o.ModelIds.Count);

    /// <summary>A move's walk and jump as the card's title has them when every model has the same (`12" + Teleport 6"`), else a line for the models of each offer
    /// (`4 of 5 models: 12" + Teleport 6"`); neither when it offers none.</summary>
    static (string? Reach, string? Some) Reach(MoveRegion m)
    {
        if (m.Jumps is not { Count: > 0 } offers) return (null, null);
        string Of(JumpOffer o) => $"{Inches(Math.Max(0, m.Allowance - o.Less))} + {o.Rule} {Inches(o.Within)}";
        var same = offers.GroupBy(Of).Select(g => (Reach: g.Key, Models: g.SelectMany(o => o.ModelIds).Distinct().Count())).ToList();
        if (same is [var only] && only.Models == m.ModelIds.Count) return (only.Reach, null);
        return (null, string.Join("\n", same.Select(x => $"{x.Models} of {m.ModelIds.Count} models: {x.Reach}")));
    }

    /// <summary>One band per team an open Ask waits on, in Ask order, each team and question once; my teams' first.</summary>
    public static IReadOnlyList<QuietBand> Quiet(Projection p, GameInfo game, IReadOnlyCollection<Guid> mine)
    {
        var n = new Names(game, p);
        return p.OpenAsks.Values.OrderBy(a => a.Ask.Id)
            .SelectMany(a => a.Ask.Teams.Where(t => !a.Answers.ContainsKey(t)).Select(t => (Team: t, Doing: Doing(a.Ask, p, n))))
            .Distinct()
            .Select(x => new QuietBand(x.Team, game.Teams.FirstOrDefault(t => t.Id == x.Team)?.Ordinal ?? 0, n.Team(x.Team), x.Doing, mine.Contains(x.Team)))
            .OrderByDescending(b => b.Mine).ToList();
    }

    /// <summary>The tag after a target's name when the Ask lists it as the acting unit's closest valid target.</summary>
    public const string ClosestTag = "closest";

    /// <summary>The targets an Ask lists as closest (a charge's pieces, a shot's assignment); empty for any other.</summary>
    public static IReadOnlyList<Guid> Closest(Ask ask) => ask.Legal switch
    {
        PieceSelection s => s.Closest ?? [],
        Assignment a => a.Closest ?? [],
        _ => [],
    };

    /// <summary>A target's row text: its name, then <c>· closest</c> when the Ask lists it.</summary>
    public static string TargetText(Ask ask, Guid unit, string name) => Closest(ask).Contains(unit) ? $"{name} · {ClosestTag}" : name;

    /// <summary>declare_targets' rows under the weapon-group chips: each closest unit, in the Ask's order, named and tagged.</summary>
    public static IReadOnlyList<TargetRow> ClosestRows(Ask ask, Names n) =>
        ask.Legal is Assignment ? Closest(ask).Select(u => new TargetRow(u, TargetText(ask, u, n.Unit(u)))).ToList() : [];

    /// <summary>The waiting band's and header's lead: "Waiting for Team 2".</summary>
    public static string WaitingFor(string team) => $"Waiting for {team}";

    /// <summary>What a team is doing while its Ask is open, as the waiting band and the header's waiting line say it: the scheduler's and the
    /// common steps' words (activating, deploying, removing casualties…), else the title that team's own card shows, so a charged unit's
    /// "Strike back?", a melee's "Consolidation" or "Close in" and a unit's own "Advance" read as the decision it is.</summary>
    public static string Doing(Ask ask, Projection p, Names n) =>
        (ask.Legal is MoveRegion ? null : Known(ask.Question)) ?? (Head(ask, p, n).Title is { Length: > 0 } title ? title : RosterView.Words(ask.Question.Replace('_', ' ')));

    static string? Known(string question) => question switch
    {
        AskQuestions.Activate or AskQuestions.ActOrEndPhase => "activating",
        AskQuestions.Deploy or AskQuestions.DeployScouts or AskQuestions.DeployAmbusher or AskQuestions.DeployReinforcement => "deploying",
        "declare_targets" => "declaring targets",
        "remove_casualties" => "removing casualties",
        AskQuestions.SpendTokens => "spending tokens",
        AskQuestions.EndRound => "ending the round",
        "cast" => "casting",
        _ => null,
    };
}
