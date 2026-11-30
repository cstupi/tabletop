// viewer/src/lib/replay/replayFollow.ts
// The replay page's timeline over a watch socket (Session.Replay's StartReplay and OnReplayEvents): a ReplayPlayer from each board. A
// reconnect's board comes before its log, so the new timeline starts at 0 and returns to where the drop left it as the log's pages
// arrive (Session's _resumeAt); once the catch-up ends the position is the viewer's again.

import type { ConnectionState, GameConnection } from '../connection/gameConnection';
import { ReplayPlayer } from './replayPlayer';
import { ReplayTimeline } from './replayTimeline';

/** `player` on each new player (null after the teardown); `changed` on every state or player change. Returns the teardown. */
export function followReplay(
  connection: GameConnection, player: (player: ReplayPlayer | null) => void, changed: (state: ConnectionState) => void,
): () => void {
  let built: { board: object; player: ReplayPlayer; stop: () => void } | null = null;
  let resumeAt = 0;
  let catchingUp = false;
  const stopState = connection.subscribe((s) => {
    if (s.board !== null && s.game !== null && built?.board !== s.board) {
      if (built !== null) {
        // A drop during a catch-up keeps the furthest position asked for.
        const at = built.player.timeline.position;
        resumeAt = catchingUp ? Math.max(resumeAt, at) : at;
      }
      built?.player.pause();
      built?.stop();
      const timeline = new ReplayTimeline(s.board, s.game, () => connection.state.log);
      const next = new ReplayPlayer(timeline, () => connection.state.game?.status === 'ended');
      built = { board: s.board, player: next, stop: next.subscribe(() => changed(connection.state)) };
      catchingUp = true;
      player(next);
    }
    if (built !== null && catchingUp) {
      const t = built.player.timeline;
      if (t.position < resumeAt) built.player.seek(Math.min(resumeAt, t.count));
      if (!s.catchingUp) { catchingUp = false; resumeAt = 0; }
    }
    changed(s);
  });
  return () => { stopState(); built?.player.pause(); built?.stop(); built = null; player(null); };
}
