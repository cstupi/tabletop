using Tabletop.Protocol;

namespace Tabletop.Client.Core;

/// <summary>Where a unit stands during deployment, one group each (spec 2026-12-22-deployment-panel-design.md).</summary>
public enum DeployGroup { ToPlace, Placed, InTransport, SetAside, Reserve }

/// <summary>A state word's kind: the panel colours its badge by it.</summary>
public enum DeployBadge { BeingPlaced, Placed, Carrying, InTransport, SetAside, Reserve }

/// <summary>A state as a word on its row; Tip the rule's text where the server sent one.</summary>
public sealed record DeployChip(DeployBadge Kind, string Text, string Tip = "");

/// <summary>A unit's row: its name, its state words, Place when my open deploy Ask names it, InHand while its team is placing it.</summary>
public sealed record DeployRow(Guid UnitId, string Name, IReadOnlyList<DeployChip> Chips, bool CanPlace, bool InHand)
{
    public string Key => $"{UnitId}:{Name}:{string.Join(",", Chips)}:{CanPlace}:{InHand}";
}

public sealed record DeploySection(DeployGroup Group, string Title, IReadOnlyList<DeployRow> Rows);

/// <summary>A team's units grouped by state, mine first; Left the units it still has to place.</summary>
public sealed record DeployTeam(Guid TeamId, int Ordinal, string Name, bool Mine, int Left, IReadOnlyList<DeploySection> Sections);

/// <summary>The panel and the header's banner: whose turn, then what each side has left. BannerOrdinal is the team the banner speaks of.</summary>
public sealed record DeploymentModel(string Banner, bool BannerMine, int BannerOrdinal, IReadOnlyList<DeployTeam> Teams)
{
    /// <summary>What the panel draws, as one string: the panel builds again only when it changes.</summary>
    public string Key => string.Join("|", Teams.Select(t => $"{t.TeamId}:{t.Left}:{t.Mine}:" +
        string.Join(";", t.Sections.Select(s => s.Group + "=" + string.Join(",", s.Rows.Select(r => r.Key))))));
}

/// <summary>
/// Deployment as the player reads it: every unit of every team in one of five groups, each state a word, and the banner (my turn, my unit
/// in hand, another team's turn, then the units left per team). The server's phases before round one (`deployment`, `scouts`).
/// </summary>
public static class DeploymentView
{
    public const string Deployment = "deployment", Scouts = "scouts";
    static readonly string[] Titles = ["To place", "Placed", "In a transport", "Set aside", "Reserve"];
    static readonly HashSet<string> PickQuestions = [AskQuestions.Deploy, AskQuestions.DeployScouts];

    /// <summary>The panel replaces the roster: before round one, in deployment or the Scouts phase.</summary>
    public static bool Active(Projection p) => p.Scheduler.Round == 0 && p.Scheduler.Phase is Deployment or Scouts;

    /// <summary>My open deploy Ask: the first open deploy pick addressed to a team of mine that it has not answered.</summary>
    public static Ask? MyPick(Projection p, IReadOnlyCollection<Guid> mine) =>
        p.OpenAsks.Values.OrderBy(a => a.Ask.Id).FirstOrDefault(a => PickQuestions.Contains(a.Ask.Question) && a.Ask.Teams.Any(t => mine.Contains(t) && !a.Answers.ContainsKey(t)))?.Ask;

    /// <summary>The header's third line during deployment: the banner, in my team's colour on my turn.</summary>
    public static WaitLine Line(DeploymentModel m) => new(m.BannerMine, m.BannerOrdinal, m.Banner);

    public static DeploymentModel Of(Projection p, GameInfo game, IReadOnlyList<GameEvent> log, IReadOnlyCollection<Guid> mine, bool watching,
        IReadOnlyDictionary<Guid, SetAsideRule> rules)
    {
        var names = new Names(game, p);
        if (watching) mine = [];
        var pick = MyPick(p, mine);
        var eligible = pick is null ? [] : DeployView.Pickable(p, pick).ToHashSet();
        var inHand = game.Teams.Select(t => DeployView.MidDeploy(p, log, t.Id)).OfType<MidDeploy>().Select(m => m.UnitId).ToHashSet();
        var teams = game.Teams.OrderBy(t => mine.Contains(t.Id) ? 0 : 1).ThenBy(t => t.Ordinal)
            .Select(t => Team(p, game, names, t, mine.Contains(t.Id), eligible, inHand, rules)).ToList();
        var (banner, bannerMine, ordinal) = Banner(p, game, log, names, mine, pick, teams);
        return new DeploymentModel(banner, bannerMine, ordinal, teams);
    }

