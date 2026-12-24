import { readdirSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { NO_MODIFIERS } from '../src/lib/board/interaction';
import { intentOf, keyTaken, textFocused } from '../src/lib/play/keys';

const ctrl = { ...NO_MODIFIERS, ctrl: true };

describe('Hotkeys', () => {
  it('digits are options', () => {
    for (let i = 1; i <= 9; i++) expect(intentOf(String(i), NO_MODIFIERS)).toEqual({ kind: 'option', key: i });
    expect(intentOf('0', NO_MODIFIERS)).toEqual({ kind: 'option', key: 10 });
  });

  it('Enter, Escape, Q, E, C map', () => {
    expect(intentOf('Enter', NO_MODIFIERS)).toEqual({ kind: 'confirm' });
    expect(intentOf('Escape', NO_MODIFIERS)).toEqual({ kind: 'cancel' });
    expect(intentOf('q', NO_MODIFIERS)).toEqual({ kind: 'turnLeft' });
    expect(intentOf('E', { ...NO_MODIFIERS, shift: true })).toEqual({ kind: 'turnRight' });
    expect(intentOf('c', NO_MODIFIERS)).toEqual({ kind: 'stopHere' });
    expect(intentOf('Shift', NO_MODIFIERS)).toEqual({ kind: 'singleModel' });
    expect(intentOf('l', NO_MODIFIERS)).toEqual({ kind: 'sight' });
    expect(intentOf('g', NO_MODIFIERS)).toEqual({ kind: 'toggleLog' });
    expect(intentOf('v', NO_MODIFIERS)).toEqual({ kind: 'toggleRangeRings' });
    expect(intentOf('t', NO_MODIFIERS)).toEqual({ kind: 'toggleAllThreats' });
    expect(intentOf('Delete', NO_MODIFIERS)).toEqual({ kind: 'remove' });
    expect(intentOf('Backspace', NO_MODIFIERS)).toEqual({ kind: 'remove' });
    expect(intentOf('z', NO_MODIFIERS)).toBeNull();
    expect(intentOf('/', NO_MODIFIERS)).toBeNull();
  });

  it('Ctrl+Z is undo and other Ctrl chords are nothing', () => {
    expect(intentOf('z', ctrl)).toEqual({ kind: 'undo' });
    expect(intentOf('Z', ctrl)).toEqual({ kind: 'undo' });
    expect(intentOf('g', ctrl)).toBeNull();
    expect(intentOf('1', ctrl)).toBeNull();
    expect(intentOf('Delete', ctrl)).toBeNull();
    expect(intentOf('s', ctrl)).toBeNull();
  });

  it('a key in a text field is no hotkey', () => {
    expect(textFocused({ tagName: 'INPUT' } as never)).toBe(true);
    expect(textFocused({ tagName: 'textarea' } as never)).toBe(true);
    expect(textFocused({ tagName: 'SELECT' } as never)).toBe(true);
    expect(textFocused({ tagName: 'DIV', isContentEditable: true } as never)).toBe(true);
    expect(textFocused({ tagName: 'CANVAS' } as never)).toBe(false);
    expect(textFocused({ tagName: 'BUTTON' } as never)).toBe(false);
    expect(textFocused(null)).toBe(false);
  });

  // Stand-ins for elements: keyTaken reads the tag, the attributes and the parent.
  const el = (tagName: string, attributes: Record<string, string> = {}, parentElement: unknown = null): EventTarget =>
    ({ tagName, parentElement, getAttribute: (name: string) => attributes[name] ?? null }) as never;
  const KEYS = ['1', 'z', 'l', 'Enter', ' ', 'Escape', 'Delete'];
  const taken = (target: EventTarget | null, open = false): string[] => KEYS.filter((key) => keyTaken(key, target, open));

  it('with nothing open and the table focused every key is the game\'s', () => {
    expect(taken(null)).toEqual([]);
    expect(taken({} as never)).toEqual([]);                          // the document or the window
    expect(taken(el('CANVAS', {}, el('DIV', {}, el('BODY'))))).toEqual([]);
  });

  it('a text field and an open dialog or menu take every key', () => {
    expect(taken(el('INPUT'))).toEqual(KEYS);
    expect(taken(el('BODY'), true)).toEqual(KEYS);
    expect(taken(el('BUTTON'), true)).toEqual(KEYS);
    expect(taken(null, true)).toEqual(KEYS);
  });

  it('a focused button, link or menu item takes Enter and Space', () => {
    expect(taken(el('BUTTON'))).toEqual(['Enter', ' ']);
    expect(taken(el('A', { href: '#/games' }))).toEqual(['Enter', ' ']);
    expect(taken(el('LI', { role: 'menuitem' }))).toEqual(['Enter', ' ']);
    expect(taken(el('SPAN', {}, el('svg', {}, el('button'))))).toEqual(['Enter', ' ']);
    expect(taken(el('A'))).toEqual([]);                              // no href: not a link
    expect(taken(el('LI', { role: 'option' }))).toEqual([]);
  });

  it('every window key listener of the play page asks keyTaken', () => {
    const listeners = readdirSync('src/lib/play').filter((f) => f.endsWith('.svelte') && f !== 'PieceMenu.svelte')   // the menu's own Escape
      .map((f) => ({ f, text: readFileSync(`src/lib/play/${f}`, 'utf8') }))
      .filter(({ text }) => /<svelte:window[^\n]*onkeydown/.test(text));
    expect(listeners.map((l) => l.f).sort()).toEqual(['InfoColumn.svelte', 'PlayPage.svelte', 'Roster.svelte']);
    for (const { f, text } of listeners) expect(text, f).toMatch(/function onKeydown[\s\S]{0,400}keyTaken\(e\.key, e\.target, /);
  });
});
