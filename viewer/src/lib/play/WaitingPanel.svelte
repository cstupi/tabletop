<!-- viewer/src/lib/play/WaitingPanel.svelte -->
<!-- WaitingPanel.cs over waitingLines: while deployment waits for players, one line per team it waits on, for everyone; Join on a team no one
     holds, and a list of my armies on a team of mine with no army (the army is final once it joins, so picking sends it). The rows are
     rebuilt only when the lines change (linesChanged), so an open army list survives unrelated frames. -->
<script lang="ts">
  import type { Api } from '../api/client';
  import type { ArmySummary } from '../api/types';
  import type { ConnectionState, GameConnection } from '../connection/gameConnection';
  import { sendEdit } from '../game/send';
  import ComputerControls from '../lobby/ComputerControls.svelte';
  import { armyOptions, pickArmy } from '../lobby/lobbyView';
  import { WAITING_TITLE, linesChanged, waitHolds, waitingComputer, waitingLines, waitingTeams, type WaitingLine } from './waiting';

  let { connection, api, snap }: { connection: GameConnection; api: Api; snap: ConnectionState } = $props();

  let shown = $state.raw<readonly WaitingLine[] | null>(null);
  let armies = $state.raw<readonly ArmySummary[] | null>(null);
  let problem = $state<string | null>(null);

  const now = $derived.by((): WaitingLine[] | null => {
    const game = snap.game, p = snap.projection;
    if (game === null || p === null || game.status !== 'playing' || !waitHolds(game, p.board, p.lastSeq)) return null;
    return waitingLines(game, waitingTeams(game, p.board), snap.participantId, snap.computers);
  });
  const ai = $derived(snap.game === null ? null : waitingComputer(snap.game, snap.participantId, snap.computers));
  // The rows change only when the lines do; an equal frame keeps the old lines (and the open list).
  $effect(() => {
    const next = now;
    if (next === null) { shown = null; return; }
    if (linesChanged(shown, next)) {
      shown = next;
      if (next.some((l) => l.army !== null)) {
        armies = null;
        api.listArmies(snap.game?.gameRules).then((list) => { armies = list; })
          .catch((e: Error) => { problem = e.message; });
      }
    }
  });

  async function send(edit: Parameters<typeof sendEdit>[1]): Promise<void> { problem = await sendEdit(connection, edit); }
</script>

{#if shown !== null}
  <section class="panel waiting" aria-label="Waiting for players">
    <h2>Waiting for players</h2>
    <p class="dim">{WAITING_TITLE}</p>
    {#each shown as line, i (i)}
      <p class="warn">{line.text}</p>
      {#if line.join !== null}
        {@const join = line.join}
        <button type="button" class="primary small" title={join.why} onclick={() => send(join.edit)}>{join.text}</button>
      {/if}
      {#if line.computer !== null}
        <ComputerControls add={line.computer} {send} />
        {#if line.computer.why !== null}<p class="dim">{line.computer.why}</p>{/if}
      {/if}
      {#if line.army !== null}
        {@const seat = line.army}
        <label>{seat.label}
          <select disabled={armies === null || armies.length === 0} onchange={(e) => { if (e.currentTarget.value !== '') void send(pickArmy(seat, e.currentTarget.value)); }}>
            <option value="">{armies !== null && armies.length === 0 ? 'No armies: import one in the web app' : 'Pick an army'}</option>
            {#each snap.game === null ? [] : armyOptions(armies ?? []) as o (o.army.id)}<option value={o.army.id} disabled={o.disabledReason !== null} title={o.disabledReason}>{o.text}</option>{/each}
          </select>
        </label>
      {/if}
    {/each}
    {#if ai !== null}<div class="ai"><span>{ai.text}</span><ComputerControls row={ai.row} {send} /></div>{/if}
    {#if problem !== null}<p role="alert">{problem}</p>{/if}
  </section>
{/if}

<style>
  .waiting { display: flex; flex-direction: column; align-items: flex-start; gap: var(--space-2); margin: 0; padding: var(--space-3); flex: none; }
  h2 { margin: 0; font-size: .95rem; }
  p { margin: 0; }
  .ai { display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-2); }
  .warn { color: var(--warning); }
  label { display: grid; gap: var(--space-1); width: 100%; }
  select { width: 100%; }
</style>
