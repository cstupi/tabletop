import { describe, expect, it } from 'vitest';
import { RuleTexts } from '../src/lib/play/ruleTexts';
import { nameOfOption, ofOption, ofTarget, ofTile, split, tooltip } from '../src/lib/play/spellText';
import type { PieceSelection } from '../src/lib/protocol/wire.generated';

const catalog = RuleTexts.from([
  { name: 'Hex', kind: 'spell', takesParameter: false, ruleText: 'Pick one enemy unit within 18", which takes 2 hits.' },
  { name: 'Blast | Ruin (Wizards)', kind: 'spell', takesParameter: false, ruleText: 'Pick up to 3 units.' },
  { name: 'Precision Shooter Buff', kind: 'model', takesParameter: false, ruleText: 'Once per activation, before attacking, pick one friendly unit within 12", which gets +1 to hit rolls when shooting once.' },
]);

describe('SpellText', () => {
  it('an option id names its spell before the last bar', () => {
    expect(nameOfOption('Hex|0198d1a0-0000-7000-8000-000000000001')).toBe('Hex');
    expect(nameOfOption('Blast | Ruin (Wizards)|m')).toBe('Blast | Ruin (Wizards)');
    expect(nameOfOption('Hex')).toBe('Hex');
  });

  it('a label splits into name and casting value', () => {
    expect(split('Hex (3)')).toEqual({ name: 'Hex', cost: 3 });
    expect(split('Blast | Ruin (Wizards) (2)')).toEqual({ name: 'Blast | Ruin (Wizards)', cost: 2 });
    expect(split('Blast | Ruin (Wizards)')).toEqual({ name: 'Blast | Ruin (Wizards)', cost: null });
  });

  it('the tooltip is name, value, then catalog text', () => {
    expect(ofOption(catalog, 'Hex|m', 'Hex (3)')).toBe('Hex\nCasting value 3\nPick one enemy unit within 18", which takes 2 hits.');
  });

  it('a spell with no entry or no catalog still names itself and its value', () => {
    expect(tooltip(catalog, 'Bolt', 1)).toBe('Bolt\nCasting value 1');
    expect(tooltip(RuleTexts.empty, 'Hex')).toBe('Hex');
    expect(tooltip(catalog, '')).toBeNull();
  });

  it('a before-attacking option naming a rule tips its text, and the cast option none', () => {
    const text = 'Once per activation, before attacking, pick one friendly unit within 12", which gets +1 to hit rolls when shooting once.';
    expect(ofTile(catalog, 'react', 'Precision Shooter Buff|0198d1a0000070008000000000000001', 'Sgt: pick a target')).toBe(`Precision Shooter Buff\n${text}`);
    expect(ofTile(catalog, 'react', 'cast', 'Cast a spell')).toBeNull();
    expect(ofTile(catalog, 'react', 'Unknown Rule|m', 'Unknown Rule')).toBeNull();
    expect(ofTile(catalog, 'cast', 'Hex|m', 'Hex (3)')).toBe('Hex\nCasting value 3\nPick one enemy unit within 18", which takes 2 hits.');
    expect(ofTile(catalog, 'activate', 'Precision Shooter Buff|m', 'x')).toBeNull();
  });

  it('a target pick with a range shows what its spell or rule does', () => {
    const pick: PieceSelection = { kind: 'pieces', eligible: ['u'], min: 1, max: 1, range: { name: 'Hex', inches: 18, from: 'm' } };
    expect(ofTarget(catalog, pick)).toBe('Pick one enemy unit within 18", which takes 2 hits.');
    expect(ofTarget(catalog, { ...pick, range: undefined })).toBeNull();
    expect(ofTarget(RuleTexts.empty, pick)).toBeNull();
  });
});
