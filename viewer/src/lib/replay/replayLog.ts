// viewer/src/lib/replay/replayLog.ts
// The whole game's combat log as a text file: every entry of the log, not only those up to the replay's position, in the log panel's
// words (logSheet.ts), summary or detailed (each roll's dice, modifiers and totals).

import { Applier } from '../live/apply';
import type { Board, GameEvent, GameInfo } from '../protocol/wire.generated';
import { build } from '../play/combatLog';
import { sheetOf, sheetText } from '../play/logSheet';
import { Names } from '../play/names';
import { slugOf } from '../shell/download';

/** Names are read off the projection after the whole log, so every unit is named as the log names it. */
export function replayLogText(game: GameInfo, board: Board, log: readonly GameEvent[], detailed: boolean): string {
  const final = new Applier(board, game);
  for (const e of log) final.apply(e);
  const head = `${game.name} · combat log${detailed ? ' (detailed)' : ''}`;
  return `${head}\n\n${sheetText(sheetOf(build(log, new Names(game, final.projection)), detailed))}\n`;
}

export const logFileName = (gameName: string, detailed: boolean): string => `${slugOf(gameName)}-log${detailed ? '-detailed' : ''}.txt`;
