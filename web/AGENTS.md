# web

The Svelte SPA for account, library and armies: SvelteKit 3 + Svelte 5, `adapter-static`, `ssr = false`, `prerender = false`. Talks only to the management API's `/v1`. Players use it to upload meshes and import armies for the Godot client.

## Layout

- `src/routes/` pages: `login`, `reset-password`, `account`, `library` (+ `[id]`, `offered`, `sent`, `shared`), `armies` (+ `[id]`), `download`; `+layout.ts` sets `ssr`/`prerender`.
- `src/lib/api/` typed client: `client.ts` (`api`, one function per endpoint), `http.ts` (`http`, `ApiError` with `retryAfter`, `API_BASE`, `setTokenProvider`), `types.ts` (DTOs), `errors.ts` (`errorMessage(e, context)`: every failure as one sentence).
- `src/lib/session/` `session.svelte.ts` (token and account in `$state`, persisted under `tabletop.session`), `jwt.ts` (expiry, refresh delay, `decodeRoles`), `messages.ts` (`loginErrorMessage`), `redirect.ts` (`safeNext`, `loginHref`).
- `src/lib/replays.ts` `REPLAYS_URL`: where the header's Play link goes, `PUBLIC_VIEWER_URL` or `/viewer/`.
- `src/lib/validation.ts` `nameProblem`, `sizeProblem`, `MAX_NAME`, `MAX_BYTES`, `ASSET_QUOTA`, `libraryUsage`, `formatBytes`: management's limits, checked before sending.
- `src/lib/mesh/` STL to GLB: `stl.ts` (parse, `mergeSoups`), `weld.ts`, `decimate.ts` (`BUDGETS`), `normals.ts` (creased), `glb.ts` (`readGlb` registers the extensions management accepts, so a dropped quantized GLB reads, positions dequantized), `supports.ts`, `bounds.ts` (`terrainVolume`), `guess.ts`, `size.ts` (`GLB_DEFAULTS`, `suggestUnit`, `describeSize`, `toggleUpright`), `three-frame.ts` (`eulerFor`), `convert.ts` (`convert`, `convertInWorker`, `describeGlb`), `convert.worker.ts`.
- `src/lib/units/` `units.ts` (`mmToInches`, `inchesToMm`, `UNIT_SCALES`), `bases.ts` (`BASE_PRESETS`), `volumes.ts` (eight declarations, `defaultVolume`).
- `src/lib/upload/` `intake.ts` (`classifyFiles`, `assetName`, `PICKS`), `sha256.ts`, `upload.ts` (presigned sequence, `STAGE_LABELS`, byte progress).
- `src/lib/library/` `folders.ts` (`moveTargets`), `selection.ts` (multi-select: `click`, `selectAll`, `keepOnly`), `bulk.ts` (`uploadTarget`,
  `folderOptions`, `holdersIn`, `runBulk` in chunks of `BULK_MAX` = 200, `ASSET_DRAG`), `volume-edit.ts` (`toDraft`, `fromDraft`), `offers.ts` (`playerContext`, `filterPlayers`, `offerSummary`, `STATE_LABELS`, `stateChip`, `alreadyHeld`, `appendPage`), `shared.ts` (`usernameProblem`, `sharedFolders`, `copySummary`).
