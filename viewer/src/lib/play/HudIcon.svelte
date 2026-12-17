<!-- viewer/src/lib/play/HudIcon.svelte -->
<!-- The play Hud's icons, the paths of Godot's client/content/themes/*/icons/<name>.svg, drawn in currentColor: Fantasy one heavier line,
     Sci-fi a translucent glow under a thinner one (the website's --icon-* tokens). -->
<script lang="ts" module>
  export { HUD_ICONS, HUD_FILLS, type HudIconName } from './hudIcons';
  import { HUD_ICONS, HUD_FILLS, type HudIconName } from './hudIcons';
</script>

<script lang="ts">
  let { name, size = 18, label }: { name: HudIconName | (string & {}); size?: number; label?: string } = $props();
  const strokes = $derived<readonly string[]>(HUD_ICONS[name as HudIconName] ?? []);
  const fills = $derived<readonly string[]>(HUD_FILLS[name as HudIconName] ?? []);
</script>

<svg class="hud-icon" viewBox="0 0 32 32" width={size} height={size} role={label ? 'img' : undefined} aria-label={label} aria-hidden={label ? undefined : 'true'} focusable="false">
  <g class="glow">{#each [...strokes, ...fills] as d}<path {d} />{/each}</g>
  <g class="line">{#each strokes as d}<path {d} />{/each}{#each fills as d}<path {d} class="fill" />{/each}</g>
</svg>

<style>
  .hud-icon { flex: none; display: block; fill: none; stroke: currentColor; stroke-linecap: round; stroke-linejoin: round; }
  .line { stroke-width: var(--icon-stroke, 2.5); }
  .line .fill { fill: currentColor; stroke-width: 1.5; }
  .glow { stroke-width: var(--icon-glow, 0); stroke-opacity: var(--icon-glow-opacity, 0); }
</style>
