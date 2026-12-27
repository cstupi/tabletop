// viewer/src/lib/play/decisionCard.ts
// client/src/Core/DecisionCard.cs: the decision box as a card (UX redesign part 2 → Decision box): the title band, the option tiles grouped
// by unit, the move's allowance bar, the key caps, and the quiet band for an Ask that is not mine. Words are the server's: a tile's word is
// its label after the colon.

import type { Projection } from '../live/apply';
import type { Ask, AskOption, GameInfo, JumpOffer, MoveRegion } from '../protocol/wire.generated';
import { unitNamed, type Numbered } from './decisionView';
import { actionFrame, outline } from './headerView';
import { isDisembark, type RulerReadout } from './moveRuler';
import type { Names } from './names';
import { words } from './rosterView';
import { pipsOf } from './unitCard';

/** The card's title band: the Ask's icon key, its title, the unit it is about, and the prompt as a body line when the title is not it. `reach`: a move's walk
 *  and the jump in it (`12" + Teleport 6"`), written after the title. */
/** The card's title band; text is what the rule whose use the Ask is does (Ask.rule), under the prompt. */
export interface CardHead { readonly text?: string; readonly icon: string; readonly title: string; readonly subject: string | null; readonly prompt: string | null; readonly reach?: string }
export const fullTitle = (h: CardHead): string => (h.reach === undefined ? h.title : `${h.title} ${h.reach}`);
/** One option as a tile: the word after the label's colon (the whole label with no unit), its icon key (null: none), its number key (0: none). */
export interface OptionTile { readonly optionId: string; readonly key: number; readonly word: string; readonly icon: string | null; readonly pieces: readonly string[]; readonly label: string }
/** A run of tiles: one unit's options under its name, pips and team band (unit null: options naming no one unit), and the run's note once. */
export interface OptionGroup {
  readonly unitId: string | null; readonly unit: string | null; readonly teamOrdinal: number; readonly pips: string | null;
  readonly tiles: readonly OptionTile[]; readonly note: string | null;
}
/** A move's allowance as a bar: the farthest held model's distance over what the move allows, and the least it must go; and beside it the jump the move may
 *  take, never added to it. */
export interface AllowanceBar {
  readonly used: number; readonly allowance: number; readonly minimum: number | null;
  readonly over: boolean; readonly fraction: number; readonly minimumFraction: number | null; readonly text: string; readonly jump?: JumpBar;
}
/** The jump's part of the bar: the longest any held model takes over the longest the rule allows. */
export interface JumpBar { readonly rule: string; readonly used: number; readonly within: number; readonly fraction: number; readonly text: string }
/** An open Ask waiting on a team, as a quiet band: whose it is and what it does. mine: a team this client holds. */
export interface QuietBand { readonly teamId: string; readonly ordinal: number; readonly team: string; readonly doing: string; readonly mine: boolean }
/** One team's answer to a sealed Ask, as its band and a chip. */
export interface RevealChip { readonly ordinal: number; readonly team: string; readonly choice: string }

/** The questions whose options are one unit's actions. */
export const ACTIVATIONS: ReadonlySet<string> = new Set(['activate', 'act_or_end_phase']);
const DEPLOYS: ReadonlySet<string> = new Set(['deploy', 'deploy_scouts', 'deploy_ambusher', 'deploy_reinforcement']);
const SHORT_TITLE = 36;

/** client/src/Core/DecisionCard.ClosestTag: the tag after a target's name when the Ask lists it as the acting unit's closest valid target. */
export const CLOSEST_TAG = 'closest';
/** The targets an Ask lists as closest (a charge's pieces, a shot's assignment); empty for any other. */
export const closestOf = (ask: Ask): readonly string[] =>
  ask.legal.kind === 'pieces' || ask.legal.kind === 'assignment' ? ask.legal.closest ?? [] : [];
/** A target's row text: its name, then `· closest` when the Ask lists it. */
export const targetText = (name: string, id: string, closest: readonly string[]): string => (closest.includes(id) ? `${name} · ${CLOSEST_TAG}` : name);

export const inches = (d: number): string => `${Number((Math.round(d * 10) / 10).toFixed(1))}"`;
/** A number key's cap: 1 to 9, the tenth 0, none for 0 (no key). */
export const keyCap = (key: number): string => (key === 10 ? '0' : key > 0 ? String(key) : '');

