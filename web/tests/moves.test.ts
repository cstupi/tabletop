import { describe, expect, it } from 'vitest';
import type { Army, ArmyUpgrade, ModelSlot, Unit } from '#lib/api/types';
import { movable, movedStatus, moveRows, plainMarks, slotUpgrades } from '#lib/armies/moves';
import { slotGroups } from '#lib/armies/cards';
import { menuStep } from '#lib/components/menuKeys';

const slot = (n: number, weapons: string[], rules: string[] = []): ModelSlot => ({
  id: `s${n}`, ordinal: n, name: `Witches ${n}`, stats: {}, properties: rules.map((name) => ({ name })),
  base: { shape: 'circle', a: 0.5, b: 0.5 }, height: 1, weapons: weapons.map((name, i) => ({ id: `w${n}${i}`, name, stats: {}, properties: [] })),
});
const witches = (sergeantOn: number): Unit => ({
  id: 'u', ordinal: 1, name: 'Witches', stats: {}, properties: [],
  models: [1, 2, 3, 4, 5].map((n) => slot(n, n === 5 ? ['Spiked Catchpole'] : ['Dual Toxin Daggers'], n === sergeantOn ? ['Sergeant'] : [])),
});
const sergeant = (on: number): ArmyUpgrade => ({
  id: 'up-s', slotId: `s${on}`, section: 'Upgrade up to three models with one each', label: 'Sergeant', gave: ['Sergeant'],
  moveTo: [1, 2, 3, 4, 5].filter((n) => n !== on).map((n) => ({ slotId: `s${n}`, refused: n === 2 ? 'Witches 2 already has Musician from the same upgrade.' : null })),
});
const army = (on: number): Army => ({ id: 'a', name: 'A', gameSystem: 'age-of-fantasy', edition: '3.6', displayName: 'AoF', source: 'x', units: [witches(on)], upgrades: [sergeant(on)] });

describe('moving an upgrade', () => {
  it('lists the slot its upgrades, and drops what they gave from the marks', () => {
    expect(slotUpgrades(army(4), 's4').map((u) => u.label)).toEqual(['Sergeant']);
    expect(slotUpgrades(army(4), 's1')).toEqual([]);
    expect(slotUpgrades({ ...army(4), upgrades: undefined }, 's4')).toEqual([]);
    expect(plainMarks(['Spiked Catchpole', 'Sergeant'], [sergeant(5)])).toEqual(['Spiked Catchpole']);
    expect(plainMarks(['Tough(3)'], [{ ...sergeant(5), gave: ['Tough'] }])).toEqual([]);
  });

  it('offers the other models in slot order, a refused one with its reason', () => {
    const rows = moveRows(witches(4), sergeant(4));
    expect(rows.map((r) => r.slot.name)).toEqual(['Witches 1', 'Witches 2', 'Witches 3', 'Witches 5']);
    expect(rows.find((r) => r.slot.id === 's2')!.refused).toBe('Witches 2 already has Musician from the same upgrade.');
    expect(rows.find((r) => r.slot.id === 's5')!.refused).toBeNull();
    expect(movable(sergeant(4))).toBe(true);
    expect(movable({ ...sergeant(4), moveTo: [] })).toBe(false);
    expect(movable({ ...sergeant(4), moveTo: [{ slotId: 's1', refused: 'no' }] })).toBe(false);
    expect(movedStatus(sergeant(4), witches(4).models[4]!)).toBe('Moved Sergeant to Witches 5.');
  });

  it('folds the models that came to match into one row after a move', () => {
    expect(slotGroups(witches(4)).map((g) => g.label)).toEqual(['Witches ×3', 'Witches 4', 'Witches 5']);
    expect(slotGroups(witches(5)).map((g) => g.label)).toEqual(['Witches ×4', 'Witches 5']);
  });
});

describe('menu keys', () => {
  it('steps and wraps over the enabled choices, Home and End to the ends', () => {
    expect(menuStep(-1, 3, 'ArrowDown')).toBe(0);
    expect(menuStep(2, 3, 'ArrowDown')).toBe(0);
    expect(menuStep(-1, 3, 'ArrowUp')).toBe(2);
    expect(menuStep(0, 3, 'ArrowUp')).toBe(2);
    expect(menuStep(1, 3, 'Home')).toBe(0);
    expect(menuStep(1, 3, 'End')).toBe(2);
    expect(menuStep(1, 3, 'Enter')).toBeNull();
    expect(menuStep(-1, 0, 'ArrowDown')).toBeNull();
  });
});
