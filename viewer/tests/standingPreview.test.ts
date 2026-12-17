import { describe, expect, it } from 'vitest';
import type { PlacedModel } from '../src/lib/geometry';
import type { StandingTerms } from '../src/lib/protocol/wire.generated';
import { chipText, DEPLOY_HEADING, MOVE_HEADING, OPEN_WORD, readStanding, standingIcons, standingLines } from '../src/lib/play/standingPreview';

// StandingPreview.Read (client/src/Core/StandingPreview.cs), on measures given: the chips, their words and the card's lines.
const terms = (needed: number): StandingTerms => ({ coverVolumeIds: ['wood'], coverWholeBase: true, coverNeeded: needed, difficultVolumeIds: ['wood'], dangerousVolumeIds: ['marsh'] });
const at = (x: number, y = 10): PlacedModel => ({ body: { base: { shape: 'round', a: 1, b: 1 } as never, height: 1.5 }, placement: { position: { x, y, z: 0 }, yaw: { degrees: 0 } } });
const texts = (v: ReturnType<typeof readStanding>) => v!.chips.map(chipText);

describe('standing preview', () => {
  it('names cover with its count, then difficult ground, over the ghosts\' centroid', () => {
    const v = readStanding(terms(3), { coverInside: 3, difficult: true, dangerous: false }, 5, [at(9), at(11)], MOVE_HEADING);
    expect(texts(v)).toEqual(['In cover · 3 of 5', 'Difficult']);
    expect(v!.anchor).toEqual({ x: 10, y: 10 });
  });

  it('says how many more cover needs', () => {
    expect(texts(readStanding(terms(3), { coverInside: 2, difficult: true, dangerous: false }, 5, [at(9)], MOVE_HEADING)))
      .toEqual(['Difficult', 'Not in cover · 2 of 5, needs 3']);
  });

  it('names what it leaves, and open ground when nothing applies', () => {
    const v = readStanding(terms(2), { coverInside: 0, difficult: false, dangerous: true }, 2, [at(30)], MOVE_HEADING, ['cover', 'difficult']);
    expect(texts(v)).toEqual(['Dangerous', 'Leaves cover', 'Leaves difficult ground']);
    expect(v!.chips.map((c) => c.kind)).toEqual(['gains', 'leaves', 'leaves']);
    expect(texts(readStanding(terms(2), { coverInside: 0, difficult: false, dangerous: false }, 2, [at(50)], DEPLOY_HEADING))).toEqual([OPEN_WORD]);
  });

  it('gives nothing with no ghosts, and the card reads the server\'s sentence and words', () => {
    expect(readStanding(terms(1), { coverInside: 1, difficult: false, dangerous: false }, 1, [], MOVE_HEADING)).toBeNull();
    const v = readStanding(terms(1), { coverInside: 1, difficult: false, dangerous: false }, 1, [at(10)], DEPLOY_HEADING)!;
    expect(standingLines(v, { cover: '+1 to Defense rolls against shooting.' })).toBe('Where it lands\nIn cover · 1 of 1: +1 to Defense rolls against shooting.');
  });

  it('the focused unit\'s icons come in the effects\' order, in the server\'s words', () => {
    expect(standingIcons(['dangerous', 'cover'], { dangerous: 'Hazard' }).map((c) => [c.icon, c.word, c.colour]))
      .toEqual([['cover', 'Cover', '#4FB86A'], ['dangerous', 'Hazard', '#F0722E']]);
    expect(standingIcons(undefined)).toEqual([]);
  });
});