/** The icon of an action word the rulebook uses; null for any other. */
export function actionIcon(word: string | null | undefined): string | null {
  const w = word?.trim().toLowerCase();
  return w === 'hold' || w === 'advance' || w === 'rush' || w === 'charge' || w === 'shoot' ? w : null;
}

/** A label's word after the colon the scheduler prints ("Red unit 1: Hold" is "Hold"); the label itself without one. */
export function word(label: string): string {
  const at = label.indexOf(': ');
  return at < 0 ? label : label.slice(at + 2);
}

/** What a rule's Ask says after its name, a sentence of its own: `Wave-Step: rolled 3, move up to 2"` is `Rolled 3, move up to 2"`. */
function ofRule(ask: Ask): string {
  const said = afterRule(ask, ask.prompt);
  return said.length === 0 ? ask.prompt : said[0]!.toUpperCase() + said.slice(1);
}

const afterRule = (ask: Ask, text: string): string => (ask.rule !== undefined && text.startsWith(`${ask.rule}: `) ? text.slice(ask.rule.length + 2) : text);

/** The acting unit's charge move once its target is gone (3.6.1 p.7: it "may complete its move in any direction and ends its activation"): the Ask names
 *  nothing to make contact with, and its prompt says so. */
export function targetGone(ask: Ask, p: Projection): boolean {
  const l = ask.legal, frame = actionFrame(p);
  return l.kind === 'move_region' && ask.rule === undefined && ask.allowPass && (l.contactWith ?? []).length === 0 && frame?.context.action === 'Charge'
    && frame.id === ask.frameId && l.modelIds.length > 0 && p.models.get(l.modelIds[0]!)?.unitId === frame.context.actorUnitId;
}

export function headOf(ask: Ask, p: Projection, n: Names): CardHead {
  const acting = actionFrame(p)?.context;
  const actor = (): string | null => (acting?.actorUnitId !== undefined && acting.actorUnitId !== null ? n.unit(acting.actorUnitId) : null);
  const head = (icon: string, title: string, subject: string | null = null, prompt: string | null = null): CardHead => ({ icon, title, subject, prompt });
  const l = ask.legal;
  if (l.kind === 'move_region') {
    const lead = l.modelIds.length > 0 ? p.models.get(l.modelIds[0]!) : undefined;
    const unit = lead !== undefined ? n.unit(lead.unitId) : actor();
    if (ask.rule !== undefined) return head('advance', ask.rule, unit, ofRule(ask));
    const gone = targetGone(ask, p) ? ask.prompt : null;
    if (isDisembark(l)) return head('advance', 'Disembark', unit, gone);
    // A move that is not the acting unit's own action move (the charged unit's close-in, p.9; a consolidation, p.10, in the melee's frame)
    // is titled by its frame's current outline step, the book's name for it, where the frame has one.
    const frame = ask.frameId === undefined || ask.frameId === null ? undefined : p.stack.find((f) => f.id === ask.frameId);
    if (frame !== undefined) {
      const own = frame.id === actionFrame(p)?.id && (lead === undefined || lead.unitId === acting?.actorUnitId);
      const step = own ? undefined : outline(frame).find((o) => o.state === 'current');
      if (step !== undefined) return head('advance', step.label, unit);
    }
    const action = acting?.action ?? null;
    const { reach, some } = reachOf(l);
    return { ...head(actionIcon(action) ?? 'advance', action ?? 'Move', unit, gone ?? some), ...(reach === null ? {} : { reach }) };
  }
  if (l.kind === 'assignment') return head('shoot', 'Shoot', actor());
  const q = ask.question;
  const icon = ACTIVATIONS.has(q) ? 'activation' : DEPLOYS.has(q) ? 'army'
    : q === 'remove_casualties' ? 'wound' : q === 'charge_target' ? 'charge'
    : q === 'takedown_target' || q === 'strike_back' || q === 'counter' ? 'melee' : q === 'shoot_or_not' ? 'shoot'
    : q === 'cast' || q === 'spell_targets' || q === 'spend_tokens' ? 'cast'
    : q === 'end_round' || q === 'confirm' || q === 'game_over' ? 'ready' : l.kind === 'marker_placement' ? 'objective' : 'activation';
  if (l.kind === 'marker_placement') return head(icon, `Place ${n.marker(l.markerId)}`, null, ask.prompt);
  if (ask.rule !== undefined) return head(icon, ask.rule, actor(), ofRule(ask));
  if (q === 'game_over') return head(icon, 'End or continue?', null, ask.prompt);
  if (q === 'spend_tokens') return head(icon, 'Spend extra tokens', null, ask.prompt);   // the spell's cost is already paid
  return ask.prompt.length <= SHORT_TITLE && !ask.prompt.includes('\n') ? head(icon, ask.prompt) : head(icon, words(q.replaceAll('_', ' ')), null, ask.prompt);
}

