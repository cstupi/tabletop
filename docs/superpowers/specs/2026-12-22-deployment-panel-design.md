# Deployment panel

Owner, 2026-12-22, on the client's setup and deployment: *"We need to clearly indicate state to the user about what something is
(activated, set aside, ambushing, in transport etc)"*. They chose the Deployment mock-up (artifact "Play screen options" →
Deployment), without the "click inside your zone to place" hint and the "Your deployment zone" legend.

## Problem

- The roster's deployment rows mark ○ / ✓ / — and a rule chip that shows whether the unit is set aside or only may be (`SetAsideView.Of`);
  set aside, in a transport and reserve read alike, and nothing counts what is left to place.
- The header reads `Deployment · Team 2's turn` and a waiting line `Team 1: deploy`; its dots count acted units, always 0 in deployment.
- The unit to deploy is picked from the decision box's tiles, away from the roster that holds the same units.

## Design

### The panel (the roster during deployment)

While the scheduler's phase is `deployment` or `scouts` (round 0) the roster draws `DeploymentView` in its own `HudFrame` slot, so no
frame row changes. One section per team, mine first, each headed by its band and `N to place`. Rows are grouped, each group with its
count, empty groups left out:

| Group | A unit is in it when | Row badge |
| --- | --- | --- |
| To place | a model on the shelf, not set aside, no reserve, not inside a model | `Being placed` while in hand (mine, a teammate's, or the other team's mid-deploy); otherwise none, the group heading says it |
| Placed | a model on the table | none, the heading says it (the name dimmed) |
| In a transport | every model inside a model | the transport's name |
| Set aside | the `set-aside` condition | the rule's name from `SetAsideRules`, else none |
| Reserve | `RosterView.ReserveOf` names it | its `Reserve: …` text |

`Carrying {units}` goes on any unit whose models hold passengers. A badge never repeats its group heading. Every badge is a small solid
tag tinted by its state (`Ui` colours, no literals; `Being placed` in the accent itself); the rule's text is the set-aside badge's tooltip.

The panel keeps one grid: every text, heading and band label starts `S` in from the fill edge and every count, badge and button ends `S`
in from it. A row is one line as tall as a badge: the name takes the room left and trims, its badges sit against the actions. Place and ⋯
are columns, each standing on every row of a team once one of its rows has that action (unseen where the row has none), so badges and
buttons line up down the team. Vertically: rows touch, `XS` inside; a heading `XS` over its rows; `M` between groups; `L` between teams.

Row actions, on my team's rows only (none for a watcher or a replay):
- **Place** on a row my open deploy Ask's eligible set holds (`DeployView.Pickable`): picks it, as the decision box's tile did.
- **⋯** where `MenuModel.ForRosterUnit` has items (Set aside / Return to deployment, Put in transport: X, Take out of transport): the same
  menu the roster's right-click opens. No new command.

Placed units have no action: the server has no command to take one back (strict refuses a table → shelf hand move); Undo does.

### The banner (the header's third line during deployment)

The header's top line already names the phase (`Deployment`, `Scouts`). `DeploymentView.Line` replaces the waiting line with
- my deploy Ask open: `Your turn: place one unit` (Scouts: `Your turn: place a Scout`), in my team's colour;
- my team's unit in hand: `Placing {unit}`;
- another team's turn: `{Team} is placing a unit`, in its colour;

then the units each team has left, other teams first: `· Team 2: 1 left · You: 2 left`, `all placed` at none. An account holding several
teams, and a watcher, read every team by name.

### The decision box

- A deploy pick (`deploy`, `deploy_scouts`) of shelved units draws no card: the panel's Place answers it (`DecisionBox.PickDeploy(unit)`,
  the tile's own toggle). A pick that allows a pass keeps the card with only its Pass.
- The placement card loses its prompt "Click the table where the unit goes"; the teammate line, the gate reasons and Place stay.
- Ambush, Reinforcement and re-deploy picks after round 0 are unchanged.

## Not in this change

The lobby, the terrain/objectives/zones tools, the play roster outside deployment, the browser viewer.

## Tests

`DeploymentViewTests` (Core): grouping for each state, counts, the transport's `Carrying`, set aside with and without a rule, Place only on
the eligible set of my open Ask, no actions for a watcher, banner texts for my turn, my unit in hand, another team's turn, Scouts, watcher.
`HeaderViewTests` for the deployment top line. Godot: the panel, the hidden pick card and the placement card checked in the running client
with screenshots for the pull request.
