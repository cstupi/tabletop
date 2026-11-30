import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { Auth } from '../src/lib/shell/auth';
import { checkSession, type SessionCheck } from '../src/lib/shell/sessionCheck';

/** An Auth whose jwt() answers from a script: an Error fails that call, a string signs in. */
function auth(answers: (string | Error)[]): Auth & { calls: number } {
  let access: Auth['access'] = 'checking';
  const a = {
    calls: 0,
    get access() { return access; },
    jwt: async () => {
      const next = answers[a.calls++] ?? new Error('no answer');
      if (next instanceof Error) throw next;
      access = 'player';
      return next;
    },
    account: async () => ({ id: 'a', name: 'Ann' }),
  };
  return a;
}

beforeEach(() => { vi.useFakeTimers(); });
afterEach(() => { vi.useRealTimers(); });

describe('checkSession', () => {
  it('signed in at once: one call, no error', async () => {
    const a = auth(['jwt']);
    const seen: SessionCheck[] = [];
    checkSession(a, (s) => seen.push(s));
    await vi.advanceTimersByTimeAsync(0);
    expect(seen.at(-1)).toEqual({ access: 'player', error: null });
    expect(a.calls).toBe(1);
  });

  it('a failed refresh shows its error and tries again after 1, 2 and 5 s until it answers', async () => {
    const a = auth([new Error('502'), new Error('502'), new Error('503'), 'jwt']);
    const seen: SessionCheck[] = [];
    checkSession(a, (s) => seen.push(s));
    await vi.advanceTimersByTimeAsync(0);
    expect(seen.at(-1)).toEqual({ access: 'checking', error: '502' });
    await vi.advanceTimersByTimeAsync(999);
    expect(a.calls).toBe(1);
    await vi.advanceTimersByTimeAsync(1);
    expect(a.calls).toBe(2);
    await vi.advanceTimersByTimeAsync(2000);
    expect(a.calls).toBe(3);
    expect(seen.at(-1)).toEqual({ access: 'checking', error: '503' });
    await vi.advanceTimersByTimeAsync(5000);
    expect(a.calls).toBe(4);
    expect(seen.at(-1)).toEqual({ access: 'player', error: null });
    await vi.advanceTimersByTimeAsync(60_000);
    expect(a.calls).toBe(4);
  });

  it('retry() tries at once and the waiting retry is dropped', async () => {
    const a = auth([new Error('502'), 'jwt']);
    const seen: SessionCheck[] = [];
    const check = checkSession(a, (s) => seen.push(s));
    await vi.advanceTimersByTimeAsync(0);
    check.retry();
    await vi.advanceTimersByTimeAsync(0);
    expect(seen.at(-1)).toEqual({ access: 'player', error: null });
    await vi.advanceTimersByTimeAsync(10_000);
    expect(a.calls).toBe(2);
  });

  it('stop() ends the retries', async () => {
    const a = auth([new Error('502'), 'jwt']);
    const check = checkSession(a, () => {});
    await vi.advanceTimersByTimeAsync(0);
    check.stop();
    await vi.advanceTimersByTimeAsync(10_000);
    expect(a.calls).toBe(1);
  });

  it('signed out ends the check without a retry', async () => {
    let access: Auth['access'] = 'checking';
    let calls = 0;
    const out: Auth = { get access() { return access; }, jwt: async () => { calls++; access = 'signed-out'; throw new Error('signed out of Tabletop'); }, account: async () => ({ id: '', name: '' }) };
    const seen: SessionCheck[] = [];
    checkSession(out, (s) => seen.push(s));
    await vi.advanceTimersByTimeAsync(10_000);
    expect(seen.at(-1)).toEqual({ access: 'signed-out', error: null });
    expect(calls).toBe(1);
  });
});
