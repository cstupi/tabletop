<!-- viewer/src/lib/lobby/TeamColumns.svelte -->
<!-- TeamColumnsPanel.cs over columnsOf (spec 2026-11-07-lobby-and-setup-redesign-design.md): one column per team in its colour, then Watching;
     each player with their army, each of my rows with its army picker; Join at a column's foot (compact: the band's +) adds a seat for my
     account; a row's Move to menu and a row dragged onto another column move it, and my row's Leave team gives its team up. The lobby's are wide; setup's
     sidebar holds them `compact`. -->
<script lang="ts">
  import type { ArmySummary } from '../api/types';
  import type { ConnectionState } from '../connection/gameConnection';
  import { teamColour } from '../board/palette';
  import type { Edit } from '../protocol/wire.generated';
  import { createTeam } from './lobbyEdits';
  import { armyOptions, pickArmy } from './lobbyView';
  import { ADD_TEAM, ADD_TEAM_COMPACT, JOIN, JOIN_COMPACT, LEAVE_COMPACT, LEAVE_TEAM, MOVE_MENU, NO_ARMY, YOU, columnsOf, leaveTip, moveTo, type ColumnMember, type ColumnMove, type TeamColumn } from './teamColumns';
  import { isCreator } from './seats';
  import ComputerControls from './ComputerControls.svelte';
  import TeamIcon from './TeamIcon.svelte';

  let { snap, armies, send, compact = false }: {
    snap: ConnectionState; armies: readonly ArmySummary[]; send: (edit: Edit) => Promise<void>; compact?: boolean;
  } = $props();

  const game = $derived(snap.game!);
  const creator = $derived(isCreator(game, snap.participantId));
  const columns = $derived(columnsOf(game, snap.participantId, creator, compact, snap.computers));
  const options = $derived(armyOptions(armies));

  let dragging: string | null = $state(null);
  let over: string | null = $state(null);           // the column key a drop would land on
  /** My row's own give-up move (Watch, or Leave Team N while I hold several), shown as Leave team; the rest go in Move to. */
  const leaveOf = (m: ColumnMember): ColumnMove | undefined => (m.you ? m.moves.find((x) => x.teamId === null) : undefined);
  const keyOf = (c: TeamColumn) => c.teamId ?? 'watching';
  const colourOf = (c: TeamColumn) => (c.ordinal > 0 ? teamColour(c.ordinal) : 'var(--dim)');
  const dropFor = (c: TeamColumn) => (dragging === null ? null : moveTo(game, snap.participantId, creator, dragging, c.teamId));

  function drop(c: TeamColumn, e: DragEvent) {
    e.preventDefault();
    const edit = dropFor(c);
    dragging = null; over = null;
    if (edit !== null) void send(edit);
  }
</script>

