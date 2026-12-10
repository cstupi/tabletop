<script lang="ts">
  // The ▸ menu on a thing: its rare actions, behind one button. Closes on a choice, Escape or a click elsewhere.
  import type { Snippet } from 'svelte';
  import Icon from './Icon.svelte';
  import type { IconName } from './icons';
  import { menuStep } from './menuKeys';
  let { label, icon = 'menu', text, children }: { label: string; icon?: IconName; text?: string; children: Snippet } = $props();
  let details = $state<HTMLDetailsElement>();
  const close = () => { if (details) details.open = false; };
  function outside(e: MouseEvent) { if (details?.open && !details.contains(e.target as Node)) close(); }
  function key(e: KeyboardEvent) {
    if (!details?.open) return;
    if (e.key === 'Escape') { close(); details.querySelector('summary')?.focus(); return; }
    // Up, Down, Home and End walk the menu's enabled choices.
    const choices = [...details.querySelectorAll<HTMLElement>('.menu-list :is(button, a):not(:disabled)')];
    const next = menuStep(choices.indexOf(document.activeElement as HTMLElement), choices.length, e.key);
    if (next === null) return;
    e.preventDefault();
    choices[next]?.focus();
  }
</script>

<svelte:window onclick={outside} onkeydown={key} />
<details class="menu" bind:this={details}>
  <summary class="button icon-btn" aria-label={label} title={label}>{#if text}<span class="text">{text}</span>{/if}<Icon name={icon} size="1.1em" /></summary>
  <!-- a choice inside closes the menu after its own handler runs -->
  <!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_static_element_interactions -->
  <div class="menu-list" onclick={(e) => { if ((e.target as HTMLElement).closest('button, a')) close(); }}>{@render children()}</div>
</details>
<style>
  summary { gap: var(--space-1); }
  .text { max-width: 12rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
</style>
