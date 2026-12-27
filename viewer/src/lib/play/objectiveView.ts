// viewer/src/lib/play/objectiveView.ts
// client/src/Core/ObjectiveView.cs and ObjectiveReach.cs, member for member (objective standing spec): every word and colour the round-end
// forecast shows, from the server's ModelFacts.objectives, and the mover's preview over the move Ask's two outcomes. No rule here.

import { markersOnTable, type Projection } from '../live/apply';
import type { GameInfo, Marker, MoveRegion, ObjectiveOutcome, ObjectiveStanding } from '../protocol/wire.generated';
import type { PlacedModel } from '../geometry/types';
import { Names } from './names';
import { teamOf } from './sheetFocus';

/** Plain: the thin ring when no unit that counts is in range; team: thick in the one team's colour that takes or keeps it; contested: dashed
 *  in the contesting teams' colours. */
export type ObjectiveRing = 'plain' | 'team' | 'contested';

/** One objective's look: the ring and its ordinals, the chip's ordinals (empty: no chip, the marker keeps its holder) and the chip's words. */
export interface ObjectiveLook {
  readonly ring: ObjectiveRing; readonly ringTeams: readonly number[]; readonly chipTeams: readonly number[]; readonly chipWords: string | null;
}
export const PLAIN: ObjectiveLook = { ring: 'plain', ringTeams: [], chipTeams: [], chipWords: null };

/** A round-end forecast: the outcome, the team for taken, the contesting teams' ids for contested. */
export interface ObjectiveForecast { readonly outcome: ObjectiveOutcome; readonly teamId: string | null; readonly contesting: readonly string[] }

export interface ObjectiveHoverLine { readonly text: string; readonly ordinal: number }
export interface ObjectiveHover {
  readonly title: string; readonly titleOrdinal: number; readonly forecast: string; readonly note: string;
  readonly counting: readonly ObjectiveHoverLine[]; readonly notCounting: readonly ObjectiveHoverLine[];
}

export const CAVEAT = 'if nothing else changes';

/** The objective markers: the setup rows not moved in play, then the moved ones. */
export const objectiveMarkers = (p: Projection): Marker[] => markersOnTable(p);

const ordinalOf = (game: GameInfo, team: string | null | undefined): number =>
  team === null || team === undefined ? 0 : game.teams.find((t) => t.id === team)?.ordinal ?? 0;
const holderOf = (p: Projection, marker: string): string | null => p.control.get(marker) ?? null;
const teamsOf = (p: Projection, game: GameInfo, units: Iterable<string>): string[] =>
  [...new Set([...units].map((u) => teamOf(p, game, u)?.id).filter((t): t is string => t !== undefined))];

export function forecastOf(p: Projection, game: GameInfo, s: ObjectiveStanding): ObjectiveForecast {
  return { outcome: s.outcome, teamId: s.teamId ?? null, contesting: s.outcome === 'contested' ? teamsOf(p, game, s.counting.map((c) => c.unitId)) : [] };
}

export function lookOf(game: GameInfo, names: Names, holder: string | null, f: ObjectiveForecast): ObjectiveLook {
  if (f.outcome === 'taken' && f.teamId !== null) {
    const o = ordinalOf(game, f.teamId);
    return f.teamId === holder ? { ring: 'team', ringTeams: [o], chipTeams: [], chipWords: null }
      : { ring: 'team', ringTeams: [o], chipTeams: [o], chipWords: `${names.team(f.teamId)} takes it at round end` };
  }
  if (f.outcome === 'destroyed' && f.teamId !== null) {
    const o = ordinalOf(game, f.teamId);
    return { ring: 'team', ringTeams: [o], chipTeams: [o], chipWords: `${names.team(f.teamId)} destroys it at round end` };
  }
  if (f.outcome === 'contested') {
    const teams = f.contesting.map((t) => ordinalOf(game, t)).filter((o) => o > 0).sort((a, b) => a - b);
    return holder === null ? { ring: 'contested', ringTeams: teams, chipTeams: [], chipWords: null }
      : { ring: 'contested', ringTeams: teams, chipTeams: teams, chipWords: 'Contested: goes neutral at round end' };
  }
  return PLAIN;
}

/** Each marker's look: the preview's forecast where it names the marker, else the server's standing; plain with neither. */
export function looksOf(p: Projection, game: GameInfo, standings: readonly ObjectiveStanding[],
  preview?: ReadonlyMap<string, ObjectiveForecast>): Map<string, ObjectiveLook> {
  const names = new Names(game, p);
  const byMarker = new Map(standings.map((s) => [s.markerId, s]));
  const looks = new Map<string, ObjectiveLook>();
  for (const m of objectiveMarkers(p)) {
    const s = byMarker.get(m.id);
    const f = preview?.get(m.id) ?? (s === undefined ? null : forecastOf(p, game, s));
    looks.set(m.id, f === null ? PLAIN : lookOf(game, names, holderOf(p, m.id), f));
  }
  return looks;
}

export function sentence(names: Names, holder: string | null, outcome: ObjectiveOutcome, team: string | null | undefined): string {
  if (outcome === 'taken' && team !== null && team !== undefined)
    return team === holder ? `${names.team(team)} keeps it at round end` : `${names.team(team)} takes it at round end`;
  if (outcome === 'destroyed' && team !== null && team !== undefined) return `${names.team(team)} destroys it at round end`;
  if (outcome === 'contested') return holder === null ? 'Contested: stays neutral at round end' : 'Contested: goes neutral at round end';
  return holder !== null ? `Nobody in range: it stays with ${names.team(holder)}` : 'Nobody in range: it stays neutral';
}

