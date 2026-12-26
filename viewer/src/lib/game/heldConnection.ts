// viewer/src/lib/game/heldConnection.ts
// The game page's view of its GameConnection across a reconnect. A drop resets the connection (game: null), which would unmount the
// lobby, setup or play page and lose what it holds locally (unsent lobby settings, placement ghosts, the selection, open menus, the
// move workers). Instead the last state shown is held, its phase `reconnecting`, until the new connection has caught up: the lobby on
// the welcome, setup on its board, play once the log is in (model facts or an empty events page). While held every send is refused
// `not_connected`, so nothing built on the held state reaches the server; the page is inert meanwhile.
// On release the live state replaces the held one, and the events the held log lacks go to `onEvents` as one batch. A log that does
// not carry on from the one shown (a desync's rebuild) bumps `generation` instead, which remounts the page.

import { SendError, type ConnectionState, type GameConnection } from '../connection/gameConnection';
import type { GameEvent } from '../protocol/wire.generated';

export interface HeldConnection extends GameConnection {
  /** The state is the last one shown, not the connection's. */
  readonly holding: boolean;
  /** Bumped when a reconnect's state does not carry on from the one shown. */
  readonly generation: number;
}

/** The connection has caught up after a connect. */
function caughtUp(s: ConnectionState): boolean {
  if (s.phase !== 'connected' || s.game === null) return false;
  switch (s.game.status) {
    case 'lobby': return true;
    case 'setup': return s.draft !== null;
    default: return s.board !== null && !s.catchingUp;
  }
}

/** The events `next` adds to `shown`, or null when `next` does not carry on from it. */
function missed(shown: readonly GameEvent[], next: readonly GameEvent[]): readonly GameEvent[] | null {
  if (next.length < shown.length) return null;
  if (shown.length > 0 && next[shown.length - 1]!.seq !== shown[shown.length - 1]!.seq) return null;
  return next.slice(shown.length);
}

export function holdThroughReconnect(live: GameConnection): HeldConnection {
  let shown: ConnectionState | null = null;   // the last state passed through with a game
  let holding = false;
  let generation = 0;
  let state = live.state;
  const listeners = new Set<(state: ConnectionState) => void>();
  const eventListeners = new Set<(events: readonly GameEvent[]) => void>();

  function publish(next: ConnectionState): void {
    state = next;
    for (const l of [...listeners]) l(state);
  }

  live.subscribe((s) => {
    if (!holding && shown !== null && s.phase !== 'connected' && s.phase !== 'closed') holding = true;
    if (holding) {
      if (s.phase === 'closed') holding = false;
      else if (caughtUp(s)) {
        holding = false;
        const before = shown!;
        const lost = before.board === null || s.board === null ? [] : missed(before.log, s.log);
        if (lost === null) generation++;
        shown = s;
        publish(s);
        if (lost !== null && lost.length > 0) for (const l of [...eventListeners]) l(lost);
        return;
      } else {
        publish({ ...shown!, phase: s.phase === 'connected' ? 'reconnecting' : s.phase, closeReason: s.closeReason });
        return;
      }
    }
    if (s.game !== null) shown = s;
    publish(s);
  });
  live.onEvents((events) => { if (!holding) for (const l of [...eventListeners]) l(events); });

  const refuse = <T>(): Promise<T> => Promise.reject(new SendError('Not connected to the game.', 'not_connected'));

  return {
    gameId: live.gameId,
    get state() { return state; },
    get holding() { return holding; },
    get generation() { return generation; },
    subscribe(listener) {
      listeners.add(listener);
      listener(state);
      return () => { listeners.delete(listener); };
    },
    onEvents(listener) { eventListeners.add(listener); return () => { eventListeners.delete(listener); }; },
    onRefused: (listener) => live.onRefused(listener),
    onPing: (listener) => live.onPing(listener),
    ping: (at) => live.ping(at),
    sendEdit: (edit) => (holding ? refuse() : live.sendEdit(edit)),
    sendCommand: (command) => (holding ? refuse() : live.sendCommand(command)),
    querySight: (observer, target) => (holding ? refuse() : live.querySight(observer, target)),
    close: () => live.close(),
  };
}
