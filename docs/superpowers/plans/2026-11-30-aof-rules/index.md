# Age of Fantasy 3.6.1 rules — Implementation Plan (index)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. Executors run on Opus or Sonnet as each task names, never on Fable: Opus for engine and suite work, Sonnet for data, generator, skill pages and docs. One worktree per task under `.worktrees/<task>` on a branch `wt/<task>` from `aof-rules`; at most three executors at once; a spec review and a quality review per task (Opus on engine).

**Goal:** Age of Fantasy 3.6.1 plays by its own book: the AoF core document, AoF's army-book rules and spells all played (0 text-only), every entry covered by a suite game with exact checks, AoF coverage gated, and a whole-list AoF lifecycle shape.

**Architecture:** The core rules are GF 3.6.1's (`OprCore.V36` unchanged); the differences are the AoF core document and one `OprGame` switch (`MarksActivationMoves`). The AoF army books need one predicate (`closest_target`), one unit condition (`activated and moved this round`), a failure branch on a `roll` row, and seven rule reads in `Tabletop.Rules.Opr`. Both clients gain a `closest` tag on target Asks and one hidden bookkeeping condition.

**Tech Stack:** .NET 10 / C# (`server/engine`, `server/rules/opr`, `scripts/ArmyBooks`, `sim`), xUnit, one plain-SQL migration, Godot 4.7 C# client, SvelteKit viewer (Vitest).

**Spec:** `docs/superpowers/specs/2026-11-29-aof-3-6-1-rules-diff.md` (core, table rows, clients, done criteria, rulings 1–5) and `docs/superpowers/specs/2026-11-29-aof-3-6-1-rules-diff-army-books.md` (the hand part, A–G, spells, verification table, ruling 6). The phase files cite their sections and do not restate rule text; executors read both.

## Files of this plan

| File | Tasks |
| --- | --- |
| `index.md` | constraints, review focus, task table, parallel groups, verification |
| `phase-1-core.md` | 1.1–1.4: rulebook pages, the AoF core document, `OprGame.MarksActivationMoves`, zone diagrams |
| `phase-2-army-engine.md` | 2.1–2.7: grammar and migration, closest target, name reads, the G rules |
| `phase-2-army-content.md` | 2.8–2.10: generator, the hand part, regeneration |
| `phase-3-clients.md` | 3.1–3.2: Godot client, viewer |
| `phase-4-suite.md` | 4.1–4.10: scaffolding, army batches, spell tables |
| `phase-5-gate.md` | 5.1–5.3: the gate and seeds, the whole-list lifecycle shape, docs |

Phase 3 (clients) follows Task 2.2, which adds the Ask field the clients read; it runs beside the rest of phase 2.

## Global Constraints

- Grimdark Future does not move: the 3.5.1 and 3.6 hashes in `GameModulesTests.Seeded_hashes_match_the_pins` stay `sha256:c43d9fb4…` and `sha256:aeb3f8a1…`, `GeneratedOutputTests` stays green, and no Grimdark Future game's log gains an event or a recorded key (`OprGame.MarksActivationMoves` false; closest-target keys only for a unit carrying a `closest_target` entry). The AoF pin is updated by every task that edits AoF content.
- No rule-set test in code: no `ruleSet == …`, `GameSystem == …` or `OprGame.Of(state) == OprGame.AgeOfFantasy` branch. A difference by game is a field of `OprGame`, by core version a field of `OprCore`, read as a value.
- `server/engine` names no OPR rule. A rule name lives in `GfNames` or a content file; grammar names are the spec's (`closest_target`, `onFail`).
- Printed text is the authority: every `ruleText` byte for byte from the AoF dump (`.superpowers/armyforge/age-of-fantasy/3.6/`) or, for a core entry, the AoF rulebook page; every check quotes it. AoF citations are `AoF p.N`; no page citation in a player-visible string.
- `*.book.json` and `army-book-rules.part.json` are never edited by hand: author in `Content/age-of-fantasy-3.6/army-rules.part.json`, then `./scripts/army-books generate --rule-set age-of-fantasy-3.6`.
- Test-driven, xUnit under `tests/`; a file over 500 lines is split before a long edit. AoF engine tests are `tests/Tabletop.GameServer.Tests/GfAof*Tests.cs`, run through `Sim.Aof(state, dice…)` (Task 1.2); a behaviour that must not change under Grimdark Future 3.6 is a paired `[Theory]` over `RuleSets.Gf360Id` and `RuleSets.Aof36Id`.
- A suite game holds by construction (`sim/AGENTS.md` → Writing a suite game that holds): placed, scripted, keyed dice, passing on seeds 1–5; never fixed by changing its seed.
- UI text stops at the fact: the tag reads `closest`.
- Work only in the task's worktree; never touch the main checkout, never push `main`, never commit `.env` or `docs/handoff.md`. Each commit ends with the executing session's attribution lines.

## Review Focus

Inputs the spec implies that a task's obvious tests would miss; each is pinned to the task that owns the code.

