import { describe, expect, it } from 'vitest';
import type { PlacedModel } from '../src/lib/geometry';
import type { StandingTerms } from '../src/lib/protocol/wire.generated';
import type { Scene } from '../src/lib/board/frame';
import { chipText, conditionBadges, conditionBadgesOf, DEPLOY_HEADING, MOVE_HEADING, OPEN_WORD, readStanding, standingIcons, standingIconsOverlay, standingLines, standingPreviewOverlay, TERRAIN_ICON } from '../src/lib/play/standingPreview';
import { effectOf } from '../src/lib/play/terrainEffects';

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
      .toEqual([['cover', 'Cover', '#56B4E9'], ['dangerous', 'Hazard', '#D55E00']]);
    expect(standingIcons(undefined)).toEqual([]);
  });

  it('draws the focused unit\'s badges above its name label, and over the ghosts only what they would stand in', () => {
    const rects: { x: number; y: number; w: number; h: number }[] = [];
    const fills: string[] = [];
    const ctx = new Proxy({ roundRect: (x: number, y: number, w: number, h: number) => { rects.push({ x, y, w, h }); }, measureText: () => ({ width: 40 }) }, {
      get: (t, k) => k in t ? (t as Record<string | symbol, unknown>)[k] : () => {},
      set: (_t, k, v) => { if (k === 'fillStyle') fills.push(v as string); return true; },
    }) as unknown as CanvasRenderingContext2D;
    const scene = { models: [{ unitId: 'u', centre: { x: 0, y: 0 }, circle: { kind: 'circle', centre: { x: 0, y: 0 }, radius: 0.5 } }] } as unknown as Scene;
    const project = (p: { x: number; y: number }) => ({ x: p.x * 10 + 200, y: p.y * 10 + 200 });
    const icons = standingIcons(['cover', 'difficult']);
    standingIconsOverlay(scene, 'u', icons, 0)!(ctx, project as never, 10);
    expect(rects.map((r) => r.h)).toEqual([TERRAIN_ICON + 8, TERRAIN_ICON + 8]);
    expect(fills).toEqual([effectOf('cover').colour, effectOf('difficult').colour]);
    const bare = rects[0]!.y;
    rects.length = 0;
    standingIconsOverlay(scene, 'u', icons, 2)!(ctx, project as never, 10);
    expect(rects[0]!.y).toBe(bare - 32);
    rects.length = 0;
    standingPreviewOverlay(readStanding(terms(3), { coverInside: 3, difficult: false, dangerous: false }, 5, [at(9)], DEPLOY_HEADING, ['difficult'])!)!(ctx, project as never, 10);
    expect(rects.map((r) => r.h)).toEqual([TERRAIN_ICON + 8]);   // cover, not the difficult ground it leaves: that is the card's line
    expect(standingPreviewOverlay(readStanding(terms(2), { coverInside: 0, difficult: false, dangerous: false }, 2, [at(50)], DEPLOY_HEADING)!)).toBeNull();
  });

  it('fills each icon with its effect\'s colour, the one its volumes are tinted', () => {
    expect(standingIcons(['cover', 'difficult', 'dangerous']).map((c) => c.colour)).toEqual(['cover', 'difficult', 'dangerous'].map((n) => effectOf(n).colour));
  });

  it('badges a fatigued unit in grey with the hourglass, whether the unit or one of its models on the table carries it', () => {
    expect(conditionBadges(['shaken', 'fatigued', 'fatigued'])).toEqual([{ kind: 'gains', name: 'fatigued', icon: 'fatigued', colour: '#BBBBBB', word: 'Fatigued' }]);
    expect(conditionBadges(['shaken', 'pinned'])).toEqual([]);
    const terrain = ['cover', 'difficult', 'dangerous'].map((n) => effectOf(n).colour);
    expect(terrain).not.toContain(conditionBadges(['fatigued'])[0]!.colour);   // tells apart from every terrain badge
    const unit = (conditions: string[], model: string[], where: 'table' | 'shelf') => ({
      units: new Map([['u', { id: 'u', conditions: new Set(conditions) }]]),
      models: new Map([['m', { id: 'm', unitId: 'u', location: { kind: where }, conditions: new Set(model) }]]),
    }) as never;
    expect(conditionBadgesOf(unit(['fatigued'], [], 'table'), 'u').map((c) => c.name)).toEqual(['fatigued']);
    expect(conditionBadgesOf(unit([], ['fatigued'], 'table'), 'u').map((c) => c.name)).toEqual(['fatigued']);
    expect(conditionBadgesOf(unit([], ['fatigued'], 'shelf'), 'u')).toEqual([]);
    expect(conditionBadgesOf(unit([], [], 'table'), 'missing')).toEqual([]);
  });
});
