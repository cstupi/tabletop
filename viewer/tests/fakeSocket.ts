// viewer/tests/fakeSocket.ts — a SocketLike the test drives: opens, closes and delivers frames by hand.
import type { SocketLike } from '../src/lib/feed/liveFeed';

export class FakeSocket implements SocketLike {
  readonly sent: string[] = [];
  readonly #handlers = new Map<string, (event: never) => void>();
  closed = false;
  send(data: string) { this.sent.push(data); }
  close() { this.closed = true; }
  addEventListener(type: string, handler: (event: never) => void) { this.#handlers.set(type, handler); }
  fire(type: string, event: unknown = {}) { this.#handlers.get(type)?.(event as never); }
  deliver(message: unknown) { this.fire('message', { data: JSON.stringify(message) }); }
  frames(): Array<Record<string, unknown>> { return this.sent.map((s) => JSON.parse(s) as Record<string, unknown>); }
}
