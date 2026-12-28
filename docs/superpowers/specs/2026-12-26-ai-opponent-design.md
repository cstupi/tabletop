# AI opponent

A computer player takes an empty seat, brings its own army and plays a whole game against one player (issue #38). Lines marked
*(call)* are the author's, open to the owner's correction; the rest is the owner's or follows from the code.

## Intent

Owner: *"multiple. practice oponent, learning rules, test your own army list etc. we can start with predefined army for the ai to use
against you so it reduces the problem area"*. One AI serves all three: it plays sensibly enough to practise against, its moves can be
followed by someone learning, and beating it says something about a list.

## Goals

- **Add AI** on an empty team, Easy or Normal. It is an ordinary seat: the same questions, the same dice, nothing hidden shown to it.
- It deploys, activates, moves, shoots, charges and answers every question to its team, from the roll-off to the end screen.
- It chooses *where* to stand, not only an action: how far to move is part of the decision (owner: *"there is the choice of how much of its
  movement to use"*).
- It weighs *"the enemy range and what they could do to it. can it stay out of range while still dealing its wounds"*.
- One unit helps another: *"Clearing a path for another is important."*
- An activation is chosen within **10 seconds**, always.
- The log says why, one short line per activation.
- The same in Godot and the browser.

## Non-goals

Later, by the owner's word: harder levels, play styles, more list types. Also not here: a player choosing or editing the AI's army, points
sizes other than 1,000, team games and more than two teams, two AIs in a player's lobby, Age of Fantasy, Grimdark Future 3.5.1, games under Player turn, planning longer
than one unit helping another, reading the opponent's intentions, machine learning.

## Anti-goals

- **A cheat.** It never reads the dice seed or coming dice, or an opponent's sealed answer, and never uses a command a player's client
  would not send. It never uses the menu's edits (wounds, conditions, scores) or Undo. `MoveModels` it sends only to place a unit it picked to
  deploy; that command shares the menu edits' command class, so the ban is on the edits by name.
- **A second rules engine.** The server's questions and refusals decide what is legal. The AI's estimates only rank legal choices.
- **A stuck game.** Whatever happens, an open question to the AI gets an answer (`end_round` is the player's), and a unit it picked to deploy gets placed.

## Constraints

- **It is a module of its own** (owner: *"Make sure it's built modularly so it's not coupled to the other modules and can be broken out
  completely in the future"*). `ai/` (`Tabletop.Ai`) holds the player, its weights, levels and armies. It references `libs/` only: no engine, no rules
  module, no host. It is given the socket messages a player's client is given and gives back the commands a client sends, so it could run as a
  separate program over the socket with nothing in it changed.
- Nothing depends on it but one file of the host, which registers it, and the simulator. The host knows an interface of its own; with nothing registered
  the server runs as today and Add AI is not offered. A test holds both reference lists.
- Rules still live only in `server/rules/`. The AI names some (AP, Blast, Tough) to *estimate*, as a player does; it decides no outcome, and nothing
  reads its estimates.
- It runs in the game server, so no player's client has to stay open.
- `GameSession` runs one mailbox per game and nothing may block it. Thinking happens off the mailbox on the AI's own copy, built from the messages it is given, and the answer
  is posted back to the mailbox and dropped if the question has closed or the log has moved on (an undo).
- Not all its work is an open question. The answer to a deploy question picks the unit; its models are then placed with `MoveModels`, and the
  activation is unfinished until none is left on the shelf (`GfRules.Scheduling.cs`, `ActivationComplete`). "The AI owes a placement" is a second
  trigger beside "a question is open to the AI", for keeping the session, restarts, undo and the fallback alike.
- `EnumerateLegalCommands` lists answers for two of the eight legal sets only; for the others, movement above all, the AI builds its own
  candidates. `sim/Answers/AnswerPolicy` already answers all eight legally and is the model for that. It stays a random player: *"The policy is
  not an AI opponent and must not become one"* (simulation spec).
- `libs/Tabletop.Geometry` has what movement needs: `MoveReach`, `UnitFormation`, `LineOfSight`, `Cover`.
- `participant.account_id` null means today a deleted account's seat (`participant_account_removed_check`, `left_at` set). An AI seat has no
  account and has not left, so it needs a mark of its own and a migration. Every reader of a null account or of `ArmyId` as "has an army"
  (team columns, setup, waiting for players, progress, leaving and deleting a game) must read an AI seat as present and ready.
- An AI seat is not a player for keeping a game alive: when the last human leaves, the game is treated as it is with no AI in it.

## Approaches

1. **The rulebook's solo decision tree** (3.6.1 pp.59–60). Quick to build and predictable; random activation order, closest target. A decent
   player beats it every time, and it ignores most of #38's priorities.
2. **Score every option.** Rank places to stand and things to do by expected wounds, objectives and danger. Explains itself, gives levels
   cheaply, thinks about one activation ahead.
3. **Play the turn out many times in copies of the game.** Strongest, slow, hard to explain. Can be laid over 2 later.

**Picked: 2**, with movement and one unit helping another added by the owner. Owner: *"There is A LOT to calculate that we will have to
simplify"*; the simplifications are below.

## How it decides an activation

1. **Expected wounds.** For each unit against each enemy unit, the average wounds dealt by shooting and by melee, from attacks, Quality,
   Defense, AP, Blast against the model count, Deadly, Tough, cover and the common special rules. Averages, never simulated dice.
   Recomputed for a unit when its models or conditions change. A rule the estimate does not know is ignored by it, and the engine still applies it.
2. **Danger map.** An enemy threatens what it can reach by Advance plus weapon range, and by Charge (`ModelFacts.Threats`, sent to every client, gives both
   distances). Any spot reads the wounds to expect there. Enemies still to activate this round count in full; those already activated
   count less *(call: half)*.
3. **A job per unit:** take an objective, hold one, kill a unit, stay safe, or help another unit. Jobs are given across the army before
   each of its activations, so two units are not sent to a marker one can hold, and are worked out afresh each time.
4. **Spots.** For each unit, a coarse grid over what it can reach, from standing still to its full Rush or Charge, plus the distances that
   matter: just inside each weapon's range of a target, just outside an enemy's charge or shooting range, within 3" of a marker, in
   cover, out of sight, and in place to charge or seize next round. The unit is a rough footprint here. Only spots that suit its job are scored.
5. **Score of a spot:** wounds dealt, less wounds taken, each worth the points they remove; plus markers held, contested or set up for the
   next round, worth more as the end nears and by what the game's scoring pays.
   - **What it can do next.** A spot also counts for a share of the unit's best charge or shooting next round from there, less the farther it
     still has to come, so a melee unit closes in on an enemy it cannot charge yet. Nothing in the last round.
   - **Danger is shared.** An enemy's attack falls on one of the units in its reach, so units that go in together each fear it less, and a unit
     that draws it from one worth more is credited.
   - **Safety is no end of its own** *(owner: "just taking yourself off the board because it cant deal a wound is a losing strategy")*: less
     danger counts only for a move that also attacks or gains a marker. Falling back while shooting is fine.
   - **Behind on the score, losses weigh less**, the more so the later the round.
6. **Exact check.** The best few get real model positions, line of sight and cover, in coherency, with as many weapons in range and
   models in cover as fit. The positions are checked against the move's own limits before they are sent.
7. **Which unit goes.** Its best score plus what waiting would cost: a unit about to be shot or charged, or whose target is about to act, goes
   sooner.

**Clearing a path** is the *help* job. When a unit's best spot or route is blocked, a friendly unit in the way gets credit for moving aside, and
units that could kill an enemy unit in the way get credit for that, both going first. The credit is a share of what the blocked unit would gain.
Pairs only, no chains.

#38's priorities are the starting weights: objectives from round 2, enemies not yet activated first, AP at good Defense, Blast at many
models. Weights are data, apart from the code, so that later levels and styles are new sets of weights.

## The other questions

- **Deployment:** alternating as players do. Units go where they can reach a marker, spread over the markers, in cover when there is any, out of
  Difficult and Dangerous ground. The hero goes with infantry.
- **Inside an activation** (targets, casualties, strike back, consolidation, reactions, optional rules): answered at once from the same
  estimates. It always strikes back. Casualties come first from the models worth least.
- **End of round:** the first answer to `end_round` starts the next round for everyone, so the AI leaves it to the player. With no human seat
  (the simulator) it answers.
- **`game_over`** (*warn*, after the last round): any End ends the game, so the AI answers Continue and the player decides. With no human seat it
  answers End *(call)*.
- **A question it does not know:** a legal answer from the shape of the legal set, never a stop.
- **Enforcement:** it plays by the rules under every setting; under *warn* and *silent* it still sends only answers *strict* would accept.
- **Undo by the player** is allowed as it is now. The AI thinks again from where the undo lands and may choose differently. The Undo button
  goes to the player's own last action: undone alone, the AI's would be taken again at once. The log's Undo to here reaches any entry.

## Time

- 10 seconds is the limit for choosing an activation, from the question opening to the answer *(owner)*. At the limit it plays the best it has
  found; a first legal answer exists before the search starts. Other questions aim for under half a second *(call)*.
- When time is short, spots are cut first; the danger map and path clearing are kept.
- Measured early, before the scoring is tuned, on a 1,000-point AI army against a 1,000-point horde on a table full of terrain. If it does not
  fit, the coarse grid and the number of exact checks shrink.
- A new message from the server (an undo, say) stops the thinking it makes stale.
- Thinking takes at most half the machine's cores across all games *(call)*; games wait their turn, inside the same 10 seconds.
- Its steps are shown one at a time with about a second between them *(call)*, so a player can follow. That pause is not thinking time.

## Levels

- **Normal** plays the best it finds.
- **Easy** picks, about half the time, at random among its next six choices. Never a senseless one: a choice that scores below doing nothing is
  not in the draw *(call: half; next six)*. Everything else is the same.

## Its army

Battle Brothers, Grimdark Future 3.6.1, exactly 1,000 points *(owner: "It should be 1k not about 1k")*:

| Unit | Upgrades | Points |
| --- | --- | --- |
| Master Brother (hero, joined to the first Battle Brothers) | Burst Heavy Rifle and Hand Weapon, 10 | 90 |
| Battle Brothers × 5 | one Fusion Rifle (AP(4), Deadly(3)), 25 | 155 |
| Battle Brothers × 5 | one Flamer (Blast(3)), 5 | 135 |
| Assault Brothers × 5 | none | 150 |
| Support Brothers × 3 | three Plasma Cannons (AP(2), Blast(3)), 75 | 210 |
| Brother Bikers × 3 (the tough unit) | none | 260 |
| **Total** | 115 | **1,000** |

Prices are the 3.6.1 army book's. A test adds up the shipped list and fails unless it is 1,000. No spells, transports, Ambush, Scout, Aircraft or
Artillery *(call: the faction, units and upgrades; the owner asked for infantry, one tough unit and a hero)*.

It ships in `ai/` and is in no player's library. It has no miniatures of its own: it is drawn as any army whose models have none
picked. The list and its level are kept so that further armies are added beside it.

## In the lobby

```
 Team 1                 Team 2                 Watching
 Ready                  Needs a player
 Clay (you)
 My Orcs · 3.6          [ Join ]  [ Add AI ]

 Add AI opens: Easy, Normal

 Team 2 after Add AI
 Ready
 AI · Normal            [ Normal ▾ ] [ Remove ]
 Battle Brothers · 1,000 pts
```

- **Add AI** is the creator's, on a team no one holds, in the lobby and in setup, and while deployment waits for a player. It asks
  Easy or Normal, since play may start the moment the AI sits down. Its row changes the level or removes it until play starts.
- Offered only in a Grimdark Future 3.6 or Age of Fantasy 3.6 game with alternating activation *(call)* and exactly two teams, a human on the other. Otherwise the button is disabled and says why.
  A change that breaks this (another rule set, Player turn, a third team) removes the AI.
- Its row is named `AI · Easy` or `AI · Normal` everywhere a player's name shows.
- No points check against the player's list. The AI's row shows its points.
- Rows and buttons keep their places when the AI is added or removed.
- Optional rules and scorings: every one can be played against it. It plays for `most_markers` and the round-by-round scorings
  (`progressive`, `capture_and_hold`, `mosh_pit`) with the same scoring of markers; in the others it answers legally and may play them badly *(call)*.

## The reason in the log

One line under the activation's header in both logs and in both clients, also in replays: `Battle Brothers rush to objective 2: nobody holds it`.
It is made from the largest part of the winning score, in table words, with no numbers. It is recorded with the game when the activation is
chosen, and hides nothing the opponent should not see.

## Coming back

The AI plays on while its game is open on the server. A session is not released while the AI has a question to answer or a
placement to make. After a restart, or a player coming back, it takes up whatever it owes from the stored log alone.

## When it goes wrong

An exception or the time limit sends the legal fallback answer and logs a server error. An answer the server refuses is replaced once by the
fallback; a second refusal passes or picks the first listed option. The player sees a weaker move, not a stuck game.

## How we know it works

- **AI against AI in the simulator**, writing recordings the viewer plays, so games can be watched many at a time. The AI also plays the random
  player there.
- Over 100 games with sides swapped, on the predefined tables: every game ends by its own rules, with no refused answer and no fallback; Normal beats
  the random player in at least 95 and Easy in at least 65 *(call)*. A draw is half a win.
- No activation takes over 10 seconds in those games or in the timing case above.
- Small set tables, each with one right idea, as tests: shoots from outside the enemy's reach when it can; stops outside charge range; takes a
  free marker; moves a friendly unit out of the way first; kills the unit in the way first; AP at the high Defense target; Blast at the big unit.
- One whole game played by hand against it in Godot, lobby to end screen, then one in the browser.

## Left to the builder

The interface between host and AI, the grid's step and the number of exact checks, the first weights and their
tuning, how the AI seat is marked in the database and on the wire, the event or field carrying the reason, the wording of the reasons,
and how the work is split into pull requests.
