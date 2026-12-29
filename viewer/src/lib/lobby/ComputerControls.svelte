<!-- viewer/src/lib/lobby/ComputerControls.svelte -->
<!-- TeamColumnsPanel.AddComputer and ComputerControls: Add AI as a menu of levels, or the AI's level, its army's size and Remove on its row. -->
<script lang="ts">
  import type { Edit } from '../protocol/wire.generated';
  import type { ColumnComputer, ComputerRow } from './computers';
  import { ADD_COMPUTER, ADD_COMPUTER_COMPACT, REMOVE_COMPUTER } from './teamColumns';

  let { add = null, row = null, compact = false, send }: {
    add?: ColumnComputer | null; row?: ComputerRow | null; compact?: boolean; send: (edit: Edit) => unknown;
  } = $props();
</script>

{#if add !== null}
  {@const ai = add}
  <select class="add" class:compact aria-label={ADD_COMPUTER} disabled={ai.why !== null} title={ai.why ?? undefined} value=""
    onchange={(e) => { const i = e.currentTarget.value; e.currentTarget.value = ''; if (i !== '') void send(ai.levels[Number(i)]!.edit); }}>
    <option value="">{compact ? ADD_COMPUTER_COMPACT : ADD_COMPUTER}</option>
    {#each ai.levels as l, i (l.text)}<option value={String(i)}>{l.text}</option>{/each}
  </select>
{/if}
{#if row !== null}
  {@const ai = row}
  <select class="level" aria-label="Level" value={ai.level}
    onchange={(e) => { const l = ai.levels[e.currentTarget.selectedIndex]; if (l !== undefined) void send(l.edit); }}>
    {#each ai.levels as l (l.text)}<option value={'level' in l.edit ? l.edit.level : ''}>{l.text}</option>{/each}
  </select>
  {#if ai.sizes.length > 0}
    <select class="level" aria-label="Army size" value={String(ai.large)}
      onchange={(e) => { const z = ai.sizes[e.currentTarget.selectedIndex]; if (z !== undefined) void send(z.edit); }}>
      {#each ai.sizes as z (z.text)}<option value={String(z.edit.large)}>{z.text}</option>{/each}
    </select>
  {/if}
  <button type="button" class="remove" onclick={() => send(ai.remove)}>{REMOVE_COMPUTER}</button>
{/if}

<style>
  .add { width: auto; min-width: 8rem; }
  .add.compact { min-width: 0; min-height: 0; padding: 0 var(--space-1); }
  .level, .remove { flex: none; width: auto; min-height: 1.8rem; padding: 0 var(--space-2); font-size: .9rem; }
  .level { padding-right: var(--space-4); }   /* the arrow's */
</style>
