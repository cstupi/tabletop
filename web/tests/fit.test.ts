import { describe, expect, it } from 'vitest';
import { fitBase, footprint, nearestBase } from '../src/lib/mesh/fit';
import { circle, oval, rect } from '../src/lib/units/bases';

const ident = { scale: 1 / 25.4, orientation: { pitch: 0, yaw: 0, roll: 0 } };   // millimetres, Z up

/** A ring of `n` points at height z: a disc of diameter d (or an ellipse l × w) on the table frame's X/Y. */
function ring(l: number, w: number, z: number, n = 32): number[] {
  const out: number[] = [];
  for (let i = 0; i < n; i++) { const t = (2 * Math.PI * i) / n; out.push((l / 2) * Math.cos(t), (w / 2) * Math.sin(t), z); }
  return out;
}
/** A miniature on a base: the base disc's two rims, then a figure whose arms reach well past the base. */
const mini = (base: [number, number], reach: number, tall: number) =>
  new Float32Array([...ring(base[0], base[1], 0), ...ring(base[0], base[1], 3), ...ring(reach, reach, tall * 0.6, 8), 0, 0, tall]);

describe('footprint', () => {
  it('measures where the model meets the table, not its overhanging arms, and its full height', () => {
    const f = footprint(mini([32, 32], 60, 40), ident);
    expect(f.length * 25.4).toBeCloseTo(32, 0); expect(f.width * 25.4).toBeCloseTo(32, 0); expect(f.height * 25.4).toBeCloseTo(40, 6);
  });
  it('stands a glTF (Y up, metres) on the table', () => {
    const p = new Float32Array([-0.0125, 0, -0.0125, 0.0125, 0, 0.0125, 0, 0.032, 0]);
    const f = footprint(p, { scale: 1000 / 25.4, orientation: { pitch: 90, yaw: 180, roll: 0 } });
    expect(f.height * 25.4).toBeCloseTo(32, 4); expect(f.width * 25.4).toBeCloseTo(25, 4);
  });
});

describe('nearestBase', () => {
  const mm = (x: number) => x / 25.4;
  it('snaps a round footprint to the nearest published round base', () => {
    expect(nearestBase(mm(30), mm(30))).toEqual(circle(32));
    expect(nearestBase(mm(24), mm(25))).toEqual(circle(25));
    expect(nearestBase(mm(47), mm(48))).toEqual(circle(50));
  });
  it('snaps a long footprint to the nearest oval, whichever way it lies', () => {
    expect(nearestBase(mm(36), mm(58))).toEqual(oval(60, 35));
    expect(nearestBase(mm(104), mm(72))).toEqual(oval(105, 70));
  });
  it('snaps a boxy hull to the vehicle base', () => expect(nearestBase(mm(118), mm(82))).toEqual(rect(120, 80)));
  it('puts a tiny footprint on the smallest base', () => expect(nearestBase(mm(5), mm(5))).toEqual(circle(25)));
  it('stands a hull no published base fits on its own footprint, to the millimetre', () => {
    expect(nearestBase(mm(119.2), mm(220.6))).toEqual(rect(221, 119));
    expect(nearestBase(mm(140), mm(100))).toEqual(rect(140, 100));
    expect(nearestBase(mm(150), mm(118))).toEqual(oval(160, 122));   // within 15% of the largest oval
  });
});

describe('fitBase', () => {
  it('guesses the base from the mesh', () => expect(fitBase(mini([40, 40], 70, 50), ident)).toEqual(circle(40)));
});
