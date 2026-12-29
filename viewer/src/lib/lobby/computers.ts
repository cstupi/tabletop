// viewer/src/lib/lobby/computers.ts
// ComputerSeats (libs/Tabletop.Protocol/Computers.cs), and TeamColumns.cs's ColumnComputer and ComputerRow: where the AI may sit down, and what
// the creator may do about it (AI opponent spec → In the lobby).

import type { AddComputer, ComputerArmy, ComputerOffer, GameInfo, Participant, RemoveComputer, SetComputerLevel, SetComputerSize } from '../protocol/wire.generated';

export interface ComputerChoice { readonly text: string; readonly edit: AddComputer | SetComputerLevel }
export interface SizeChoice { readonly text: string; readonly edit: SetComputerSize }
/** A column's Add AI: a menu of levels, each at either size where the server has large armies, or the line that says why not. */
export interface ColumnComputer { readonly teamId: string; readonly levels: readonly ComputerChoice[]; readonly why: string | null }
/** What the creator may do on the AI's row: its level's menu, its army's size until play starts (empty where there is no choice), and Remove. */
export interface ComputerRow {
  readonly level: string; readonly levels: readonly ComputerChoice[]; readonly large: boolean; readonly sizes: readonly SizeChoice[]; readonly remove: RemoveComputer;
}

const word = (level: string): string => level.slice(0, 1).toUpperCase() + level.slice(1);

/** "2,000 pts", in every locale. */
export const pointsText = (points: number): string => `${points.toLocaleString('en-US')} pts`;

/** ComputerSeats.ArmyOf: the army a seat brings, said by its id's last eight digits; null when the offer names none. */
export const armyOf = (offer: ComputerOffer, seat: string): ComputerArmy | null =>
  offer.armies.length === 0 ? null : offer.armies[parseInt(seat.replaceAll('-', '').slice(24), 16) % offer.armies.length]!;

/** The army the seat brings, at the size it is set to. */
export function armyOfSeat(offer: ComputerOffer, seat: Participant): ComputerArmy | null {
  const army = armyOf(offer, seat.id);
  return army !== null && seat.computerLarge === true && offer.largePoints !== undefined ? { ...army, points: offer.largePoints } : army;
}

/** The usual size, then the large one; null where there is no choice. */
const sizesOf = (offer: ComputerOffer): readonly [number, number] | null =>
  offer.largePoints === undefined || offer.armies.length === 0 ? null : [offer.armies[0]!.points, offer.largePoints];

/** ComputerSeats.ProblemOn: why none may sit down on this team now; null when one may. */
export function problemOn(game: GameInfo, offer: ComputerOffer, teamId: string): string | null {
  if (game.gameRules !== offer.gameRules) return `Needs ${offer.ruleSet}`;
  if (game.schedulerShape !== 'alternating-activation') return 'Needs alternating activation';
  if (game.teams.length !== 2) return 'Needs two teams';
  const person = game.participants.some((p) => p.teamId !== undefined && p.teamId !== teamId && p.computer === undefined && p.left !== true);
  return person ? null : 'Take the other team first';
}

export function columnComputer(game: GameInfo, offer: ComputerOffer, teamId: string): ColumnComputer {
  const sizes = sizesOf(offer);
  const levels: ComputerChoice[] = sizes === null
    ? offer.levels.map((level) => ({ text: word(level), edit: { kind: 'add_computer', teamId, level } }))
    : sizes.flatMap((points, i) => offer.levels.map((level): ComputerChoice => ({
      text: `${word(level)} · ${pointsText(points)}`, edit: { kind: 'add_computer', teamId, level, ...(i === 1 ? { large: true } : {}) },
    })));
  return { teamId, why: problemOn(game, offer, teamId), levels };
}

export const computerRow = (game: GameInfo, p: Participant, offer: ComputerOffer): ComputerRow | null => p.computer === undefined ? null : {
  level: p.computer, remove: { kind: 'remove_computer', participantId: p.id }, large: p.computerLarge === true,
  levels: offer.levels.map((level) => ({ text: word(level), edit: { kind: 'set_computer_level', participantId: p.id, level } })),
  sizes: game.status === 'playing' ? [] : (sizesOf(offer) ?? []).map((points, i) => ({ text: pointsText(points), edit: { kind: 'set_computer_size', participantId: p.id, large: i === 1 } })),
};

/** The AI plays its team alone. */
export const hasComputer = (game: GameInfo, teamId: string): boolean => game.participants.some((p) => p.teamId === teamId && p.computer !== undefined);
