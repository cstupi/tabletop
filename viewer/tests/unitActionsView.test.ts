// UnitActionsViewTests' placement cases, through the port (the view itself agrees with Godot in unitActions.agreement.test.ts).
import { expect, it } from 'vitest';
import { placeRect, tipOf, UnitActionsHold } from '../src/lib/play/unitActionsView';

const view = { x: 0, y: 0, w: 1280, h: 720 };

it('the row sits centred a step above the models inside the view', () => {
  expect(placeRect(640, 348, 120, 40, view, [], 8)).toEqual({ x: 580, y: 300, w: 120, h: 40 });
  expect(placeRect(10, 20, 120, 40, view, [], 8)).toEqual({ x: 8, y: 8, w: 120, h: 40 });
  expect(placeRect(1270, 900, 120, 40, view, [], 8)).toEqual({ x: 1152, y: 672, w: 120, h: 40 });
});

it('the row stands a step above the unit name label', () => {
  expect(placeRect(640, 348, 120, 40, view, [], 8, { bottom: 330, height: 50 })).toEqual({ x: 580, y: 232, w: 120, h: 40 });
  expect(placeRect(640, 348, 120, 40, view, [], 8, { bottom: 400, height: 20 })).toEqual({ x: 580, y: 300, w: 120, h: 40 });
  expect(placeRect(640, 120, 120, 40, view, [], 8, { bottom: 90, height: 60 })).toEqual({ x: 580, y: 8, w: 120, h: 40 });
});

it('the row keeps off covered panels', () => {
  expect(placeRect(900, 508, 120, 40, view, [{ x: 840, y: 400, w: 432, h: 312 }], 8)).toEqual({ x: 840, y: 352, w: 120, h: 40 });
  expect(placeRect(640, 68, 120, 40, view, [{ x: 260, y: 0, w: 760, h: 96 }], 8)).toEqual({ x: 580, y: 104, w: 120, h: 40 });
});

it('the row takes a clear corner between two panels', () => {
  const corner = { x: 8, y: 8, w: 420, h: 40 }, header = { x: 436, y: 8, w: 408, h: 122 }, log = { x: 8, y: 138, w: 480, h: 394 };
  expect(placeRect(440, 148, 134, 42, { x: 0, y: 0, w: 960, h: 540 }, [corner, header, log], 8)).toEqual({ x: 294, y: 88, w: 134, h: 42 });
});

it('the tooltip is the word and its key cap', () => {
  const tile = { optionId: 'a', key: 2, word: 'Advance', icon: 'advance', pieces: [], label: 'Squad: Advance' };
  expect(tipOf(tile)).toBe('Advance  2');
  expect(tipOf({ ...tile, key: 0 })).toBe('Advance');
});

// UnitActionsHoldTests' cases.
it('the first place is taken at once and a held bar keeps its place', () => {
  const hold = new UnitActionsHold();
  expect(hold.step('a', { x: 100, y: 200, w: 120, h: 40 }, false, 0.016)).toEqual({ x: 100, y: 200, w: 120, h: 40 });
  expect(hold.step('a', { x: 100, y: 180, w: 120, h: 40 }, true, 0.016)).toEqual({ x: 100, y: 200, w: 120, h: 40 });
  expect(hold.step('a', { x: 100, y: 180, w: 160, h: 40 }, true, 0.016)).toEqual({ x: 100, y: 200, w: 160, h: 40 });
});

it('let go it eases to the new place without a jump', () => {
  const hold = new UnitActionsHold();
  hold.step('a', { x: 100, y: 200, w: 120, h: 40 }, false, 0.016);
  const want = { x: 100, y: 180, w: 120, h: 40 };
  const first = hold.step('a', want, false, 0.016);
  expect(first.y).toBeLessThan(200);
  expect(first.y).toBeGreaterThan(195);
  let at = first;
  for (let i = 0; i < 60; i++) at = hold.step('a', want, false, 0.016);
  expect(at).toEqual(want);
});

it('another unit or a hidden bar takes its place at once', () => {
  const hold = new UnitActionsHold();
  hold.step('a', { x: 100, y: 200, w: 120, h: 40 }, false, 0.016);
  expect(hold.step('b', { x: 600, y: 300, w: 120, h: 40 }, false, 0.016)).toEqual({ x: 600, y: 300, w: 120, h: 40 });
  hold.reset();
  expect(hold.step('b', { x: 10, y: 10, w: 120, h: 40 }, true, 0.016)).toEqual({ x: 10, y: 10, w: 120, h: 40 });
});
