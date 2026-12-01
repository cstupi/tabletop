# Phase 3: the clients

Spec: `2026-11-29-aof-3-6-1-rules-diff.md` → Client and viewer. Both tasks follow Task 2.2 (`PieceSelection.Closest`, `Assignment.Closest`) and run in parallel. Neither client holds a rule: each shows what the Ask carries.

---

### Task 3.1: the Godot client — **Opus**

**Files:**
- Modify: `client/src/Core/DecisionCard.cs` (the target rows of `declare_targets` and `charge_target`), `client/src/Hud/DecisionBox.Picks.cs` (the row's label), `client/src/Core/Bookkeeping.cs:8`
- Test: `tests/Tabletop.Client.Tests/DecisionCardTests.cs` (or the file that holds the card's pick rows), `tests/Tabletop.Client.Tests/BookkeepingTests.cs`
- Modify: `client/AGENTS.md` (How it works: one line)

**Interfaces:**
- Consumes: `PieceSelection.Closest`, `Assignment.Closest` (`IReadOnlyList<Guid>?`).
- Produces: `DecisionCard.ClosestTag = "closest"`; a target row's text is `"<unit name> · closest"` when the Ask lists the unit, the name alone otherwise.

- [ ] **Step 1: failing tests.**

  ```csharp
  [Fact] public void A_target_the_ask_lists_as_closest_is_tagged()        // Assignment.Closest = [near]: the near row's text ends " · closest", the far row's does not
  [Fact] public void A_charge_target_is_tagged_the_same_way()             // PieceSelection.Closest
  [Fact] public void An_ask_with_no_closest_list_tags_nothing()           // null and empty
  [Fact] public void Activated_and_moved_is_bookkeeping()                 // Bookkeeping.Shown("activated and moved this round") == false; OnCard leaves it out
  ```
- [ ] **Step 2:** Run `dotnet test tests/Tabletop.Client.Tests --filter "FullyQualifiedName~DecisionCard|FullyQualifiedName~Bookkeeping"`; expected: FAIL.
- [ ] **Step 3:** Implement. The tag uses the separator the card's rows already use between a name and a note; spacing from the named scale (`client/AGENTS.md` → Spacing), no literal.
- [ ] **Step 4:** Run `dotnet test tests/Tabletop.Client.Tests` and `./scripts/check-client`; expected: PASS, no output.
- [ ] **Step 5: by eye.** Run the worktree's game server on a free port and leave an AoF game at a `declare_targets` Ask of a unit carrying Ferocious with two targets at different distances (`sim/AGENTS.md` → A game left at an Ask; a throwaway scenario, never committed; Task 2.10 merged, or the test entry of Task 2.2 granted by `unitRules`). Open it in Godot (`client/AGENTS.md` → Driving a game by eye), capture frames of: the decision box with one row tagged `closest`; the same unit's card after an Advance, showing no `activated and moved this round` chip; a `charge_target` Ask with the tag. Report the frame paths. Delete the game's rows after.
- [ ] **Step 6:** Commit: `git commit -m "Client: closest tag on target picks; activated-and-moved is bookkeeping"`

---

### Task 3.2: the viewer — **Sonnet**

**Files:**
- Modify: `viewer/src/lib/play/decisionCard.ts`, `viewer/src/lib/play/decisionBox.ts`, `viewer/src/lib/play/rosterReserve.ts:23` (`BOOKKEEPING`), the protocol types that mirror `Asks.cs` (`viewer/src/lib/protocol/` `PieceSelection`, `Assignment`: `closest?: string[] | null`)
- Test: `viewer/tests/decisionCard.test.ts`, `viewer/tests/rosterReserve.test.ts` (the files that test those modules today)
- Modify: `viewer/AGENTS.md` (one line)

**Interfaces:**
- Consumes: the wire's `closest` on both legal sets.
- Produces: `CLOSEST_TAG = 'closest'`; the same row text as Task 3.1.

- [ ] **Step 1: failing tests.** The four cases of Task 3.1 in Vitest, over hand-built Asks.
- [ ] **Step 2:** Run `cd viewer && npm test -- decisionCard rosterReserve`; expected: FAIL.
- [ ] **Step 3:** Implement. If a fixture under `viewer/tests/fixtures/` pins the Ask shapes against the C# types (`calls.json` or an agreement test), regenerate it: `TABLETOP_WRITE_FIXTURES=1 dotnet test tests/Tabletop.Viewer.Tests`.
- [ ] **Step 4:** Run `cd viewer && npm run check && npm test`; expected: PASS.
- [ ] **Step 5:** Commit: `git commit -m "Viewer: closest tag on target picks; activated-and-moved is bookkeeping"`