- `src/lib/download/` `platforms.ts` (`detectPlatform`, `orderDownloads`, `FIRST_RUN`): the Download page's OS pick and unsigned-build steps.
- `src/lib/armies/` `import.ts` (`normaliseSource`, `reimport`), `patches.ts` (`PatchArmyRequest` builders), `moves.ts` (`slotUpgrades`,
  `plainMarks`, `movable`, `moveRows`, `movedStatus`: the army page's upgrade chips and move menu).
- `src/lib/meshpicker/` the army page's mesh picker: `search.ts` (`words`, `wordScore`, `buildIndex`, `search`, `fits`), `suggest.ts`,
  `scope.ts` (`modelName`, `scopes`, `defaultScope`, `scopePatch`, `changeLine`), `nav.ts` (`gridMove`), `memory.ts` (recent picks and the
  open folder per account: `tabletop.meshRecent.<accountId>`, `tabletop.meshFolder.<accountId>`).
- `src/lib/components/` `MeshPreview` (three.js), `UploadDialog`, `OfferDialog`, `ScaleOrientation` (Scale and Orientation fieldsets, shared by the dialog and the asset page), `VolumeEditor`, `BasePicker`, `MeshPicker` (the army page's mesh dialog), `FolderTree`, `LibraryTabs`, `Icon`
  (paths in `icons.ts`), `ThemeSwitch` (the two theme swatch tiles), `Menu` (a thing's ▸ menu), `Thumb` (an asset's thumbnail, else its icon).
- `src/lib/armies/cards.ts` `systemIcon` (a presentation map keyed by `gameSystem`: `age-of-fantasy` the fantasy icon, any other the grimdark one), `meshPips`, `meshLine`, `slotRows`, `statBadges`, `shownUnits` (the army without its reserve copies, Reinforcement's "new copy" of a unit: the page, its totals and the picker never show one, and the game server stands it on its original's miniatures), `slotGroups` (a unit's rows: models alike in name, marks, mesh, base and height are one row, `Infantry Squad ×12`, with **per model** under it; a model unlike the rest is its own row), `slotMarks` (the weapons and rules a model carries that the rest of its unit does not, drawn under its slot name: the banner, the special weapon): the army cards and the army page's unit cards.
- `src/lib/thumbnail/` `frame.ts` (`thumbnailView`, `THUMBNAIL_SIZE`), `render.ts` (`renderThumbnail`, `sendThumbnail`: three.js
  offscreen, WebP or PNG, `PUT /v1/assets/{id}/thumbnail`).
- `src/lib/theme/theme.ts` `THEMES`, `resolveTheme`, `loadTheme`, `saveTheme`, `applyTheme` (`tabletop.theme` in `localStorage`).
- `src/themes.css` the client's two themes as tokens and `@font-face`; `src/app.css` base, shell, panels, controls, states.
- `static/` `theme-init.js` (sets `data-theme` before first paint), `themes/<id>/fonts/` (the client's OFL fonts, `LICENSES.md`),
  `themes/<id>/*.png` (the client's material images from `scripts/theme-textures`, the same bytes as `client/content/themes/<id>/`).
- `tests/` Vitest; `tests/fixtures/` STL files and `make-fixtures.ts`.

## How it works

- Shared vocabulary in `app.css`: `.cards`/`.card` (title row, facts, one primary action at `.foot`), `.tiles`/`.tile`, `.chip`
  and `.chip.status-*`, `kbd`, `.pips`, `.quiet-band`, `.thumb`, `.menu`. A thing's rare actions go in its `Menu`, not in a
  row of buttons. The header holds the tabs and one menu on the account name (Account, theme swatches, Log out).
- Thumbnails: the upload dialog renders one after confirm and the asset page when the asset has none or its scale or
  orientation is saved; lists carry `thumbnail` (presigned, 60 min). Assets without one draw their kind icon.
- Library: an upload is filed into the folder open in the tree (the dialog's "Adds to", changeable); tiles multi-select (checkbox,
  Ctrl/Cmd-click, Shift range, Space, long-press) for add/move to a folder (picker or drag onto the tree), remove from folder and delete,
  through management's bulk endpoints.
- Offers: **Offer…** on the selection, **Offer folder…** on the folder in view and **Offer to a player…** on the asset page open
  `OfferDialog` (players the account has been in a game with). `/library/offered` (the tab shows the open count) previews, accepts
  into a chosen folder, declines or blocks; `/library/sent` shows each offer's state and withdraws a waiting one.
- Shared folders: the Account page sets the username; the Library tree puts the Shared folder first with a `shared` tag, no Move
  tool and a line naming the username (or pointing to the Account page), and offers **Make a Shared folder** when there is none;
  filing into it is the library's add/move. `/library/shared?user=<username>` (tab **Shared by players**) opens a player's Shared
  folder: its tree, the folder's models with **Preview**, tick boxes and **Copy selected**, **Copy folder**, **Into folder**.
- Live check on a dev port other than 5173: MinIO's CORS refuses the browser's presigned PUT, so drive the upload with Chromium
  started with `--disable-web-security` (Playwright), or upload over HTTP from a script.
- Live check of a management change from a worktree: copy the main checkout's `.env` in, `dotnet build server/management`, run
  `ASPNETCORE_ENVIRONMENT=Development TABLETOP_DEV_MODE=1 TABLETOP_MANAGEMENT_URL=http://127.0.0.1:<port> dotnet server/management/bin/Debug/net10.0/Tabletop.Management.dll`
  from the worktree root (`TABLETOP_MANAGEMENT_URL` beats `.env`'s 5100, which compose holds), then
  `TABLETOP_API_PROXY_TARGET=http://127.0.0.1:<port> npx vite dev --port <web port> --strictPort --host 127.0.0.1` in `web/`. Seed
  over HTTP: `POST /v1/dev/sessions`, assets created with an uploaded hash (a starter's) need no upload, `PUT .../thumbnail`, and
  `POST /v1/dev/armies/import` with an export body; `DELETE /v1/account` removes it all. Playwright's headless shell
  (`~/.cache/ms-playwright/chromium_headless_shell-*`) needs `libnspr4` and `libnss3`: `apt-get download` both, `dpkg-deb -x` each
  into a directory and set `LD_LIBRARY_PATH` to its `usr/lib/x86_64-linux-gnu`.
- Army page, upgrades (spec `2026-12-10-move-upgrade-design.md`): a single-model row (its own row, or a **per model** row) draws a chip
  per entry of the army's `upgrades` on its slot, and the marks less what they gave; a chip of an upgrade some model may take carries a
  `Menu` (icon `swap`): "Move Sergeant to", the unit's other models, a refused one disabled with the server's reason under its name. A
  pick posts the move and the page takes the army it answers. `Menu` walks its enabled choices with Up, Down, Home and End
  (`components/menuKeys.ts`).
- Army page, names: the pencil beside the army's name and beside each unit's heading turns it into a field (Enter or leaving it saves, Escape keeps the old name).
- Army page: each slot row's mesh button opens the one `MeshPicker` (spec `2026-11-07-mesh-picker-design.md`). The page loads every
  miniature once (keyset pages of 200), `buildIndex`es it once and fetches `GET /v1/armies/meshes` for the suggestions; search,
  chips and folders filter in the browser, and the grid draws only the rows in view. A pick is one `PATCH` with a `SlotPatch` per
  slot of the chosen scope, which starts as the row the picker was opened from (one model, or a group row's models); a wider scope is chosen. Slot names carry the import's number (`Orc Boyz 3`); `modelName` drops it to group a unit's models.
- Upload: `classifyFiles` sorts the drop into STLs (one kit, merged), one GLB, one image, or a batch of several GLBs and images. `UploadDialog` runs `convertInWorker` (a module Web Worker over `convert`).
- A batch has no preview: its table names each file (editable), one folder and kind apply to all, each GLB takes `GLB_DEFAULTS` (or mm/cm when `suggestUnit` says metres are implausible), and its modelled base is guessed per row by `mesh/fit.ts` (`footprint` of the lowest 3 mm snapped by `nearestBase` to `BASE_PRESETS`, or a footprint over 60 mm that no preset fits within 15% kept as a rect of its own size; editable; management's `BaseFit` is the same rule) beside its measured height; the files go up one after another; a file that fails says why in its row and the rest carry on.
- The drop zone has one button per file type (`PICKS`: **Choose GLB files**, **STL files**, **Textures**), each opening the one hidden file input with that type's `accept`: a single-type filter shows that type alone, where a list of types shows as "all supported types".
- `convert` order: parse, merge, weld, recentre on the footprint, decimate to a triangle budget, creased normals, export GLB, then analysis (bounds, supports, `Proposal`, terrain `Volume`).
- `guess.ts` proposes millimetres (`scale = mmToInches(1)`) and an up axis: `y` when the model is tallest along Y, else `z`. Y-up gets `pitch: 90`.
- A dropped GLB takes `GLB_DEFAULTS` (glTF: metres, Y up, front +Z → scale 39.37, pitch 90, yaw 180); `suggestUnit` offers mm or cm
  when the size is implausible (outside 2 mm–1 m), never switching by itself.
- `MeshPreview` orbit: polar 0–85° about table Z (never under the table), starting at 45° from the front-right, fitted to
  model + ring; code-built `RoomEnvironment`, hemisphere fill, camera-following key and rim lights.
- `upload.ts` stages: `hash`, `create`, `put` (presigned), `confirm`, `volumes`. An existing hash returns `deduplicated`. The `PUT` uses
  `XMLHttpRequest` for upload progress where it exists, `fetch` otherwise (Node tests).
- Errors: pages show `errorMessage(e, context)`, never `e.message` of an `ApiError`; the context (`auth`, `import`, `upload`) decides
  what a `401` and a `502` say. Names go through `nameProblem` and files through `sizeProblem` before a request.
- Orientation is `{ pitch, yaw, roll }` in degrees, stored on the asset with the scale; `eulerFor` maps it to a three.js `ZYX` Euler.
- `http.ts` sends requests to `API_BASE + path`; `API_BASE` is `PUBLIC_API_BASE` or empty, so dev is same-origin through the Vite proxy.
- Play: the header shows a Play link (`data-sveltekit-reload`, a full page load) to every signed-in account.
  It opens the viewer's hosted build at `/viewer/` (`viewer/AGENTS.md`), which reads this app's `tabletop.session` entry and sends
  a signed-out reader to `/login?next=/viewer/`; changing that entry's key or shape changes `viewer/src/lib/hosted/hosted.ts`.
- `session.svelte.ts` refreshes the JWT before expiry through `/v1/auth/session/refresh`. A bearer `401`, or a refresh refused with any
  4xx but 429, clears the session with `expired` set; the layout sends the reader to `/login?next=<path>&expired=1`, and sign-in returns
  to `safeNext(next)`.

## Commands

- `docker compose up -d` runs the dev server as the `web` service on `http://127.0.0.1:5173`, `/v1` proxied to
  `http://management:5100`. It shares `web/node_modules` with the host and runs `npm ci` on start when
  `package-lock.json` differs from the hash in `node_modules/.tabletop-lock.sha256`.
- Host run: `npm install` once in `web/` (Node 26 LTS from mise), `docker compose stop web`, then `./scripts/web`; `/v1` goes to
  `TABLETOP_API_PROXY_TARGET`, default `http://localhost:5100`.
- `cd web && npm test`: Vitest (`tests/**/*.test.ts`, node environment, 60 s timeout).
- `cd web && npm run check`: `svelte-kit sync` and `svelte-check`.
- `cd web && npm run build`: static output to `web/build`, SPA fallback `index.html`. Production builds set `TABLETOP_BLOB_ORIGIN`
  (the presigned URLs' origin) for the CSP; Caddy serves `web/build` (`deploy/README.md`).
- An army shows its game system's icon and a chip reading management's `displayName` ("Grimdark Future 3.6") on its card and on the army page (`ArmySummary`/`Army` in `src/lib/api/types.ts`); an import takes no game system or edition from the page: the server stamps those of the rule set the list's game system imports as (`GameSystem.ImportsAs`). The page encodes no rule-set name.
- `web/Dockerfile` (context: repo root, build arg `TABLETOP_BLOB_ORIGIN`): the same build served by Caddy on :8080 with SPA
  fallback and the `frame-ancestors` header (`web/Caddyfile`), plus the viewer's hosted build (`npm run build:hosted` in `viewer/`)
  at `/viewer/` with its own CSP header; the home-server stack's `web` service. Base image `caddy:2.11-alpine` (2.10 answered 206 to a
  plain request for a precompressed file). Content-hashed files (`/_app/immutable/*`, `/viewer/assets/*`, `/viewer/geometry/_framework/*`
  but `dotnet.js`) are `public, max-age=31536000, immutable`; everything else `no-cache`.
- `docker compose` sets `PUBLIC_VIEWER_URL=http://127.0.0.1:5174/` so the dev Play link opens the dev viewer (its own login).
- `cd web && npm run fixtures`: regenerates the STL fixtures.

## Conventions and pitfalls

- The API speaks inches. Millimetres exist only in the UI; convert at the edge with `src/lib/units/`.
- The client calls `/v1/auth`, `/v1/account`, `/v1/assets`, `/v1/offers`, `/v1/shared`, `/v1/folders`, `/v1/armies`, `/v1/client/latest`. It never calls `/v1/games*`, `/v1/properties` or `/v1/layouts`.
- `npm` with exact versions: `.npmrc` sets `save-exact=true` and `engine-strict=true`; `package.json` pins every dependency.
- The mesh pipeline is headless: no DOM in `src/lib/mesh/` outside `convertInWorker` and the worker, so Vitest runs it against `tests/fixtures`.
- `vite.config.ts` excludes `meshoptimizer` from `optimizeDeps` and sets `worker.format: 'es'`.
- Vite exposes only `VITE_*` and `PUBLIC_*` on `import.meta.env` (`envPrefix`); `PUBLIC_API_BASE` is read there, not through `$env`.
- `session.svelte.ts` wraps `localStorage` in try/catch; a blocked store leaves the session in memory.
- Accessibility: forms submit on Enter (`<form onsubmit>`), every control has a label or `aria-label`, progress and confirmations are
  `role="status"`, failures `role="alert"`, each page sets `<title>`. `UploadDialog` is a modal `<dialog>` (`showModal`); its `close`
  event is the one exit path. Layout helpers in `app.css`: `.stack`, `.actions`, `.scroll-x`, `.visually-hidden`, `.skip`.
- Svelte trims whitespace at the start of an `{#if}` block: write `{' · '}` rather than a leading space inside it.
- MinIO's CORS (`docker-compose.yml`) admits only the `5173` origins; a preview on another port cannot `PUT` presigned uploads.
- Table frame: Z up, origin at the corner; mesh space is converted by `Proposal.orientation`, not by the page.
- Themes mirror the client's `UiThemes` (Sci-fi default, Fantasy): change a colour or font in both. Theme-wide control rules use
  `:where()` so scoped component styles win; buttons take `.primary`, `.danger`, `.quiet`; blocks are `.panel`, `.seg`, `.empty`,
  `.loading`, `.notice`; spacing `--space-1`…`--space-6` (→ Spacing). Panels, dialogs, buttons and inputs are the
  theme's material images as `border-image` nine-patches (`--mat-panel`, `--mat-button`…`--mat-primary`, `--mat-input`: the 2× file sliced
  at twice the 1× margin), the page's `--page-bg` the backdrop picture and tile; a component that draws a flat control resets
  `border-image: none`. Inputs write in `--field-text` (Fantasy's parchment takes dark ink). Text meets 4.5:1 on every material
  (`tests/Tabletop.ThemeTextures.Tests`).
- `static/theme-init.js` duplicates `loadTheme`'s read; `tests/theme.test.ts` runs it to keep them in step. It loads after
  `%sveltekit.head%` so the CSP meta covers it.
- `src/lib` is imported as `#lib/...`: `package.json` `imports` for Vite and Node, `tsconfig.json` `paths` for extensionless imports in svelte-check (SvelteKit 3 has no `$lib`).
- `kit.config.js` (the options `vite.config.ts` passes to `sveltekit()`) sets `csp` (hash mode): `script-src 'self' 'wasm-unsafe-eval'` (meshoptimizer's WASM), `worker-src 'self' blob:`,
  `connect-src` and `img-src` add the blob origin (`TABLETOP_BLOB_ORIGIN`, default `http://127.0.0.1:9000`) and `PUBLIC_API_BASE`'s origin. A new
  outside origin goes there. `font-src 'self'`: fonts are self-hosted, never a CDN.

## Spacing

- Every padding, margin and gap is `var(--space-1)` 4px, `--space-2` 8, `--space-3` 16, `--space-4` 24, `--space-5` 32 or `--space-6` 48,
  defined once in `src/themes.css` (the viewer imports it); `0` and `auto` stay. Negative offsets are `calc(-1 * var(--space-N))`, a
  material's frame adds `var(--frame-inset)` (panels) or `var(--control-inset)` (buttons, inputs) outside the padding, and a lone `-1px`
  lays a border over its neighbour's. Inside any border or filled box (chips, `kbd`, badges, tiles) at least `--space-2` on every side,
  `--space-3` for a box of a title or several lines. A text button pads `--space-3` across and `--space-2` down.
- A container's padding is smaller than the gap to its siblings (card 16 inside, 24 between); related items sit closer than unrelated;
  even padding, one left edge. Pages here take the upper steps.
- `tests/spacing.test.ts` fails on a literal in `src/**/*.{css,svelte}`. Rules: `docs/superpowers/specs/2026-11-21-spacing-rules-design.md`.

## Docs

- `docs/design/web-app/design.md`
- `docs/superpowers/specs/2026-08-29-web-app-design.md`
- `docs/superpowers/specs/2026-09-04-mesh-conversion-design.md`
- `docs/superpowers/specs/2026-10-01-starter-meshes-design.md`
- `docs/superpowers/specs/2026-10-25-shared-models-design.md`
- `docs/superpowers/specs/2026-11-07-shared-folders-design.md`
- `docs/superpowers/specs/2026-11-07-mesh-picker-design.md`
- `docs/superpowers/specs/2026-10-10-client-ux-and-themes-design.md` (Themes)