/** The hover panel for one marker, or null when the server sent no standing for it. */
export function objectiveHoverOf(p: Projection, game: GameInfo, marker: string, standing: ObjectiveStanding | undefined): ObjectiveHover | null {
  if (standing === undefined) return null;
  const names = new Names(game, p);
  const holder = holderOf(p, marker);
  const unitOrdinal = (u: string) => teamOf(p, game, u)?.ordinal ?? 0;
  return {
    title: holder !== null ? `${names.marker(marker)} · ${names.team(holder)}` : `${names.marker(marker)} · neutral`,
    titleOrdinal: ordinalOf(game, holder),
    forecast: sentence(names, holder, standing.outcome, standing.teamId),
    note: CAVEAT,
    counting: standing.counting.map((c) => ({ text: `${names.unit(c.unitId)} · ${c.inches.toFixed(1)}"`, ordinal: unitOrdinal(c.unitId) })),
    notCounting: standing.notCounting.map((x) => ({ text: `${names.unit(x.unitId)} · ${x.reason}: can't seize or contest`, ordinal: unitOrdinal(x.unitId) })),
  };
}

// --- ObjectiveReach: the server names both outcomes; the page measures the ghosts. ---

/** Tabletop.Geometry's distance tolerance, which GfObjectives adds to the range too. */
const EPSILON = 1e-6;

/** Base edge to a point, Distance.EdgeToEdge: the page passes Geometry's, the tests a circle's. */
export type EdgeToPoint = (m: PlacedModel, x: number, y: number) => number;

/** A point as a base for Geometry.edgeToEdge: a circle this wide, its radius added back. */
const POINT_BASE = 1e-4;
/** Distance.EdgeToEdge from a base to a point, on the page's Geometry: the point as a base too small to matter (its radius added back). */
export const edgeToPointOf = (g: { edgeToEdge(a: PlacedModel, b: PlacedModel): number }): EdgeToPoint => (m, x, y) =>
  g.edgeToEdge(m, { body: { base: { shape: 'circle', a: POINT_BASE, b: POINT_BASE }, height: 0 }, placement: { position: { x, y, z: 0 }, yaw: { degrees: 0 } } })
  + POINT_BASE / 2;

export interface ObjectivePreview { readonly markerId: string; readonly reached: boolean; readonly forecast: ObjectiveForecast }

export const reaches = (models: readonly PlacedModel[], x: number, y: number, range: number, edge: EdgeToPoint): boolean =>
  models.some((m) => edge(m, x, y) <= range + EPSILON);

const moverOf = (p: Projection, legal: MoveRegion): string | undefined =>
  legal.modelIds.map((id) => p.models.get(id)?.unitId).find((u): u is string => u !== undefined);

/** Each marker the Ask names after the move as placed (unitModels: every model of the moving unit where it would stand). */
export function previewsOf(p: Projection, game: GameInfo, legal: MoveRegion, unitModels: readonly PlacedModel[], range: number,
  standings: readonly ObjectiveStanding[], edge: EdgeToPoint): ObjectivePreview[] {
  const outcomes = legal.objectives ?? [];
  if (outcomes.length === 0) return [];
  const markers = new Map(objectiveMarkers(p).map((m) => [m.id, m]));
  const mover = moverOf(p, legal);
  const moverTeam = mover === undefined ? undefined : teamOf(p, game, mover)?.id;
  const byMarker = new Map(standings.map((s) => [s.markerId, s]));
  const previews: ObjectivePreview[] = [];
  for (const o of outcomes) {
    const marker = markers.get(o.markerId);
    if (marker === undefined) continue;
    const reached = reaches(unitModels, marker.position.x, marker.position.y, range, edge);
    const outcome = reached ? o.reachedOutcome : o.missedOutcome;
    const team = (reached ? o.reachedTeamId : o.missedTeamId) ?? null;
    let contesting: string[] = [];
    if (outcome === 'contested') {
      const others = (byMarker.get(o.markerId)?.counting ?? []).map((c) => c.unitId).filter((u) => u !== mover);
      const teams = others.map((u) => teamOf(p, game, u)?.id).filter((t): t is string => t !== undefined);
      if (reached && moverTeam !== undefined) teams.push(moverTeam);
      contesting = [...new Set(teams)];
    }
    previews.push({ markerId: o.markerId, reached, forecast: { outcome, teamId: team, contesting } });
  }
  return previews;
}

export const forecastsOf = (previews: readonly ObjectivePreview[]): Map<string, ObjectiveForecast> =>
  new Map(previews.map((x) => [x.markerId, x.forecast]));

/** The decision box's lines: one per marker whose forecast the move changes, or why the unit may not seize once it reaches a marker. */
export function objectiveLines(p: Projection, game: GameInfo, legal: MoveRegion, previews: readonly ObjectivePreview[],
  standings: readonly ObjectiveStanding[], unitModels: readonly PlacedModel[], range: number, edge: EdgeToPoint): string[] {
  const names = new Names(game, p);
  if (legal.cannotHoldReason !== undefined && legal.cannotHoldReason !== null) {
    const mover = moverOf(p, legal);
    return objectiveMarkers(p).some((m) => reaches(unitModels, m.position.x, m.position.y, range, edge))
      ? [`${names.unit(mover ?? '')} can't seize or contest objectives this round: ${legal.cannotHoldReason}`] : [];
  }
  const byMarker = new Map(standings.map((s) => [s.markerId, s]));
  const lines: string[] = [];
  for (const x of previews) {
    const before = byMarker.get(x.markerId);
    if (before !== undefined && before.outcome === x.forecast.outcome && (before.teamId ?? null) === x.forecast.teamId) continue;
    lines.push(`${names.marker(x.markerId)}: ${sentence(names, holderOf(p, x.markerId), x.forecast.outcome, x.forecast.teamId)}, ${CAVEAT}`);
  }
  return lines;
}
