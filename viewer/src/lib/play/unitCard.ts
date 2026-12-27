// viewer/src/lib/play/unitCard.ts
// client/src/Core/UnitCardContent.cs: what the unit card draws. Equal by value, lists element by element, so the card rebuilds only
// when what it shows changed and otherwise keeps its scroll and tooltip.

import { ACTIVATED_PREFIX, STOOD_PREFIX, type SheetModel, type SheetWeapon, type UnitSheetModel } from './unitSheet';

/** Like models of a unit (SheetModel.kind equal), in the order of their first model. loadout is what sets the group apart from the
 * unit's main group (the most models, the first on a tie): its loadout items the main group lacks, empty for the main group. Wounds are
 * summed over every model of the group; standing lists the models not removed, which a click on the row cycles through. */
export interface ModelGroup {
  readonly label: string; readonly loadout: string; readonly hero: boolean; readonly alive: number; readonly size: number;
  readonly woundsLeft: number; readonly woundsMax: number; readonly standing: readonly string[];
}

/** Some model of the group has more than one wound: the row shows the wound total, else the alive count is it. */
const showsWounds = (g: ModelGroup): boolean => g.woundsMax > g.size;
/** `6/8 Orc Warrior — Field Doctor`: the row's text, which clips. */
export const groupTitle = (g: ModelGroup): string => `${g.alive}/${g.size} ${g.label}` + (g.loadout.length > 0 ? ` — ${g.loadout}` : '');
/** `Wounds 9/12`, beside the title so a long loadout never clips it; null for one-wound models. */
export const groupWounds = (g: ModelGroup): string | null => (showsWounds(g) ? `Wounds ${g.woundsLeft}/${g.woundsMax}` : null);
/** The whole row: the title and the wounds, the row's tooltip. */
export const groupLine = (g: ModelGroup): string => groupTitle(g) + (groupWounds(g) !== null ? ` · ${groupWounds(g)}` : '');

/** The standing model after the selected one, wrapping; the first when the selection is not of this group; null when none stands. */
export function nextModel(g: ModelGroup, selected: string | null): string | null {
  if (g.standing.length === 0) return null;
  const at = selected !== null ? g.standing.indexOf(selected) : -1;
  return g.standing[(at + 1) % g.standing.length]!;
}

const MAX_PIPS = 12;
/** UnitCardContent.PipsOf: `●` per left, `○` per taken; past twelve `left/max`. */
export const pipsOf = (left: number, max: number): string =>
  max <= MAX_PIPS ? '●'.repeat(Math.max(0, left)) + '○'.repeat(Math.max(0, max - left)) : `${left}/${max}`;
/** ModelGroup.Pips: one pip per model of the group, filled alive. */
export const groupPips = (g: ModelGroup): string => pipsOf(g.alive, g.size);
/** ModelGroup.Name: the label, then what sets the group apart. */
export const groupName = (g: ModelGroup): string => g.label + (g.loadout.length > 0 ? ` · ${g.loadout}` : '');
/** ModelGroup.WoundPips: the group's wounds as pips when a model has more than one, else null. */
export const groupWoundPips = (g: ModelGroup): string | null => (showsWounds(g) ? pipsOf(g.woundsLeft, g.woundsMax) : null);
export const groupWoundCount = (g: ModelGroup): string => `${g.woundsLeft}/${g.woundsMax}`;

/** UnitCardContent.Pips: the unit's wounds as the roster and the decision card draw them, those left first; past twelve `left/max`. */
export const cardPips = (c: UnitCardContent): string =>
  pipsOf(c.sheet.models.filter((m) => !m.removed).reduce((s, m) => s + m.left, 0), c.sheet.models.reduce((s, m) => s + m.max, 0));

/** UnitCardContent.CountNote: `5 models · 2 wounds left on Sergeant · 170 pts`, the points when the army list gave them. */
export function countNote(c: UnitCardContent): string {
  const points = c.sheet.points === undefined ? '' : ` · ${c.sheet.points} pts`;
  const count = c.sheet.alive === 1 ? '1 model' : `${c.sheet.alive} models`;
  const tough = c.sheet.models.filter((m) => !m.removed && m.max > 1);
  if (tough.length === 0) return count + points;
  const named = tough.length === 1 && c.sheet.alive > 1;
  const left = named ? tough[0]!.left : c.sheet.models.filter((m) => !m.removed).reduce((s, m) => s + m.left, 0);
  const wounds = left === 1 ? '1 wound left' : `${left} wounds left`;
  return (named ? `${count} · ${wounds} on ${tough[0]!.label}` : `${count} · ${wounds}`) + points;
}

/** UnitCardContent.ChipText: the activated chip names only its actions (its icon says activated), and "· didn't move" after them when the
 * unit activated but didn't move during its activation. */
export const chipText = (c: { kind: string; text: string }): string =>
  c.kind !== 'activated' ? c.text
    : c.text.startsWith(STOOD_PREFIX) ? `${c.text.slice(STOOD_PREFIX.length)} · didn't move`
    : c.text.startsWith(ACTIVATED_PREFIX) ? c.text.slice(ACTIVATED_PREFIX.length) : c.text;

