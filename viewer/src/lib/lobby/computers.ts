// viewer/src/lib/lobby/computers.ts
// ComputerSeats (libs/Tabletop.Protocol/Computers.cs), and TeamColumns.cs's ColumnComputer and ComputerRow: where the AI may sit down, and what
// the creator may do about it (AI opponent spec → In the lobby).

import type { AddComputer, ComputerArmy, ComputerOffer, GameInfo, Participant, RemoveComputer, SetComputerLevel } from '../protocol/wire.generated';

export interface ComputerChoice { readonly text: string; readonly edit: AddComputer | SetComputerLevel }
/** A column's Add AI: a menu of levels, or the line that says why not. */
export interface ColumnComputer { readonly teamId: string; readonly levels: readonly ComputerChoice[]; readonly why: string | null }
/** What the creator may do on the AI's row: its level's menu, and Remove. */
export interface ComputerRow { readonly level: string; readonly levels: readonly ComputerChoice[]; readonly remove: RemoveComputer }

const word = (level: string): string => level.slice(0, 1).toUpperCase() + level.slice(1);

/** ComputerSeats.ArmyOf: the army a seat brings, said by its id's last eight digits; null when the offer names none. */
export const armyOf = (offer: ComputerOffer, seat: string): ComputerArmy | null =>
  offer.armies.length === 0 ? null : offer.armies[parseInt(seat.replaceAll('-', '').slice(24), 16) % offer.armies.length]!;

/** ComputerSeats.ProblemOn: why none may sit down on this team now; null when one may. */
export function problemOn(game: GameInfo, offer: ComputerOffer, teamId: string): string | null {
  if (game.gameRules !== offer.gameRules) return `Needs ${offer.ruleSet}`;
  if (game.schedulerShape !== 'alternating-activation') return 'Needs alternating activation';
  if (game.teams.length !== 2) return 'Needs two teams';
  const person = game.participants.some((p) => p.teamId !== undefined && p.teamId !== teamId && p.computer === undefined && p.left !== true);
  return person ? null : 'Take the other team first';
}

export const columnComputer = (game: GameInfo, offer: ComputerOffer, teamId: string): ColumnComputer => ({
  teamId, why: problemOn(game, offer, teamId), levels: offer.levels.map((level) => ({ text: word(level), edit: { kind: 'add_computer', teamId, level } })),
});

export const computerRow = (p: Participant, offer: ComputerOffer): ComputerRow | null => p.computer === undefined ? null : {
  level: p.computer, remove: { kind: 'remove_computer', participantId: p.id },
  levels: offer.levels.map((level) => ({ text: word(level), edit: { kind: 'set_computer_level', participantId: p.id, level } })),
};

/** The AI plays its team alone. */
export const hasComputer = (game: GameInfo, teamId: string): boolean => game.participants.some((p) => p.teamId === teamId && p.computer !== undefined);
