// viewer/src/lib/play/logSheet.ts
// client/src/Core/LogSheet.cs and LogSheet.Detail.cs: the log as plain text, what the panel draws and what a copy holds, one entry per
// paragraph. The summary gives a block its summary header (no round or team) and a volley (a unit's attacks at the same targets, one after
// another) a ledger: a row per weapon profile, tabs before its hits, blocked and wounds (summary-log-ledger spec); the detailed log
// gives an attack 1–6 tables of its faces, each block's modifiers over its table and `H: X  W: Y`. Words come from the log's entries.

import type { RollModifier, RollRecord } from '../protocol/wire.generated';
import {
  type AttackTag, type DieView, type LogEntry, type RollEntry, RollWords, amendmentLine, capital, isTest, outcome, parseTrigger, signed, successes, sum as rollSum,
} from './rollEntry';

/** One piece of the drawn log: an entry, or an attack's rolls (entries), as lines at a depth (two spaces each). entry is what a click picks. */
export interface LogParagraph { readonly entry: LogEntry; readonly entries: readonly LogEntry[]; readonly depth: number; readonly lines: readonly string[] }

/** The lines indented two spaces per depth; an empty line stays empty. */
export const indented = (p: LogParagraph): string[] => p.lines.map((l) => (l.length === 0 ? l : ' '.repeat(p.depth * 2) + l));

export function sheetOf(entries: readonly LogEntry[], detailed: boolean): LogParagraph[] {
  const out: LogParagraph[] = [];
  add(out, entries, 0, null, detailed);
  return out;
}

/** The paragraphs as one text, a line each: what Copy puts on the clipboard. */
export const sheetText = (paragraphs: readonly LogParagraph[]): string => paragraphs.flatMap(indented).join('\n');

function add(into: LogParagraph[], entries: readonly LogEntry[], depth: number, actor: string | null, detailed: boolean): void {
  // The summary keeps an empty line after an activation, ahead of what follows it, so each activation stands apart.
  const gap = { on: false };
  const para = (e: LogEntry, group: readonly LogEntry[], lines: readonly string[]): void => {
    into.push({ entry: e, entries: group, depth, lines: detailed && lines.length > 1 ? [...lines, ''] : gap.on ? ['', ...lines] : lines });
    gap.on = false;
  };
  // The targets the block's own unit attacks: one, and its header has named it.
  const aims = new Set(entries.flatMap((x) => (x.type === 'roll' && x.inAttack !== null && x.inAttack.targets.length > 0 && actor !== null && x.inAttack.actorId === actor ? [x.inAttack.targets] : []))).size;
  const head = (t: AttackTag): string | null =>
    actor !== null && t.actorId === actor ? (aims <= 1 || t.targets.length === 0 ? null : `→ ${t.targets}`)
      : actor !== null && t.melee && t.source === null ? `${t.actor} · strike back` : who(t);
  // A condition several units of one activation take (both sides of a melee Fatigued) reads once, where the last took it: `A, B · Fatigued`.
  const shared = new Map<LogEntry, { text: string; lines: LogEntry[] } | null>();
  if (!detailed && depth > 0) {
    const byCondition = new Map<string, { line: LogEntry; unit: string }[]>();
    for (const l of entries) {
      if (l.type !== 'line' || l.undone) continue;
      const m = CONDITION_LINE.exec(l.text);
      if (m === null) continue;
      byCondition.set(m[2]!, [...(byCondition.get(m[2]!) ?? []), { line: l, unit: m[1]! }]);
    }
    for (const [condition, g] of byCondition) {
      if (g.length < 2) continue;
      for (const x of g) shared.set(x.line, null);
      shared.set(g[g.length - 1]!.line, { text: `${[...new Set(g.map((x) => x.unit))].join(', ')} · ${condition}`, lines: g.map((x) => x.line) });
    }
  }
  for (let i = 0; i < entries.length; i++) {
    const e = entries[i]!;
    gap.on = !detailed && depth === 0 && i > 0 && entries[i - 1]!.type === 'block';
    if (e.type === 'block') {
      para(e, [e], [detailed ? e.header : depth === 0 && attacks(e.entries) && !reasoned(e.entries) ? heads(e.summary ?? e.header) : e.summary ?? e.header]);
      add(into, e.entries, depth + 1, e.actor ?? actor, detailed);
    } else if (e.type === 'roll') {
      const group = run(entries, i); i += group.length - 1;
      if (!isAttack(group)) for (const x of group) para(x, [x], detailed ? rollDetail(x, actor) : test(x, actor));
      else if (detailed) para(e, group, attackDetail(group));
      else {
        // A volley: the attacks that follow of the same unit at the same targets (each weapon is an attack), and the rolls per wound of any of them.
        const volley = [...group]; const frames = new Set([e.inAttack!.frame]); const name = who(e.inAttack!);
        while (i + 1 < entries.length) {
          const next = entries[i + 1]!;
          if (next.type !== 'roll' || next.inAttack === null || next.undone !== e.undone) break;
          const more = run(entries, i + 1);
          if (!frames.has(next.inAttack.frame) && !(isAttack(more) && who(next.inAttack) === name)) break;
          frames.add(next.inAttack.frame); volley.push(...more); i += more.length;
        }
        para(e, volley, ledger(volley, head(e.inAttack!)));
      }
    } else if (shared.has(e)) {
      const w = shared.get(e) ?? null;
      if (w !== null) para(e, w.lines, [w.text]);
    } else para(e, [e], detailed && e.worked !== null ? e.worked : [!detailed && depth === 1 && i === 0 && reasoned(entries) && attacks(entries) ? heads(e.text) : e.text]);
  }
}

