# Phase 6: Docs

### Task 6.1: Architecture, data model, AGENTS

**Files:**
- Modify: `docs/architecture.md` ("What is actually shared", "Rules as data" → "Where data stops, for now": AoF is a rule set of the OPR
  module; StarCraft TMG is the second game, at which `IGameRules` and the engine's OPR vocabulary (spec → Non-goals list) are generalised;
  "Repository layout"), `docs/data-model.md:81,154,178,349-370` (`army.game_system` is the game-system id; refusal by `ArmyLimits.RuleSetBreach`),
  `docs/schema.md` (`army.game_system`; `:114` content folders under `server/rules/opr/Content/`), `docs/design/README.md`,
  `docs/design/game-server/design.md`, `docs/design/interpreter/design.md:21-27`, `README.md:89`, `AGENTS.md:15,70`,
  `server/management/AGENTS.md` (import by game system, reserve files by rule set), `sim/AGENTS.md` (suite ids by label, AoF shape, coverage
  gating), `viewer/AGENTS.md`, `web/AGENTS.md`, `client/AGENTS.md` (rule-set facts from the API).
- Modify: `server/rules/opr/AGENTS.md` — recipes "Add a rule set to the OPR module" (catalog entry, `GfEdition` instance, rules instance,
  module id, content folder, generator run, sim label) and "Add a game module" (`server/rules/<game>/Tabletop.Rules.<Game>`, an `IGameModule`,
  catalog entries, host registration in `GameModules.Shipped`, Dockerfile `COPY`, content embedding).

- [ ] **Step 1: Grep for stale facts** and fix each hit:
  `grep -rn "server/game/Rules\|server/game/Content\|Tabletop.GameServer.Rules\|Tabletop.GameServer.Content\|GameRulesRegistry\|EditionOf\|RulesIdOf\|EditionBreach\|army-book-units.3\|armyforge/3\.\|\"aof\"\] = \"grimdark-future\"\|AoF.*not.*second" docs AGENTS.md README.md server client viewer web sim scripts --include=*.md`
  (excluding dated specs and plans, which stay as written).
- [ ] **Step 2: Commit** `Docs: game modules, rule-set catalog, Age of Fantasy`.
