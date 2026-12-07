// viewer/src/lib/play/expandingChoice.ts
// client/src/Core/ExpandingChoice.cs: the pick-spell Ask (`cast`) and a window's Ask (`react`: Before attacking's Buffs, Marks and Debuffs) as a list
// that expands (spec 2026-12-07-expanding-choice-design.md): every option a row with its range and, for a spell, its casting value; a click expands one
// in place (a spell always, another option with rule text), its text beside the other options down the card's side and its ring on the board; the primary (Cast, Use) sends it, the way
// back (All spells, All options; Esc) returns to the list. Nothing is sent until the primary. An option with no rule text ("Cast a spell") is chosen at once.

import type { Ask, AskOption, TargetRange } from '../protocol/wire.generated';
import type { RuleTexts } from './ruleTexts';
import { nameOfOption, split } from './spellText';

/** One option as the card lists it: its option, name (the spell or rule; the label for an option with no rule text), casting value (a spell's), range
 *  from the model using it, catalog text, the user's name when the options come from more than one model, its key (0: none). */
export interface ExpandRow {
  readonly optionId: string; readonly name: string; readonly cost: number | null; readonly range: TargetRange | null; readonly text: string | null;
  readonly user: string | null; readonly key: number; readonly pieces: readonly string[];
  /** A spell always (its range and ring); another option only with rule text. One that does not is chosen at once. */
  readonly expands: boolean;
}

/** "cast 2": the casting value, as the card's pill reads it. */
export const costText = (r: ExpandRow): string | null => (r.cost === null ? null : `cast ${r.cost}`);
/** "18\"": the printed range; null for an option with none. */
export const rangeText = (r: ExpandRow): string | null => (r.range === null || r.range.inches <= 0 ? null : `${Number(r.range.inches.toFixed(1))}"`);

const textOf = (rules: RuleTexts, optionId: string): string | null => { const t = rules.textOf(nameOfOption(optionId)); return t !== null && t.length > 0 ? t : null; };

/** The pick-spell Ask always; a react Ask when one of its options has rule text to expand. */
export function expandsAsk(ask: Ask, rules: RuleTexts): boolean {
  if (ask.legal.kind !== 'options') return false;
  return ask.question === 'cast' || (ask.question === 'react' && ask.legal.choices.some((c) => textOf(rules, c.id) !== null));
}

/** The words of the expanded card: its primary, its way back, and the side list's heading. */
export function wordsOf(ask: Ask): { primary: string; back: string; heading: string } {
  return ask.question === 'cast' ? { primary: 'Cast', back: 'All spells', heading: 'Spells' } : { primary: 'Use', back: 'All options', heading: 'Options' };
}

export function rowsOf(ask: Ask, rules: RuleTexts, numbered: readonly { key: number; optionId: string }[], name: (id: string) => string): ExpandRow[] {
  if (ask.legal.kind !== 'options') return [];
  const choices = ask.legal.choices;
  const spell = ask.question === 'cast';
  const userOf = (c: AskOption): string | null => c.range?.from ?? c.pieces[0] ?? null;
  const several = new Set(choices.map(userOf).filter((u) => u !== null)).size > 1;
  return choices.map((c) => {
    const rule = nameOfOption(c.id);
    const text = textOf(rules, c.id);
    const user = userOf(c);
    return {
      optionId: c.id, name: spell || text !== null ? rule : c.label, cost: spell ? split(c.label).cost : null, range: c.range ?? null, text,
      user: several && user !== null ? name(user) : null, key: numbered.find((n) => n.optionId === c.id)?.key ?? 0, pieces: c.pieces,
      expands: spell || text !== null,
    };
  });
}
