# Client shot scripts: repeatable screenshots of the Godot client

Owner's rulings, 2026-12-16: a development tool that photographs the client from a small script, for pull requests and design reviews; it
signs in as a named dev account without touching the player's saved login; it drives a game that already exists and never creates one; the
input helpers `PerfScript` uses are shared with it.

## Why

Screenshots for the terrain standing work (PR #124) were taken by a throwaway node: hard-coded to one game, timed by sleeps, failing silently,
and signed in by overwriting the player's `session.bin` and restoring it after. Every UI change that wants pictures pays that again.

## Running it

A development build only, as `PerfProbe`: a release build never reads these.

```bash
scripts/shots docs/superpowers/specs/assets/my-change/my-change.shots --out docs/superpowers/specs/assets/my-change
```

`scripts/shots` builds the client, imports it if it never was, and runs Godot (found by `scripts/godot`: the Windows host's under WSL,
else on PATH or in `/Applications`; `GODOT_EXE` overrides) with these:

- `TABLETOP_SHOTS`: the script. With it set the client runs the script and quits: exit code 0 when every step ran, 1 at the first step that
  failed, with the step's line and why on stderr.
- `TABLETOP_SHOTS_OUT`: the folder the pictures go to; created when missing. Default: `shots/` beside the script.

The run never writes the player's files: the login is held in memory (`SessionStore.InMemory`), and settings (the window's rect among them)
are not saved.

## The script

One step a line; `#` starts a comment; blank lines are skipped. A unit is named by its roster name in double quotes; a name two units share
is an error naming both teams. Points are table inches.

| Step | What it does | Done when |
| --- | --- | --- |
| `account <name>` | Signs in as the dev account of that name (`POST /v1/dev/sessions`, the dev stack only). Required, first. | Signed in. |
| `game <id>` | Joins the game if needed and opens it. Required, after `account`. | The table stands and its meshes have loaded. |
| `window <w>x<h>` | The window's size in pixels. | Next frame. |
| `focus "<unit>"` / `focus <x> <y>` | Centres the camera on the unit's models or the point. | Next frame. |
| `zoom <inches>` | The camera's distance from its target. | Next frame. |
| `hover "<unit>"` | The pointer over the unit's first model. | The table reports the unit hovered. |
| `click "<unit>"` | A click on the unit's first model. | Next frame. |
| `drag "<unit>" <x> <y>` | The unit's first model picked up and dragged over a second to a table point, in inches, and held there. | The drag is over. |
| `drop` | What `drag` holds let go. | Nothing is held. |
| `key <key>` | A key pressed and released: a Godot key name (`1`, `Enter`, `Escape`, `T`). | Next frame. |
| `place <x> <y>` | Puts the picked unit's ghosts there (`TableInput.PlacementPoint`). | Ghosts are down. |
| `wait <seconds>` | Lets animations settle. | The time has passed. |
| `shot <name>` | Saves the window as `<name>.png`. | Two frames after the step before it. |
| `shot <name> around "<unit>" <w>x<h>` | Also saves `<name>.crop.png`: a `w`×`h` crop centred on the unit, kept inside the window. | As `shot`. |

A step whose condition does not hold within 10 seconds fails. A script that does not parse fails before the client signs in, with every error
and its line.

Example (the terrain standing PR's hover shot):

```
account standing-demo
game 01a2816a-ec3f-77bc-8e15-c499f528b9be
window 1600x1000
focus "Battle Brothers"
zoom 16
hover "Battle Brothers"
shot bb-hover around "Battle Brothers" 420x240
```

## Structure

- `Tabletop.Client.Core.ShotScript` (Godot-free): parses a script into steps or errors with their lines; `ShotScript.FindUnit` resolves a
  unit's name against the projection. Unit-tested.
- `Tabletop.Client.Core.SessionStore.InMemory()`: a store that holds the login for the run only. `ManagementClient.DevSession(name)`.
- `Tabletop.TableDriver` (Godot): the table's input as a hand gives it, moved out of `PerfScript`: a unit's screen point, the pointer, a
  click, a key, a held key, a drag, a Hud button. `PerfScript` and `ShotRunner` both use it; `PerfScript` behaves as before.
- `Tabletop.ShotRunner` (Godot): runs the steps in order, each until its condition holds, saves the pictures, quits with the exit code.
- `Main`: with `TABLETOP_SHOTS` set, an in-memory store, no settings saves, and `ShotRunner` signs in and opens the game.

## Tests

- `ShotScriptTests`: every step's forms, comments and blanks, the errors (unknown step, missing or misplaced `account` / `game`, a bad
  size, number or name), unit names found, missing and shared.
- `SessionStoreTests`: the in-memory store reads what it was given, clears, and writes no file.