/** LogSheet.Test: a test its frame gives a reason for as two lines, `Looters lose melee` over `  Morale Quality 5+: rolled 3, failed → Fled!`. */
function test(r: RollEntry, actor: string | null): string[] {
  const reason = why(r.context.action ?? null);
  if (!isTest(r.record, r.sequence) || r.roller !== null || r.unit === null || reason === null) return [rollLine(r, actor)];
  return [`${r.unit} ${reason}`, '  ' + rollLine(r, r.context.actorUnitId ?? null).replace(` → ${r.unit} · `, ' → ').replace(` → ${r.unit} `, ' → ')];
}

const why = (action: string | null): string | null => (action === 'melee' ? 'lose melee' : action === 'wounds' ? 'at half strength' : null);

/** `{unit} · {Condition}`: a change line that sets a condition on a unit. */
const CONDITION_LINE = /^([^·:]+) · ([A-Z][A-Za-z ]*)$/;

/** A block, or a block in it, holds an attack: its summary header carries the column heads, or the computer's reason under it. */
const attacks = (entries: readonly LogEntry[]): boolean =>
  entries.some((e) => (e.type === 'roll' && e.inAttack !== null && (e.record.roll === 'hit' || e.record.roll === 'defense')) || (e.type === 'block' && attacks(e.entries)));

/** LogSheet.Reasoned: a block's entries open with a computer's reason for the activation. */
const reasoned = (entries: readonly LogEntry[]): boolean => entries[0]?.type === 'line' && entries[0].event.payload.kind === 'ask_answered';

const perWound = (r: RollEntry): boolean => RollWords.perWound(r.record.roll, r.sequence);
const isDefense = (r: RollEntry): boolean => r.record.roll === 'defense';
const sum = (xs: readonly number[]): number => xs.reduce((s, x) => s + x, 0);

/** `{unit} → {targets}`, with ` (Impact)` for hits a rule dealt and ` (melee)` for a melee weapon's. */
const who = (t: AttackTag): string =>
  [t.actor, t.targets].filter((s) => s.length > 0).join(' → ') + (t.source !== null ? ` (${t.source})` : t.melee ? ' (melee)' : '');

/** The extra things (`hit`, `wound`) the faces set off. */
const extra = (dice: readonly DieView[], word: string): number =>
  sum(dice.flatMap((d) => d.triggered ?? []).map(parseTrigger).filter((t) => t.word === word).map((t) => t.amount));

interface Totals { rolled: number; bonus: number; hits: number; wounds: number; cover: boolean }

/** LogSheet.Sum: hits are the dice the blocks rolled, else the hits scored with their extra hits, multiplied; wounds the blocks' failures and
 * extra wounds less those a roll per wound ignored; cover a block's verdict applied. */
