import { describe, expect, it } from 'vitest';
import { costText, expandsAsk, rangeText, rowsOf, wordsOf } from '../src/lib/play/expandingChoice';
import { RuleTexts } from '../src/lib/play/ruleTexts';
import type { Ask, AskOption } from '../src/lib/protocol/wire.generated';

// client/src/Core/ExpandingChoice.cs's tests (tests/Tabletop.Client.Tests/ExpandingChoiceTests.cs), case for case.
const seer = 'seer', acolyte = 'acolyte', squad = 'squad';
const catalog = RuleTexts.from([
  { name: 'Hex', kind: 'spell', takesParameter: false, ruleText: 'Pick one enemy unit within 18", which takes 2 hits.' },
  { name: 'Defense Debuff', kind: 'model', takesParameter: false, ruleText: 'Once per activation, before attacking, pick one enemy unit within 18", which gets -1 to defense rolls once.' },
]);
const of = (question: string, ...choices: AskOption[]): Ask =>
  ({ id: 'a', question, prompt: '?', teams: ['t'], legal: { kind: 'options', choices }, allowPass: true, sealed: false, windowKind: null, frameId: null }) as unknown as Ask;
const spell = (name: string, cost: number, caster: string, inches: number | null): AskOption =>
  ({ id: `${name}|${caster}`, label: `${name} (${cost})`, pieces: [caster], ...(inches === null ? {} : { range: { name, inches, from: caster } }) }) as AskOption;
const pick = (rule: string, model: string): AskOption => ({ id: `${rule}|${model}`, label: `${rule} (Seer): pick a target`, pieces: [squad], range: { name: rule, inches: 18, from: model } }) as AskOption;
const castASpell = { id: 'cast', label: 'Cast a spell', pieces: [squad] } as AskOption;
const keys = (ask: Ask) => (ask.legal.kind === 'options' ? ask.legal.choices : []).map((c, i) => ({ key: i + 1, optionId: c.id }));
const name = (id: string) => (id === seer ? 'Seer' : id === acolyte ? 'Acolyte' : 'Squad');

describe('ExpandingChoice', () => {
  it('the pick-spell question expands, and a window only with rule text to show', () => {
    expect(expandsAsk(of('cast', spell('Hex', 1, seer, 18)), catalog)).toBe(true);
    expect(expandsAsk(of('react', castASpell, pick('Defense Debuff', seer)), catalog)).toBe(true);
    expect(expandsAsk(of('react', castASpell), catalog)).toBe(false);
    expect(expandsAsk(of('activate', spell('Hex', 1, seer, 18)), catalog)).toBe(false);
  });

  it('a spell row is its name, value, range, text and key', () => {
    const ask = of('cast', spell('Hex', 2, seer, 18), spell('Shield', 1, seer, null));
    const [hex, shield] = rowsOf(ask, catalog, keys(ask), name);
    expect(hex).toEqual({ optionId: `Hex|${seer}`, name: 'Hex', cost: 2, range: { name: 'Hex', inches: 18, from: seer }, text: 'Pick one enemy unit within 18", which takes 2 hits.', user: null, key: 1, pieces: [seer], expands: true });
    expect([costText(hex!), rangeText(hex!), hex!.expands]).toEqual(['cast 2', '18"', true]);
    expect([costText(shield!), rangeText(shield!), shield!.text]).toEqual(['cast 1', null, null]);
  });

  it('a window row names its rule, and an option with no text keeps its label and does not expand', () => {
    const ask = of('react', castASpell, pick('Defense Debuff', seer));
    const [cast, debuff] = rowsOf(ask, catalog, keys(ask), name);
    expect([cast!.name, cast!.cost, cast!.expands]).toEqual(['Cast a spell', null, false]);
    expect([debuff!.name, debuff!.cost, rangeText(debuff!), debuff!.expands]).toEqual(['Defense Debuff', null, '18"', true]);
  });

  it('a spell expands before its rule text has loaded', () => {
    const ask = of('cast', spell('Hex', 2, seer, 18));
    const hex = rowsOf(ask, RuleTexts.empty, keys(ask), name)[0]!;
    expect([hex.text, hex.expands, rangeText(hex)]).toEqual([null, true, '18"']);
  });

  it('the user is named only when the options come from more than one model', () => {
    const one = of('cast', spell('Hex', 2, seer, 18), spell('Bolt', 1, seer, 12));
    expect(rowsOf(one, catalog, keys(one), name).map((r) => r.user)).toEqual([null, null]);
    const two = of('cast', spell('Hex', 2, seer, 18), spell('Hex', 2, acolyte, 18));
    expect(rowsOf(two, catalog, keys(two), name).map((r) => r.user)).toEqual(['Seer', 'Acolyte']);
  });

  it('a row takes the key it is numbered with', () => {
    const ask = of('cast', spell('Hex', 2, seer, 18), spell('Bolt', 1, seer, 12));
    expect(rowsOf(ask, catalog, [{ key: 4, optionId: `Bolt|${seer}` }], name).map((r) => r.key)).toEqual([0, 4]);
  });

  it('the words follow the question', () => {
    expect(wordsOf(of('cast'))).toEqual({ primary: 'Cast', back: 'All spells', heading: 'Spells' });
    expect(wordsOf(of('react'))).toEqual({ primary: 'Use', back: 'All options', heading: 'Options' });
  });
});
