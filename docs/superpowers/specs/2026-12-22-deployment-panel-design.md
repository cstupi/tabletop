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
frame row changes. One section per team, mine first, each headed by its band and `N to place`, then every unit of the team in one list by
name. Owner, 2026-12-22: *"Don't have buttons jump around. CONSISTENCY."* A row never moves when its unit's state changes, and no
column appears or goes:

| State | A unit has it when | Dot | Words under the name |
| --- | --- | --- | --- |
| To place | a model on the shelf, not set aside, no reserve, not inside a model | ring | `To place`; `Being placed` in the accent while in hand (mine, a teammate's, or the other team's mid-deploy) |
| Placed | a model on the table | success | `Placed` (the name dimmed) |
| In a transport | every model inside a model | success | `In {transport}` |
| Set aside | the `set-aside` condition | warning | the rule's name from `SetAsideRules` (its text the tooltip), else `Set aside` |
| Reserve | `RosterView.ReserveOf` names it | chrome | its `Reserve: …` text |

`Carrying {units}` follows the state on any unit whose models hold passengers. Colours are `Ui`'s, no literals.

Every row is two lines, the name over its state, so names never trim for the state and every row is as tall as the next. Every text and
band label starts `S` in from the fill edge, every button ends `S` in from it. My team's rows always keep the Place and ⋯ columns,
whether or not it is my turn, unseen where the row has nothing there, so a button is always in the same place. Vertically: rows touch,
`XS` inside; `S` under a band; `L` between teams.

Row actions, on my team's rows only (none for a watcher or a replay):
- **Place** on a row my open deploy Ask's eligible set holds (`DeployView.Pickable`): picks it, as the decision box's tile did.
- **⋯** where `MenuModel.ForRosterUnit` has items (Set aside / Return to deployment, Put in transport: X, Take out of transport): the same
  menu the roster's right-click opens. No new command.

Placed units have no action: the server has no command to take one back (strict refuses a table → shelf hand move); Undo does.

### The banner (under the header's first line during deployment)

The header's top line already names the phase (`Deployment`, `Scouts`). Under it, in place of the waiting line (`DeploymentView.Line`):
- the headline, whose turn it is to place, large (`Variation.Headline`, 32 px) in that team's colour: `Your turn to place`, else
  `{Team}'s turn to place` (Scouts: `… to place a Scout`). It stands from the turn's start until the next team's, a unit in hand included.
- a line under it: `Placing {unit}` while that team has a unit in hand, then the units each team has left, other teams first:
  `Team 2: 1 left · You: 2 left`, `all placed` at none.

An account holding several teams reads every team by name. A watcher's and a replay's header keep their own line.

### The decision box

- A deploy pick (`deploy`, `deploy_scouts`) of shelved units draws no card: the panel's Place answers it (`DecisionBox.PickDeploy(unit)`,
  the tile's own toggle). A pick that allows a pass keeps the card with only its Pass.
- The placement card loses its prompt "Click the table where the unit goes"; the teammate line, the gate reasons and Place stay.
- Ambush, Reinforcement and re-deploy picks after round 0 are unchanged.

## Not in this change

The lobby, the terrain/objectives/zones tools, the play roster outside deployment, the browser viewer.

## Tests

`DeploymentViewTests` (Core): each state and its words, one order by name whatever the states, counts, the transport's `Carrying`, set aside with and without a rule, Place only on
the eligible set of my open Ask, no actions for a watcher, headline and line for my turn, a unit in hand, another team's turn, Scouts, watcher.
`HeaderViewTests` for the deployment top line. Godot: the panel, the hidden pick card and the placement card checked in the running client
with screenshots for the pull request.
