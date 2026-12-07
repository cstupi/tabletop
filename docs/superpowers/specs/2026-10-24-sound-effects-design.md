# Sound effects

Owner, 2026-10-24: *"We also need to add some basic sound effects for shooting, melee, moving, wounds."*

Owner, 2026-10-25: *"We need to add a few more sounds. Longer shooting, maybe a couple of shooting sounds. Add spell cast sound
different for friendly vs enemy targets on the spell. We need a wound sound when things take wounds. If things all miss it should
make a bullet miss sound. If they hit it should play a sound for the hit. Melee should have sound when a hit lands and again when
wounds land. If all are blocked it should play armor block sound for example."*

Owner, 2026-10-25: *"The shooting sounds should scale with the number of shots. 10 bolters should be rapid fire of the shot that
semi overlap for the 10 shots."* *"Same logic with melee: 10 hits and 10 misses in melee can overlap to give a more immersive
sound. It shouldn't just start them all at the same time but should stagger a bit."* *"5 seconds is a good cap."*

Owner, 2026-12-05: *"It should play the shots, hits/misses back to back - the models can just fall off the board and if they are
wiped can play a sound."* *"Hit 2 would have been a good wound sound."* *"Someone's death yell would be better."* (for a unit wiped
out). *"We are creating sound for actions that happened. Just like a battle wounds and blocks happen at near the same time to create
the hectic immersion of battle."* Owner, 2026-12-06: *"Shots tightly bunched then miss/hit sounds then wound sounds then unit death
noise."* The sounds were picked by ear in blind rounds (below).

The Godot client plays them. The browser game has no sound (owner: *"The browser game doesn't need sound"*).

## Cues

| Cue | Plays when the log gains |
| --- | --- |
| Shoot | a `hit` roll under `shooting`: a volley, one shot per die; the variant is the weapon group of the attack sequence's first weapon, read off the words of its name (below), so a weapon sounds the same in every game |
| Impact | after that volley, when the roll has at least one success |
| Miss | after that volley, when it has none |
| Melee | a `hit` roll under `melee`: a volley, one strike per die that hits |
| Whiff | the same volley, one swish per die that misses, in die order with the strikes |
| Block | a `defense` roll: a volley, one per die that blocks and sets off no extra wound |
| Wound | the same volley, one per die that fails or sets off an extra wound, in die order with the blocks; and a `WoundsSet` whose total rose or a model leaving the table for the shelf, which carries the table's shake and fall and is muted after a defense volley that sounded wounds |
| CastFriendly | a `casting` frame's `targets` step answered with a piece of the caster's team (a buff) |
| CastEnemy | the same answered with a piece of another team (a hex, a spell's hits) |
| Fizzle | a `casting` roll with no success |
| Move | a unit's move applied (a move step's answer, a hand move, a forced move, a deployment placement) |
| Wipe | a rule's step taking a unit's last model off the table (a hand move to the shelf is no casualty) |

A roll is under `shooting` or `melee` when that frame is the innermost open one of `shooting`, `melee`, `casting`, `spell-hits`,
`rule-hits` and `pick-rule`; a spell's or a rule's hits (which cannot miss) play no Impact, and their `defense` roll plays Block or
Wound. A pick-rule's target answer is no cast.

`Core/SoundCues` (Godot-free, unit-tested) reads the events a log append adds, from the records the combat log reads (`CombatLog`:
frame starts and ends, `RollRecord` dice, a step's `SelectedPieces` answer, `WoundsSet`, `ModelsMoved`), and the team of a unit; the
client names no rule. It returns each cue with a delay, a variant, a pitch and a level, and marks a volley's die sounds.

## Sequence

The server sends each engine batch as its own message, so a shooting's weapon groups, their defense rolls and the pooled fall arrive
milliseconds apart. A batch that arrives while the cues before it still play joins their run; one after a pause (a casualty card
answered) starts a new run. A run plays in phases, as every weapon fires at once:

1. Shots: every weapon group's volley (or a melee strike's clash) starts together; a shooting's shots fit `ShotSeconds`.
2. Results: the hit or miss follows the longest volley by `ResultGap`, and the first shot by at least `ResultAfter`; each of Impact
   and Miss sounds once per run (a second is muted and only times the table's effects). A group whose dice arrive after the result is
   placed squeezes its shots in before it, down to a third of their spacing.
3. Wounds: every defense volley, a block per blocked die and a wound per die through, starts `GroupGap` after the results.
4. The shake and fall follow the last die by `ResultGap` (muted after a defense volley that sounded wounds), and a Wipe follows the
   fall by `WipeGap`.

Another unit's volley in the same run (a strike back) starts a new round after everything placed. Any other cue (a move, a cast, a
fizzle) follows everything placed before it by its gap:

| After | Gap |
| --- | --- |
| a volley's last shot, before its Impact or Miss; a defense volley's last die, before its shake and fall (`ResultGap`) | 0.12 s |
| the first shot, at least, before the hit or miss (`ResultAfter`) | 0.3 s |
| the results, before the defense volleys; a volley's last die, when another volley follows (`GroupGap`) | 0.15 s |
| Wound, before its unit's Wipe (`WipeGap`) | 0.3 s |
| CastFriendly, CastEnemy | 0.5 s |
| Melee, Whiff (a clash's last die) | 0.45 s |
| Fizzle, Move, Wipe | 0.4 s |

A volley of n dice (`SoundCues`):

| Constant | Value |
| --- | --- |
| `VolleyInterval`, the natural spacing | 95 ms |
| `MaxVolleySeconds`, first die sound to the last one's start (owner) | 5 s |
| `ShotSeconds`, the same for a shooting's shots (owner: tightly bunched) | 0.6 s |
| `MinVolleyInterval`, the floor | 30 ms |
| `MaxVolleySounds`, the count played at the floor | 167 |
| `VolleyJitter`, each die's shift off its slot (at most a quarter of the spacing; none on the first, never later on the last) | ±12 ms |
| `PitchSpread`, `VolumeSpreadDb` | ±6 %, 0 to -3 dB |

The spacing is 95 ms while the volley fits 5 s (up to 53 dice), then 5 s / (n - 1) down to the floor; past 167 dice the volley plays
167 of them, spread evenly over its dice, 30 ms apart. Jitter, pitch and level come from a hash of the roll's frame id and the die's
index, so the same volley sounds the same every time.

Cues play for events that arrive live and for a replay's forward steps (Play at 1× or slower, Step and Action forward): not for the
log a join or reconnect loads, not for a replay's jump, step back or faster Play, not for an undo, which also drops cues still waiting.

## Sounds

Each sound is cut from a CC0 recording (Freesound, OpenGameArt) and mastered by `scripts/Sounds/` into `client/content/sounds/` as a
16-bit mono 44.1 kHz WAV; `client/content/sounds/LICENSES.md` names each recording and its author. `Recordings.All` holds each file's
target loudness, its recording's URL (and the file inside it, for a zip), and its cut: `peak` the one sound holding the recording's
loudest moment, `whole` the recording, `window` a stretch of a long one, `lead` from a time before the loudest moment to a time after
it (a charge-up and its shot), each trimmed to a length. The recordings are downloaded once and decoded by ffmpeg (on PATH, else in a
container). The master stage removes DC and rumble under 25 Hz, sets the loudest 400 ms window (ITU-R BS.1770 K-weighted, "momentary
max") to the target through a soft limiter whose ceiling is -1.2 dBFS, then fades 2 ms in and 15 ms out. The targets rank the cues: a
heavy gun loudest, footsteps quietest.

The owner picked each in blind rounds: the generated sound and recorded takes levelled to the same loudness, shuffled, the names shown
after the pick, with "None of these" sending a sound to another round.

| File | Target LUFS | For | Recording |
| --- | --- | --- | --- |
| `shoot-1` | -15 | plasma | *laser blast*, pointparkcinema, cut `lead` |
| `shoot-2` | -15 | ballistic | *HeavyMachineGun*, SuperPhat |
| `shoot-3` | -16 | las | *blaster shot single 4*, MikeE63 |
| `shoot-4` | -13 | heavy | *shotty*, tabasco |
| `shoot-5` | -16 | flame | *Flamethrower Weapon Short Medium Bursts*, AslakHostaker (2 s) |
| `impact` | -14 | hit | *Shooting Bullets Binaural*, DylanTheFish |
| `miss` | -18 | miss | *Bouncy Sound*, Jofae |
| `melee` | -15 | melee hit | *Sword Impact*, TheBuilder15 |
| `whiff` | -19 | melee miss | *Knife/sword swing*, spycrah |
| `block` | -15 | armour block | *Shield / sword hits*, PixelsphereStudios |
| `wound` | -14 | wound | *Single Rock hit Dirt*, worthahep88 |
| `cast-friendly` | -17 | spell on friends | *Cure1*, someoneman |
| `cast-enemy` | -16 | spell on enemies | *Magic Spell 01*, LilMati |
| `fizzle` | -19 | spell fails | *spell_01*, rubberduck |
| `move` | -21 | march | *Snowshoeing on hard packed snow*, superfreq (1.6 s) |
| `wipe` | -15 | a unit wiped out | *male pain sound effects*, rockittt (a death yell) |

Weapon groups (`SoundCues.VariantOf`): the first group with a word of the weapon's name starting with one of its words, in this order;
else ballistic.

| Group | Words |
| --- | --- |
| plasma (`shoot-1`) | plasma, fusion, melta, disintegrat, psy, warp, flux, graviton |
| las (`shoot-3`) | las, laser, beam, ray, lance, gauss, ion, particle, shock, lightning, tesla, arc, volt |
| flame (`shoot-5`) | flame, fire, burn, incinerat, inferno, napalm, torch, blaze, pyre, scorch |
| heavy (`shoot-4`) | cannon, launcher, missile, rocket, mortar, artillery, howitzer, grenade, bomb, siege, demolish, quake |
| ballistic (`shoot-2`) | every other weapon (Rifle, Pistol, Autocannon, Spore Gun …) |

Tests (`tests/Tabletop.Sounds.Tests`) check each shipped file: format, under 3 s, loudness within 0.5 LU of its target and peak at or
under -1 dBFS, the fades, and that the files, the stamp and `LICENSES.md` are the tool's output. `./scripts/sounds measure` prints
each file's measures.

## Playing

`SoundPlayer` holds one stream per file and two pools of `AudioStreamPlayer` voices: sixteen for a volley's die sounds and eight for
every other cue, so a long volley never takes an impact's or a wound's voice. Each cue waits its delay, then takes an idle voice of
its pool (else the oldest) at its pitch and level. Settings has **Sound** (on by default) and **Volume** (0–100, default
70), kept in `ClientSettings`, which gate and scale every cue.
`SoundPlayer.Cued` raises every live batch's cues, Sound on or off, for the table's effects.

## On the table

The table draws the same cues on the same clock (`Core/BattleEffects`, `Table/BattleFx`), while Settings' **Animate** is on:

| Cue | Effect |
| --- | --- |
| Shoot, per die | the frame's shots round robin: a muzzle flash in the weapon group's colour and a recoil on the shooter, a tracer flying at the group's speed (las 600"/s, ballistic 140, plasma 80, heavy 70, flame 40, at most 0.35 s; a flamer's is rolling puffs of fire), then a strike (flash and sparks) on the target model for a hit, or a puff of dust 0.7–1.8" beyond it, within 35° of the line of fire, for a miss |
| Melee, Whiff, per die | the attacking unit's next model jabs 0.4" at the nearest target model; a Melee strikes it when the jab reaches |
| Block, per die | a pale flash and sparks off a model of the target unit |
| Wound | each wounded model shakes for 0.32 s under a red flash; each removed model, kept standing until then, topples 85° to a side of its own, sinks and fades over 1.1 s |

Every shot also draws a faint aim beam in the shooter's team colour from its chest to the target point, held until its volley's last
shot, Animate on or off.
