import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { connectGame } from '../src/lib/connection/gameConnection';
import { followReplay } from '../src/lib/replay/replayFollow';
import type { ReplayPlayer } from '../src/lib/replay/replayPlayer';
import { FakeSocket } from './fakeSocket';
import { loadFixture } from './fixture';

const fixture = loadFixture('skirmish');
const [welcome, board] = fixture.frames;
const half = Math.floor(fixture.events.length / 2);

function rig() {
  const sockets: FakeSocket[] = [];
  const conn = connectGame({ url: 'ws://h/ws?watch=1', gameId: 'g1', jwt: async () => 'jwt', open: () => { const s = new FakeSocket(); sockets.push(s); return s; } });
  let player: ReplayPlayer | null = null;
  const stop = followReplay(conn, (p) => { player = p; }, () => {});
  return { conn, sockets, stop, player: () => player };
}

async function connect(s: FakeSocket, batches: (readonly unknown[])[]): Promise<void> {
  s.fire('open');
  await vi.advanceTimersByTimeAsync(0);
  s.deliver(welcome);
  s.deliver(board);
  for (const events of batches) s.deliver({ kind: 'events', events });
}

beforeEach(() => { vi.useFakeTimers(); });
afterEach(() => { vi.useRealTimers(); });

describe('followReplay', () => {
  it('opens at the start of the log', async () => {
    const r = rig();
    await connect(r.sockets[0]!, [fixture.events, []]);
    expect(r.player()!.timeline.position).toBe(0);
    expect(r.player()!.timeline.count).toBe(fixture.events.length);
    r.stop();
  });

  it('a reconnect returns to the position it left once the log has caught up that far', async () => {
    const r = rig();
    await connect(r.sockets[0]!, [fixture.events, []]);
    r.player()!.seek(half + 3);
    r.sockets[0]!.fire('close', { code: 1006 });
    await vi.advanceTimersByTimeAsync(1000);
    // The log arrives in pages after the board.
    await connect(r.sockets[1]!, [fixture.events.slice(0, half), fixture.events.slice(half), []]);
    expect(r.player()!.timeline.position).toBe(half + 3);
    r.stop();
  });

  it('a drop during the catch-up keeps the furthest position asked for', async () => {
    const r = rig();
    await connect(r.sockets[0]!, [fixture.events, []]);
    r.player()!.seek(half + 3);
    r.sockets[0]!.fire('close', { code: 1006 });
    await vi.advanceTimersByTimeAsync(1000);
    await connect(r.sockets[1]!, [fixture.events.slice(0, 2)]);
    r.sockets[1]!.fire('close', { code: 1006 });
    await vi.advanceTimersByTimeAsync(2000);
    await connect(r.sockets[2]!, [fixture.events, []]);
    expect(r.player()!.timeline.position).toBe(half + 3);
    r.stop();
  });

  it('once caught up, a step back stays where the viewer put it as the log grows', async () => {
    const r = rig();
    await connect(r.sockets[0]!, [fixture.events.slice(0, half), []]);
    r.player()!.seek(half);
    r.sockets[0]!.fire('close', { code: 1006 });
    await vi.advanceTimersByTimeAsync(1000);
    await connect(r.sockets[1]!, [fixture.events.slice(0, half), []]);
    r.player()!.seek(1);
    r.sockets[1]!.deliver({ kind: 'events', events: fixture.events.slice(half) });
    expect(r.player()!.timeline.position).toBe(1);
    r.stop();
  });
});
