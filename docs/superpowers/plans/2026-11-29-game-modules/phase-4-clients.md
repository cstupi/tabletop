# Phase 4: Clients

Each client reads rule-set facts from the API (Task 3.2) and holds no rule-set list, edition map or version regex.

Disabled-army reason (all three clients, exact copy): `"{army.displayName} list; this game plays {game.displayName}"`, and when the army's
`(gameSystem, edition)` is not its system's `served` rule set, append `"; re-import it from Army Forge"`. An army whose system and edition
match the game's is selectable.

### Task 4.1: Godot client

**Files:**
- Modify: `client/src/Core/TeamColumns.cs:68` (label `"{name} · {displayName}"` when the game's `DisplayName` is known, else `name`),
  `client/src/Core/LobbyView.cs:34-47` (`ArmyLabel` "{name} ({displayName})"; `ArmyOptions` compares `(GameSystem, Edition)`; reasons above;
  remove `ReimportReason`, `NoLongerServedReason`), `client/src/Core/HomeView.cs:79-83` (drop `EditionOf`; show `DisplayName`, else the set's
  name), `client/src/Core/ManagementDtos.cs:24` (drop the `"3.5"` literal default), callers in `Panels/TeamColumnsPanel.cs`,
  `Panels/WaitingPanel.cs`, `Panels/LobbyPanel.cs`.
- Test: `tests/Tabletop.Client.Tests` (`LobbyViewTests`, `TeamColumnsTests`, `HomeViewTests`).

- [ ] **Step 1: Update/write tests:** `Army_of_another_system_is_disabled_with_reason` ("Age of Fantasy 3.6 list; this game plays Grimdark
  Future 3.6"); `Unserved_edition_adds_reimport` ("Grimdark Future 3.5 list; this game plays Grimdark Future 3.6; re-import it from Army
  Forge"); `Matching_army_is_selectable`; `Game_line_shows_display_name`; remove tests of the deleted members.
- [ ] **Step 2: Run** `dotnet test tests/Tabletop.Client.Tests` → FAIL; implement; → PASS.
- [ ] **Step 3: Check the client never names a rule set:** `grep -rn "RuleSets\.\|ArmyEditions\.\|grimdark-future" client/src` prints nothing.
- [ ] **Step 4: Commit** `Godot client reads rule-set facts from the API`.

### Task 4.2: Viewer

**Files:**
- Modify: `viewer/src/lib/lobby/lobbyView.ts` (drop `EDITION_OF`, `REIMPORT_REASON`, `NO_LONGER_SERVED_REASON`; `armyOptions` as above),
  `viewer/src/lib/lobby/teamColumns.ts:57`, `viewer/src/lib/games/homeView.ts:91-92` (drop `editionOf`), `GamesPage.svelte:102`,
  `lobby/lobbyPage.ts`, `play/headerText.ts`, `suite/model.ts` only if it reads the dropped map.
- Test: matching `*.test.ts` files.

- [ ] **Step 1: Tests with the same cases and copy as Task 4.1.**
- [ ] **Step 2: Run** `cd viewer && npm test` → FAIL; implement; → PASS. `npm run check` clean.
- [ ] **Step 3: Commit** `Viewer reads rule-set facts from the API`.

### Task 4.3: Web app

**Files:**
- Modify: `web/src/lib/armies/cards.ts` (drop `SYSTEMS`; the card's system line is `army.displayName`; icon map
  `{ 'age-of-fantasy': 'fantasy' }` defaulting to `'grimdark'`), `web/src/routes/armies/+page.svelte:79-81`, `armies/[id]/+page.svelte:105-115`.
- Test: `web/src/lib/armies/cards.test.ts`.

- [ ] **Step 1: Tests:** an AoF army card shows "Age of Fantasy 3.6" and the fantasy icon; a GF one "Grimdark Future 3.6" and grimdark;
  an unknown system the grimdark icon.
- [ ] **Step 2: Run** `cd web && npm test` → FAIL; implement; → PASS. `npm run check` clean.
- [ ] **Step 3: Commit** `Web app shows each army's rule set from the API`.