function totals(group: readonly RollEntry[]): Totals {
  const hitRolls = group.filter((r) => !isDefense(r) && !perWound(r));
  const blocks = group.filter(isDefense);
  const rolled = sum(hitRolls.map(successes));
  const multiplier = Math.max(1, ...hitRolls.map((r) => r.hitMultiplier));
  const hits = blocks.length > 0 ? sum(blocks.map((b) => b.dice.length)) : (rolled + sum(hitRolls.map((r) => extra(r.dice, 'hit')))) * multiplier;
  const wounds = sum(blocks.map((b) => b.dice.filter((d) => !d.success).length + extra(b.dice, 'wound'))) * group[0]!.inAttack!.woundMultiplier
    - sum(group.filter(perWound).map(successes));
  const cover = blocks.some((b) => b.record.cover !== undefined && b.record.cover.inCover && b.record.cover.ignoredBy === undefined);
  return { rolled, bonus: Math.max(0, hits - rolled), hits, wounds: Math.max(0, wounds), cover };
}

/** LogSheet.Run: the rolls from index start on that share its attack (and its undone state); a roll of no attack alone. */
function run(entries: readonly LogEntry[], start: number): RollEntry[] {
  const first = entries[start] as RollEntry; const out = [first];
  for (let i = start + 1; first.inAttack !== null && i < entries.length; i++) {
    const next = entries[i]!;
    if (next.type !== 'roll' || next.inAttack?.frame !== first.inAttack.frame || next.undone !== first.undone) break;
    out.push(next);
  }
  return out;
}

const isAttack = (group: readonly RollEntry[]): boolean => group.some((x) => x.record.roll === 'hit' || x.record.roll === 'defense');

/** LogSheet.LedgerHeads: the ledger's column heads, each after a tab on a volley's first line. */
export const LEDGER_HEADS: readonly string[] = ['Hits', 'Blocks', 'Wounds'];

const row = (label: string, a: string | number | null, b: string | number | null, c: string | number | null): string => `${label}\t${a ?? ''}\t${b ?? ''}\t${c ?? ''}`;

const heads = (label: string): string => row(label, LEDGER_HEADS[0]!, LEDGER_HEADS[1]!, LEDGER_HEADS[2]!);

interface LedgerRow { key: string; names: string[]; hits: number; blocked: number | null; wounds: number | null }

/** LogSheet.Ledger: a volley as `{unit} → {targets}` over the column heads, then a row per weapon profile, tab between its label
 * (`{weapons} · {profile}[ · {granted modifiers}][ · cover]`) and its hits, blocked and wounds; blocks alike in everything but their weapons'
 * names are one row; an attack no block followed reads its hits alone; then a row per roll per wound and `Total` past one row. */