/**
 * The options as tiles. An activation's options are grouped by unit, each run of options naming the same pieces with the same note one
 * group, its note once; any other Ask's options are one group. The keys are the numbered list's, so they continue across groups.
 */
export function groupsOf(ask: Ask, shown: readonly AskOption[], numbered: readonly Numbered[], p: Projection, game: GameInfo, n: Names,
  maxWounds: ReadonlyMap<string, number>): OptionGroup[] {
  const activation = ACTIVATIONS.has(ask.question);
  const keyOf = (c: AskOption) => numbered.find((x) => x.optionId === c.id)?.key ?? 0;
  const tile = (c: AskOption, byUnit: boolean): OptionTile => {
    const w = byUnit ? word(c.label) : afterRule(ask, c.label);
    const icon = actionIcon(w) ?? (activation && byUnit ? 'activation' : ask.question === 'cast' ? 'cast' : null);
    return { optionId: c.id, key: keyOf(c), word: w, icon, pieces: c.pieces, label: c.label };
  };
  if (!activation) return shown.length === 0 ? [] : [{ unitId: null, unit: null, teamOrdinal: 0, pips: null, tiles: shown.map((c) => tile(c, false)), note: null }];
  const groups: OptionGroup[] = [];
  const same = (a: AskOption, b: AskOption) => (a.note ?? null) === (b.note ?? null) && a.pieces.length === b.pieces.length && a.pieces.every((x, i) => x === b.pieces[i]);
  for (let i = 0; i < shown.length;) {
    let j = i + 1;
    while (j < shown.length && same(shown[j]!, shown[i]!)) j++;
    const run = shown.slice(i, j);
    const unit = unitNamed(run[0]!.pieces, p);
    const team = unit === null ? null : n.teamOfUnit(unit);
    const ordinal = team === null ? 0 : game.teams.find((t) => t.id === team)?.ordinal ?? 0;
    groups.push({ unitId: unit, unit: unit === null ? null : n.unit(unit), teamOrdinal: ordinal, pips: unit === null ? null : unitPips(p, unit, maxWounds),
      tiles: run.map((c) => tile(c, unit !== null)), note: run[0]!.note ?? null });
    i = j;
  }
  return groups;
}

/** The unit's wound pips as the unit card draws them (pipsOf): wounds left over its models not removed, past twelve `left/max`. */
export function unitPips(p: Projection, unitId: string, maxWounds: ReadonlyMap<string, number>): string {
  const models = [...p.models.values()].filter((m) => m.unitId === unitId).map((m) => ({ m, max: maxWounds.get(m.id) ?? 1 }));
  const left = models.filter((x) => !(x.m.location.kind === 'shelf' && x.m.wounds >= x.max)).reduce((s, x) => s + Math.max(0, x.max - x.m.wounds), 0);
  return pipsOf(left, models.reduce((s, x) => s + x.max, 0));
}

/** The spell tokens a caster has left, in words, for its row of the token spend; the Ask's max for a model the projection lacks. */
export function tokensLeft(p: Projection, modelId: string, max: number): string {
  const n = p.models.get(modelId)?.spellTokens ?? max;
  return `${n} token${n === 1 ? '' : 's'} left`;
}

/** A move's walk and jump as the card's title has them when every model has the same (`12" + Teleport 6"`), else a line for the models of each offer
 *  (`4 of 5 models: 12" + Teleport 6"`); neither when it offers none. */
function reachOf(m: MoveRegion): { reach: string | null; some: string | null } {
  const same = new Map<string, Set<string>>();
  for (const o of m.jumps ?? []) {
    const reach = `${inches(Math.max(0, m.allowance - o.less))} + ${o.rule} ${inches(o.within)}`;
    same.set(reach, new Set([...(same.get(reach) ?? []), ...o.modelIds]));
  }
  if (same.size === 0) return { reach: null, some: null };
  const [only] = same;
  if (same.size === 1 && only![1].size === m.modelIds.length) return { reach: only![0], some: null };
  return { reach: null, some: [...same].map(([reach, ids]) => `${ids.size} of ${m.modelIds.length} models: ${reach}`).join('\n') };
}

