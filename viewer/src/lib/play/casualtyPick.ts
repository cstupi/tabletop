// viewer/src/lib/play/casualtyPick.ts
// client/src/Core/CasualtyPick.cs: the remove-casualties pick (in-game UX spec → Casualties). A click adds one wound to an offered model up
// to its wounds left, and on a model that can take no more puts it back; a right-click takes one away; Clear empties the pick; Auto fills
// the rest in the Ask's order. Required is the lesser of the amount and what the models it may use can take, so a pick whose wounds
// outnumber the models still completes. A model takes wounds only once every picked model is full (p.15). Under the Ask's maxTargets of one, a click on another model moves the pick there. The answer is
// Allocated, summing to the amount, any surplus on the last model counted for the server to carry over (p.8).
// A pooled card (Allocation.batches: a whole shooting's or strike's wounds) counts picks: the models' counts, in the order first picked, take the
// batches' picks in order, Deadly first; a Deadly(X) pick lays X of a model's wounds left (at least one, the excess lost), an ordinary one lays one,
// and a model is full when its wounds left are laid (laid). Removing a pick lays the rest again.

import type { Allocated, Allocation, Ask } from '../protocol/wire.generated';
import type { Projection } from '../live/apply';

export class CasualtyPick {
  readonly #legal: Allocation;
  readonly #woundsLeft: ReadonlyMap<string, number>;
  readonly #counts = new Map<string, number>();
  readonly #total: number | null;

  /** `total`: the wounds the Ask's frame started with (`totalOf`), when the Ask asks for what an earlier segment left of them. */
  constructor(legal: Allocation, woundsLeft: ReadonlyMap<string, number>, total: number | null = null) {
    this.#legal = legal;
    this.#woundsLeft = woundsLeft;
    this.#total = total;
  }

  /** The wounds the Ask's deal-wounds frame started with (`wounds_total`, which the server writes on each segment it completed); null on its
   *  first segment, which asks for them all. */
  static totalOf(p: Projection, ask: Ask): number | null {
    const frame = p.stack.find((f) => f.id === ask.frameId);
    const step = frame === undefined ? undefined : [...frame.steps].reverse().find((s) => s.values?.['wounds_total'] !== undefined);
    return step?.values?.['wounds_total'] ?? null;
  }

  /** `1 of 2 wounds assigned`: the frame's wounds an earlier segment already placed, so the card agrees with the block's count; null when none. */
  get assigned(): string | null {
    const t = this.#total;
    return t !== null && t > this.#legal.amount ? `${t - this.#legal.amount} of ${t} wounds assigned` : null;
  }

