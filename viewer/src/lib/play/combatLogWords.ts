// viewer/src/lib/play/combatLogWords.ts
// client/src/Core/CombatLog.Words.cs: the combat log's headers and change words (combat-log spec → The log).

import type {
  AskAnswer, GameEvent, ModelsMoved, SequenceStarted, StateChange, StepCompleted, Team,
} from '../protocol/wire.generated';
import type { ActivationBlock } from './combatLog';
import { OPENING, declares } from './headerView';
import { describe, roundChange } from './logText';
import { Names } from './names';
import { type LogEntry, RollWords, capital, isTest } from './rollEntry';
import { shownCondition } from './rosterReserve';
import { nameOfOption, split } from './spellText';

/**
 * What a step did to the table: models wounded, models removed (wounded to the shelf), a unit that left the table unwounded fled,
 * each condition set or cleared (a unit other than actor, or a model's unit, named first), each grant (`{unit} gets {entry}`).
 * Outside an action a deployment and an objective's control also read, in LogText's words.
 */
export function changeLines(changes: readonly StateChange[], n: Names, outside: boolean, actor: string | null, before: ((model: string) => number) | null = null): string[] {
  return changeEntries(changes, n, outside, actor, before).map((x) => x.text);
}

/** CombatLog.ChangeEntries: changeLines with what the detailed log draws for each: a wounded line lists each model with the wounds the step
 * put on it, a removed line each model removed; any other line draws as it reads. before: a model's wounds ahead of the step (WoundsBefore);
 * a model the step left at those wounds is not wounded, and one it left with fewer is restored (back from the shelf) or healed. A condition names its unit unless it is actor's (null: always). */
export function changeEntries(
  changes: readonly StateChange[], n: Names, outside: boolean, actor: string | null, before: ((model: string) => number) | null = null,
  left: ((unit: string) => { left: number; of: number } | null) | null = null,
): { text: string; worked: readonly string[] | null }[] {
  const entries: { text: string; worked: readonly string[] | null }[] = [];
  const moves = changes.filter((c): c is ModelsMoved => c.kind === 'models_moved').flatMap((m) => m.moves);
  const shelved = new Set(moves.filter((m) => m.to.kind === 'shelf').map((m) => m.modelId));
  const woundedIds = new Set(changes.flatMap((c) => (c.kind === 'wounds_set' ? [c.modelId] : [])));
  const lastWounds = new Map<string, number>();
  for (const c of changes) if (c.kind === 'wounds_set') lastWounds.set(c.modelId, c.wounds);
  const returned = new Set(moves.filter((m) => m.from.kind === 'shelf' && m.to.kind === 'table').map((m) => m.modelId));
  const healed = ([m, w]: readonly [string, number]): number => (before?.(m) ?? 0) - w;
  const changed = [...lastWounds].filter((x) => !shelved.has(x[0]) && (before === null || healed(x) !== 0));
  const woundedNow = changed.filter((x) => healed(x) <= 0);
  const healedNow = changed.filter((x) => healed(x) > 0);
  // A line per unit: `{unit}: 2 models wounded`, `{unit}: 3 models removed · 7 of 10 left` (the count where left gives it); a model of no known unit reads without one.
  const of = (unit: string | null): string => (unit !== null ? `${n.unit(unit)}: ` : '');
  const byUnit = <T>(items: readonly T[], model: (x: T) => string): [string | null, T[]][] => {
    const groups = new Map<string | null, T[]>();
    for (const x of items) { const u = n.unitOfModel(model(x)); if (!groups.has(u)) groups.set(u, []); groups.get(u)!.push(x); }
    return [...groups];
  };
  for (const [unit, group] of byUnit(woundedNow, ([m]) => m))
    entries.push({
      text: `${of(unit)}${RollWords.plural(group.length, 'model')} wounded`,
      worked: group.map(([m, w]) => `${n.model(m)} · ${RollWords.plural(w - (before?.(m) ?? 0), 'wound')}`),
    });
  for (const [unit, group] of byUnit([...lastWounds.keys()].filter((m) => shelved.has(m)), (m) => m)) {
    const l = unit !== null ? left?.(unit) ?? null : null;
    entries.push({
      text: `${unit !== null ? `${n.unit(unit)} lose ${RollWords.plural(group.length, 'model')}` : `${RollWords.plural(group.length, 'model')} removed`}${l !== null ? ` · ${l.left} of ${l.of} left` : ''}`,
      worked: group.map((m) => `${n.model(m)} · removed`),
    });
  }
  for (const [unit, group] of byUnit(healedNow.filter(([m]) => returned.has(m)), ([m]) => m))
    entries.push({ text: `${of(unit)}${RollWords.plural(group.length, 'model')} restored`, worked: group.map(([m]) => `${n.model(m)} · restored`) });
  for (const [unit, group] of byUnit(healedNow.filter(([m]) => !returned.has(m)), ([m]) => m))
    entries.push({
      text: `${of(unit)}${RollWords.plural(group.reduce((sum, x) => sum + healed(x), 0), 'wound')} healed`,
      worked: group.map((x) => `${n.model(x[0])} · ${RollWords.plural(healed(x), 'wound')} healed`),
    });
  for (const text of otherLines(changes, n, outside, actor, shelved, woundedIds)) entries.push({ text, worked: null });
  return entries;
}

