import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { connectGame, type ConnectionState } from '../src/lib/connection/gameConnection';
import { holdThroughReconnect } from '../src/lib/game/heldConnection';
import type { Edit, GameEvent } from '../src/lib/protocol/wire.generated';
import { FakeSocket } from './fakeSocket';
import { loadFixture } from './fixture';

const fixture = loadFixture('skirmish');
const [welcome, board] = fixture.frames;
const lobbyWelcome = { kind: 'welcome', participantId: 'p1', game: { ...fixture.game, status: 'lobby' }, options: { options: [], presets: [] } };
const setupWelcome = { ...lobbyWelcome, game: { ...fixture.game, status: 'setup' } };
const half = Math.floor(fixture.events.length / 2);
const edit = (kind: string) => ({ kind }) as unknown as Edit;

function rig() {
  const sockets: FakeSocket[] = [];
  const live = connectGame({ url: 'ws://h/ws', gameId: 'g1', jwt: async () => 'jwt', open: () => { const s = new FakeSocket(); sockets.push(s); return s; } });
  const held = holdThroughReconnect(live);
  const states: ConnectionState[] = [];
  const batches: (readonly GameEvent[])[] = [];
  held.subscribe((s) => states.push(s));
  held.onEvents((e) => batches.push(e));
  return { live, held, sockets, states, batches, socket: () => sockets.at(-1)! };
}

async function open(s: FakeSocket): Promise<void> {
  s.fire('open');
  await vi.advanceTimersByTimeAsync(0);
}
async function drop(r: ReturnType<typeof rig>): Promise<FakeSocket> {
  r.socket().fire('close', { code: 1006 });
  await vi.advanceTimersByTimeAsync(10_000);
  const s = r.socket();
  await open(s);
  return s;
}

beforeEach(() => { vi.useFakeTimers(); });
afterEach(() => { vi.useRealTimers(); });

describe('holdThroughReconnect', () => {
  it('passes the first connect through: nothing is held before a game was shown', async () => {
    const r = rig();
    expect(r.held.state.game).toBeNull();
    await open(r.socket());
    r.socket().deliver(welcome);
    r.socket().deliver(board);
    expect(r.held.state.board).toEqual(fixture.board);
    expect(r.held.holding).toBe(false);
  });

  it('a drop keeps the last game, board and log, marked reconnecting, until the catch-up ends', async () => {
    const r = rig();
    await open(r.socket());
    r.socket().deliver(welcome);
    r.socket().deliver(board);
    r.socket().deliver({ kind: 'events', events: fixture.events.slice(0, half) });
    r.socket().deliver({ kind: 'events', events: [] });
    const shown = r.held.state;
    r.socket().fire('close', { code: 1006 });
    expect(r.live.state.game).toBeNull();
    expect(r.held.holding).toBe(true);
    expect(r.held.state).toMatchObject({ phase: 'reconnecting', game: shown.game, board: shown.board, log: shown.log, projection: shown.projection });
    await vi.advanceTimersByTimeAsync(1000);
    const s = r.socket();
    await open(s);
    s.deliver(welcome);
    s.deliver(board);
    s.deliver({ kind: 'events', events: fixture.events.slice(0, 3) });
    expect(r.held.state).toMatchObject({ phase: 'reconnecting', log: shown.log });
    s.deliver({ kind: 'events', events: fixture.events.slice(3) });
    expect(r.held.state.log).toBe(shown.log);
    s.deliver({ kind: 'model_facts', maxWounds: {} });
    expect(r.held.holding).toBe(false);
    expect(r.held.state.phase).toBe('connected');
    expect(r.held.state.log).toHaveLength(fixture.events.length);
  });

  it('on release the events missed while away arrive as one batch; the catch-up\'s own batches never do', async () => {
    const r = rig();
    await open(r.socket());
    r.socket().deliver(welcome);
    r.socket().deliver(board);
    r.socket().deliver({ kind: 'events', events: fixture.events.slice(0, half) });
    r.socket().deliver({ kind: 'events', events: [] });
    r.batches.length = 0;
    const s = await drop(r);
    s.deliver(welcome);
    s.deliver(board);
    s.deliver({ kind: 'events', events: fixture.events });
    s.deliver({ kind: 'model_facts', maxWounds: {} });
    expect(r.batches.map((b) => b.map((e) => e.seq))).toEqual([fixture.events.slice(half).map((e) => e.seq)]);
    expect(r.held.generation).toBe(0);
    r.socket().deliver({ kind: 'events', events: [] });
    expect(r.batches).toHaveLength(2);
  });

  it('a log that is not the one shown, carried on, starts a new generation', async () => {
    const r = rig();
    await open(r.socket());
    r.socket().deliver(welcome);
    r.socket().deliver(board);
    r.socket().deliver({ kind: 'events', events: fixture.events.slice(0, half) });
    r.socket().deliver({ kind: 'events', events: [] });
    const s = await drop(r);
    s.deliver(welcome);
    s.deliver(board);
    s.deliver({ kind: 'events', events: fixture.events.slice(0, 2) });
    s.deliver({ kind: 'model_facts', maxWounds: {} });
    expect(r.held.generation).toBe(1);
  });

  it('sends while held are refused not_connected, and nothing is queued for the new socket', async () => {
    const r = rig();
    await open(r.socket());
    r.socket().deliver(lobbyWelcome);
    r.socket().fire('close', { code: 1006 });
    await expect(r.held.sendEdit(edit('create_team'))).rejects.toMatchObject({ why: 'not_connected' });
    await expect(r.held.sendCommand({ kind: 'undo', toSeq: 0 } as never)).rejects.toMatchObject({ why: 'not_connected' });
    await expect(r.held.querySight('a', 'b')).rejects.toMatchObject({ why: 'not_connected' });
    await vi.advanceTimersByTimeAsync(1000);
    const s = r.socket();
    await open(s);
    s.deliver(lobbyWelcome);
    expect(s.frames().map((f) => f.kind)).toEqual(['connect']);
    expect(r.held.holding).toBe(false);
    const sent = r.held.sendEdit(edit('create_team'));
    sent.catch(() => {});
    expect(s.frames().map((f) => f.kind)).toEqual(['connect', 'edit']);
  });

  it('setup is released by the welcome\'s board', async () => {
    const r = rig();
    await open(r.socket());
    r.socket().deliver(setupWelcome);
    r.socket().deliver(board);
    const s = await drop(r);
    s.deliver(setupWelcome);
    expect(r.held.holding).toBe(true);
    s.deliver(board);
    expect(r.held.holding).toBe(false);
    expect(r.held.state.draft).toEqual(fixture.board.table);
  });

  it('a status change while connected is no hold: setup to playing passes through', async () => {
    const r = rig();
    await open(r.socket());
    r.socket().deliver(setupWelcome);
    r.socket().deliver(board);
    r.socket().deliver({ kind: 'game', game: fixture.game });
    expect(r.held.holding).toBe(false);
    expect(r.held.state.game?.status).toBe('playing');
  });

  it('closed for good passes through', async () => {
    const r = rig();
    await open(r.socket());
    r.socket().deliver(lobbyWelcome);
    r.socket().deliver({ kind: 'rejected', reason: 'not_a_participant' });
    expect(r.held.holding).toBe(false);
    expect(r.held.state.phase).toBe('closed');
    expect(r.held.state.game).toBeNull();
  });
});
