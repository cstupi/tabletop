# AI opponent implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans, task by task. Steps use checkbox (`- [ ]`) syntax.

**Goal:** a player adds an Easy or Normal AI to an empty team and plays a whole Grimdark Future 3.6.1 game against it.

**Architecture:** `ai/` (`Tabletop.Ai`) is a headless client: socket messages in, commands out, `libs/` the only references. `server/game/Computer/` seats it
as an in-process `ISessionClient` behind an interface the host owns. The simulator plays it through the same class.

**Tech stack:** C# / .NET 10, xUnit, Postgres migration, Godot client (C#), viewer (Svelte/TS, vitest).

**Spec:** `docs/superpowers/specs/2026-12-26-ai-opponent-design.md`

## Global constraints

- `Tabletop.Ai` references only `Tabletop.Protocol`, `Tabletop.Content`, `Tabletop.Geometry`. Only `server/game/Computer/ShippedComputers.cs` and `sim/` name `Tabletop.Ai`.
- 10 seconds at most from an activation's question opening to its answer; other answers under 0.5 s; about 1 s between shown steps; at most half the cores.
- Never: dice seed, sealed answers, Undo, menu edits, an answer *strict* would refuse, an answer to `end_round` while a human holds a seat.
- Army exactly 1,000 points. Rows named `AI · Easy`, `AI · Normal`. Offered only with `grimdark-future-3.6`, alternating activation, exactly two teams, a human on the other.
- No filler in player-visible text; lobby rows and buttons keep their places.
- TDD. New files under 500 lines. All work in one PR from `feat/ai-opponent`.

## Review focus

1. The player undoes while the AI is thinking: the stale answer is dropped and it thinks again (Task 6).
2. The server restarts between the AI's deploy pick and its placement: play goes on (Task 6).
3. The player's list has units or rules the AI does not know (aircraft, transports, casters, 40 models): no exception, no time over (Tasks 3, 4, 7).
4. No legal spot: a crammed deployment zone, a unit walled in: it places what it can legally or passes, never stops (Tasks 2, 4).
5. The human leaves or closes the browser on the AI's turn: the game is not lost, nor kept in memory for good (Tasks 5, 6).

## Interfaces

```csharp
// ai/ (Tabletop.Ai)
public enum ComputerLevel { Easy, Normal }
public sealed record ComputerMove(Command Command, string? Reason, bool Activation);
public sealed class ComputerPlayer(ComputerLevel level, ulong seed, Weights? weights = null)
{
    public void Receive(SocketMessage message);                                   // Welcome, GameInfo, Board, Events, ModelFacts, Refused; others ignored
    public bool Owes { get; }                                                     // a question to answer or a picked unit to place
    public ComputerMove? Decide(TimeSpan limit, CancellationToken stop);          // null when it owes nothing
    public ComputerMove? Fallback();                                              // legal from the shape of the legal set alone
}
public static class ComputerArmies { public static Army For(string gameRules); public static bool Plays(string gameRules); public static int Points(Army army); }
// ai/Thinking/
sealed class Table                 // read-only view of one position: units, bodies, volumes, facts, who has activated
static class Wounds { static double Shooting(UnitView from, UnitView at, double distance, bool cover, bool moved); static double Melee(UnitView from, UnitView at, bool charging); static double Worth(UnitView u, double wounds); }
sealed class DangerMap(Table t, Guid team, Weights w) { double At(Point2 spot, UnitView unit, bool cover); }
enum JobKind { Take, Hold, Kill, Safe, Help }
sealed record Job(JobKind Kind, Guid Unit, Guid? Marker, Guid? Target, Guid? Helps);
sealed record Plan(Guid Unit, string Action, Point2 Spot, Guid? Target, double Score, Reason Why);
static class Planner { static IReadOnlyList<Plan> Rank(Table t, Weights w, Deadline d); }   // best first

// server/game/Computer/
public interface IComputerOpponents { bool Plays(string gameRules); ArmySnapshot Army(string gameRules, Guid id); IComputerOpponent Seat(string level, ulong seed); IReadOnlyList<string> Levels { get; } }
public interface IComputerOpponent { void Receive(SocketMessage m); bool Owes { get; } (Command Command, string? Reason, bool Activation)? Decide(TimeSpan limit, CancellationToken stop); (Command Command, string? Reason, bool Activation)? Fallback(); }

// libs/Tabletop.Protocol
Participant.Computer : string?          // "easy" | "normal"; null on a person's seat; omitted from the wire when null
Participant.HasArmy  : bool             // ArmyId or Computer
AddComputer(Guid TeamId, string Level) : LobbyEdit;  SetComputerLevel(Guid ParticipantId, string Level) : LobbyEdit;  RemoveComputer(Guid ParticipantId) : LobbyEdit
Welcome.Computers : ComputerOffer?      // levels, game rules, army name and points; null: Add AI is not offered
AnswerAsk.Reason : string?  → AskAnswered.Reason : string?   // the host keeps it from a computer seat only
```