    static DeployTeam Team(Projection p, GameInfo game, Names names, Team team, bool mine, IReadOnlySet<Guid> eligible, IReadOnlySet<Guid> inHand,
        IReadOnlyDictionary<Guid, SetAsideRule> rules)
    {
        var participants = game.Participants.Where(x => x.TeamId == team.Id).Select(x => x.Id).ToHashSet();
        var rows = new List<(DeployGroup Group, DeployRow Row)>();
        foreach (var u in p.Units.Values.Where(u => participants.Contains(u.ParticipantId)).OrderBy(u => u.Definition.Name, StringComparer.OrdinalIgnoreCase))
        {
            var models = p.Models.Values.Where(m => m.UnitId == u.Id).ToList();
            var chips = new List<DeployChip>();
            DeployGroup group;
            if (models.Count > 0 && models.All(m => m.Location is Inside))
            {
                group = DeployGroup.InTransport;
                var hull = p.Models.GetValueOrDefault(((Inside)models[0].Location).ContainerId);
                chips.Add(new(DeployBadge.InTransport, hull is null ? "In a transport" : $"In {names.Unit(hull.UnitId)}"));
            }
            else if (models.Any(m => m.Location is OnTable)) { group = DeployGroup.Placed; chips.Add(new(DeployBadge.Placed, "✓ Placed")); }
            else if (u.Conditions.Contains(MenuModel.SetAside))
            {
                group = DeployGroup.SetAside;
                chips.Add(rules.TryGetValue(u.Id, out var rule) ? new(DeployBadge.SetAside, $"Set aside · {rule.Name}", SetAsideView.FirstSentence(rule.Text)) : new(DeployBadge.SetAside, "Set aside"));
            }
            else if (RosterView.ReserveOf(p, u) is { } reserve) { group = DeployGroup.Reserve; chips.Add(new(DeployBadge.Reserve, reserve)); }
            else
            {
                group = DeployGroup.ToPlace;
                if (inHand.Contains(u.Id)) chips.Add(new(DeployBadge.BeingPlaced, "Being placed"));   // the group's heading says the rest
            }
            var hulls = models.Select(m => m.Id).ToHashSet();
            var carried = p.Models.Values.Where(m => m.Location is Inside i && hulls.Contains(i.ContainerId)).Select(m => m.UnitId).Distinct()
                .Select(names.Unit).Order(StringComparer.OrdinalIgnoreCase).ToList();
            if (carried.Count > 0) chips.Add(new(DeployBadge.Carrying, $"Carrying {string.Join(", ", carried)}"));
            rows.Add((group, new DeployRow(u.Id, u.Definition.Name, chips, mine && group == DeployGroup.ToPlace && eligible.Contains(u.Id), inHand.Contains(u.Id))));
        }
        var sections = Enum.GetValues<DeployGroup>().Select(g => new DeploySection(g, Titles[(int)g], rows.Where(r => r.Group == g).Select(r => r.Row).ToList()))
            .Where(s => s.Rows.Count > 0).ToList();
        return new DeployTeam(team.Id, team.Ordinal, names.Team(team.Id), mine, rows.Count(r => r.Group == DeployGroup.ToPlace), sections);
    }

    static (string Text, bool Mine, int Ordinal) Banner(Projection p, GameInfo game, IReadOnlyList<GameEvent> log, Names names, IReadOnlyCollection<Guid> mine,
        Ask? pick, IReadOnlyList<DeployTeam> teams)
    {
        var scouts = p.Scheduler.Phase == Scouts;
        int OrdinalOf(Guid team) => game.Teams.FirstOrDefault(t => t.Id == team)?.Ordinal ?? 0;
        string? turn = null; var turnMine = false; var ordinal = 0;
        if (pick is not null)
        {
            turn = scouts ? "Your turn: place a Scout" : "Your turn: place one unit"; turnMine = true;
            ordinal = OrdinalOf(pick.Teams.First(mine.Contains));
        }
        else if (mine.Select(t => (Team: t, Mid: DeployView.MidDeploy(p, log, t))).FirstOrDefault(x => x.Mid is not null) is { Mid: { } mid } placing)
        {
            turn = $"Placing {names.Unit(mid.UnitId)}"; turnMine = true; ordinal = OrdinalOf(placing.Team);
        }
        else if ((p.OpenAsks.Values.Select(a => a.Ask).Where(a => a.Question.StartsWith("deploy", StringComparison.Ordinal)).SelectMany(a => a.Teams).Cast<Guid?>().FirstOrDefault()
            ?? p.Scheduler.ActiveTeamId) is { } other && !mine.Contains(other))
        {
            turn = $"{names.Team(other)} is placing a unit"; ordinal = OrdinalOf(other);
        }
        // "You" only while I hold one team: an account playing both sides reads each team by name. The header's top line names the phase.
        var you = teams.Count(t => t.Mine) == 1;
        var counts = teams.OrderBy(t => t.Mine && you ? 1 : 0).ThenBy(t => t.Ordinal)
            .Select(t => $"{(t.Mine && you ? "You" : t.Name)}: {(t.Left == 0 ? "all placed" : $"{t.Left} left")}");
        return (string.Join(" · ", new[] { turn }.OfType<string>().Concat(counts)), turnMine, ordinal);
    }
}
