<!-- viewer/src/lib/play/ObjectiveHoverPanel.svelte -->
<!-- HoverLabels.cs's objective panel (objective standing spec): beside the pointer over a marker or its chip, the marker and its holder, the
     round-end forecast with its caveat, then the units in range that count (with their distance) and those that do not (with the reason), each
     in its team's colour. Kept inside the board and off the HUD's panels (cursorPanelAt over the frame's obstacles). -->
<script lang="ts">
  import { teamColour } from '../board/palette';
  import { cursorPanelAt, type Rect } from './hudFrame';
  import type { ObjectiveHover, ObjectiveHoverLine } from './objectiveView';

  let { hover, at, obstacles = [] }: { hover: ObjectiveHover; at: { x: number; y: number }; obstacles?: readonly Rect[] } = $props();
  let width = $state(0), height = $state(0), stageW = $state(0), stageH = $state(0);
  let el: HTMLDivElement | undefined = $state();
  $effect(() => {
    const parent = el?.parentElement;
    if (parent) { stageW = parent.clientWidth; stageH = parent.clientHeight; }
  });
  const place = $derived(cursorPanelAt(at, { w: width, h: height }, { x: 0, y: 0, w: stageW, h: stageH }, obstacles));
  const ink = (ordinal: number): string | null => (ordinal > 0 ? teamColour(ordinal) : null);
</script>

{#snippet group(heading: string, lines: readonly ObjectiveHoverLine[])}
  {#if lines.length > 0}
    <div class="group">
      <span class="dim">{heading}</span>
      {#each lines as l (l.text)}<span style:color={ink(l.ordinal)}>{l.text}</span>{/each}
    </div>
  {/if}
{/snippet}

<div class="panel hover" bind:this={el} bind:clientWidth={width} bind:clientHeight={height} style:left="{place.x}px" style:top="{place.y}px" role="tooltip">
  <div class="group">
    <strong style:color={ink(hover.titleOrdinal)}>{hover.title}</strong>
    <span>{hover.forecast}</span>
    <span class="dim">{hover.note}</span>
  </div>
  {@render group('In range', hover.counting)}
  {@render group('Not counting', hover.notCounting)}
</div>

<style>
  .hover { position: absolute; z-index: 3; pointer-events: none; display: flex; flex-direction: column; gap: var(--space-2); margin: 0;
    padding: var(--space-2); max-width: 22rem; background: var(--panel-solid); box-shadow: 0 4px 14px #00000059; }
  .group { display: flex; flex-direction: column; gap: var(--space-1); }
  strong { font-family: var(--font-display, inherit); font-size: 1.1rem; }
  .dim { color: var(--dim); font-size: .9rem; }
</style>