### Task 1: the module and its army

**Files:** create `ai/Tabletop.Ai.csproj`, `ai/AGENTS.md`, `ai/Armies/ComputerArmies.cs`, `ai/Armies/battle-brothers.json` (embedded), `tests/Tabletop.Ai.Tests/{ComputerArmiesTests,BoundaryTests}.cs`; add both to `Tabletop.sln`.

- [ ] Tests: `The_army_is_exactly_1000_points` (sum of `Unit.Points` is 1000; 90 on the hero, 155, 135, 150, 210, 260); `Its_units_and_weapons_are_the_specs_table`; `It_holds_no_spell_transport_ambush_scout_aircraft_or_artillery`; `The_module_references_libs_only` (referenced assemblies starting `Tabletop.` ⊆ the three); `Only_the_host_registration_and_the_simulator_name_it` (scan `*.csproj` and `*.cs`). Ids are fixed in the file; two games' snapshots get fresh ids.
- [ ] In `tests/Tabletop.Management.Tests`: the shipped army equals what the importer makes of the same Army Forge list (stats, weapons, bases, joined hero), so it cannot drift from an imported one.
- [ ] Implement, run, commit.

### Task 2: following a game and always having a legal answer

**Files:** `ai/ComputerPlayer.cs`, `ai/Following.cs` (messages → `Board`, `Projection` through `EventApplier`, `ModelFacts`), `ai/Answers/Fallback*.cs`, `ai/Thinking/Table.cs`; tests `FollowingTests`, `FallbackTests`; simulator `sim/Answers/ComputerAnswers.cs`, a `Computer` option on scenarios.

- [ ] Tests: `Owes` true for an open question to its team, false after its answer, false for `end_round` with a human seat and true without; true between a deploy pick and the placement; after an `Undone` it matches the position undone to. `Fallback` answers each of the eight legal sets inside the set; a move stands still or passes; a crowded zone still yields a placement or none, never a throw.
- [ ] Implement. The simulator plays both seats with `Fallback` only: `dotnet run --project sim -- computer --seeds 1..10` ends every game with no refusal. Commit.

### Task 3: speed first, with estimates and danger

**Files:** `ai/Thinking/{UnitView,Wounds,DangerMap,Weights,Deadline}.cs`; tests `WoundsTests`, `DangerMapTests`; `sim/Timing/ComputerTiming.cs` (`timing computer`).

- [ ] Tests with hand-worked values: 5 shots Quality 3+, AP(1), Defense 4+ → 5·(4/6)·(4/6) = 2.222; Blast(3) at 5 models ×3, at 1 model ×1; Deadly(3) on Tough(3) ×3, on Tough(1) ×1; cover +1 Defense; out of range 0; a rule it does not know changes nothing. Danger: 0 outside every reach, positive inside; an activated enemy counts half.
- [ ] Timing case: AI army against a 1,000-point horde on the terrain-heaviest predefined table; print worst and median activation. Set the grid step and exact checks so the worst is under 10 s on 1 core. Record the figures in `ai/AGENTS.md`. Commit.

### Task 4: choosing an activation

**Files:** `ai/Thinking/{Spots,Jobs,Helping,Planner,Reasons,Formation}.cs`, `ai/Answers/{Moves,Targets,Casualties,Reactions,Deployment}.cs`; tests `SetTablesTests`, `DeploymentTests`, `ReasonTests`, `LevelTests`.

- [ ] Set tables, one right idea each: `Shoots_from_outside_the_enemys_reach`, `Stops_outside_charge_range`, `Takes_a_free_marker`, `Moves_a_friendly_unit_out_of_the_way_first`, `Kills_the_unit_in_the_way_first`, `AP_goes_at_the_high_Defense_unit`, `Blast_goes_at_the_big_unit`, `Prefers_an_enemy_not_yet_activated`, `Holds_the_marker_it_would_lose_by_leaving`.
- [ ] `Decide` returns within its limit with the clock forced to run out at once (a legal move, no exception); a unit walled in passes or holds.
- [ ] Easy: over 1,000 seeded draws half are the best plan (45–55%), the rest among the next three, none scoring below holding still.
- [ ] Reasons: `Battle Brothers rush to objective 2: nobody holds it`; no digits but an objective's number; nothing about a sealed answer.
- [ ] Implement, commit.