function ledger(volley: readonly RollEntry[], head: string | null): string[] {
  const rows: LedgerRow[] = [];
  const at = (tag: AttackTag, key: string): LedgerRow => {
    const name = tag.source ?? tag.weapons;
    let r = rows.find((x) => x.key === key && x.names.includes(name));
    if (r === undefined) { r = { key, names: [name], hits: 0, blocked: null, wounds: null }; rows.push(r); }
    return r;
  };
  const attacks = new Map<string, RollEntry[]>();
  for (const x of volley) { const f = x.inAttack!.frame; if (!attacks.has(f)) attacks.set(f, []); attacks.get(f)!.push(x); }
  for (const attack of attacks.values()) {
    const tag = attack[0]!.inAttack!; const blocks = attack.filter(isDefense);
    if (blocks.length === 0 && attack.some((x) => !perWound(x))) at(tag, tag.profile).hits += totals(attack).hits;
    for (const b of blocks) {
      const mods = b.record.modifiers;
      const own = mods.filter((m) => m.via === undefined && m.source !== 'cover' && (tag.profile.length === 0 || m.source !== 'AP')).map(RollWords.modifier);
      const cover = mods.some((m) => m.source === 'cover') || (b.record.cover !== undefined && b.record.cover.inCover && b.record.cover.ignoredBy === undefined);
      const key = [tag.profile, own.join(', '), mods.filter((m) => m.via !== undefined).map(RollWords.modifier).join(', '), cover ? 'cover' : ''].filter((x) => x.length > 0).join(' · ');
      const r = at(tag, key);
      r.hits += b.dice.length;
      r.blocked = (r.blocked ?? 0) + successes(b);
      r.wounds = (r.wounds ?? 0) + (b.dice.filter((d) => !d.success).length + extra(b.dice, 'wound')) * tag.woundMultiplier;
    }
  }
  const lines: string[] = head === null ? [] : [head]; const pad = head === null ? '' : '  ';
  for (const r of rows) {
    const label = [r.names.join(', '), r.key].filter((x) => x.length > 0).join(' · ');
    lines.push(row(pad + (label.length === 0 ? 'Hits' : label), r.hits, r.blocked, r.wounds));
  }
  const ignores = volley.filter(perWound);
  for (const r of ignores) {
    const what = r.target.length === 0 ? r.label : `${r.label} ${r.target}`;
    lines.push(row(`${pad}${what}: rolled ${r.dice.map((d) => d.raw).join(' ')}, ${successes(r)} ignored`
      + r.amendments.filter((a) => !a.undone).map((a) => ` · ${amendmentLine(a, String)}`).join(''), null, null, `-${successes(r)}`));
  }
  if (rows.length + ignores.length > 1)
    lines.push(row(pad + 'Total', sum(rows.map((x) => x.hits)), sum(rows.map((x) => x.blocked ?? 0)),
      Math.max(0, sum(rows.map((x) => x.wounds ?? 0)) - sum(ignores.map(successes)))));
  return lines;
}

/** The unit ahead of its line: always for a roll its step names a roller for (an attack-start table roll, where either side may roll),
 *  else for a test whose unit is not the block's actor. */
const prefix = (r: RollEntry, actor: string | null): string =>
  isTest(r.record, r.sequence) && r.unit !== null && (r.roller !== null || (r.context.actorUnitId ?? null) !== actor) ? `${r.unit} · ` : '';

const labelled = (r: RollEntry): readonly string[] | null =>
  r.dieLabels !== null && r.dieLabels.length > 0 && r.dieLabels.length === r.dice.length ? r.dieLabels : null;

/** LogSheet.RollLine: `{Label} {target}: rolled {faces}, {result}`, a table roll `Unpredictable Fighter: rolled 2 → AP(+1)` (a roll its modifiers add to: `Cast Hex: rolled 1 +1 token = 2, needs 4+, failed`)
 *  and each live reroll or edit. */
export function rollLine(r: RollEntry, actor: string | null): string {
  const worked = rollSum(r);
  if (worked !== null && r.record.threshold !== undefined) {
    const oc = outcome(r);
    return `${prefix(r, actor)}${r.label}: ${worked}, needs ${r.record.threshold}+${oc.length === 0 ? '' : `, ${oc}`}`
      + r.amendments.filter((a) => !a.undone).map((a) => ` · ${amendmentLine(a, String)}`).join('');
  }
  const head = r.target.length === 0 ? r.label : `${r.label} ${r.target}`;
  const labels = labelled(r);
  const faces = labels !== null ? r.dice.map((d, i) => `${labels[i]} rolled ${d.raw}`).join(' · ') : `rolled ${r.dice.map((d) => d.raw).join(' ')}`;
  const o = outcome(r);
  const tail = o.length === 0 ? '' : RollWords.table(r.record) ? ` → ${o}` : `, ${o}`;
  return `${prefix(r, actor)}${head}: ${faces}${tail}` + r.amendments.filter((a) => !a.undone).map((a) => ` · ${amendmentLine(a, String)}`).join('');
}

/** A header row of the faces 1–6 over a row of how many dice show each, columns two wide (wider for a count of 100), a space apart. */
export function table(faces: Iterable<number>): string[] {
  const counts = [0, 0, 0, 0, 0, 0, 0];
  for (const f of faces) if (f >= 1 && f <= 6) counts[f]!++;
  const width = Math.max(2, String(Math.max(...counts)).length);
  const row = (cell: (f: number) => number): string => [1, 2, 3, 4, 5, 6].map((f) => String(cell(f)).padStart(width)).join(' ');
  return [row((f) => f), row((f) => counts[f]!)];
}

