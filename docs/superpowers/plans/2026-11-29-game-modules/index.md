# Game modules and Age of Fantasy 3.6 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Split the game server into engine, OPR rules module and host; declare every game system and rule set once; add
Age of Fantasy 3.6 as a playable rule set with its 41 Army Forge books.

**Architecture:** `server/engine/Tabletop.Engine` (game-agnostic) ← `server/rules/opr/Tabletop.Rules.Opr` (GF 3.5.1, GF
3.6, AoF 3.6 and their `Content/`) ← `server/game/Tabletop.GameServer` (host). `libs/Tabletop.Content/RuleSets.cs` is the
one catalog of game systems and rule sets; clients learn rule-set facts from the API.

**Tech Stack:** .NET 10, xUnit, Godot 4.7 C# client, SvelteKit (viewer, web) with vitest, Postgres.

**Spec:** `docs/superpowers/specs/2026-11-29-game-modules-design.md`

## Global Constraints

- Every content hash stays byte-identical through every phase: `sha256:c43d9fb4898fbe174847a458a77b167e6bd561b1f8cff1634654d899eefa457b`
  (3.5.1) and the 3.6 hash pinned in Task 1.1.
- Stored ids keep their values: `grimdark-future`, `grimdark-future-3.6` (`game.game_rules`, `properties.game_rules`);
  `grimdark-future` (`army.game_system`). New: game system `age-of-fantasy`, rule set `age-of-fantasy-3.6`.
- Engine code never names a rule set, game system or `Gf*` type; the compiler enforces it by project references.
- Type names keep their `Gf` prefix. Namespaces: `Tabletop.GameServer.<Folder>` → `Tabletop.Engine.<Folder>` for engine
  folders; `Tabletop.GameServer.Rules.GrimdarkFuture` → `Tabletop.Rules.Opr`.
- Player-visible rule-set text is `RuleSets.DisplayName(ruleSet)` ("Grimdark Future 3.6", "Age of Fantasy 3.6");
  `RuleSet.Label` ("3.5", "3.6", "aof-3.6") appears only in sim suite ids. UI strings stop at the fact; no page citations.
- C# only, TDD, xUnit under `tests/`. Spacing scale rules for any UI touched.
- Run from the worktree `/home/cstupi/src/tabletop/.claude/worktrees/game-modules`; commits end with the session's
  attribution lines. Never `docker compose down -v`.
- `dotnet build && dotnet test` green at the end of every task (E2E excluded by default runsettings).

## Review Focus

1. A 3.5.1 or 3.6 game created before the split hydrates after it on the same property set (no repin): Task 1.3 test
   `Seeded_hashes_match_the_pins` plus the lifecycle run in Task 5.2.
2. A Godot client built before this branch still lists and joins games: every added API/wire field is optional on read,
   protocol version unchanged — Task 3.2 test `Old_shape_still_reads`.
3. An `aof` list imported after this branch never lands in a GF game, and a pre-existing `aof`-imported army (stored as
   `grimdark-future`) still plays GF games — Task 3.1 tests.
4. The game server refuses to start when the catalog and the modules disagree (a rule set with no module, or a module id
   not in the catalog) — Task 1.3 test `Registry_refuses_a_catalog_mismatch`.
5. AoF spells the generator cannot translate are written text-only and are not offered by `GfCasting` — Task 2.2 test
   `Untranslatable_spell_is_text_only`.

## Phases

| Phase | File | Tasks |
| --- | --- | --- |
| 1. Split the game server | `phase-1-split.md` | 1.1 pin 3.6 hash · 1.2 engine project · 1.3 OPR module and registry · 1.4 build, Docker, docs |
| 2. Catalog, generator, AoF content | `phase-2-catalog-aof.md` | 2.1 rule-set catalog · 2.2 generator by rule set · 2.3 AoF rule set |
| 3. Armies and API | `phase-3-armies-api.md` | 3.1 armies by game system and edition · 3.2 rule-set facts on the API |
| 4. Clients | `phase-4-clients.md` | 4.1 Godot client · 4.2 viewer · 4.3 web app |
| 5. Sim | `phase-5-sim.md` | 5.1 suite by rule set · 5.2 AoF lifecycle and full runs |
| 6. Docs | `phase-6-docs.md` | 6.1 architecture, data model, AGENTS |

Phases run in order; tasks inside a phase run in order.
