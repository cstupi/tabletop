import { describe, expect, it } from 'vitest';
import { Applier } from '../src/lib/live/apply';
import { build } from '../src/lib/play/combatLog';
import { sheetOf, sheetText } from '../src/lib/play/logSheet';
import { Names } from '../src/lib/play/names';
import { logFileName, replayLogText } from '../src/lib/replay/replayLog';
import { slugOf } from '../src/lib/shell/download';
import { loadFixture } from './fixture';

describe('the replay log download', () => {
  const { game, board, events } = loadFixture('skirmish');

  it('is the whole log in the panel\'s words, under the game\'s name', () => {
    const final = new Applier(board, game);
    for (const e of events) final.apply(e);
    const sheet = sheetText(sheetOf(build(events, new Names(game, final.projection)), false));
    expect(replayLogText(game, board, events, false)).toBe(`${game.name} · combat log\n\n${sheet}\n`);
    expect(sheet.length).toBeGreaterThan(0);
  });

  it('detailed adds each roll\'s dice to the summary', () => {
    const summary = replayLogText(game, board, events, false);
    const detailed = replayLogText(game, board, events, true);
    expect(detailed.startsWith(`${game.name} · combat log (detailed)\n`)).toBe(true);
    expect(detailed.length).toBeGreaterThan(summary.length);
  });

  it('names the file after the game', () => {
    expect(logFileName('Friday Night #3', false)).toBe('friday-night-3-log.txt');
    expect(logFileName('Friday Night #3', true)).toBe('friday-night-3-log-detailed.txt');
    expect(slugOf('  ***  ')).toBe('game');
  });
});