/** LogSheet.Modifier: `AP(1) -1`, `Rending AP(4) -4`, `Cover +1`: the modifier's name and the amount the roll adds. */
export function modifierText(m: RollModifier): string {
  const via = m.via !== undefined ? `${m.via} ` : '';
  return `${via}${m.source === 'AP' ? `AP(${-m.amount})` : capital(m.source)} ${signed(m.amount)}`;
}

/** LogSheet.Threshold: what a roll is judged against, ` · ` between the parts. */
export function threshold(r: RollRecord): string {
  if (r.requiredRaw !== undefined) return r.requiredRaw <= 1 ? '' : `unmodified ${r.requiredRaw}+`;
  if (r.threshold === undefined || RollWords.table(r)) return '';
  const t = r.threshold;
  if (r.roll === 'dangerous-terrain' && t === 2 && r.basis === undefined && r.modifiers.length === 0) return '1 fails';
  if (RollWords.addsToRoll(r)) return [`needs ${t}+`, ...r.modifiers.map(RollWords.rollPart)].join(' · ');
  const parts = [r.basis !== undefined ? `${r.basis.stat} ${r.basis.printed}+` : `${t}+`];
  if (r.basis !== undefined) {
    parts.push(...r.basis.changes.map((c) => (c.setTo !== undefined ? `${c.source} ${c.setTo}+` : `${c.source} ${signed(c.amount)}`)));
    parts.push(...(r.basis.ignored ?? []).map((x) => `${x.source} ${x.setTo !== undefined ? `${x.setTo}+` : signed(x.amount ?? 0)} ignored (${x.by})`));
  }
  if (r.cover?.ignoredBy !== undefined) parts.push(`Cover ignored (${r.cover.ignoredBy})`);
  parts.push(...r.modifiers.map(modifierText));
  parts.push(...(r.ignored ?? []).map((x) => `${x.source} ${signed(x.amount ?? 0)} ignored (${x.by})`));
  if (r.modifiers.length > 0 || (r.basis !== undefined && r.basis.changes.length > 0))
    parts.push(`needs ${Math.min(Math.max(t - sum(r.modifiers.map((m) => m.amount)), 2), 6)}+`);
  return parts.join(' · ');
}

/** The faces as rolled, before any live reroll or edit. */
function rolledFaces(r: RollEntry): number[] {
  const faces = r.dice.map((d) => d.raw);
  for (const a of [...r.amendments].filter((x) => !x.undone).reverse())
    a.replaced.forEach((old, i) => { const ix = a.indexes?.[i]; if (ix !== undefined && ix >= 0 && ix < faces.length) faces[ix] = old; });
  return faces;
}

/** The p.5 note, when it decided a die. */
function always(r: RollEntry): string | null {
  const t = r.record.threshold;
  if (t === undefined || r.record.requiredRaw !== undefined) return null;
  return r.dice.some((d) => (d.raw === 6 && d.success && d.modified < t) || (d.raw === 1 && !d.success && d.modified >= t)) ? 'a 6 always succeeds, a 1 always fails' : null;
}

function amended(r: RollEntry): string[] {
  const out: string[] = [];
  for (const a of r.amendments.filter((x) => !x.undone)) {
    const by = [...new Set((a.by ?? []).filter((b): b is string => b !== null))].join(', ');
    const label = capital(a.kind) + (by.length > 0 ? ` (${by})` : '');
    const w = a.with ?? [];
    if (a.replaced.length === 1) { out.push(`${label}: ${a.replaced[0]}${w.length > 0 ? ` → ${w[0]}` : ''}`); continue; }
    out.push(`${label} (${RollWords.plural(w.length, 'die')})`, ...table(w));
  }
  return out;
}