/** CombatLog.Standing: how many of a unit's models are left after each event that takes one of them to the shelf, read ahead of the build
 * in log order: its models less those that have left the table or a transport for the shelf and not come back; an undo drops what moved after its seq. */
export class Standing {
  readonly #after = new Map<string, { left: number; of: number }>();

  after(seq: number, unit: string): { left: number; of: number } | null { return this.#after.get(`${seq}|${unit}`) ?? null; }

  static of(log: readonly GameEvent[], n: Names): Standing {
    const s = new Standing();
    let history: { seq: number; model: string; gone: boolean }[] = [];
    const gone = new Set<string>(); const sizes = new Map<string, number>();
    const apply = (model: string, left: boolean): void => { if (left) gone.add(model); else gone.delete(model); };
    for (const e of log) {
      const p = e.payload;
      if (p.kind === 'undone') {
        history = history.filter((h) => h.seq <= p.toSeq);
        gone.clear();
        for (const h of history) apply(h.model, h.gone);
      }
      const moves = p.kind === 'step_completed' ? p.changes.flatMap((c) => (c.kind === 'models_moved' ? c.moves : [])) : p.kind === 'models_moved' ? p.moves : [];
      const units = new Set<string>();
      for (const m of moves) {
        const to = m.to.kind === 'shelf';
        if ((m.from.kind === 'shelf') === to) continue;
        apply(m.modelId, to); history.push({ seq: e.seq, model: m.modelId, gone: to });
        const unit = to ? n.unitOfModel(m.modelId) : null;
        if (unit !== null) units.add(unit);
      }
      for (const unit of units) {
        let size = sizes.get(unit);
        if (size === undefined) { size = n.modelsIn(unit); sizes.set(unit, size); }
        let lost = 0;
        for (const m of gone) if (n.unitOfModel(m) === unit) lost++;
        s.#after.set(`${e.seq}|${unit}`, { left: size - lost, of: size });
      }
    }
    return s;
  }
}

/** CombatLog.WoundsBefore: each model's wounds ahead of each event that sets them, read ahead of the build in log order; an undo drops
 * what was set after its seq; 0 before any. */
export class WoundsBefore {
  readonly #before = new Map<string, number>();

