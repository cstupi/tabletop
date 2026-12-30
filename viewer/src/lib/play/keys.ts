// viewer/src/lib/play/keys.ts
// Hotkeys.Of (client/src/Core/Hotkeys.cs), the keys the browser binds: digits are options (0 the tenth), Enter and Escape confirm and cancel, Q and E
// turn, PageUp and PageDown step held models between levels, C stops, Ctrl+Z undoes, G, R and V toggle the log, the roster and the range rings, T every enemy unit's threat, Shift picks models (click picks a model, drag boxes models), L is the sight check, Tab (or P) pings the board, Delete removes.
// Camera and measuring keys belong to Godot's 3D table and have no key here.

import type { Modifiers } from '../board/interaction';

export type Intent =
  | { readonly kind: 'option'; readonly key: number }
  | { readonly kind: 'confirm' | 'cancel' | 'turnLeft' | 'turnRight' | 'raise' | 'lower' | 'stopHere' | 'undo' | 'sight' | 'toggleRangeRings' | 'toggleAllThreats' | 'toggleLog' | 'toggleRoster' | 'singleModel' | 'remove' | 'ping' };

/** KeyboardEvent.key in; Ctrl+Z is undo and every other Ctrl chord is nothing. */
export function intentOf(key: string, mods: Modifiers): Intent | null {
  const k = key.length === 1 ? key.toLowerCase() : key;
  if (mods.ctrl) return k === 'z' ? { kind: 'undo' } : null;
  if (k >= '1' && k <= '9' && k.length === 1) return { kind: 'option', key: Number(k) };
  if (k === '0') return { kind: 'option', key: 10 };               // the tenth number (keyCap: 0)
  switch (k) {
    case 'Enter': return { kind: 'confirm' };
    case 'Escape': return { kind: 'cancel' };
    case 'Shift': return { kind: 'singleModel' };
    case 'l': return { kind: 'sight' };
    case 'g': return { kind: 'toggleLog' };
    case 'r': return { kind: 'toggleRoster' };
    case 'q': return { kind: 'turnLeft' };
    case 'e': return { kind: 'turnRight' };
    case 'PageUp': return { kind: 'raise' };
    case 'PageDown': return { kind: 'lower' };
    case 'c': return { kind: 'stopHere' };
    case 'v': return { kind: 'toggleRangeRings' };
    case 't': return { kind: 'toggleAllThreats' };
    case 'Tab': return mods.shift ? null : { kind: 'ping' };        // Shift+Tab stays the browser's
    case 'p': return { kind: 'ping' };
    case 'Delete': case 'Backspace': return { kind: 'remove' };
    default: return null;
  }
}

/** TableInput.TextFocused: a key typed into an input, textarea, select or contenteditable is no hotkey. */
export function textFocused(target: EventTarget | null): boolean {
  const el = target as { tagName?: string; isContentEditable?: boolean } | null;
  if (el === null || el.tagName === undefined) return false;
  return ['INPUT', 'TEXTAREA', 'SELECT'].includes(el.tagName.toUpperCase()) || el.isContentEditable === true;
}

/** A key that is not the game's: typed in a text field, pressed while a dialog or the right-click menu is open, or Enter or Space on a focused button, link or menu item. */
export function keyTaken(key: string, target: EventTarget | null, open: boolean): boolean {
  return open || textFocused(target) || ((key === 'Enter' || key === ' ') && pressable(target));
}

/** Whether the target is, or is inside, a button, a link or a menu item. */
export function pressable(target: EventTarget | null): boolean {
  for (let el = target as Element | null; el?.tagName !== undefined; el = el.parentElement) {
    const tag = el.tagName.toUpperCase();
    if (tag === 'BUTTON' || (tag === 'A' && el.getAttribute('href') !== null) || el.getAttribute('role') === 'menuitem') return true;
  }
  return false;
}

/** Whether a dialog (each opens with showModal), the right-click menu or its form is open on the page. */
export const overlayOpen = (): boolean => document.querySelector('dialog:modal, .piece-menu, .menu-dialog') !== null;

/** Enter or Escape held down: the press may have closed a dialog or the menu, so its repeats are not the game's. */
export const heldOn = (key: string, repeat: boolean): boolean => repeat && (key === 'Enter' || key === 'Escape');

/** A mouse press on a button or link takes no focus, and drops the focus of a field or button that would keep the next key from the game. An open dialog or menu keeps its own. */
export function pressWithoutFocus(e: Pick<MouseEvent, 'target' | 'preventDefault'>, focused: Element | null, open: boolean): void {
  if (!pressable(e.target)) return;
  e.preventDefault();
  if (!open && keyTaken('Enter', focused, false)) (focused as HTMLElement).blur();
}