/** LogSheet.Dice: the table as rolled, each reroll or edit, each rule the faces set off as one line (`+2 hits (Relentless)`). */
function diceLines(r: RollEntry): string[] {
  const out = [...table(rolledFaces(r)), ...amended(r)];
  // A rule a face set off rolls no dice of its own (die.triggered on these dice): one line, its total, no table.
  const groups = new Map<string, { rule: string; word: string; total: number; faces: number[] }>();
  for (const d of r.dice)
    for (const t of d.triggered ?? []) {
      const p = parseTrigger(t);
      const key = `${p.rule}\u0000${p.word}`;
      let g = groups.get(key);
      if (g === undefined) groups.set(key, g = { rule: p.rule, word: p.word, total: 0, faces: [] });
      g.total += p.amount; g.faces.push(d.raw);
    }
  for (const g of groups.values())
    out.push(g.word.length > 0 ? `${signed(g.total)} ${g.word}${Math.abs(g.total) === 1 ? '' : 's'} (${g.rule})`
      : `${g.rule} (${[...new Set(g.faces)].sort((a, b) => a - b).map((f) => `${f}s`).join(', ')}: ${RollWords.plural(g.faces.length, 'die')})`);
  const note = always(r);
  if (note !== null) out.push(note);
  return out;
}

function rules(rolls: readonly RollEntry[]): string[] {
  const applied = [...new Set(rolls.flatMap((r) => r.applied))];
  return [...(applied.length > 0 ? [`Rules: ${applied.join(', ')}`] : []), ...rolls.flatMap((r) => r.stepIgnored ?? []).map((x) => `${x.source} ignored (${x.by})`)];
}

const count = (r: RollEntry): string => `(${RollWords.plural(r.dice.length, perWound(r) ? 'wound' : 'die')})`;

function attackDetail(group: readonly RollEntry[]): string[] {
  const tag = group[0]!.inAttack!;
  const t = totals(group);
  const lines = [who(tag) + (tag.weapons.length > 0 && tag.source === null ? ` · ${tag.weapons}` : '')];
  const attack = group.find((r) => r.attack !== null && r.attack.length > 1)?.attack;
  if (attack !== undefined && attack !== null) lines.push(...attack.slice(1));
  const hitRolls = group.filter((r) => !isDefense(r) && !perWound(r));
  for (const r of hitRolls) {
    const th = threshold(r.record);
    lines.push(`${r.label} roll${th.length > 0 ? ` · ${th}` : ''} ${count(r)}`, ...diceLines(r));
  }
  const multiplier = Math.max(1, ...hitRolls.map((r) => r.hitMultiplier));
  if (multiplier > 1) lines.push(`Hits ×${multiplier}`);
  lines.push(hitRolls.length === 0 ? `${tag.source !== null ? `${tag.source}: ` : ''}${RollWords.plural(t.hits, 'hit')}`
    : RollWords.plural(t.rolled, 'hit') + (t.bonus > 0 ? ` · ${RollWords.plural(t.bonus, 'bonus hit')}` : ''));
  const after = group.filter((r) => isDefense(r) || perWound(r));
  if (after.length > 0) lines.push('');
  for (const r of after) {
    const th = threshold(r.record);
    lines.push(isDefense(r) ? `${r.record.basis === undefined ? 'Defense ' : ''}${th} ${count(r)}` : `${r.label}${th.length > 0 ? ` · ${th}` : ''} ${count(r)}`);
    lines.push(...diceLines(r));
    if (perWound(r)) lines.push(`${successes(r)} ignored`);
  }
  if (tag.woundMultiplier > 1) lines.push(`Wounds ×${tag.woundMultiplier}`);
  lines.push(`H: ${t.hits}  W: ${t.wounds}`, ...rules(group));
  return lines;
}

function rollDetail(r: RollEntry, actor: string | null): string[] {
  const th = threshold(r.record);
  const lines = [`${prefix(r, actor)}${r.label}${th.length > 0 ? ` · ${th}` : ''}${r.dice.length > 1 ? ` ${count(r)}` : ''}`];
  const labels = labelled(r);
  if (labels !== null) lines.push(...r.dice.map((d, i) => `${labels[i]} rolled ${d.raw}`), ...amended(r));
  else if (r.dice.length === 1) {
    const worked = rollSum(r);
    lines.push(worked !== null && !r.amendments.some((a) => !a.undone) ? worked : `rolled ${rolledFaces(r)[0]}`, ...amended(r));
    const note = always(r);
    if (note !== null) lines.push(note);
  } else lines.push(...diceLines(r));
  const o = outcome(r);
  if (o.length > 0) lines.push(o);
  lines.push(...rules([r]));
  return lines;
}
