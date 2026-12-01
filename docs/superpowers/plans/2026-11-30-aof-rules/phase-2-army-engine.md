# Phase 2a: the engine for the AoF army books

Spec: `2026-11-29-aof-3-6-1-rules-diff-army-books.md` → A, B, E, F, G; main spec → Grammar. Every task: Opus; tests in `tests/Tabletop.GameServer.Tests/GfAof<Rule>Tests.cs` through `Sim.Aof`. No content file is edited here: each task proves its point with entries built in the test (`TestProperties` helpers), so the hand part lands in Task 2.10 against a finished engine. Each task adds one line to `server/rules/opr/AGENTS.md` → How it works naming its read.

---

### Task 2.1: grammar and migration 041 — first of the phase

**Files:**
- Modify: `server/engine/Properties/PropertySet.cs:66` (`ConditionKind.ClosestTarget`; `Effect.OnFail`), `PropertySetDocument.cs` (document field `onFail`, written only when true; `Validate`), `server/engine/Effects/Interaction.cs` (`bool ClosestTarget = false`), `server/engine/Effects/Conditions.cs`
- Modify: `server/game/Properties/PostgresPropertiesStore.cs` (read and write `on_fail`, the new kind)
- Create: `server/management/Persistence/Migrations/041_closest_target.sql`
- Create: `tests/Tabletop.GameServer.Tests/GrammarAofTests.cs`; modify `tests/Tabletop.Management.Tests` `MigrationTests` (the assertion for 041), `docs/schema.md`

**Interfaces:**
- Produces: `ConditionKind.ClosestTarget` (document name `closest_target`); `Interaction.ClosestTarget`; `Effect.OnFail` (document `onFail`); `PropertySet.Reads(ConditionKind kind, IEnumerable<string> entryNames) → bool` (some named entry, or an entry one of them grants by `grant_property`, has a condition of that kind on a row or child).

- [ ] **Step 1: failing tests.**

  ```csharp
  [Fact] public void Closest_target_holds_only_on_an_interaction_flagged_closest()   // Conditions.Hold(c, ix with { ClosestTarget = true }) true; default false; a lone roll (no defender) false
  [Fact] public void Validate_refuses_a_subject_number_or_values_on_closest_target()
  [Fact] public void Validate_holds_onFail_to_a_set_condition_child_of_a_roll()       // refused on a top-level row, on a child of take_test, on an override_result child
  [Fact] public void The_document_round_trips_closest_target_and_onFail()            // PropertiesJson parse → write → parse equal; onFail absent from the text when false
  [Fact] public void Reads_finds_the_predicate_through_a_grant()                     // entry A grants B, B has a closest_target row: Reads(ClosestTarget, ["A"]) true; ["C"] false
  ```
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~GrammarAofTests"`; expected: FAIL to compile.
- [ ] **Step 3:** Implement. `Conditions.Hold`: `case ConditionKind.ClosestTarget: return ix.ClosestTarget;`. Migration (the shape of `027_text_only_rules_grammar.sql`): `effect_condition_kind_check` regains its list plus `'closest_target'`; `alter table management.effect add column on_fail boolean not null default false;` with `effect_on_fail_check (on_fail = false or kind = 'set_condition')`.
- [ ] **Step 4:** Run `dotnet test tests/Tabletop.GameServer.Tests tests/Tabletop.Management.Tests`; expected: PASS, the three hash pins unchanged (no content names the grammar yet). The E2E migration assertion runs with the stack (index → Verification).
- [ ] **Step 5:** Commit: `git commit -m "Grammar: closest_target predicate, onFail on a roll's set_condition child (migration 041)"`

---

### Task 2.2: the closest valid target — after 2.1

