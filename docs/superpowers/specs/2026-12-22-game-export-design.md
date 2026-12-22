# Game export: a production game replayed anywhere

Owner decisions (2026-12-22): an admin downloads a game from the replay viewer and imports it on another server (production to
development), or the same one, as a replay. Import exists in every environment: it only adds a replay. Any viewer of a replay can
download its combat log as text, summary or detailed.

## The file

`GET /v1/games/{id}/export` (admin) answers `GameExport`, `<name>-<id>.tabletop.json`: format `tabletop-game-export`, version 1, the
protocol version, the game's settings, its teams, its seats (name, team, army snapshot), its table, and every event of its log, undone
ones included. Events and snapshots are the stored JSON. No dice seed (the log holds every die rolled, so a replay needs none) and
no account ids. A game in lobby or setup is 409: it has nothing to replay.

## Import

`POST /v1/games/import` (admin, the body up to 64 MB, read after the role check) checks the file (`GameImportPlan`) and writes:

- A new `ended` game created by the importer, named `<name> (imported)`, a fresh seed. Seats have no account: named and left, as a
  deleted account's seats are, so only admins watch it.
- A fresh id for every row it owns: the game, teams, seats, table, terrain pieces and volumes, markers and zones, swapped wherever the
  events and snapshots name them (as a value or a map key). A file imports twice, and into the server it came from. Unit and model ids
  live only in the snapshots and stay.
- What the server lacks, stood in and reported as a warning: a properties set it does not hold takes its game rules' current set
  (none is 422); an uploaded mesh, texture or marker look it does not hold takes a built-in, the piece keeping its own volumes. A
  protocol version other than the server's is a warning.

The importer deletes an imported game as its creator (the viewer's All games panel).

## Viewer

- Replay page: Download log (the whole log, whatever the position, as the log panel words it; the panel gains Detailed), and for
  admins Download game.
- Games page, All games (admins): Import replay, then Watch; Download and, for games the account created, Delete on each row.
