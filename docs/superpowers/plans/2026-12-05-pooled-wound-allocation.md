# Pooled wound allocation: plan

Spec: `docs/superpowers/specs/2026-12-05-pooled-wound-allocation-design.md`.

1. Protocol: `WoundBatch`, `Allocation.Batches`; regenerate `viewer/src/lib/protocol/wire.generated.ts`.
2. Server (`server/rules/opr/`), test first in `tests/Tabletop.GameServer.Tests/GfPooledWoundsTests.cs`:
   - `ResolveHits`' `deal` step pushes nothing under a weapon-group attack (`GfAttack.OfWeaponGroups`).
   - `GfShooting.FireGroupsStep` pushes one `deal-wounds` per declared target after its last group, then spends and releases.
   - `GfMelee.EachGroup` pushes every group, then one `deal-wounds` at the target, then completes.
   - `GfAttack.Pooled.cs`: the batches off the effective log, the laying, the card, the ignore rolls and the apply; `AssignStep` hands
     a frame whose parent is `shooting` or `melee` to it.
   - `GfRuleHits.MeleeStriker` counts a `deal-wounds` whose parent is `melee`.
   - Fix the tests the change moves.
3. Clients: `client/src/Core/CasualtyPick.cs` and `viewer/src/lib/play/casualtyPick.ts` lay picks by batch; the decision cards' titles;
   `CombatLog` and the viewer's port read `wound_multiplier_<frame>` and `ignore_<i>_<frame>`. Regenerate fixtures.
4. Sim: `AnswerPolicy`, `AskFingerprint`, the suite's per-attack checks.
5. Docs: `docs/design/interpreter/opr-sequences.md`, `server/rules/opr/AGENTS.md`, combat-log and in-game UX specs, client and viewer AGENTS.md.
6. Validate: unit suite, viewer `npm test`, `sim suite` in process and over the socket, `sim lifecycle`.