**Files:**
- Create: `server/rules/opr/GfTargets.cs`
- Modify: `server/rules/opr/GfShooting.cs` (`DeclareTargetsStep`, line ~104 Ask; the step's completion), `server/rules/opr/GfMelee.cs:268-287` (`ChargeTargetStep`), `server/rules/opr/GfAttack.cs` (`AttackInteraction`)
- Modify: `libs/Tabletop.Protocol/Asks.cs:66,77` (`PieceSelection.Closest`, `Assignment.Closest`), `tests/Tabletop.Protocol.Tests` (round trip)
- Create: `tests/Tabletop.GameServer.Tests/GfAofClosestTargetTests.cs`

**Interfaces:**
- Consumes: `ConditionKind.ClosestTarget`, `Interaction.ClosestTarget`, `PropertySet.Reads` (2.1).
- Produces: `GfTargets.Closest(GameState state, Guid unit, IReadOnlyList<Guid> candidates) → IReadOnlyList<Guid>` (every candidate within 0.01" of the least `Battlefield.UnitDistance`); `GfTargets.ReadsClosest(StepContext ctx, Guid unit) → bool`; frame key `closest_<target unit id>` = `"1"` on the shooting frame (`declare-targets`) and the charge frame (`charge-target`); `PieceSelection(…, IReadOnlyList<Guid>? Closest = null)` and `Assignment(…, IReadOnlyList<Guid>? Closest = null)`, both last parameters.

- [ ] **Step 1: failing tests** (a test entry "Keen": `add_hit 1` on a raw 6 to hit under `closest_target`, one row `attack_kind eq shooting`, one `action_taken self eq Charge` + `attack_kind eq melee`):

  ```csharp
  [Fact] public void Shooting_the_closest_valid_target_fires_the_rule()            // targets at 10" and 14": a 6 against the 10" unit adds a hit, against the 14" unit none
  [Fact] public void Two_targets_tied_for_closest_both_count()                     // both at 10"
  [Fact] public void A_closer_unit_out_of_sight_is_no_valid_target()               // a unit at 6" behind a wall: the 10" unit is closest
  [Fact] public void Two_groups_at_two_targets_fire_it_on_the_closest_alone()
  [Fact] public void Charging_the_closest_charge_target_fires_it_and_a_strike_back_does_not()
  [Fact] public void The_asks_carry_the_closest_units_only_for_a_unit_that_reads_it()   // Assignment.Closest == [near]; null for a unit without Keen
  [Theory] [InlineData(RuleSets.Gf360Id)] [InlineData(RuleSets.Aof36Id)]
  public void A_unit_without_the_predicate_writes_no_key(string rules)             // no frame value starting "closest_"
  [Fact] public void A_frame_without_the_key_reads_false()                         // strip the key from the log, replay, roll: no extra hit, no throw
  ```
- [ ] **Step 2:** Run the filter `GfAofClosestTarget`; expected: FAIL.
- [ ] **Step 3:** Implement. Shooting candidates: the distinct union of `GfShooting.ValidTargets(ctx, unit, g)` over the unit's groups; charge candidates: `GfMelee.ChargeTargets(ctx.State, ctx.Properties, unit)`. `ReadsClosest`: `ctx.Properties.Reads(ConditionKind.ClosestTarget, names)` over the names on the unit's living models, their weapons, the unit, and its grants. The steps write the keys when answered (for each declared target in `Closest`); `AttackInteraction` reads the key off the nearest enclosing shooting or charge frame for the interaction's defender. `GrimdarkFutureRules.Closest` (Instinctive) is untouched.
- [ ] **Step 4:** Run `dotnet test tests/Tabletop.GameServer.Tests tests/Tabletop.Protocol.Tests` and `suite --only core,special`; expected: PASS.
- [ ] **Step 5:** Commit: `git commit -m "Closest valid target: recorded at the target Asks, read by closest_target"`

---

### Task 2.3: name reads and granted weapon rules — after 2.1

**Files:**
- Modify: `server/rules/opr/GfNames.cs`, `server/rules/opr/GfRules.RoundStart.cs` (`rally`), `server/rules/opr/GfAmbush.cs` (the `after-deploy` names; `VanguardBreach`'s reading of who is "non-Vanguard" is unchanged), `server/rules/opr/GfMelee.cs` (`ImpactStep`'s Brace read), `server/rules/opr/GfAttack.cs` (`IsTakedownGroup` and the `takedown_target` pick)
- Create: `tests/Tabletop.GameServer.Tests/GfAofNameReadsTests.cs`

**Interfaces:**
- Produces: `GfNames.RallyRules` (new: the names `rally` reads today, Steadfast, Battleborn, Honor Code, plus `"Unmovable"`, `"Vale Oath"`); `GfNames.EnhancedOf(string rule) => "Enhanced " + rule`; the after-deploy placement names gain `"Drakesworn"`.

- [ ] **Step 1: failing tests.**

  ```csharp
  [Theory] [InlineData("Unmovable")] [InlineData("Vale Oath")]
  public void A_Shaken_unit_rallies_on_4_at_the_round_start(string rule)      // die 4: Shaken cleared; die 3: kept
  [Fact] public void Enhanced_Vale_Oath_rallies_on_3()                         // unit holds Vale Oath and Enhanced Vale Oath (a once grant): die 3 clears; without the Enhanced, kept
  [Fact] public void Drakesworn_is_offered_its_placement_after_deploying()     // the after-deploy window offers `place` 9"; a landing within 9" of a non-Vanguard enemy is vanguard_distance
  [Fact] public void A_granted_Brace_takes_an_Impact_die()                     // five models each granted Brace(1) in melee (grant_property): Impact(3) rolls 2
  [Fact] public void A_granted_Brace_and_a_Spear_Brace_add()                   // Spear Brace(1) and the grant: Impact(3) rolls 1
  [Fact] public void A_granted_Takedown_offers_the_model_pick_when_shooting_only()
  ```
- [ ] **Step 2:** Run the filter `GfAofNameReads`; expected: FAIL.
- [ ] **Step 3:** Implement. The rally threshold is 3 when the unit's majority holds `EnhancedOf(the name it rallies by)`, else 4; Enhanced Steadfast (no AoF or GF unit carries it) falls out of the same read. Brace: `live.Parameter(Side.Defender, GfNames.Brace)` already sums the live set; make the granted instance count once per unit (the grant is `aggregation: all`-shaped on the model: collapse by entry name as weapons collapse by weapon name).
- [ ] **Step 4:** Run `dotnet test tests/Tabletop.GameServer.Tests` and `suite --only core,special,army:3.6:04z57ua0bwth37zh`; expected: PASS.
- [ ] **Step 5:** Commit: `git commit -m "AoF names for rally and after-deploy placement; granted Brace and Takedown"`

---

### Task 2.4: Traversal, Ethereal, Grounded Speed — after 2.1

**Files:**
- Modify: `server/rules/opr/GfNames.cs`, `server/rules/opr/GfMoves.cs` (the `MoveRegion` built for an action's move: `PassesModels`; `RepositionStep`: a taken row's `set_condition` children; `ActivationTerrainStep`), `server/rules/opr/GfHooks.cs` or `GfActivationEnd.cs` (clearing at the activation's end, where chosen conditions clear)
- Create: `tests/Tabletop.GameServer.Tests/GfAofMovesTests.cs`

**Interfaces:**
- Produces: `GfNames.Traversal = "Traversal"`; model condition `ethereal` and unit condition `grounded when activated`, both cleared when the activation ends (`GfNames.Ethereal`, `GfNames.GroundedWhenActivated`); a `place` or `move` row's `set_condition` children are set on the relocated models when the Ask is answered with a relocation.

- [ ] **Step 1: failing tests.**

  ```csharp
  [Fact] public void Traversal_moves_through_a_unit()                           // the Advance Ask's MoveRegion.PassesModels; a path through an enemy unit is no move_through_models; Applied lists Traversal
  [Fact] public void Traversal_still_ends_one_inch_clear_and_stops_at_terrain() // a landing within 1" of the crossed unit: move_separation; a path through impassable terrain: move_impassable
  [Fact] public void A_unit_with_one_model_lacking_Traversal_does_not_pass()
  [Fact] public void Ethereal_places_then_slows_the_activation()                // place within 6"; then ActionDistance Advance 0, Rush 6, Charge 6 for that model; next activation 6, 12, 12
  [Fact] public void Ethereal_passed_slows_nothing()
  [Fact] public void Grounded_Speed_reads_the_terrain_at_activation()           // most models within 1" of a wood when activated: Advance 8, Rush 16; activated in the open then moved beside it: 6, 12
  ```
- [ ] **Step 2:** Run the filter `GfAofMoves`; expected: FAIL.
- [ ] **Step 3:** Implement per the spec → G rows 1–3. "Within 1” of terrain" is the reading `position_terrain` gives the lone party of a move (`Interaction.DefenderTerrain` with no defender); `activation-terrain` writes `grounded when activated` when it holds for most living models and the unit carries an entry reading that condition (`actor_state` value lookup), so other games' logs do not change.
- [ ] **Step 4:** Run `dotnet test tests/Tabletop.GameServer.Tests` and `suite --only core,special`; expected: PASS.
- [ ] **Step 5:** Commit: `git commit -m "Traversal, Ethereal, Grounded Speed"`

---

### Task 2.5: the Feats and Reckless Piercing — after 2.1

**Files:**
- Modify: `server/rules/opr/GfAttack.AttackStart.cs` (`AttackStartStep`), `server/rules/opr/GfMoves.cs` (`PointWindowStep` at `activation-start`: an optional `roll` row) or `GfHooks.cs` (`ReactionsAt`), `server/engine/Effects/RollEffects.cs` only if the child dispatch lives there, `server/rules/opr/GfHooks.cs` (`OnRoundStarted` clears the two conditions)
- Create: `tests/Tabletop.GameServer.Tests/GfAofFeatsTests.cs`, `GfAofRecklessPiercingTests.cs`

**Interfaces:**
- Consumes: `Effect.OnFail` (2.1).
- Produces: at an attack's start, an entry whose acting rows carry `usage_count lt 1 [game]` is asked as `use_rule` (Options Yes, No; a pass is No) of the attacker's team; Yes writes `use_<entry>` on the shooting or melee-strike frame and counts the use. A `roll` row at `activation-start` with `set_condition` children sets the plain children on a success and the `onFail` children on a failure; unit conditions set this way and named in `GfNames.RoundConditions` clear at the round's start (`reckless piercing`, `reckless piercing failed`).

- [ ] **Step 1: failing tests.**

  ```csharp
  [Fact] public void A_Feat_is_asked_once_per_attack_and_acts_on_every_group()   // Yes: both weapon groups' blocks carry AP -1; the second shooting this game asks nothing
  [Fact] public void A_Feat_declined_stays_unused()                               // No, then the next attack asks again
  [Fact] public void A_Feat_acts_only_for_the_models_holding_it()                 // 3 of 5 hold Precision Feat: +1 on their pool only
  [Fact] public void A_Feat_is_asked_for_a_strike_back()                          // "when this unit attacks"
  [Fact] public void Reckless_Piercing_on_2_gives_its_weapons_AP_until_the_round_ends()   // die 2: AP +1 on its attack this activation and on its strike back later this round; next round none
  [Fact] public void Reckless_Piercing_on_1_gives_attackers_AP_against_it()               // die 1: an enemy's shot at it blocks at -1; its own attack at 0
  [Fact] public void Reckless_Piercing_declined_rolls_nothing()
  ```
- [ ] **Step 2:** Run the filters; expected: FAIL.
- [ ] **Step 3:** Implement per the spec → G rows 4–5. The `use_rule` Ask is the one `assign` opens for Protection Feat (`GfRuleHits` / `GfAttack.Wounds.cs`: read it for the option ids and the `use_<entry>` key); a row whose entry is unused and unanswered on this frame does not act.
- [ ] **Step 4:** Run `dotnet test tests/Tabletop.GameServer.Tests` and `suite --only core,special`; expected: PASS.
- [ ] **Step 5:** Commit: `git commit -m "Once-per-game Feats at the attack's start; Reckless Piercing's roll"`

---

### Task 2.6: Retreating Strike — after 2.1, parallel

**Files:**
- Modify: `server/rules/opr/GfNames.cs`, `server/rules/opr/GfMelee.cs` (the melee sequence: a step after the `after-melee` `PointWindowStep`), `server/rules/opr/GfRuleHits.cs` (`rule-wounds` pushed with the Action `"Retreating Strike|<n>"`)
- Create: `tests/Tabletop.GameServer.Tests/GfAofRetreatingStrikeTests.cs`

**Interfaces:**
- Produces: `GfNames.RetreatingStrike = "Retreating Strike"`; step `retreating-strike` in the melee sequence for the charger and the defender, in that order.

- [ ] **Step 1: failing tests.**

  ```csharp
  [Fact] public void After_a_melee_the_unit_within_3_rolls_X_per_model()   // Retreating Strike(2) on 3 living models: rule_target among enemy units within 3", then 6 dice, each 6 one wound, no block
  [Fact] public void It_acts_once_per_round()                              // charged twice this round: the second melee asks nothing
  [Fact] public void No_enemy_within_3_asks_nothing()                      // the enemy routed and removed
  [Fact] public void Both_units_holding_it_strike_charger_first()
  [Fact] public void A_Shaken_holder_strikes()                             // the text names no exception
  ```
- [ ] **Step 2:** Run the filter; expected: FAIL.
- [ ] **Step 3:** Implement per the spec → G row 6 and ruling 6; the wounds run `deal-wounds` under the rule's Action as Ravage's do, and count for neither side's melee result (the melee is resolved).
- [ ] **Step 4:** Run `dotnet test tests/Tabletop.GameServer.Tests` and `suite --only core,special`; expected: PASS.
- [ ] **Step 5:** Commit: `git commit -m "Retreating Strike"`

---

### Task 2.7: Bloodthirsty Fighter — after 2.1, parallel

**Files:**
- Modify: `server/rules/opr/GfAttack.Block.cs` (`RollToBlockStep`), `server/rules/opr/GfAttack.cs` (`AttackSequence`: the pushed generated sequence), `server/engine/Effects/RollEffects.cs` (`PerDie` for the defense roll's `attacks` rows, subject opponent, pure), `server/engine/Properties/PropertySetDocument.cs` (`Validate`: an optional `add_hit attacks` may key on the defense roll)
- Create: `tests/Tabletop.GameServer.Tests/GfAofBloodthirstyTests.cs`

**Interfaces:**
- Produces: frame value `generated` = `"1"` on an attack-sequence pushed for added attacks; `roll-to-block` asks `extra_attacks` (the Ask Predator's `roll-to-hit` opens) of the attacker's team.

- [ ] **Step 1: failing tests.**

  ```csharp
  [Fact] public void Each_raw_1_to_block_offers_an_attack_with_that_weapon()   // 3 hits, blocks 1, 1, 5: extra_attacks names 2; Yes rolls 2 attacks of the same weapon at the same target
  [Fact] public void The_generated_attacks_add_none()                          // their blocks roll 1: no second Ask
  [Fact] public void A_rerolled_1_counts_as_it_stands()                        // Bane-style forced reroll of the 1 to a 4: not counted
  [Fact] public void It_acts_in_melee_only_and_for_the_holding_models_weapons()
  [Fact] public void No_adds_nothing_and_a_pass_is_No()
  ```
- [ ] **Step 2:** Run the filter; expected: FAIL.
- [ ] **Step 3:** Implement per the spec → G row 7. The generated sequence carries the weapon, the holder models and the count in its Action as the frozen group parts do (`GfGroups.Freeze`), so a model killed in between changes nothing.
- [ ] **Step 4:** Run `dotnet test tests/Tabletop.GameServer.Tests` and `suite --only core,special`; expected: PASS.
- [ ] **Step 5:** Commit: `git commit -m "Bloodthirsty Fighter: attacks from the block roll's 1s"`