<div class="columns" class:compact>
  {#each columns as c (keyOf(c))}
    <section class="column" class:over={over === keyOf(c)} class:watching={c.teamId === null} style:--team={colourOf(c)} aria-label={c.title}
      ondragover={(e) => { if (dropFor(c) !== null) { e.preventDefault(); over = keyOf(c); } }}
      ondragleave={() => { if (over === keyOf(c)) over = null; }}
      ondrop={(e) => drop(c, e)}>
      <header class="band" title={c.stateText}>
        <TeamIcon name={c.teamId === null ? 'watch' : 'team'} size={compact ? 18 : 28} />
        <div class="words">
          <h3>{c.title}</h3>
          {#if !compact}
            <span class="state">
              {#if c.state !== 'watching'}<TeamIcon name={c.state === 'ready' ? 'ready' : 'warning'} size={14} />{/if}
              {c.stateText}
            </span>
          {/if}
        </div>
        <!-- Compact: the state is an icon after the title, its words the band's title. -->
        {#if compact && c.state !== 'watching'}<TeamIcon name={c.state === 'ready' ? 'ready' : 'warning'} size={14} />{/if}
        {#if compact && c.teamId !== null && c.join !== null}
          {@const join = c.join}
          <button class="plus" disabled={join.edit === null} title={join.why ?? `${JOIN} ${c.title}`} aria-label={`${JOIN} ${c.title}`}
            onclick={() => join.edit && send(join.edit)}>{JOIN_COMPACT}</button>
        {/if}
        {#if compact && c.computer !== null}<ComputerControls add={c.computer} compact {send} />{/if}
      </header>
      <ul class="members">
        {#each c.members as m (m.participantId)}
          {@const leave = leaveOf(m)}
          {@const others = m.moves.filter((x) => x !== leave)}
          <li class="member" class:you={m.you} draggable={m.moves.length > 0}
            title={m.moves.length > 0 ? 'Drag to another column to move' : undefined}
            ondragstart={(e) => { dragging = m.participantId; e.dataTransfer?.setData('text/plain', m.participantId); }}
            ondragend={() => { dragging = null; over = null; }}>
            <div class="name">
              <span class="player"><TeamIcon name="player" size={compact ? 16 : 22} /></span>
              <span class="text">{m.name}</span>
              {#if m.you && !compact}<span class="you-tag">{YOU}</span>{/if}
              {#if others.length > 0}
                <select class="move" aria-label={`Move ${m.name}`} value=""
                  onchange={(e) => { const i = Number(e.currentTarget.value); e.currentTarget.value = ''; if (!Number.isNaN(i)) void send(others[i]!.edit); }}>
                  <option value="">{MOVE_MENU}</option>
                  {#each others as move, i (i)}<option value={String(i)}>{move.text}</option>{/each}
                </select>
              {/if}
              {#if leave}
                <button class="leave" title={leaveTip(leave, c.title)} onclick={() => send(leave.edit)}>{compact ? LEAVE_COMPACT : LEAVE_TEAM}</button>
              {/if}
              {#if m.computer !== null}<ComputerControls row={m.computer} {send} />{/if}
            </div>
            {#if c.teamId !== null || m.army !== null || m.myArmy !== null}
            <div class="army" class:warn={m.army === null && m.noArmyWarns} class:none={m.army === null && !m.noArmyWarns}>
              <TeamIcon name={m.army === null && m.noArmyWarns ? 'warning' : 'army'} size={compact ? 14 : 18} />
              {#if m.myArmy !== null && (!compact || m.myArmy.armyId === null)}
                {@const seat = m.myArmy}
                <select aria-label={seat.label} value={seat.armyId ?? ''} onchange={(e) => send(pickArmy(seat, e.currentTarget.value === '' ? null : e.currentTarget.value))}>
                  <option value="">{NO_ARMY}</option>
                  {#each options as o (o.army.id)}<option value={o.army.id} disabled={o.disabledReason !== null} title={o.disabledReason}>{o.text}</option>{/each}
                </select>
              {:else}
                <span class="text">{m.army ?? NO_ARMY}</span>
              {/if}
            </div>
            {/if}
          </li>
        {:else}
          <li class="empty">{c.teamId === null ? 'No one' : 'No players yet'}</li>
        {/each}
      </ul>
      <!-- Compact (setup): Join is the band's +. -->
      {#if c.join !== null && !compact}
        <footer>
          <div class="actions">
            <button class="join" disabled={c.join.edit === null} title={c.join.why ?? undefined} onclick={() => c.join?.edit && send(c.join.edit)}>{c.join.text}</button>
            {#if c.computer !== null}<ComputerControls add={c.computer} {send} />{/if}
          </div>
          {#if (c.join.why ?? c.computer?.why ?? null) !== null}<p class="why">{c.join.why ?? c.computer?.why}</p>{/if}
        </footer>
      {/if}
    </section>
  {/each}
  {#if creator}
    <button class="add" onclick={() => send(createTeam())}>{compact ? ADD_TEAM_COMPACT : ADD_TEAM}</button>
  {/if}
</div>

<style>
  .columns { display: grid; grid-template-columns: repeat(auto-fill, minmax(15.5rem, 1fr)); gap: var(--space-4); align-items: start; }
  .columns.compact { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--space-2); }
  .column { display: flex; flex-direction: column; background: var(--panel-solid); border: 2px solid color-mix(in srgb, var(--team) 85%, transparent);
    border-left-width: 7px; min-width: 0; }
  .column.watching { border-color: color-mix(in srgb, var(--dim) 50%, transparent); }
  .column.over { background: color-mix(in srgb, var(--team) 22%, var(--panel-solid)); }
  .band { display: flex; align-items: center; gap: var(--space-3); padding: var(--space-3) var(--space-3); background: var(--team); color: var(--bg); }
  .watching .band { background: color-mix(in srgb, var(--dim) 25%, transparent); color: var(--text); }
  .compact .band { padding: var(--space-1) var(--space-2); gap: var(--space-2); }
  .words { display: flex; flex-direction: column; min-width: 0; }
  h3 { margin: 0; font-size: 1.15rem; letter-spacing: .06em; text-transform: uppercase; color: inherit; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .compact h3 { font-size: .95rem; }
  .state { display: inline-flex; align-items: center; gap: var(--space-1); font-size: .9rem; }
  .members { list-style: none; margin: 0; padding: var(--space-3); display: flex; flex-direction: column; gap: var(--space-3); }
  .compact .members { padding: var(--space-2); gap: var(--space-1); }
  .member { display: flex; flex-direction: column; gap: var(--space-1); padding: var(--space-2); }
  .member[draggable='true'] { cursor: grab; }
  .member.you { background: color-mix(in srgb, var(--accent) 10%, transparent); }
  .name, .army { display: flex; align-items: center; gap: var(--space-2); min-width: 0; }
  .name { flex-wrap: wrap; }
  .name .text { flex: 1 1 6rem; }   /* a narrow column drops the controls below the name */
  .player { color: var(--team); display: inline-flex; }
  .text { overflow-wrap: anywhere; min-width: 0; flex: 1 1 auto; }
  .army { padding-left: var(--space-3); font-size: .95rem; }
  .compact .army { padding-left: var(--space-1); font-size: .85rem; }
  .army.warn { color: var(--warning); }
  .army.none { color: var(--dim); }
  .army select { flex: 1 1 auto; min-width: 0; color: var(--field-text); }
  .you-tag { color: var(--accent); flex: none; }
  .move { flex: none; width: auto; min-height: 1.8rem; padding: 0 var(--space-1); font-size: .9rem; }
  .leave { flex: none; min-height: 1.8rem; padding: 0 var(--space-2); font-size: .9rem; }
  .empty { color: var(--dim); }
  footer { display: flex; flex-direction: column; align-items: center; gap: var(--space-2); padding: 0 var(--space-3) var(--space-3); }
  .actions { display: flex; flex-wrap: wrap; justify-content: center; gap: var(--space-2); }
  .join { min-width: 8rem; }
  .plus { flex: none; margin-left: auto; min-height: 0; padding: 0 var(--space-2); line-height: 1.4; }
  .why { margin: 0; color: var(--dim); font-size: .85rem; text-align: center; }
  .add { display: flex; align-items: center; justify-content: center; gap: var(--space-2); min-height: 10rem; border-style: dashed; }
  .compact .add { min-height: 0; }
</style>
