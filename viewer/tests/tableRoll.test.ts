import { describe, expect, it } from 'vitest';
import { sheetOf, sheetText } from '../src/lib/play/logSheet';
import { D, Enemy, Round1, Unit, buildSample, ctx, finished, rollOf, started, step } from './logSamples';
import { newId } from './play';

/** Issue 121, as LogSheetTests.A_table_roll_names_the_unit_that_rolled_and_reads_no_pass_or_fail. */
describe('a table roll', () => {
  it('names the unit that rolled and reads no pass or fail', () => {
    const [charge, melee] = [newId(), newId()];
    const c = ctx(Unit, [Enemy], [], 'Charge');
    const mine = rollOf('Unpredictable Fighter', 1, [D(5, 5, true)]);
    const theirs = rollOf('Unpredictable Fighter', 1, [D(2, 2, true)]);
    const n = (id: string) => id.replaceAll('-', '');
    const values = {
      [`face_${n(Unit)}_Unpredictable Fighter`]: 5, [`rolled_${n(Unit)}_Unpredictable Fighter`]: 0,
      [`face_${n(Enemy)}_Unpredictable Fighter`]: 2, [`rolled_${n(Enemy)}_Unpredictable Fighter`]: 1,
    };
    const { entries, names } = buildSample(Round1, started(charge, 'charge', c), started(melee, 'melee', c),
      { ...step(melee, 'melee-start', [mine, theirs], [], undefined, values), applied: ['Unpredictable Fighter'] }, finished(melee), finished(charge));
    const lines = sheetText(sheetOf(entries, false)).split('\n');
    expect(lines).toContain('  Unpredictable Fighter: rolled 5');
    expect(lines).toContain(`  ${names.unit(Enemy)} · Unpredictable Fighter: rolled 2`);
    const detailed = sheetText(sheetOf(entries, true));
    expect(detailed).not.toContain('pass');
    expect(detailed).not.toContain('1+');
  });
});