/** UnitCardContent.ChipIcon for the activated chip: the Hold icon for a unit that didn't move during its activation, else activated; the objective icon for a carried
 * marker's; null for any other chip. */
export const chipIcon = (c: { kind: string; text: string }): 'activated' | 'hold' | 'objective' | null =>
  c.kind === 'carries' ? 'objective' : c.kind !== 'activated' ? null : c.text.startsWith(STOOD_PREFIX) ? 'hold' : 'activated';

/** UnitCardContent.Marked: the group holds a picked model (the selection's model ids), so its row is marked. */
export const groupMarked = (g: ModelGroup, picked: readonly string[]): boolean => g.standing.some((id) => picked.includes(id));

/** The sheet, the team's ordinal for its colour bar, the model groups and the unit's wound total. inCover: the
 * server's ModelFacts names the unit in cover where it stands, and the Quality / Defense line ends in a shield. */
export interface UnitCardContent {
  readonly sheet: UnitSheetModel; readonly team: number;
  readonly groups: readonly ModelGroup[]; readonly woundsLeft: number; readonly woundsMax: number; readonly inCover: boolean;
}

export function unitCardOf(sheet: UnitSheetModel, team: number, inCover = false): UnitCardContent {
  const groups = groupModels(sheet.models, sheet.name);
  return { sheet, team, groups, woundsLeft: groups.reduce((s, g) => s + g.woundsLeft, 0), woundsMax: groups.reduce((s, g) => s + g.woundsMax, 0), inCover };
}

/** UnitCardContent.CoverTip: the cover shield's tooltip, its only words; null when the unit is not in cover and no shield shows. */
export const coverTip = (c: UnitCardContent): string | null => (c.inCover ? 'In cover' : null);

/** UnitCardContent.Short: a model named after its unit with a part in brackets ("Infantry Squad (Weapon Team)" in Infantry Squad) reads the part. */
function shortLabel(label: string, unit: string): string {
  return label.length > unit.length + 3 && label.startsWith(`${unit} (`) && label.endsWith(')') ? label.slice(unit.length + 2, -1) : label;
}

function groupModels(models: readonly SheetModel[], unit: string): ModelGroup[] {
  const byKind = new Map<string, SheetModel[]>();
  for (const m of models) {
    const g = byKind.get(m.kind);
    if (g === undefined) byKind.set(m.kind, [m]); else g.push(m);
  }
  const kinds = [...byKind.values()];
  if (kinds.length === 0) return [];
  const main = kinds.reduce((best, k) => (k.length > best.length ? k : best));   // stable: the first on a tie
  const common = new Set(main[0]!.loadout);
  return kinds.map((k): ModelGroup => ({
    label: shortLabel(k[0]!.label, unit), loadout: k === main ? '' : k[0]!.loadout.filter((i) => !common.has(i)).join(', '), hero: k[0]!.hero,
    alive: k.filter((m) => !m.removed).length, size: k.length, woundsLeft: k.reduce((s, m) => s + m.left, 0), woundsMax: k.reduce((s, m) => s + m.max, 0),
    standing: k.filter((m) => !m.removed).map((m) => m.id),
  }));
}

const sameList = <T>(a: readonly T[], b: readonly T[], eq: (x: T, y: T) => boolean): boolean => a.length === b.length && a.every((x, i) => eq(b[i]!, x));
const sameRule = (a: { label: string; text: string | null; notAutomated: boolean } | null, b: { label: string; text: string | null; notAutomated: boolean } | null): boolean =>
  a === null || b === null ? a === b : a.label === b.label && a.text === b.text && a.notAutomated === b.notAutomated;
const sameChip = (a: { kind: string; text: string; condition?: string | undefined }, b: { kind: string; text: string; condition?: string | undefined }): boolean =>
  a.kind === b.kind && a.text === b.text && a.condition === b.condition;

const sameWeapon = (a: SheetWeapon, b: SheetWeapon): boolean =>
  a.name === b.name && a.count === b.count && a.range === b.range && a.attacks === b.attacks && a.ap === b.ap && sameRule(a.apRule, b.apRule)
  && sameList(a.rules, b.rules, sameRule);

const sameGroup = (a: ModelGroup, b: ModelGroup): boolean =>
  a.label === b.label && a.loadout === b.loadout && a.hero === b.hero && a.alive === b.alive && a.size === b.size && a.woundsLeft === b.woundsLeft
  && a.woundsMax === b.woundsMax && sameList(a.standing, b.standing, (x, y) => x === y);

function sameSheet(a: UnitSheetModel, b: UnitSheetModel): boolean {
  return a.unitId === b.unitId && a.team === b.team && a.name === b.name && a.alive === b.alive && a.size === b.size && a.quality === b.quality
    && a.defense === b.defense && sameList(a.chips, b.chips, sameChip) && sameList(a.rules, b.rules, sameRule) && sameList(a.weapons, b.weapons, sameWeapon);
}

export function sameCard(a: UnitCardContent | null, b: UnitCardContent | null): boolean {
  if (a === null || b === null) return a === b;
  return a.team === b.team && a.inCover === b.inCover && sameSheet(a.sheet, b.sheet) && sameList(a.groups, b.groups, sameGroup);
}