/** The jump a move's bar shows: the one most of its models are offered; undefined when none is. */
export const barJump = (legal: MoveRegion): JumpOffer | undefined =>
  legal.jumps?.reduce<JumpOffer | undefined>((most, o) => (most === undefined || o.modelIds.length > most.modelIds.length ? o : most), undefined);

/** Whether `a` binds the drag before `b`: one past what it may walk first, then the farther. */
export const bindsBefore = (a: RulerReadout, b: RulerReadout): boolean => (a.overAllowance !== b.overAllowance ? a.overAllowance : a.distance > b.distance);

/** The bar over the held models' readouts (moveRuler.readMove): the farthest one's distance over what it may walk, one past that first; with the move's jump
 *  (barJump), the longest one taken by its rule beside it. */
export function barOf(readouts: readonly RulerReadout[], unit: number, minimum: number | null, offer?: JumpOffer): AllowanceBar {
  const farthest = readouts.reduce<RulerReadout | null>((best, r) => (best === null || bindsBefore(r, best) ? r : best), null);
  const used = farthest?.distance ?? 0, allowance = farthest?.own ?? unit;
  const clamp = (x: number) => Math.min(1, Math.max(0, x));
  const jumped = offer === undefined ? 0 : readouts.reduce((m, r) => (r.jump?.rule === offer.rule ? Math.max(m, r.jump.length) : m), 0);
  return {
    used, allowance, minimum, over: used > allowance + 1e-6,
    fraction: allowance <= 0 ? (used > 0 ? 1 : 0) : clamp(used / allowance),
    minimumFraction: minimum !== null && allowance > 0 ? clamp(minimum / allowance) : null,
    text: `${inches(used)} of ${inches(allowance)}`,
    ...(offer === undefined ? {} : { jump: { rule: offer.rule, used: jumped, within: offer.within, fraction: offer.within <= 0 ? 0 : clamp(jumped / offer.within),
      text: `${inches(jumped)} of ${inches(offer.within)}` } }),
  };
}

/** One band per team an open Ask waits on, in Ask order, each team and what it does once; my teams' first. */
export function quietOf(p: Projection, game: GameInfo, n: Names, mine: readonly string[]): QuietBand[] {
  const seen = new Set<string>();
  const out: QuietBand[] = [];
  for (const a of [...p.openAsks.values()].sort((x, y) => (x.ask.id < y.ask.id ? -1 : x.ask.id > y.ask.id ? 1 : 0)))
    for (const t of a.ask.teams) {
      if (a.answers.has(t)) continue;
      const what = doing(a.ask, p, n);
      if (seen.has(`${t}|${what}`)) continue;
      seen.add(`${t}|${what}`);
      out.push({ teamId: t, ordinal: game.teams.find((x) => x.id === t)?.ordinal ?? 0, team: n.team(t), doing: what, mine: mine.includes(t) });
    }
  return [...out.filter((b) => b.mine), ...out.filter((b) => !b.mine)];
}

/** The waiting band's and header's lead (DecisionCard.WaitingFor): "Waiting for Team 2". */
export const waitingFor = (team: string): string => `Waiting for ${team}`;

/** What a team is doing while its Ask is open (DecisionCard.Doing), as the waiting band and the header's waiting line say it: the scheduler's
 * and the common steps' words, else the title that team's own card shows ("Strike back?", "Consolidation", "Advance"). */
export function doing(ask: Ask, p: Projection, n: Names): string {
  return (ask.legal.kind === 'move_region' ? null : known(ask.question)) ?? (headOf(ask, p, n).title || words(ask.question.replaceAll('_', ' ')));
}

function known(question: string): string | null {
  if (ACTIVATIONS.has(question)) return 'activating';
  if (DEPLOYS.has(question)) return 'deploying';
  switch (question) {
    case 'declare_targets': return 'declaring targets';
    case 'remove_casualties': return 'removing casualties';
    case 'spend_tokens': return 'spending tokens';
    case 'end_round': return 'ending the round';
    case 'cast': return 'casting';
    default: return null;
  }
}
