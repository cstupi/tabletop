import { beforeAll, describe, expect, it } from 'vitest';
import type { Geometry } from '../src/lib/geometry';
import { ringLook } from '../src/lib/play/ringShape';
import { TargetRangeCache, targetRangeFor, targetRangeLabel, targetRangeRingOf } from '../src/lib/play/targetRangeArea';
import type { TargetRange } from '../src/lib/protocol/wire.generated';
import { P1, askOf, at, boardOf, gameOf, projectionOf, unitOf } from './play';
import { loadTestGeometry } from './geometry';

let g: Geometry;
beforeAll(async () => { g = await loadTestGeometry(); });

// Godot's TargetRangeAreaTests: the measuring model on a 1" base at (40, 30).
const orcs = unitOf('Orcs');
const model = orcs.models[0]!;
const hex: TargetRange = { name: 'Hex', inches: 18, from: model.id };
const table = (x = 40, y = 30) => projectionOf(gameOf(), boardOf([{ participantId: P1, units: [orcs] }]), [
  { kind: 'models_moved', moves: [{ modelId: model.id, from: { kind: 'shelf' }, to: { kind: 'table', placement: at(x, y) } }] },
]).projection;
const base = model.base.a / 2;

describe('targetRangeArea through the WebAssembly', () => {
  it('the ring is the range from the measuring model\'s base edge, labelled with the spell', () => {
    const ring = targetRangeRingOf(g, table(), hex)!;
    expect(ring.kind).toBe('spell');
    expect(ring.label).toBe('Hex 18"');
    for (const s of ring.segments) expect(Math.hypot(s.a.x - 40, s.a.y - 30)).toBeCloseTo(18 + base, 2);
  });

  it('only a target pick with a range has one', () => {
    expect(targetRangeFor(askOf({ kind: 'pieces', eligible: [orcs.id], min: 1, max: 1, range: hex }, { question: 'spell_targets' }))).toEqual(hex);
    expect(targetRangeFor(askOf({ kind: 'pieces', eligible: [orcs.id], min: 1, max: 1 }))).toBeNull();
    expect(targetRangeFor(null)).toBeNull();
  });

  it('a model off the table draws nothing', () => {
    const p = projectionOf(gameOf(), boardOf([{ participantId: P1, units: [orcs] }])).projection;
    expect(targetRangeRingOf(g, p, hex)).toBeNull();
  });

  it('the cache keeps the ring until the model moves', () => {
    const cache = new TargetRangeCache();
    const first = cache.of(g, table(), hex);
    expect(cache.of(g, table(), hex)).toBe(first);
    const moved = cache.of(g, table(50, 30), hex)!;
    expect(moved).not.toBe(first);
    for (const s of moved.segments) expect(Math.hypot(s.a.x - 50, s.a.y - 30)).toBeCloseTo(18 + base, 2);
  });

  it('the label reads the range as Godot does, and the look is the cast icon', () => {
    expect(targetRangeLabel({ ...hex, inches: 12.5 })).toBe('Hex 12.5"');
    expect(ringLook('spell')).toEqual({ fillAlpha: 0.10, lineWidth: 3, icon: 'cast' });
  });
});
