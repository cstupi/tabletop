// viewer/src/lib/shell/sessionCheck.ts
// The shell's first session check: auth.jwt() until it answers signed in or signed out. A failure worth retrying (a 5xx, 429 or no
// answer; hostedSession) shows its error and tries again after 1, 2, 5, then every 10 s; Retry tries at once.

import type { Auth } from './auth';

export interface SessionCheck {
  readonly access: Auth['access'];
  /** The last failure's text while still checking; null otherwise. */
  readonly error: string | null;
}

const BACKOFF = [1000, 2000, 5000, 10000];

export function checkSession(
  auth: Auth, changed: (check: SessionCheck) => void, backoffMs: (attempt: number) => number = (n) => BACKOFF[Math.min(n, BACKOFF.length - 1)]!,
): { retry(): void; stop(): void } {
  let attempt = 0;
  let timer: ReturnType<typeof setTimeout> | undefined;
  let run = 0;
  let stopped = false;

  function check(): void {
    clearTimeout(timer);
    timer = undefined;
    const mine = ++run;
    auth.jwt().then(
      () => { if (mine === run && !stopped) changed({ access: auth.access, error: null }); },
      (e: unknown) => {
        if (mine !== run || stopped) return;
        if (auth.access !== 'checking') { changed({ access: auth.access, error: null }); return; }
        changed({ access: 'checking', error: e instanceof Error ? e.message : String(e) });
        timer = setTimeout(check, backoffMs(attempt++));
      },
    );
  }

  check();
  return {
    retry() { if (!stopped && auth.access === 'checking') check(); },
    stop() { stopped = true; clearTimeout(timer); },
  };
}
