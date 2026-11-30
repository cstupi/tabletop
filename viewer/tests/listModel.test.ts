import { describe, expect, it } from 'vitest';
import { createDefaults, packLabel } from '../src/lib/games/listModel';

describe('createDefaults', () => {
  const packs = [{ contentHash: 'h1', name: 'GF', gameRules: 'gf', default: false }, { contentHash: 'h2', name: 'W40k', gameRules: 'w40k', default: false }];
  it('takes the first pack, alternating activation and warn', () => {
    expect(createDefaults(packs)).toEqual({
      name: '', propertiesHash: 'h1', schedulerShape: 'alternating-activation', enforcement: 'warn', waitsBetweenSteps: false,
    });
  });
  it('takes the flagged pack when it is not first', () => {
    const flagged = [packs[0]!, { ...packs[1]!, default: true }];
    expect(createDefaults(flagged)?.propertiesHash).toBe('h2');
  });
  it('is null without packs', () => {
    expect(createDefaults([])).toBeNull();
  });
});

describe('packLabel', () => {
  it("names a set by its rule set's display name, else its own name", () => {
    const facts = { id: 'grimdark-future-3.6', gameSystem: 'grimdark-future', edition: '3.6', displayName: 'Grimdark Future 3.6' };
    expect(packLabel({ contentHash: 'h', name: 'Grimdark Future v3.6.1', gameRules: facts.id, default: true, ruleSetFacts: facts })).toBe('Grimdark Future 3.6');
    expect(packLabel({ contentHash: 'h', name: 'Grimdark Future v3.6.1', gameRules: facts.id, default: true })).toBe('Grimdark Future v3.6.1');
  });
});
