<script lang="ts">
  import { goto } from '$app/navigation';
  import { page } from '$app/state';
  import { tick } from 'svelte';
  import { api } from '#lib/api/client';
  import { errorMessage } from '#lib/api/errors';
  import type { Army, ArmyMeshUse, ArmyUpgrade, AssetDto, FolderDto, Guid, ModelSlot, PatchArmyRequest, Unit } from '#lib/api/types';
  import BasePicker from '#lib/components/BasePicker.svelte';
  import Icon from '#lib/components/Icon.svelte';
  import Menu from '#lib/components/Menu.svelte';
  import MeshPicker from '#lib/components/MeshPicker.svelte';
  import Thumb from '#lib/components/Thumb.svelte';
  import { meshLine, shownUnits, slotGroups, statBadges, systemIcon } from '#lib/armies/cards';
  import { importErrorMessage, reimport } from '#lib/armies/import';
  import { movable, movedStatus, moveRows, plainMarks, slotUpgrades } from '#lib/armies/moves';
  import { rename, renameUnit, slotBase, slotHeight, slotSummary } from '#lib/armies/patches';
  import { buildIndex } from '#lib/meshpicker/search';
  import { scopePatch, type RowKind, type Scope } from '#lib/meshpicker/scope';
  import { session } from '#lib/session/session.svelte';
  import { MAX_NAME, nameProblem } from '#lib/validation';

  const id = $derived(page.params.id!);
  let army = $state<Army | null>(null); let name = $state(''); let error = $state<string | null>(null); let perModel = $state<Record<string, boolean>>({});
  let loadFailed = $state(false); let editing = $state(false); let nameInput = $state<HTMLInputElement>(); let busy = $state(false);
  let assets = $state<AssetDto[]>([]); let assetsLoaded = $state(false);
  let status = $state<string>('');
  // one picker for the page, opened on a row; it searches the library loaded below, indexed once per load
  let folders = $state<FolderDto[]>([]); let uses = $state<ArmyMeshUse[]>([]);
  const index = $derived(buildIndex(assets, folders));
  let target = $state<{ unit: Unit; slots: ModelSlot[]; row: RowKind; label: string } | null>(null);
  $effect(() => { api.folders.list().then((f) => (folders = f)).catch(fail); });
  const loadUses = () => api.armies.meshUses().then((u) => (uses = u)).catch(() => (uses = []));   // suggestions only: without them the picker still works
  $effect(() => { void loadUses(); });
  async function picked(scope: Scope, assetId: Guid | null) { await apply(scopePatch(scope, assetId)); void loadUses(); }
  const fail = (e: unknown) => { error = errorMessage(e); };
  const nameError = $derived(army ? nameProblem(name, 'Army name') : null);
  // What the page draws and counts: the army without its reserve copies.
  const shown = $derived(army ? { ...army, units: shownUnits(army) } : null);
  const slots = $derived(shown ? shown.units.flatMap((u) => u.models) : []);
  const withMesh = $derived(slots.filter((m) => m.assetId).length);
  const byId = $derived(new Map(assets.map((a) => [a.id, a])));
  const forgeUrl = $derived(army ? (army.source.startsWith('http') ? army.source : `https://army-forge.onepagerules.com/share?id=${army.source}`) : '');

  $effect(() => { api.armies.get(id).then((a) => { army = a; name = a.name; }).catch((e) => { loadFailed = true; fail(e); }); });
  // the library is loaded once and handed to every picker
  $effect(() => {
    (async () => {
      const out: AssetDto[] = [];
      for (let after: string | undefined; ;) {
        const p = await api.assets.list({ limit: 200, after, kind: 'miniature' });
        out.push(...p.items);
        if (!p.next) break;
        after = p.next;
      }
      assets = out.filter((a) => a.uploaded); assetsLoaded = true;
    })().catch(fail);
  });
  async function apply(p: PatchArmyRequest) {
    status = 'Saving…'; error = null;
    try { army = await api.armies.patch(id, p); status = 'Saved.'; }
    catch (e) { status = ''; fail(e); }
  }
  // Moves one upgrade to another model of its unit (spec 2026-12-10-move-upgrade-design.md); the answer is the army after it.
  async function move(u: ArmyUpgrade, to: ModelSlot) {
    status = 'Moving…'; error = null;
    try { army = await api.armies.moveUpgrade(id, u.id, to.id); status = movedStatus(u, to); }
    catch (e) { status = ''; fail(e); }
  }
  async function startRename() { editing = true; await tick(); nameInput?.focus(); nameInput?.select(); }
  function saveName(e?: SubmitEvent) {
    e?.preventDefault();
    if (!army || nameError) return;
    editing = false;
    if (name.trim() !== army.name) void apply(rename(name.trim()));
  }
  // One unit's name is edited at a time, in its heading.
  let unitEdit = $state<{ id: Guid; name: string } | null>(null); let unitInput = $state<HTMLInputElement>();
  const unitError = $derived(unitEdit ? nameProblem(unitEdit.name, 'Unit name') : null);
  async function startUnit(unit: Unit) { unitEdit = { id: unit.id, name: unit.name }; await tick(); unitInput?.focus(); unitInput?.select(); }
  function saveUnit(unit: Unit, e?: SubmitEvent) {
    e?.preventDefault();
    if (unitEdit?.id !== unit.id || unitError) return;
    const to = unitEdit.name.trim(); unitEdit = null;
    if (to !== unit.name) void apply(renameUnit(unit.id, to));
  }
  async function doReimport() {
    if (!army || !confirm(`Re-import "${army.name}" from Army Forge?\n\nThe army is replaced with the list as it is now. Every unit name, mesh, base and height set here is lost.`)) return;
    busy = true; error = null;
    try { const fresh = await reimport(army); await goto(`/armies/${fresh.id}`); } catch (e) { error = importErrorMessage(e); } finally { busy = false; }
  }
  const props = (ps: { name: string; parameter?: number }[]) => ps.map((p) => (p.parameter === undefined ? p.name : `${p.name}(${p.parameter})`)).join(', ');
  const plural = (n: number, w: string) => `${n} ${w}${n === 1 ? '' : 's'}`;
  function height(e: Event & { currentTarget: HTMLInputElement }, ids: Guid[], current: number) {
    const h = Number(e.currentTarget.value);
    if (Number.isFinite(h) && h > 0) void apply(slotHeight(ids, h)); else e.currentTarget.value = current.toFixed(2);
  }