1. A unit moved outside its own activation (a charged unit's 3" move, a spell's move, a consolidation after another unit's charge) keeps Guarded's +1; a Hold that turns in place keeps it; the condition clears at the next round: Task 1.3.
2. Two targets tied for closest both count; with two weapon groups at two targets only the closest target's attack gets the rule; a strike back gets none: Task 2.2.
3. A log written before the change (no `closest_<unit>` key, no `activated and moved this round` condition) hydrates and plays on: the key reads false and the condition absent, tested by replaying a log with the key stripped (`server/rules/opr/AGENTS.md` → Conventions): Tasks 1.3, 2.2.
4. A Grimdark Future 3.6 game of the same moves writes no `ActivatedAndMoved` `ConditionSet` and no `closest_` key: paired `[Theory]` in Tasks 1.3 and 2.2.
5. Bloodthirsty Fighter's generated attacks add none of their own, and a re-rolled block die counts as it stands: Task 2.7.
6. A Feat declined is not used; a Feat used in one weapon group's attack acts on the other groups of the same shooting and is spent for the game: Task 2.5.
7. An AoF army imported before this plan holds Sergeant, Brace or Aircraft-free units by name only; its game moves to the new set at hydration and plays: Task 1.2's hydration test.

## Task table

| Phase | Tasks (model) | Count | Parallel |
| --- | --- | --- | --- |
| 1 core | 1.1 rulebook pages (S), 1.2 AoF core document (O), 1.3 `MarksActivationMoves` (O), 1.4 zone diagrams (S) | 4 | 1.1 and 1.3 together; 1.2 and 1.4 after 1.1 |
| 2 army engine | 2.1 grammar + migration 041 (O), 2.2 closest target (O), 2.3 name reads and granted weapon rules (O), 2.4 Traversal, Ethereal, Grounded Speed (O), 2.5 Feats, Reckless Piercing (O), 2.6 Retreating Strike (O), 2.7 Bloodthirsty Fighter (O) | 7 | 2.1 first; then 2.2–2.7 in parallel worktrees (2.6 and 2.7 share none of 2.4's files) |
| 2 army content | 2.8 generator and translator (S), 2.9 hand part: remove, C, D, E (S), 2.10 hand part: A, B, F, G, regenerate (S) | 3 | 2.8 beside the engine tasks; 2.9 after 1.2 and 2.3; 2.10 after 2.9 and all of 2.1–2.7 |
| 3 clients | 3.1 Godot (O), 3.2 viewer (S) | 2 | both after 2.2, in parallel |
| 4 suite | 4.1 scaffolding, special games, kept games, patterns (O), 4.2 batch A (O), 4.3 batch B (O), 4.4 batches C, E (O), 4.5 batch F (O), 4.6 batch G (O), 4.7–4.10 spell tables, ten books each (O) | 10 | 4.1 first (after 2.10); 4.2–4.10 in parallel, three at a time |
| 5 gate | 5.1 gate, coverage test, seeds 1–5 (O), 5.2 whole-list lifecycle shape (O), 5.3 docs and AGENTS (S) | 3 | 5.2 beside phase 4; 5.1 after phase 4; 5.3 last |

29 tasks.

## Merging

- Each task commits on `wt/<task>` and merges `--no-ff` into `aof-rules` after its reviews, with `dotnet build`, the unit projects it touched and the suite selection its task names passing first.
- The AoF hash pin (`GameModulesTests.cs:72`) and `ContentFoldersTests.Counts` conflict between content tasks: the later merge recomputes the pin from the merged content.
- `SuiteCatalog.Army.cs`'s `Army()` list and `SuiteCatalog.Spells36.cs`'s `SpellsAof36` are touched once, by Task 4.1, which adds every batch property (empty) so 4.2–4.10 edit only their own files.
- The whole suite runs after each phase merges: `dotnet run --project sim -- suite`.

## Verification (the final run on `aof-rules`)

```bash
dotnet build                                                        # 0 errors
dotnet test                                                         # every unit project
./scripts/check-client                                              # prints nothing
./scripts/army-books generate --rule-set age-of-fantasy-3.6          # reproduces the committed output; 0 text-only rules, 0 text-only spells
./scripts/army-books generate --rule-set grimdark-future-3.6         # byte-identical
for s in 1 2 3 4 5; do dotnet run --project sim -- suite --seed $s --out recordings/seed-$s & done; wait   # PASSED ×5; age-of-fantasy-3.6: 0 uncovered, 0 not automated
cd viewer && npm run check && npm test
# with the stack up:
dotnet test --settings tests/e2e.runsettings --filter "FullyQualifiedName~Migrations"
dotnet run --project sim -- suite --driver socket --only spells:aof-3.6:VU1EFPa2uODffW8D,army:aof-3.6:qtuyeoRfXKlNflK0
TABLETOP_SIM_MANAGEMENT=http://127.0.0.1:5173 dotnet run --project sim -- lifecycle --only two-players-aof,whole-lists-aof
```
