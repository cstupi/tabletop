# The roll-off winner chooses a deployment side (#201)

## Rule

GF v3.6.1 p.6: the roll-off winner "first chooses one long table edge to deploy on and then places one unit fully within 12” of
their table edge"; the opponent deploys "within 12” of the opposite table edge". Before this change each team's zone was fixed by
its team number, so a winner who wanted the other side got a warning (Warn) or a refusal (Strict), and the computer opponent
deployed into its own zone, on the winner's side.

## Behaviour

The winner chooses by placing. There is no separate question.

- While no model is on the table, the roll-off winner's placement fully within the other team's zone is legal under every
  enforcement setting.
- The two zones then change hands. Everything that reads a team's zone follows: the breach check, Scouts' reach, the computer
  opponent, both clients' drawings, and the markers Sabotage and Demolition give each team.
- The first deploy prompt reads "Deploy one unit in either deployment zone".
- Undoing the placement undoes the choice.
- Two zones only. Free-for-all corners (p.50) keep their assigned zones.
- A placement partly in the other zone, or outside both, is judged as before.

## Structure

- `ZonesSwapped(TeamOrdinalA, TeamOrdinalB)` is a new `StateChange`. The C# and TypeScript appliers swap the two shapes in the
  projection's board. The logged zones are therefore `Projection.Board.Table.Zones`; `GameState.Board` keeps the setup's.
- `IGameRules.DeploymentSideChange(state)` returns the swap when, in round 0's deployment phase with two zones, every model on the
  table is the winner's and fully within the other team's zone. `SchedulerBase.Advance` appends it. As an engine event it has no
  actor, so undo takes it back with the placement before it.
- `ZoneBreach` judges the choosing placement against the other zone.
- The computer opponent needs no change: it reads its zone from its own replayed projection.

## Not covered

An installed client older than this change does not know `zones_swapped` and would fail to replay a game holding it. Protocol
version is left at 5, as when earlier event kinds were added.

## Checks

1. Winner places in the other zone under Strict: accepted, zones swap, the opponent is refused on that side and accepted on the other.
2. Winner places in their own zone: no swap.
3. The opponent, or the winner once a model is down, cannot swap.
4. Undo returns the zones.
5. Both appliers agree on a log holding the event.