</script>

<svelte:head><title>{army ? `${army.name} · Armies` : 'Army'} · Tabletop</title></svelte:head>

{#snippet row(unit: Unit, slots: ModelSlot[], label: string, marks: string[], sub: boolean)}
  {@const m = slots[0]!}
  {@const ids = slots.map((x) => x.id)}
  {@const mesh = m.assetId ? byId.get(m.assetId) : undefined}
  {@const ups = slots.length === 1 && army ? slotUpgrades(army, m.id) : []}
  {@const plain = plainMarks(marks, ups)}
  <div class="slot" class:sub>
    <div class="slot-name" title={slotSummary(m)}>{label}{#if plain.length}<small class="marks">{plain.join(' · ')}</small>{/if}
      {#if ups.length}
        <span class="ups">
          {#each ups as u (u.id)}
            <span class="chip up">{u.label}
              {#if movable(u)}
                <Menu label="Move {u.label}" icon="swap">
                  <p class="menu-head">Move {u.label} to</p>
                  {#each moveRows(unit, u) as r (r.slot.id)}
                    <button type="button" class="to" disabled={!!r.refused} onclick={() => move(u, r.slot)}>
                      <span>{r.slot.name}</span>{#if r.refused}<small>{r.refused}</small>{/if}
                    </button>
                  {/each}
                </Menu>
              {/if}
            </span>
          {/each}
        </span>
      {/if}
    </div>
    <button type="button" class="mesh-btn" class:none={!m.assetId} aria-haspopup="dialog" aria-label="Mesh for {label}: {mesh?.name ?? 'none'}" title="Pick a mesh"
      onclick={() => (target = { unit, slots, row: slots.length > 1 ? 'shared' : sub ? 'sub' : 'single', label })}>
      <Thumb url={mesh?.thumbnail} alt="" size="2.75rem" />
      <span class="mesh-name">{m.assetId ? (mesh?.name ?? 'Mesh') : 'No mesh'}</span>
      <Icon name="caret" size="1em" />
    </button>
    <span class="cell base"><Icon name="base" /><BasePicker value={m.base} allowNone={false} label="Base for {label}" onchangevalue={(b) => b && apply(slotBase(ids, b))} /></span>
    <span class="cell tall"><Icon name="height" /><input class="height" type="number" step="0.25" min="0.25" value={m.height.toFixed(2)} aria-label="Height in inches for {label}"
      onchange={(e) => height(e, ids, m.height)} /><span class="dim">in</span></span>
  </div>
{/snippet}

<p><a class="back" href="/armies"><Icon name="back" />Armies</a></p>
{#if army}
  <header class="head" title="Stats, weapons and rules are the list's; names, meshes, bases and heights are yours.">
    <div class="name-row">
      <span title={army.displayName}><Icon name={systemIcon(army.gameSystem)} size="1.75rem" label={army.displayName} /></span>
      {#if editing}
        <form class="rename" onsubmit={saveName}>
          <input bind:this={nameInput} bind:value={name} maxlength={MAX_NAME} aria-label="Army name" aria-invalid={!!nameError} onblur={() => saveName()}
            onkeydown={(e) => { if (e.key === 'Escape') { name = army!.name; editing = false; } }} />
        </form>
      {:else}
        <h1>{army.name}</h1>
        <button class="icon-btn" title="Rename" aria-label="Rename {army.name}" onclick={startRename}><Icon name="edit" size="1.1em" /></button>
      {/if}
      <span class="chip" title="Game system">{army.displayName}</span>
      <a class="forge" href={forgeUrl} target="_blank" rel="noopener">Army Forge<Icon name="external" size="1em" /></a>
      <span class="push"></span>
      <button onclick={doReimport} disabled={busy}><Icon name="replay" />Re-import</button>
    </div>
    {#if nameError && editing}<p><small>{nameError}</small></p>{/if}
    <div class="facts-row">
      <p class="facts">{plural(shown!.units.length, 'unit')} · {plural(slots.length, 'model')} · {meshLine(withMesh, slots.length)}</p>
      <span class="status saved" role="status">{status}</span>
    </div>
  </header>
  {#if assetsLoaded && assets.length === 0}
    <p class="quiet-band"><Icon name="mesh" />No miniatures in the <a href="/library">Library</a></p>
  {/if}
  {#each shown!.units as unit (unit.id)}
    <section class="panel unit" aria-label={unit.name}>
      <div class="unit-head">
        {#if unitEdit?.id === unit.id}
          <form class="unit-name" onsubmit={(e) => saveUnit(unit, e)}>
            <input bind:this={unitInput} bind:value={unitEdit.name} maxlength={MAX_NAME} aria-label="Unit name" aria-invalid={!!unitError} onblur={() => saveUnit(unit)}
              onkeydown={(e) => { if (e.key === 'Escape') unitEdit = null; }} />
            {#if unitError}<small>{unitError}</small>{/if}
          </form>
        {:else}
          <div class="unit-name">
            <h2 title={props(unit.properties) || undefined}>{unit.name}{#if unit.models.length > 1}<span class="count num">×{unit.models.length}</span>{/if}</h2>
            <button class="icon-btn" title="Rename" aria-label="Rename {unit.name}" onclick={() => startUnit(unit)}><Icon name="edit" size="1.1em" /></button>
          </div>
        {/if}
        <span class="stats">{#each statBadges(unit) as s (s.key)}<span class="stat" title={s.key}>{#if s.icon}<Icon name={s.icon} label={s.key} />{:else}<small>{s.key}</small>{/if}<strong class="num">{s.value}</strong></span>{/each}</span>
      </div>
      {#each slotGroups(unit) as g (g.id)}
        {@render row(unit, g.slots, g.label, g.marks, false)}
        {#if g.slots.length > 1}
          <button class="quiet per" aria-expanded={!!perModel[g.id]} onclick={() => (perModel[g.id] = !perModel[g.id])}><span class="chev"><Icon name="chevron" size="1em" /></span>per model</button>
          {#if perModel[g.id]}{#each g.slots as m (m.id)}{@render row(unit, [m], m.name, [], true)}{/each}{/if}
        {/if}
      {/each}
    </section>
  {/each}
  {#if target}
    <MeshPicker open={!!target} army={shown!} unit={target.unit} slots={target.slots} row={target.row} label={target.label} {index} {folders} {uses}
      accountId={session.account?.id ?? null} onpick={picked} onclose={() => (target = null)} />
  {/if}
{:else if !loadFailed}
  <p class="loading" role="status">Loading…</p>
{/if}
{#if error}<p role="alert">{error}</p>{/if}
<style>
  .head { margin: 0 0 var(--space-3) }
  .name-row { display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-2) var(--space-3) }
  .name-row h1 { margin: 0; min-width: 0; overflow-wrap: anywhere }
  .name-row h1::after { display: none }
  .rename input { font-family: var(--font-display); font-weight: var(--display-weight); font-size: 1.4rem; width: min(28rem, 70vw) }
  .forge { display: inline-flex; align-items: center; gap: var(--space-1) }
  .push { flex: 1 }
  .facts-row { display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-2) var(--space-3); margin-top: var(--space-3); padding-top: var(--space-3); border-top: 2px solid var(--accent) }
  :global([data-theme='fantasy']) .facts-row { border-top-color: var(--wood) }
  .facts { margin: 0; color: var(--dim) }
  .status { min-width: 4rem; margin: 0 }
  .unit { padding: var(--space-3); margin-bottom: var(--space-4); border-left: 6px solid var(--dim) }
  :global([data-theme='fantasy']) .unit { padding: calc(var(--space-3) + var(--frame-inset)) }
  .unit-head { display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-2) var(--space-3); margin: 0 0 var(--space-2); padding-bottom: var(--space-2); border-bottom: 1px solid var(--rule) }
  .unit-name { display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-2); flex: 1; min-width: 0; min-height: 3.0625rem }
  .unit-name h2 { margin: 0; font-size: 1.05rem; min-width: 0; overflow-wrap: anywhere }
  .unit-name input { font-family: var(--font-display); font-weight: var(--display-weight); font-size: 1.05rem; width: min(24rem, 60vw) }
  .count { margin-left: var(--space-2); color: var(--dim); font-size: .85em }
  .stats { display: inline-flex; gap: var(--space-3) }
  .stat { display: inline-flex; align-items: center; gap: var(--space-1) }
  .stat :global(.icon) { color: var(--accent) }
  :global([data-theme='fantasy']) .stat :global(.icon) { color: var(--wood) }
  .slot { display: grid; grid-template-columns: minmax(7rem, 11rem) minmax(12rem, 1fr) auto auto; align-items: center; gap: var(--space-2) var(--space-3); padding: var(--space-1) 0 }
  .slot.sub { margin-left: var(--space-4) }
  .slot-name { overflow-wrap: anywhere }
  .marks { display: block }
  .ups { display: flex; flex-wrap: wrap; gap: var(--space-2); margin-top: var(--space-1) }
  .slot-name { min-width: 0 }
  .up { display: inline-flex; align-items: center; gap: var(--space-1); max-width: 100%; white-space: normal; overflow-wrap: anywhere }
  /* the menu opens inside the chip: it takes the page's type, not the chip's */
  .up :global(.menu-list) { left: 0; right: auto; min-width: 20rem; font-family: var(--font-body); font-size: var(--body-size); font-weight: var(--body-weight);
    letter-spacing: normal; text-transform: none; color: var(--text) }
  .menu-head { margin: 0; padding: var(--space-1) var(--space-2); color: var(--dim) }
  .to { flex-direction: column; align-items: flex-start; gap: var(--space-1); text-align: left; white-space: normal }
  .to small { font-size: .85em }
  .cell { display: inline-flex; align-items: center; gap: var(--space-1); min-width: 0; flex-wrap: wrap }
  .cell :global(.icon) { color: var(--dim) }
  .mesh-btn { justify-content: flex-start; gap: var(--space-3); min-height: 3.25rem; padding: var(--space-1) var(--space-3) var(--space-1) var(--space-1); min-width: 0; max-width: 100%; text-align: left; white-space: normal }
  .mesh-btn .mesh-name { flex: 1; min-width: 0; overflow-wrap: anywhere }
  .mesh-btn.none .mesh-name { color: var(--dim); font-style: italic }
  .base { flex-wrap: nowrap; min-width: max-content }
  .base :global(input[type='number']) { width: 4.5rem }
  .tall { flex-wrap: nowrap }
  input.height { width: 5.5rem }
  .unit { overflow: visible }
  .per { margin: var(--space-1) 0 0; gap: var(--space-1) }
  .chev { display: inline-flex; transition: transform .15s }
  .per[aria-expanded='true'] .chev { transform: rotate(90deg) }
  @media (max-width: 60rem) {
    .slot { grid-template-columns: minmax(0, 1fr) }
    .base { flex-wrap: wrap; min-width: 0 }
  }
</style>
