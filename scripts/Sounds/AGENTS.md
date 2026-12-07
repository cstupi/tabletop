# scripts/Sounds

The tool behind the client's sound effects, `client/content/sounds/*.wav` (spec `docs/superpowers/specs/2026-10-24-sound-effects-design.md`):
each file is cut from a CC0 recording and mastered to its loudness. Tests: `tests/Tabletop.Sounds.Tests`.

```bash
./scripts/sounds                         # downloads and decodes the recordings once, writes every file, the stamp and LICENSES.md
./scripts/sounds some/dir                # or into another directory, no stamp
./scripts/sounds measure [dir]           # each WAV's loudness, peak, tail, spectrum (default: the shipped files)
godot --headless --path client --import  # then refresh the .import files
```

## Layout

- `Recordings`: `All`, one `Recording` per shipped file: name, target loudness (the loudest 400 ms window, LUFS), the recording's
  download URL (a Freesound `-hq.mp3` preview, or an OpenGameArt zip and the `Member` inside it), its page and author, and its `Clip`
  recipe; `Cut` applies the recipe: `peak:max`, `whole:max`, `window:start:length`, `lead:before:after` (seconds).
- `Sources`: downloads each recording once into `scripts/Sounds/sources/` (git-ignored) and decodes it to 44.1 kHz mono float with
  ffmpeg, the one on PATH or `alpine:3.22` with ffmpeg in Docker.
- `Mastering`: `Master` (25 Hz high pass, gain searched to the target's momentary-max LUFS through a soft limiter under `CeilingDb`,
  -1.2 dBFS, then a 2 ms fade in and 15 ms out) and `Fade`.
- `Measure`: BS.1770 K-weighting and momentary-max loudness, peak, DC, peak time, -40 dB tail, centroid, share under 150 Hz,
  spectral flatness, crest; `Measure.Read` decodes a shipped WAV.
- `Wav`: 16-bit mono 44.1 kHz PCM.
- `Credits`: `client/content/sounds/LICENSES.md`, a row per file naming its recording and author.
- `Stamp`: `sounds.sha256` holds the hash of this folder's source and of each shipped file; the tests fail when either differs, so
  run `./scripts/sounds` after any change here.

## Recipes

Pick a sound by ear: download candidate CC0 recordings (Freesound's search with `f=license:"Creative Commons 0"`; take each preview
URL from the sound's own page, `https://freesound.org/s/<id>/`, never from a search page, whose markup interleaves results), cut and
master each to the cue's target with `Recordings.Cut` and `Mastering.Master`, and put them with the current file on a blind listening
page: shuffled takes at one loudness, the names shown after the pick, "None of these" with a note. Only the owner's pick ships.

Change a sound:

1. Edit its row in `Recordings.All`: the recording's URL (the sound's own page gives its `-hq.mp3` preview), page, author, recipe,
   target. A new file also needs a variant or cue in `client/src/Core/SoundCues.cs` and a row in the spec's Sounds table.
2. `./scripts/sounds some/dir` and `./scripts/sounds measure some/dir` against `./scripts/sounds measure` (the shipped files).
3. `./scripts/sounds` writes the shipped files, the stamp and `LICENSES.md`; `dotnet test tests/Tabletop.Sounds.Tests`.
4. A new file needs its `.import`: `godot --headless --path client --import` (then `dotnet build client/Tabletop.csproj`).
5. Listen in the client: a kept suite game's replay plays the cues on its forward steps (`client/AGENTS.md` → `PerfProbe`,
   `TABLETOP_PERF_REPLAY_FROM` and `_STEP`); a `--write-movie` run also writes the mixed audio as `<name>.wav` beside the frames.