### Task 5: the AI's seat

**Files:** migration `server/management/Persistence/Migrations/043_computer_seat.sql` (`participant.computer text`, check `in ('easy','normal')`; `participant_account_removed_check` allows a computer row, which has no account and a null `left_at`); `libs/Tabletop.Protocol/{Game,Edits,Commands,Events,Wire}.cs`; `server/game/Persistence/*`; `server/game/Session/GameSession.{Lobby,EndSetup}.cs`; `server/management/Games/GameRepository.cs`; `docs/schema.md`.

- [ ] Tests: only the creator adds; refused on a held team, with three teams, on 3.5.1 or Age of Fantasy, under Player turn, with no human on the other team, on an unknown level, with no opponents registered; a third team, another rule set or Player turn removes it; `EndSetup` snapshots its army; adding while deployment waits starts the roll-off; level and removal refused once the log opens; `Leave` of the last human ends the game though an AI sits there; `TeamsReady` counts it; an old game's wire is byte-identical.
- [ ] A person's `AnswerAsk.Reason` is dropped; `Reason` over 160 characters is cut.
- [ ] `GameRowsContract` against memory and Postgres. Commit.

### Task 6: seating it in a live game

**Files:** `server/game/Computer/{IComputerOpponents,ComputerClient,ThinkingSlots,ShippedComputers}.cs`, `GameSession.cs`, `Hydrator.cs`, `Program.cs`; tests `ComputerSeatTests`.

`ComputerClient : ISessionClient` runs one loop: drain messages into the opponent, `Decide` off the mailbox, wait the step pause, send through `ReceiveAsync`. New events cancel a running `Decide`.

- [ ] Tests with a fake opponent: answers its question; a new event cancels and it decides again; refused once → `Fallback`, refused twice → pass or first option; an exception → `Fallback` and an error logged; the session is kept while it `Owes` and released once it does not and no person is connected; hydration with a pick unplaced goes on; two thinking games on one slot take turns inside the limit; never receives another team's sealed answer or the seed.
- [ ] Whole game through `GameServerFactory`: a scripted person against the shipped AI to `game_ended`. Commit.

### Task 7: does it play well

**Files:** `sim/Computer/ComputerMatch.cs` (`computer --games N --a normal --b random|easy|normal`), `tests/Tabletop.Sim.Tests/ComputerMatchTests.cs`, `sim/AGENTS.md`.

- [ ] 100 games, sides swapped, over the predefined tables: 0 refusals, 0 fallbacks, no activation over 10 s, every game ends by its rules; Normal ≥ 95% against random, ≥ 65% against Easy (a draw is half). Tune `Weights` only.
- [ ] 20 games against each list in `sim/Lifecycle/Armies/3.6` and one with aircraft, transport and caster: no exception.
- [ ] Watch several recordings in the viewer; fix what looks senseless, each with a set table. Commit.

### Task 8: both clients

**Files:** `client/src/Core/{TeamColumns,LobbyEdits,WaitingView,LogText,CombatLog*}.cs`, `client/src/Panels/{TeamColumnsPanel,WaitingPanel}.cs`; `viewer/src/lib/lobby/{teamColumns.ts,lobbyEdits.ts,TeamColumns.svelte}`, the viewer's log and `apply.ts`; regenerated `wire.generated.ts`.

- [ ] Tests in both: **Add AI** beside Join on an empty team, the creator's only, a menu of Easy and Normal; disabled with its reason (`Needs Grimdark Future 3.6`, `Needs alternating activation`, `Needs two teams`, `Take the other team first`); absent without `Computers`; the AI's row with level menu, Remove and `Battle Brothers · 1,000 pts`; ready without an `ArmyId`; the reason is one line under the activation's header in both logs, and in a replay.
- [ ] Implement; screenshots under Xvfb; commit.

### Task 9: play it, document it, ship it

- [ ] One whole game by hand in Godot, lobby to end screen; one in the browser; close and reopen during the AI's turn; undo into its activation.
- [ ] `ai/AGENTS.md`, root `AGENTS.md` table, `server/game`, `sim`, `docs/architecture.md:167` and `docs/design/README.md:199` (the action-space claim), `docs/shipped.md`; production `Dockerfile`s copy `ai/`.
- [ ] Every suite, `check-client`, rules suite, lifecycle; a fresh reviewer over the whole branch; security review; fetch; PR closing #38.