  get counts(): ReadonlyMap<string, number> { return this.#counts; }
  get chosen(): number { let n = 0; for (const v of this.#counts.values()) n += v; return n; }
  get complete(): boolean { return this.chosen === this.required; }

  /** The wounds the pick lays on the model: its count, or on a pooled card what its picks lay. */
  laid(modelId: string): number {
    return this.#legal.batches == null ? (this.#counts.get(modelId) ?? 0) : (this.#lay(this.#counts).laid.get(modelId) ?? 0);
  }

  /** Each pick's wounds, in order: the batches' multipliers, Deadly first. */
  #picks(): number[] {
    return (this.#legal.batches ?? []).flatMap((b) => Array.from({ length: b.amount }, () => Math.max(1, b.multiplier)));
  }

  /** The counts laid in their order over the picks: each model's wounds and the picks it took (a count past a full model takes none). */
  #lay(counts: ReadonlyMap<string, number>): { laid: Map<string, number>; placed: Map<string, number> } {
    const picks = this.#picks();
    let next = 0;
    const laid = new Map<string, number>();
    const placed = new Map<string, number>();
    for (const [m, n] of counts)
      for (let i = 0; i < n && next < picks.length; i++) {
        const room = this.#capacity(m) - (laid.get(m) ?? 0);
        if (room <= 0) break;
        laid.set(m, (laid.get(m) ?? 0) + Math.min(room, picks[next++]!));
        placed.set(m, (placed.get(m) ?? 0) + 1);
      }
    return { laid, placed };
  }

  #room(modelId: string): number { return this.#capacity(modelId) - this.laid(modelId); }

  /** The models it may still use: all of them, or under maxTargets the ones counted once that many are, else the roomiest. */
  get required(): number {
    if (this.#legal.batches != null) {
      const copy = new CasualtyPick(this.#legal, this.#woundsLeft, this.#total);
      for (const [m, n] of this.#counts) copy.#counts.set(m, n);
      copy.#fillPooled();
      return copy.chosen;
    }
    let targets = [...new Set(this.#legal.targets)];
    const most = this.#legal.maxTargets;
    if (most !== undefined && most !== null && most < targets.length)
      targets = this.#counts.size >= most ? [...this.#counts.keys()] : [...targets].sort((a, b) => this.#capacity(b) - this.#capacity(a)).slice(0, most);
    return Math.min(this.#legal.amount, targets.reduce((n, m) => n + this.#capacity(m), 0));
  }

  /** Every offered model takes one wound: the pick is which models are removed. */
  get oneEach(): boolean { return this.#legal.targets.every((m) => this.#capacity(m) <= 1); }

  get title(): string {
    if (this.oneEach) return `Remove ${this.required} ${this.required === 1 ? 'model' : 'models'}`;
    const batches = this.#legal.batches;
    if (batches != null)
      return 'Assign ' + batches.filter((b) => b.amount > 0).map((b) => `${b.amount} ${b.multiplier > 1 ? `${b.label} ` : ''}${b.amount === 1 ? 'wound' : 'wounds'}`).join(', then ');
    return `Assign ${this.#legal.amount} ${this.#legal.amount === 1 ? 'wound' : 'wounds'}${this.#legal.maxTargets === 1 ? ' to one model' : [...new Set(this.#legal.targets)].filter((m) => this.#capacity(m) > 1).length > 1 ? ', one model at a time' : ''}`;
  }

  get status(): string { return `${this.chosen} of ${this.required} chosen`; }

  /** Wounds left; a model the facts do not name takes one. */
  #capacity(modelId: string): number { return Math.max(0, this.#woundsLeft.get(modelId) ?? 1); }

  add(modelId: string): void {
    if (!this.#legal.targets.includes(modelId)) return;
    if (this.#legal.batches != null) {
      if (this.chosen >= this.#legal.amount || this.#room(modelId) <= 0) return;
      // p.15: a new model waits for every picked one to be full.
      if (!this.#counts.has(modelId) && [...this.#counts.keys()].some((m) => this.#room(m) > 0)) return;
      this.#counts.set(modelId, (this.#counts.get(modelId) ?? 0) + 1);
      return;
    }
    const most = this.#legal.maxTargets;
    if (!this.#counts.has(modelId) && most !== undefined && most !== null && this.#counts.size >= most) {
      if (most !== 1) return;
      this.#counts.clear();                                                // one model at a time: the click moves the pick
    }
    if (this.chosen >= this.required || (this.#counts.get(modelId) ?? 0) >= this.#capacity(modelId)) return;
    // p.15: a Tough model takes wounds until it is killed before the next takes any, so a new model waits for every picked one to be full.
    if (!this.#counts.has(modelId) && [...this.#counts].some(([m, n]) => n < this.#capacity(m))) return;
    this.#counts.set(modelId, (this.#counts.get(modelId) ?? 0) + 1);
  }

  /** A left click: a picked model that can take no more (its wounds left, or the pick full) is put back, anything else is add. */
  click(modelId: string): void {
    const pooled = this.#legal.batches != null;
    if (pooled && this.#counts.has(modelId) && (this.chosen >= this.required || this.#room(modelId) <= 0)) { this.#counts.delete(modelId); this.#relay(); }
    else if (!pooled && this.#counts.has(modelId) && (this.chosen >= this.required || this.#counts.get(modelId)! >= this.#capacity(modelId))) this.#counts.delete(modelId);
    else this.add(modelId);
  }

  /** A pooled card after a pick is taken away: the counts laid again, each cut to the picks it still takes. */
  #relay(): void {
    if (this.#legal.batches == null) return;
    const placed = this.#lay(this.#counts).placed;
    for (const m of [...this.#counts.keys()]) {
      const n = placed.get(m) ?? 0;
      if (n > 0) this.#counts.set(m, n); else this.#counts.delete(m);
    }
  }

  #fillPooled(): void {
    for (const m of this.#legal.targets)
      while (this.chosen < this.#legal.amount && this.#room(m) > 0 && (this.#counts.has(m) || ![...this.#counts.keys()].some((x) => this.#room(x) > 0)))
        this.#counts.set(m, (this.#counts.get(m) ?? 0) + 1);
  }

  remove(modelId: string): void {
    const n = this.#counts.get(modelId);
    if (n === undefined) return;
    if (n <= 1) this.#counts.delete(modelId); else this.#counts.set(modelId, n - 1);
    this.#relay();
  }

  clear(): void { this.#counts.clear(); }

  auto(): void {
    if (this.#legal.batches != null) { this.#fillPooled(); return; }
    const most = this.#legal.maxTargets;
    for (const m of this.#legal.targets) {
      if (!this.#counts.has(m) && most !== undefined && most !== null && this.#counts.size >= most) continue;
      while (this.chosen < this.required && (this.#counts.get(m) ?? 0) < this.#capacity(m)) this.add(m);
    }
  }

  answer(): Allocated | null {
    if (!this.complete) return null;
    const counts = new Map(this.#counts);
    const keys = [...this.#counts.keys()];
    const last = keys.length > 0 ? keys[keys.length - 1]! : this.#legal.targets[this.#legal.targets.length - 1];
    if (this.#legal.amount > this.chosen && last !== undefined) counts.set(last, (counts.get(last) ?? 0) + this.#legal.amount - this.chosen);
    return { kind: 'allocated', counts: Object.fromEntries(counts) };
  }
}