  before(seq: number, model: string): number { return this.#before.get(`${seq}|${model}`) ?? 0; }

  static of(log: readonly GameEvent[]): WoundsBefore {
    const w = new WoundsBefore();
    let history: { seq: number; model: string; wounds: number }[] = [];
    let now = new Map<string, number>();
    for (const e of log) {
      const p = e.payload;
      const set = p.kind === 'step_completed' ? p.changes.flatMap((c) => (c.kind === 'wounds_set' ? [c] : [])) : p.kind === 'wounds_set' ? [p] : [];
      if (p.kind === 'undone') {
        history = history.filter((h) => h.seq <= p.toSeq);
        now = new Map();
        for (const h of history) now.set(h.model, h.wounds);
      }
      for (const x of set) { const key = `${e.seq}|${x.modelId}`; if (!w.#before.has(key)) w.#before.set(key, now.get(x.modelId) ?? 0); }
      for (const x of set) { now.set(x.modelId, x.wounds); history.push({ seq: e.seq, model: x.modelId, wounds: x.wounds }); }
    }
    return w;
  }
}

function otherLines(changes: readonly StateChange[], n: Names, outside: boolean, actor: string | null, shelved: ReadonlySet<string>, woundedIds: ReadonlySet<string>): string[] {
  const out: string[] = [];
  const fled = [...shelved].filter((m) => !woundedIds.has(m)).map((m) => n.unitOfModel(m)).filter((u): u is string => u !== null);
  for (const unit of new Set(fled)) out.push(`${n.unit(unit)} Fled!`);
  for (const c of changes) {
    if (c.kind !== 'condition_set' || !shownCondition(c.condition)) continue;   // not the bookkeeping ones: the header's "moved 2\"" already says it
    const unit = c.subject.kind === 'unit' ? c.subject.id : n.unitOfModel(c.subject.id) ?? c.subject.id;
    out.push((unit === actor ? '' : `${n.unit(unit)} · `) + capital(c.condition) + (c.present ? '' : ' cleared'));
  }
  for (const c of changes) if (c.kind === 'grant_added') out.push(`${n.unit(c.unitId)} gets ${c.grant.entryName}`);
  for (const c of changes) if (c.kind === 'objective_carried' || c.kind === 'objective_dropped') out.push(roundChange(c, n));
  if (!outside) return out;
  for (const c of changes)
    if ((c.kind === 'models_moved' && c.moves.length > 0 && c.moves[0]!.from.kind === 'shelf' && c.moves[0]!.to.kind === 'table') || c.kind === 'objective_control_set')
      out.push(change(c, n));
  return out;
}

/** LogText's words for a step's change, without the actor: the engine applied it. */
function change(c: StateChange, n: Names): string {
  const text = describe({ seq: 0, payload: c } as GameEvent, n);
  const engine = `${n.participant(null)} `;
  return text.startsWith(engine) ? text.slice(engine.length) : text;
}

/** One line per unit a player placed from the shelf: `{Team} · {unit} deployed`. */
export function deployed(m: ModelsMoved, n: Names): string[] {
  const units = [...new Set(m.moves.map((x) => n.unitOfModel(x.modelId) ?? x.modelId))];
  return units.map((u) => {
    const t = n.teamOfUnit(u);
    return [t !== null ? n.team(t) : null, n.unit(u)].filter((x): x is string => x !== null).join(' · ') + ' deployed';
  });
}

type Dead = { event: GameEvent; dead: boolean };

/**
 * What later steps settle about a roll, read ahead of the build. A judged single die (isTest) takes the change words of its frame's
 * later steps up to the frame's finish or the next step with a roll (those steps draw no change line: absorbed). A roll-off record's
 * dice belong, in ordinal order, to the teams whose faces so far (live amendments applied) equal another team's, every team for the
 * first record; the record after which no team is tied (else the step's last) takes winner_ordinal.
 */
export class Aftermath {
  readonly #words = new Map<string, string[]>();
  readonly labels = new Map<string, readonly string[]>();
  readonly absorbed = new Set<number>();

  consequence(roll: string): string | null {
    const w = this.#words.get(roll);
    return w !== undefined && w.length > 0 ? w.join(', ') : null;
  }

  static of(
    log: readonly GameEvent[], frames: ReadonlyMap<string, SequenceStarted>, isDead: (e: GameEvent) => boolean, n: Names,
    amendments: ReadonlyMap<string, readonly Dead[]>, wounds: WoundsBefore,
  ): Aftermath {
    const a = new Aftermath();
    const test = new Map<string, { roll: string; dead: boolean }>();
    const rollOff = new Map<string, { roll: string; dead: boolean }>();
    const teams = n.teams;
    for (const e of log) {
      const dead = isDead(e);
      const p = e.payload;
      switch (p.kind) {
        case 'sequence_started': test.delete(p.frameId); rollOff.delete(p.frameId); break;
        case 'sequence_finished': case 'sequence_abandoned': {
          const t = test.get(p.frameId);
          if (t !== undefined && t.dead === dead) test.delete(p.frameId);
          break;
        }
        case 'step_completed': {
          const started = frames.get(p.frameId);
          const pending = test.get(p.frameId);
          if (p.rolls.length > 0) test.delete(p.frameId);   // a later roll's changes are its own
          else if (pending !== undefined && pending.dead === dead) {
            const words = changeLines(p.changes, n, false, started?.context.actorUnitId ?? null, (m) => wounds.before(e.seq, m));
            if (words.length > 0) { a.#words.get(pending.roll)!.push(...words); a.absorbed.add(e.seq); }
          }
          for (const r of p.rolls.filter((x) => isTest(x, started?.sequence ?? null))) { test.set(p.frameId, { roll: r.id, dead }); a.#words.set(r.id, []); }
          const offs = p.rolls.filter((r) => r.roll === 'roll-off');
          if (offs.length > 0) rollOff.set(p.frameId, { roll: a.#rollOff(offs, teams, n, amendments), dead });
          const k = p.values?.['winner_ordinal'];
          const won = rollOff.get(p.frameId);
          const winner = k === undefined ? undefined : teams.find((x) => x.ordinal === k);
          if (k !== undefined && won !== undefined && won.dead === dead && winner !== undefined) a.#words.set(won.roll, [`${n.team(winner.id)} wins`]);
          break;
        }
      }
    }
    return a;
  }

  /** Labels one roll-off step's records by the teams tied before each; the record the winner goes on. */
  #rollOff(records: readonly StepCompleted['rolls'][number][], teams: readonly Team[], n: Names, amendments: ReadonlyMap<string, readonly Dead[]>): string {
    const keys = new Map<string, number[]>(teams.map((t) => [t.id, []]));
    const same = (x: number[], y: number[]) => x.length === y.length && x.every((v, i) => v === y[i]);
    const tiedNow = (): Team[] => teams.filter((t) => teams.some((o) => o.id !== t.id && same(keys.get(o.id)!, keys.get(t.id)!)));
    let settled: string | null = null;
    for (const r of records) {
      const tied = tiedNow();
      const faces = r.dice.map((d) => d.raw);
      for (const x of (amendments.get(r.id) ?? []).filter((y) => !y.dead)) {
        const p = x.event.payload;
        if (p.kind !== 'dice_rerolled' && p.kind !== 'dice_edited') continue;
        for (const d of p.replaced) if (d.index >= 0 && d.index < faces.length) faces[d.index] = d.new.raw;
      }
      this.labels.set(r.id, faces.length === tied.length ? tied.map((t) => n.team(t.id)) : []);
      for (let i = 0; i < Math.min(tied.length, faces.length); i++) keys.get(tied[i]!.id)!.push(faces[i]!);
      if (settled === null && tied.length > 0 && tiedNow().length === 0) settled = r.id;
    }
    return settled ?? records[records.length - 1]!.id;
  }
}

/** The inner sequences whose targets are the action's: a placement's (Spawn, Split) is the unit it places, not a target. */
const ATTACK_SEQUENCES = new Set(['shooting', 'attack-sequence', 'melee', 'charge']);

/** An open block: its entries and chain so far, and what its header gathers from the events seen while it is open. A live block reads
 * only live events; an undone one reads all of its own. */
export class Draft {
  readonly #s: SequenceStarted;
  readonly #startDead: boolean;
  readonly #nested: boolean;
  readonly #n: Names;
  readonly #round: number;
  /** The action, and the frame whose picks are its targets: of an activation opened before its action is picked, the declared one's. */
  #word: string;
  #frame: string;
  readonly #targets: string[] = [];
  readonly #labels = new Map<string, string>();
  readonly #moved = new Map<string, number>();
  /** By rule, in the order first taken: each model's jumps by it. */
  readonly #jumped = new Map<string, Map<string, number>>();
  #verb: string | null = null;
  #chosen: string | null = null;

  readonly start: GameEvent;
  readonly entries: LogEntry[] = [];
  readonly chain: string[] = [];

  /** word: the action, or `Cast` for a nested casting frame, whose own targets are not its header's. */
  constructor(start: GameEvent, s: SequenceStarted, startDead: boolean, n: Names, round: number, word: string, nested = false) {
    this.start = start; this.#s = s; this.#startDead = startDead; this.#n = n; this.#round = round; this.#word = word; this.#nested = nested; this.#frame = s.frameId;
    if (!nested) this.#target(s.context.targetUnitIds);
  }

  get actor(): string | null { return this.#s.context.actorUnitId ?? null; }

  /** A casting block's spell once picked, by its label's name (`Hex`), else null. */
  get spell(): string | null {
    if (!this.#nested || this.#chosen === null) return null;
    const label = this.#labels.get(this.#chosen);
    return label !== undefined ? split(label).name : nameOfOption(this.#chosen);
  }

  /** `R{round} · {Team} · {Unit} · {Action}`: the header before its targets and move, what an undo into it names. */
  get baseHeader(): string {
    const a = this.actor;
    const t = a !== null ? this.#n.teamOfUnit(a) : null;
    return [`R${this.#round}`, t !== null ? this.#n.team(t) : null, a !== null ? this.#n.unit(a) : null, this.#word]
      .filter((x): x is string => x !== null).join(' · ');
  }

  see(e: GameEvent, dead: boolean): void {
    if (dead && !this.#startDead) return;
    const p = e.payload;
    if (!this.#nested && this.#word === OPENING && p.kind === 'sequence_started' && declares(p.sequence, p.context, this.actor)) {
      this.#word = p.context.action!; this.#frame = p.frameId;
    }
    switch (p.kind) {
      case 'sequence_started':
        if (p.frameId !== this.#s.frameId && (this.#nested || ((p.context.actorUnitId ?? null) === this.actor && ATTACK_SEQUENCES.has(p.sequence)))) {
          this.#target(p.context.targetUnitIds);
          if (!this.#nested && p.sequence === 'shooting') this.#verb ??= 'shoots';   // the server pushes `shooting` with no targets; its children carry them
        }
        break;
      case 'step_completed': {
        const answer: AskAnswer | undefined = p.answer;
        if (p.frameId === this.#frame && answer?.kind === 'selected_pieces') this.#target(answer.pieceIds);
        if (this.#nested && p.frameId === this.#s.frameId && answer?.kind === 'chosen') this.#chosen = answer.optionId;
        if (!this.#nested) this.#moves(p.changes);
        break;
      }
      case 'ask_opened':
        if (this.#nested && p.ask.legal.kind === 'options' && p.ask.frameId === this.#s.frameId)
          for (const choice of p.ask.legal.choices) this.#labels.set(choice.id, choice.label);
        break;
    }
  }

  #target(ids: readonly string[]): void {
    for (const id of ids) if (!this.#targets.includes(id)) this.#targets.push(id);
  }

  /** Each model's table-to-table distance, summed over the block's moves, what a rule placed it (a jump) apart from what it walked. */
  #moves(changes: readonly StateChange[]): void {
    for (const c of changes) {
      if (c.kind !== 'models_moved') continue;
      let into = c.rule === undefined ? this.#moved : this.#jumped.get(c.rule);
      if (into === undefined) this.#jumped.set(c.rule!, into = new Map());
      for (const m of c.moves)
        if (m.from.kind === 'table' && m.to.kind === 'table') {
          const a = m.from.placement.position, b = m.to.placement.position;
          into.set(m.modelId, (into.get(m.modelId) ?? 0) + Math.hypot(b.x - a.x, b.y - a.y));
        }
    }
  }

  /** The farthest any of the actor's models went, to 0.5", as ` · {words} 6"`; nothing for none. */
  #farthest(words: string, by: ReadonlyMap<string, number>): string {
    const actor = this.actor;
    let farthest = 0;
    for (const [model, d] of by) if (actor === null || this.#n.unitOfModel(model) === actor) farthest = Math.max(farthest, d);
    const inches = Math.round(farthest * 2) / 2;
    return inches > 0 ? ` · ${words} ${inches}"` : '';
  }

  /** The header with its targets and the farthest any of the actor's models moved, to 0.5", then the same of each rule's jump, never added to it; brief:
   *  without the round and team. */
  #header(brief = false): string {
    const n = this.#n;
    const targets = this.#targets.length === 0 ? '' : ` → ${this.#verb !== null ? this.#verb + ' ' : ''}${this.#targets.map((t) => n.piece(t)).join(', ')}`;
    if (this.#nested) {
      const label = this.#chosen === null ? undefined : this.#labels.get(this.#chosen);
      return `${this.#word}${label !== undefined ? ' ' + label : ''}${targets}`;
    }
    const actor = this.actor;
    const head = brief ? [actor !== null ? n.unit(actor) : null, this.#word].filter((x): x is string => x !== null).join(' · ') : this.baseHeader;
    return head + targets + this.#farthest('moved', this.#moved) + [...this.#jumped].map(([rule, by]) => this.#farthest(rule, by)).join('');
  }

  close(undone: boolean): ActivationBlock {
    const label = this.#nested && this.#chosen !== null ? this.#labels.get(this.#chosen) : undefined;
    return {
      type: 'block', seq: this.start.seq, event: this.start, undone, header: this.#header(), actor: this.actor, targets: [...this.#targets],
      entries: this.entries, chainParts: this.chain, nested: this.#nested,
      spell: this.#nested && this.#chosen !== null ? nameOfOption(this.#chosen) : null,
      spellCost: label !== undefined ? split(label).cost : null,
      summary: this.#nested ? null : this.#header(true),
    };
  }
}
