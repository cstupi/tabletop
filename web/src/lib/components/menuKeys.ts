/** Where a key moves the focus among a menu's `count` enabled choices from `at` (-1: none focused yet): Down and Up step and wrap, Home and
 *  End go to the ends. Null for any other key, or a menu with no choice. */
export function menuStep(at: number, count: number, key: string): number | null {
  if (count === 0) return null;
  switch (key) {
    case 'ArrowDown': return at < 0 ? 0 : (at + 1) % count;
    case 'ArrowUp': return at < 0 ? count - 1 : (at - 1 + count) % count;
    case 'Home': return 0;
    case 'End': return count - 1;
    default: return null;
  }
}
