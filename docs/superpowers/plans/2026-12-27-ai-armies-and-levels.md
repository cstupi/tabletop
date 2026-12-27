# AI armies, styles and Hard: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans (one session, tasks in order).

**Goal:** five random AI armies with play styles, a stronger Medium, and a Hard that looks ahead.

**Architecture:** every preference stays in `Weights`; the strength of Normal as released is kept as `Weights.First`, which Easy plays with and the
simulator measures against. Hard re-ranks Medium's best plans by estimating the enemy's replies on a copy of the position. The seat's army is a
function of the seat's id, so nothing new is stored.

**Tech stack:** .NET 10, xUnit, SvelteKit viewer (vitest), Godot client.

**Spec:** `docs/superpowers/specs/2026-12-27-ai-armies-and-levels-design.md`

## Global constraints

- `ai/` references `libs/` only and names no rule as legal or not; `BoundaryTests` holds it.
- 10 s an activation on every level. Every army exactly 1,000 points of 3.6, no base under 32 mm.
- Medium stronger than `first`, Hard than Medium, on seeds not used for tuning; the spec holds the measured scores.
- No refused answer and no fallback in any simulated game.

## Review focus

- The level changes mid-game: the army and style stay.
- A set-aside unit no question offers again, or that cannot be placed anywhere: the AI passes and the game goes on.
- The time limit is hit in the look-ahead: Hard plays Medium's best, never nothing.
- The look-ahead when the enemy has no unit left on the table, or the AI has one unit.
- An undo to before the activation Hard is thinking about: its answer is dropped as Medium's is.

## Tasks

### 1. Levels
Files: `ai/ComputerPlayer.cs`, `ai/Thinking/{Levels,Weights}.cs`, `sim/Computer/*`, tests.
- [x] `enum ComputerLevel { Easy, Medium, Hard }`; `Weights.First` (the released values), `Weights.Medium`; Easy uses `First`.
- [x] sim players `hard, medium, easy, first, random, fallback`; `first` plays every activation's best under `Weights.First`.
- [x] `LevelTests`: Easy draws as before; `first` and Medium take the best.

### 2. Medium
Files: `ai/Thinking/*`.
- [x] Measure each candidate change alone with `sim -- computer --a medium --b first`; keep what wins; confirm on fresh seeds.
- [x] A term that is new has a weight that is 0 in `First`, and a table in `SetTablesTests`.

### 3. Hard
Files: create `ai/Thinking/Foresight.cs`; `Battle` gains a constructor for a position after a plan.
- [x] `Foresight.Rank(Battle, Weights, IReadOnlyList<Plan>, Deadline) → IReadOnlyList<Plan>`: the best distinct plans, each less what the enemy's best replies then earn.
- [x] Tests: passes over the best single activation when the reply loses more; returns the given order when the deadline has passed; one unit; no enemy.

### 4. Armies and styles
Files: `ai/Armies/*.json`, `ComputerArmies.cs`, `Styles.cs`, fixtures, `ai/Answers/{Deployment,Ambushing}.cs`.
- [x] Fixture lists built from the book dump with book prices; `ComputerArmyTests` a theory over all five; `ComputerArmiesTests`: 1,000 points, bases, fresh ids.
- [x] `ComputerArmies.All(gameRules)` → `(Name, Style, Points)`; `For(gameRules, name)`; `Weights` changed by the style of the army on the AI's board.
- [x] Setting aside before deployment and arriving, by weighing places; tests for both and for passing.

### 5. Host and clients
Files: `libs/Tabletop.Protocol/Computers.cs`, `server/game/Computer/*`, `GameSession.{Computer,EndSetup}.cs`, `client/src/Core/TeamColumns.cs`, `viewer/src/lib/lobby/*`, wire generation, tests.
- [x] `ComputerOffer(Levels, GameRules, RuleSet, Armies)`, `ComputerArmy(Name, Style, Points)`, `ComputerSeats.ArmyOf(offer, seatId)`: the seat id's last eight hex digits, modulo the armies. Same in TypeScript, with a shared test vector.
- [x] Row text `Orc Marauders · Aggressive · 1,000 pts`; levels Easy, Medium, Hard.
- [x] The level changed keeps the army, in the lobby and while deployment waits.

### 6. Validation
- [x] Both scores, every army on every level, style round robin, timing; full test suites; a game in Godot and one in the browser.
- [x] `ai/AGENTS.md`, `sim/AGENTS.md`, `docs/schema.md`, `docs/shipped.md`; PR.
